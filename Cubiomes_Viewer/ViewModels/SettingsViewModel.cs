using System.Collections.Frozen;
using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Engine.Service.StructureServ;
using Cubiomes_Viewer.Engine.Service.TileServ;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;
using Cubiomes_Viewer.Service.DensityServ;
using Cubiomes_Viewer.Service.ThemeServ;
using Cubiomes_Viewer.Service.UiZoomServ;
using Cubiomes_Viewer.Service.WindowServ;

namespace Cubiomes_Viewer.ViewModels;

public sealed partial class SettingsViewModel : ViewModelBase
{
    private const long BytesPerMegabyte = 1024 * 1024;
    private const double SmallMarkerScale = 1;
    private const double NormalMarkerScale = 2;
    private const double LargeMarkerScale = 3;
    private const int MaxGridSpacing = 1_000_000;

    public string Title { get; } = "Settings";
    public string AppearanceLabel { get; } = "Appearance";
    public string ThemeLabel { get; } = "Theme";
    public string DensityLabel { get; } = "Density";
    public string UiZoomLabel { get; } = "Interface size";
    public string MapLabel { get; } = "Map";
    public string SmoothMotionLabel { get; } = "Smooth motion";
    public string BiomeReliefLabel { get; } = "Shade the biome map by terrain height";
    public string BiomeReliefHint { get; } = "Hills and valleys show on the biome map. The heights are generated next to the biomes, so the map fills in more slowly. The Nether and Beta 1.7 have none.";
    public string ChestLootLabel { get; } = "Show what chests hold";
    public string ChestLootHint { get; } = "A picked structure lists its chests and what the game fills them with, and structure and stronghold conditions can ask for an item in them.";
    public string CacheLabel { get; } = "Tile cache (MB)";
    public string GridSpacingLabel { get; } = "Grid lines every, in blocks";
    public string GridMultiplierLabel { get; } = "Zoomed out, spaced wider by";
    public string MarkerSizeLabel { get; } = "Marker size";
    public string ZoomLimitsLabel { get; } = "When structures are marked";
    public string ZoomLimitsHint { get; } = "A structure type is marked while the map shows at most this many blocks per pixel, with markers too close together grouped. Higher limits show more at once but take longer to work out.";
    public string StartLabel { get; } = "Start";
    public string RestoreLabel { get; } = "Open the last world and search";
    public string RestoreHint { get; } = "When off, the app starts with a random seed and an empty search.";
    public string RememberWindowLabel { get; } = "Remember the window size and position";
    public string ExportLabel { get; } = "Export";
    public string CsvSeparatorLabel { get; } = "CSV separator";
    public string DiagnosticsLabel { get; } = "Diagnostics";
    public decimal MinCacheMegabytes { get; } = MapSettings.MinCacheMegabytes;
    public decimal MaxCacheMegabytes { get; } = MapSettings.MaxCacheMegabytes;
    public decimal MinGridSpacingValue { get; } = 1;
    public decimal MaxGridSpacingValue { get; } = MaxGridSpacing;

    [ObservableProperty]
    public partial ComboChoice<AppTheme>? SelectedTheme { get; set; }

    [ObservableProperty]
    public partial ComboChoice<UiDensity>? SelectedDensity { get; set; }

    [ObservableProperty]
    public partial ComboChoice<int>? SelectedUiZoom { get; set; }

    [ObservableProperty]
    public partial bool SmoothMotion { get; set; } = true;

    [ObservableProperty]
    public partial bool BiomeRelief { get; set; }

    [ObservableProperty]
    public partial bool ShowChestLoot { get; set; }

    [ObservableProperty]
    public partial decimal? CacheMegabytes { get; set; } = MapSettings.DefaultCacheMegabytes;

    [ObservableProperty]
    public partial decimal? GridSpacing { get; set; } = MapSettings.DefaultGridSpacing;

    [ObservableProperty]
    public partial ComboChoice<int>? SelectedGridMultiplier { get; set; }

    [ObservableProperty]
    public partial ComboChoice<MarkerSize>? SelectedMarkerSize { get; set; }

    [ObservableProperty]
    public partial bool RestoreLastSession { get; set; } = true;

    [ObservableProperty]
    public partial bool RememberWindow { get; set; } = true;

    [ObservableProperty]
    public partial ComboChoice<CsvSeparator>? SelectedCsvSeparator { get; set; }

    /// <summary>Whether the app has a window whose size and position can be kept, as on the desktop.</summary>
    public bool CanRememberWindow { get; }

    public ObservableCollection<ComboChoice<AppTheme>> Themes { get; } =
    [
        new() { Display = "System", Value = AppTheme.System },
        new() { Display = "Light", Value = AppTheme.Light },
        new() { Display = "Dark", Value = AppTheme.Dark },
    ];

    public ObservableCollection<ComboChoice<UiDensity>> Densities { get; } =
    [
        new() { Display = "Roomy", Value = UiDensity.Roomy },
        new() { Display = "Compact", Value = UiDensity.Compact },
    ];

    public ObservableCollection<ComboChoice<int>> UiZooms { get; } =
    [
        new() { Display = "100 %", Value = AppearanceSettings.DefaultUiZoom },
        new() { Display = "125 %", Value = 125 },
        new() { Display = "150 %", Value = 150 },
        new() { Display = "200 %", Value = 200 },
    ];

    public ObservableCollection<ComboChoice<int>> GridMultipliers { get; } =
    [
        new() { Display = "2 (doubling)", Value = 2 },
        new() { Display = "4", Value = 4 },
        new() { Display = "5", Value = 5 },
        new() { Display = "10 (decimal)", Value = 10 },
    ];

    public ObservableCollection<ComboChoice<MarkerSize>> MarkerSizes { get; } =
    [
        new() { Display = "Small", Value = MarkerSize.Small },
        new() { Display = "Normal", Value = MarkerSize.Normal },
        new() { Display = "Large", Value = MarkerSize.Large },
    ];

    public ObservableCollection<ComboChoice<CsvSeparator>> CsvSeparators { get; } =
    [
        new() { Display = "Comma ( , )", Value = CsvSeparator.Comma },
        new() { Display = "Semicolon ( ; )", Value = CsvSeparator.Semicolon },
        new() { Display = "Tab", Value = CsvSeparator.Tab },
    ];

    /// <summary>Every structure type the map can mark, with how far out it is marked.</summary>
    public ObservableCollection<StructureZoomLimitViewModel> ZoomLimits { get; } = [];

    public WorldSettingsViewModel World { get; }
    public UpdateViewModel Updates { get; }
    public SelfTestViewModel SelfTest { get; }

    private readonly MapViewModel _map;
    private readonly SearchSetupViewModel _searchSetup;
    private readonly ISettingsService _settingsService;
    private readonly IThemeService _themeService;
    private readonly IDensityService _densityService;
    private readonly IUiZoomService _uiZoomService;
    private readonly IMapTileService _tileService;
    private readonly IStructureCatalog _structureCatalog;
    private readonly IStructureFinder _structureFinder;
    private readonly IVersionCatalog _versionCatalog;
    private bool _isShowingSettings;

    private ComboChoice<UiDensity> DefaultDensity => Densities.First(choice => choice.Value == AppearanceSettings.DefaultDensity);

    public SettingsViewModel(MapViewModel map, SearchSetupViewModel searchSetup, WorldSettingsViewModel world, UpdateViewModel updates, SelfTestViewModel selfTest,
        ISettingsService settingsService, IThemeService themeService, IDensityService densityService, IUiZoomService uiZoomService, IMapTileService tileService, IStructureCatalog structureCatalog,
        IStructureFinder structureFinder, IVersionCatalog versionCatalog, IWindowService windowService)
    {
        _map = map;
        _searchSetup = searchSetup;
        _settingsService = settingsService;
        _themeService = themeService;
        _densityService = densityService;
        _uiZoomService = uiZoomService;
        _tileService = tileService;
        _structureCatalog = structureCatalog;
        _structureFinder = structureFinder;
        _versionCatalog = versionCatalog;
        World = world;
        Updates = updates;
        SelfTest = selfTest;
        CanRememberWindow = windowService.HasWindows;
        ShowWithoutStoring(() =>
        {
            SelectedTheme = Themes[0];
            SelectedDensity = DefaultDensity;
            SelectedUiZoom = UiZooms[0];
            SelectedGridMultiplier = GridMultipliers[0];
            SelectedMarkerSize = MarkerSizes[1];
            SelectedCsvSeparator = CsvSeparators[0];
            ShowZoomLimits([]);
        });
    }

    /// <summary>Shows and applies the stored settings; called once they are loaded.</summary>
    public void ShowSettings()
    {
        World.ShowSettings();
        Updates.ShowSettings();

        var settings = _settingsService.Current;
        ShowWithoutStoring(() =>
        {
            SelectedTheme = Themes.FirstOrDefault(choice => choice.Value == settings.Appearance.Theme) ?? Themes[0];
            SelectedDensity = Densities.FirstOrDefault(choice => choice.Value == settings.Appearance.Density) ?? DefaultDensity;
            SelectedUiZoom = UiZooms.FirstOrDefault(choice => choice.Value == settings.Appearance.UiZoom) ?? UiZooms[0];
            SmoothMotion = settings.Map.SmoothMotion;
            BiomeRelief = settings.Map.BiomeRelief;
            ShowChestLoot = settings.Map.ShowChestLoot;
            CacheMegabytes = ClampCacheMegabytes(settings.Map.CacheMegabytes);
            GridSpacing = ClampGridSpacing(settings.Map.GridSpacing);
            SelectedGridMultiplier = GridMultipliers.FirstOrDefault(choice => choice.Value == settings.Map.GridMultiplier) ?? GridMultipliers[0];
            SelectedMarkerSize = MarkerSizes.FirstOrDefault(choice => choice.Value == settings.Map.MarkerSize) ?? MarkerSizes[1];
            RestoreLastSession = settings.Session.RestoreLastSession;
            RememberWindow = settings.Session.RememberWindow;
            SelectedCsvSeparator = CsvSeparators.FirstOrDefault(choice => choice.Value == settings.Export.CsvSeparator) ?? CsvSeparators[0];
            ShowZoomLimits(settings.Map.ZoomLimits);
        });

        Apply();
    }

    partial void OnSelectedThemeChanged(ComboChoice<AppTheme>? value) => Store(settings => settings.Appearance.Theme = value?.Value ?? AppTheme.System);

    partial void OnSelectedDensityChanged(ComboChoice<UiDensity>? value) => Store(settings => settings.Appearance.Density = value?.Value ?? AppearanceSettings.DefaultDensity);

    partial void OnSelectedUiZoomChanged(ComboChoice<int>? value) => Store(settings => settings.Appearance.UiZoom = value?.Value ?? AppearanceSettings.DefaultUiZoom);

    partial void OnSmoothMotionChanged(bool value) => Store(settings => settings.Map.SmoothMotion = value);

    partial void OnBiomeReliefChanged(bool value) => Store(settings => settings.Map.BiomeRelief = value);

    partial void OnShowChestLootChanged(bool value) => Store(settings => settings.Map.ShowChestLoot = value);

    partial void OnCacheMegabytesChanged(decimal? value)
    {
        if (value is { } megabytes)
            Store(settings => settings.Map.CacheMegabytes = (int)megabytes);
    }

    partial void OnGridSpacingChanged(decimal? value)
    {
        if (value is { } spacing)
            Store(settings => settings.Map.GridSpacing = (int)Math.Clamp(Math.Round(spacing), 1, MaxGridSpacing));
    }

    partial void OnSelectedGridMultiplierChanged(ComboChoice<int>? value) => Store(settings => settings.Map.GridMultiplier = value?.Value ?? MapSettings.DefaultGridMultiplier);

    partial void OnSelectedMarkerSizeChanged(ComboChoice<MarkerSize>? value) => Store(settings => settings.Map.MarkerSize = value?.Value ?? MarkerSize.Normal);

    partial void OnRestoreLastSessionChanged(bool value) => Store(settings => settings.Session.RestoreLastSession = value);

    partial void OnRememberWindowChanged(bool value) => Store(settings => settings.Session.RememberWindow = value);

    partial void OnSelectedCsvSeparatorChanged(ComboChoice<CsvSeparator>? value) => Store(settings => settings.Export.CsvSeparator = value?.Value ?? CsvSeparator.Comma);

    private void OnZoomLimitChanged(StructureZoomLimitViewModel limit)
        => Store(settings => settings.Map.ZoomLimits = [.. ZoomLimits.Where(row => row.IsChanged).Select(row => new StructureZoomLimit { Type = row.Type, MaxBlocksPerPixel = row.SelectedLimit?.Value ?? row.DefaultLimit })]);

    private void ShowZoomLimits(IReadOnlyList<StructureZoomLimit> stored)
    {
        ZoomLimits.Clear();
        var structures = _structureCatalog.Structures;
        foreach (var structure in structures)
        {
            var name = structures.Count(other => other.Name == structure.Name) > 1 ? $"{structure.Name} ({DescribeDimension(structure)})" : structure.Name;
            var limit = stored.LastOrDefault(entry => entry.Type == structure.Type)?.MaxBlocksPerPixel ?? structure.MaxBlocksPerPixel;
            ZoomLimits.Add(new StructureZoomLimitViewModel(structure.Type, name, structure.MaxBlocksPerPixel, limit, OnZoomLimitChanged));
        }
    }

    private string DescribeDimension(StructureInfo structure)
        => _structureFinder.TryGetPlacement(structure.Type, _versionCatalog.Newest, out var placement) ? placement.Dimension.ToString() : string.Empty;

    /// <summary>Shows values without storing them, as they are either the stored ones or defaults standing in until those are loaded.</summary>
    private void ShowWithoutStoring(Action show)
    {
        _isShowingSettings = true;
        try
        {
            show();
        }
        finally
        {
            _isShowingSettings = false;
        }
    }

    private void Store(Action<AppSettings> change)
    {
        if (_isShowingSettings)
            return;

        change(_settingsService.Current);
        _settingsService.RequestSave();
        Apply();
    }

    private void Apply()
    {
        var settings = _settingsService.Current;
        _themeService.Apply(SelectedTheme?.Value ?? AppTheme.System);
        _densityService.Apply(SelectedDensity?.Value ?? AppearanceSettings.DefaultDensity);
        _uiZoomService.Apply(SelectedUiZoom?.Value ?? AppearanceSettings.DefaultUiZoom);
        _map.SmoothMotion = settings.Map.SmoothMotion;
        _map.BiomeRelief = settings.Map.BiomeRelief;
        _map.ShowChestLoot = settings.Map.ShowChestLoot;
        _searchSetup.ShowChestLoot = settings.Map.ShowChestLoot;
        _map.GridSpacing = ClampGridSpacing(settings.Map.GridSpacing);
        _map.GridMultiplier = SelectedGridMultiplier?.Value ?? MapSettings.DefaultGridMultiplier;
        _map.MarkerScale = GetMarkerScale(SelectedMarkerSize?.Value ?? MarkerSize.Normal);
        _map.MarkerZoomLimits = settings.Map.ZoomLimits.GroupBy(limit => limit.Type).ToFrozenDictionary(group => group.Key, group => group.Last().MaxBlocksPerPixel);
        _tileService.CacheBudgetBytes = ClampCacheMegabytes(settings.Map.CacheMegabytes) * BytesPerMegabyte;
    }

    private static int ClampCacheMegabytes(int megabytes) => Math.Clamp(megabytes, MapSettings.MinCacheMegabytes, MapSettings.MaxCacheMegabytes);

    private static int ClampGridSpacing(int spacing) => Math.Clamp(spacing, 1, MaxGridSpacing);

    private static double GetMarkerScale(MarkerSize size) => size switch
    {
        MarkerSize.Small => SmallMarkerScale,
        MarkerSize.Normal => NormalMarkerScale,
        MarkerSize.Large => LargeMarkerScale,
        _ => throw new NotSupportedException($"Unsupported marker size: {size}"),
    };
}
