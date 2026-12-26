using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Search;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Service.AnalysisServ;
using Cubiomes_Viewer.Engine.Service.SeedServ;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Engine.Service.StructureServ;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;
using Cubiomes_Viewer.Service.CsvServ;
using Cubiomes_Viewer.Service.MapStyleServ;
using Cubiomes_Viewer.Service.NotificationServ;
using Cubiomes_Viewer.Service.ProgressServ;
using Cubiomes_Viewer.Service.StorageServ;
using Cubiomes_Viewer.Service.StructureDescriptionServ;

namespace Cubiomes_Viewer.ViewModels;

/// <summary>
/// The structures of the chosen types in what the map shows, nearest first, and the quads of hut-like structures, all of them
/// or only those in chosen biomes. Only the types and biomes of the dimension the map shows are offered.
/// </summary>
public sealed partial class StructureAnalysisViewModel : AnalysisTabViewModel
{
    public override string Title { get; } = "Structures";
    public override string RunLabel { get; } = "List structures";
    public string TypesLabel { get; } = "Structures";
    public string DescribeLabel { get; } = "With their details";
    public string QuadsLabel { get; } = "Also list quads of";
    public string QuadTypeLabel { get; } = "Structure";
    public string QuadQualityLabel { get; } = "At least as close as";
    public string BiomesLabel { get; } = "Only in chosen biomes";
    public string ModeLabel { get; } = "What has to lie in them";
    public string ModeHint { get; } = "The middle is the spot whose biome let the game place the structure. Mineshafts, nether fortresses and end cities are looked at piece by piece; of villages, bastions, ancient cities and trial chambers only the start piece is known, and of mansions, shipwrecks and others of unknown size only the middle. The structures of a quad count as one. Ancient cities, trial chambers and geodes count with the biome at their depth, everything else with the one at the surface.";

    [ObservableProperty]
    public partial bool Describe { get; set; } = true;

    [ObservableProperty]
    public partial bool ListQuads { get; set; }

    [ObservableProperty]
    public partial ComboChoice<StructureType>? SelectedQuadType { get; set; }

    [ObservableProperty]
    public partial ComboChoice<QuadQuality>? SelectedQuadQuality { get; set; }

    [ObservableProperty]
    public partial bool FilterBiomes { get; set; }

    /// <summary>
    /// Picks among the biomes of the dimension the map shows; every dimension keeps its own choice. It is made when the filter is
    /// first turned on, as loading the icons of all biomes would slow down the start of the app.
    /// </summary>
    [ObservableProperty]
    public partial BiomePickerViewModel? Picker { get; private set; }

    [ObservableProperty]
    public partial ComboChoice<StructureBiomeMode>? SelectedMode { get; set; }

    /// <summary>The structure types of the version and dimension the map shows, the ones on the map chosen to begin with.</summary>
    public ObservableCollection<MarkerToggleViewModel> Types { get; } = [];

    public IReadOnlyList<ComboChoice<StructureType>> QuadTypes { get; }
    public IReadOnlyList<ComboChoice<QuadQuality>> QuadQualities => QuadChoices.Qualities;

    public IReadOnlyList<ComboChoice<StructureBiomeMode>> Modes { get; } =
    [
        new() { Display = "Its middle", Value = StructureBiomeMode.Center },
        new() { Display = "Any part of it", Value = StructureBiomeMode.AnyPiece },
        new() { Display = "All of it", Value = StructureBiomeMode.EntireStructure },
    ];

    protected override string FileName { get; } = "structures.csv";

    private readonly IAnalysisService _analysis;
    private readonly IStructureCatalog _structureCatalog;
    private readonly IBiomeCatalog _biomeCatalog;
    private readonly IMapStyleService _styleService;
    private readonly IStructureDescriptionService _descriptions;
    private readonly WorldSession _session;
    private readonly MapViewModel _map;
    private readonly Dictionary<Dimension, BiomePickerViewModel> _pickers = [];
    private readonly HashSet<StructureType> _chosen = [];
    private bool _isChosenHere;

    public StructureAnalysisViewModel(AnalysisScopeViewModel scope, IAnalysisService analysis, IStructureCatalog structureCatalog, IBiomeCatalog biomeCatalog, IMapStyleService styleService, IStructureDescriptionService descriptions, WorldSession session, MapViewModel map, ISeedHistoryService seedHistory, IStorageService storage, ICsvService csv, ISettingsService settingsService, IProgressService progress, INotificationService notifications)
        : base(scope, session, map, seedHistory, storage, csv, settingsService, progress, notifications)
    {
        _analysis = analysis;
        _structureCatalog = structureCatalog;
        _biomeCatalog = biomeCatalog;
        _styleService = styleService;
        _descriptions = descriptions;
        _session = session;
        _map = map;
        QuadTypes = [.. QuadChoices.CreateTypeChoices(structureCatalog)];
        SelectedQuadType = QuadTypes[0];
        SelectedQuadQuality = QuadQualities[^1];
        SelectedMode = Modes[0];
        ChooseTheMapsStructures();
        session.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(WorldSession.Version) or nameof(WorldSession.Dimension))
            {
                ShowTypes();
                ShowPicker();
            }
        };
        map.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MapViewModel.VisibleStructures) && !_isChosenHere)
                ChooseTheMapsStructures();
        };
    }

    protected override async Task<AnalysisResult> AnalyseAsync(AnalysisView view, IProgress<double> progress, CancellationToken cancellationToken)
    {
        var worlds = Scope.GetWorlds(Dimension.Overworld);
        var (area, reference) = (view.Area, view.Reference);
        var biomeFilter = CreateBiomeFilter();
        StructureListRequest[] structures = [.. worlds.SelectMany(world => ChosenTypesOf(world.Version, view).Select(type => new StructureListRequest(world, type, area, reference, Describe, biomeFilter)))];
        QuadListRequest[] quads = ListQuads && SelectedQuadType is { } quadType && view.Dimension == Dimension.Overworld
            ? [.. worlds.Where(world => _analysis.FindQuadProblems(quadType.Value, world.Version, area).Count == 0).Select(world => new QuadListRequest(world, quadType.Value, area, reference, SelectedQuadQuality?.Value ?? QuadQuality.Barely, biomeFilter))]
            : [];
        if (structures.Length == 0 && quads.Length == 0)
            throw new InvalidOperationException("Choose at least one structure of this version and dimension; zoom in if the map shows too much for it.");

        var listings = await _analysis.ListStructuresAsync(structures, progress, cancellationToken);
        var quadListings = await _analysis.ListQuadsAsync(quads, cancellationToken: cancellationToken);
        List<(WorldKey World, AnalysisRow Row, string[] Fields)> entries = [.. CreateEntries(structures, listings), .. CreateEntries(quads, quadListings)];
        var multipleSeeds = worlds.Count > 1;

        var table = new CsvTable("Seed", "Structure", "X", "Z", "Distance", "Details", "Biomes");
        foreach (var entry in entries)
            table.Add(entry.Fields);
        return new AnalysisResult([.. entries.Select(entry => multipleSeeds ? entry.Row with { Title = Format($"{entry.Row.Title} · seed {entry.World.Seed}") } : entry.Row)], table, Format($"Found {SearchProgressText.Count(entries.Count, "structure")} in {SearchProgressText.Count(worlds.Count, "seed")}."));
    }

    private StructureBiomeFilter? CreateBiomeFilter()
    {
        if (!FilterBiomes)
            return null;
        if (Picker is not { Chosen.IsEmpty: false } picker)
            throw new InvalidOperationException("Choose at least one biome for the structures to lie in.");
        return new StructureBiomeFilter(picker.Chosen, SelectedMode?.Value ?? StructureBiomeMode.Center);
    }

    private IEnumerable<StructureType> ChosenTypesOf(McVersion version, AnalysisView view)
    {
        var available = _structureCatalog.GetAvailable(version, view.Dimension).Select(info => info.Type).ToHashSet();
        return _chosen.Where(type => available.Contains(type) && _analysis.FindStructureProblems(type, version, view.Area).Count == 0).Order();
    }

    /// <summary>The structures of each world, nearest first over all types.</summary>
    private IEnumerable<(WorldKey, AnalysisRow, string[])> CreateEntries(IReadOnlyList<StructureListRequest> requests, IReadOnlyList<StructureListing> listings)
        => requests.Zip(listings)
            .SelectMany(pair => pair.Second.Entries.Select(entry => (Request: pair.First, pair.Second.Dimension, Entry: entry)))
            .GroupBy(item => item.Request.World)
            .SelectMany(group => group.OrderBy(item => item.Entry.Position.SquaredDistanceTo(item.Request.Reference)))
            .Select(item => CreateEntry(item.Request, item.Dimension, item.Entry));

    /// <summary>A structure as a line that opens the dimension the structure generates in.</summary>
    private (WorldKey, AnalysisRow, string[]) CreateEntry(StructureListRequest request, Dimension dimension, StructureEntry entry)
    {
        var name = _structureCatalog.GetInfo(request.Type).Name;
        var details = entry.Details is { } known ? string.Join(", ", _descriptions.Describe(known, request.World.Version)) : string.Empty;
        var biomes = DescribeBiomes(entry.Biomes, request.World.Version);
        var pick = MapSelection.ForStructure(name, _styleService.GetStructureMarker(request.Type), entry.Position, request.Type, BlockPosText.ToDistance(request.Reference, entry.Position));
        var row = new AnalysisRow(name, DescribeLine(DescribePosition(entry.Position, request.Reference), biomes, details), request.World with { Dimension = dimension }, entry.Position, pick);
        return (request.World, row, [Format($"{request.World.Seed}"), name, Format($"{entry.Position.X}"), Format($"{entry.Position.Z}"), Format($"{entry.Position.DistanceTo(request.Reference):0.#}"), details, biomes]);
    }

    private IEnumerable<(WorldKey, AnalysisRow, string[])> CreateEntries(IReadOnlyList<QuadListRequest> requests, IReadOnlyList<QuadListing> listings)
        => requests.Zip(listings).SelectMany(pair => pair.Second.Entries.Select(entry => CreateEntry(pair.First, entry)));

    private (WorldKey, AnalysisRow, string[]) CreateEntry(QuadListRequest request, QuadEntry entry)
    {
        var name = Format($"Quad of {_structureCatalog.GetInfo(request.Type).Name.ToLowerInvariant()}s");
        var quality = QuadChoices.Qualities.FirstOrDefault(choice => choice.Value == entry.Quality)?.Display ?? entry.Quality.ToString();
        var details = Format($"{quality} · {entry.Generating} of 4 generate");
        var biomes = DescribeBiomes(entry.Biomes, request.World.Version);
        var row = new AnalysisRow(name, DescribeLine($"middle {DescribePosition(entry.Middle, request.Reference)}", biomes, details), request.World, entry.Middle);
        return (request.World, row, [Format($"{request.World.Seed}"), name, Format($"{entry.Middle.X}"), Format($"{entry.Middle.Z}"), Format($"{entry.Middle.DistanceTo(request.Reference):0.#}"), details, biomes]);
    }

    private string DescribeBiomes(BiomeSet biomes, McVersion version)
        => string.Join(", ", biomes.ToArray().Select(biome => _biomeCatalog.GetDisplayName(version, biome)).Order(StringComparer.Ordinal));

    private static string DescribeLine(string position, string biomes, string details)
        => string.Join(" · ", new[] { position, biomes.Length > 0 ? $"in {biomes}" : string.Empty, details }.Where(part => part.Length > 0));

    private void ShowTypes()
    {
        Types.Clear();
        foreach (var info in _structureCatalog.GetAvailable(_session.Version, _session.Dimension))
            Types.Add(new MarkerToggleViewModel(info.Name, _styleService.GetStructureMarker(info.Type), _chosen.Contains(info.Type), isChosen => Choose(info.Type, isChosen)));
    }

    partial void OnFilterBiomesChanged(bool value) => ShowPicker();

    private void ShowPicker()
    {
        if (!FilterBiomes)
            return;

        if (_pickers.TryGetValue(_session.Dimension, out var picker))
            picker.ShowVersion(_session.Version);
        else
            _pickers.Add(_session.Dimension, picker = CreatePicker(_session.Dimension));
        Picker = picker;
    }

    private BiomePickerViewModel CreatePicker(Dimension dimension)
        => new(BiomeSet.Empty, dimension, _session.Version, [.. DimensionChoices.Create(_styleService).Where(choice => choice.Value == dimension)], _biomeCatalog, _styleService);

    /// <summary>Chooses the structures the map shows, which load after this tab is made, until types are chosen here.</summary>
    private void ChooseTheMapsStructures()
    {
        _chosen.Clear();
        _chosen.UnionWith(_map.VisibleStructures.Count > 0 ? _map.VisibleStructures : [StructureType.Village]);
        ShowTypes();
    }

    private void Choose(StructureType type, bool isChosen)
    {
        _isChosenHere = true;
        if (isChosen)
            _chosen.Add(type);
        else
            _chosen.Remove(type);
    }
}
