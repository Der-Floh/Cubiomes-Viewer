using Avalonia.Headless.XUnit;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Engine.Data.Compute;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Service.ComputeServ;
using Cubiomes_Viewer.Engine.Service.MeasurementServ;
using Cubiomes_Viewer.Engine.Service.PinServ;
using Cubiomes_Viewer.Service.MapStyleServ;
using Cubiomes_Viewer.Service.NotificationServ;
using Cubiomes_Viewer.Service.StructureDescriptionServ;
using Cubiomes_Viewer.ViewModels;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.ViewModels;

public sealed class SelectionViewModelTests : IDisposable
{
    private const int SearchSide = 8192;
    private static readonly BlockPos _spawn = new(-544, -432);
    private static readonly BlockArea _searchArea = new(-SearchSide / 2, -SearchSide / 2, SearchSide, SearchSide);
    private static readonly JobPriority _priority = new(JobPriorityClass.Interactive);

    private readonly ServiceProvider _services = TestServices.Create();
    private readonly SelectionViewModel _selection;
    private readonly MapViewModel _map;
    private readonly WorldSession _session;
    private readonly IMapStyleService _styleService;
    private readonly IComputeService _computeService;

    public SelectionViewModelTests()
    {
        _selection = _services.GetRequiredService<SelectionViewModel>();
        _map = _services.GetRequiredService<MapViewModel>();
        _session = _services.GetRequiredService<WorldSession>();
        _styleService = _services.GetRequiredService<IMapStyleService>();
        _computeService = _services.GetRequiredService<IComputeService>();
        _session.Seed = 262;
    }

    public void Dispose() => _services.Dispose();

    [AvaloniaFact]
    public void Selection_Landmark_OpensTheCardWithItsNameAndPosition()
    {
        _map.Selection = new MapSelection("World spawn", _styleService.Spawn, _spawn);

        Assert.True(_selection.IsOpen);
        Assert.Equal("World spawn", _selection.Title);
        Assert.Same(_styleService.Spawn, _selection.Marker);
        Assert.Equal("X -544, Z -432  ·  Chunk -34, -27", _selection.PositionText);
        Assert.False(_selection.IsLoading);
        Assert.False(_selection.IsPin);
        Assert.Empty(_selection.Details);
        Assert.Empty(_selection.Boxes);
    }

    [AvaloniaFact]
    public void Selection_Spot_ShowsItsNoteAndItsBadge()
    {
        var marker = _styleService.GetDimensionMarker(Dimension.Overworld);
        _map.Selection = MapSelection.ForSpot("From the Overworld", new BlockPos(12, -7), "Overworld X 100, Z -50", marker,
            _styleService.GetPinLook(MarkerNames.Of(Dimension.Overworld)));

        Assert.True(_selection.IsOpen);
        Assert.Equal("From the Overworld", _selection.Title);
        Assert.Same(marker, _selection.Marker);
        Assert.False(_selection.IsPin);
        Assert.Equal("X 12, Z -7  ·  Chunk 0, -1", _selection.PositionText);
        Assert.Equal("Overworld X 100, Z -50", _selection.Note);
        Assert.Empty(_selection.Details);

        _map.Selection = new MapSelection("World spawn", _styleService.Spawn, _spawn);

        Assert.Empty(_selection.Note);
    }

    [AvaloniaFact]
    public void Selection_Pin_ShowsItsLookAndStoresAnotherOnePicked()
    {
        var pin = _services.GetRequiredService<IPinService>().Add(_map.World.Seed, _map.World.Dimension, _spawn);

        _map.Selection = MapSelection.ForPin(pin);

        Assert.True(_selection.IsPin);
        Assert.Equal(MapSelection.PinName, _selection.Title);
        Assert.Equal("X -544, Z -432  ·  Chunk -34, -27", _selection.PositionText);
        Assert.Same(_styleService.PlainPin, _selection.SelectedPinLook?.Look);
        Assert.Equal(_selection.PinLooks.Count, _selection.PinLooks.Select(choice => choice.Look).Distinct().Count());
        Assert.Equal(_selection.PinLooks.Count, _selection.PinLooks.Select(choice => choice.Display).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(_selection.PinLooks, choice => choice.Display == "Stronghold");

        _selection.SelectedPinLook = _selection.PinLooks.Single(choice => choice.Display == "Village");

        Assert.Equal("Village", pin.Icon);
    }

    [AvaloniaFact]
    public void Selection_PinWithAnIcon_ShowsThatLook()
    {
        var pins = _services.GetRequiredService<IPinService>();
        var pin = pins.Add(_map.World.Seed, _map.World.Dimension, _spawn);
        pins.SetIcon(pin, MarkerNames.Stronghold);

        _map.Selection = MapSelection.ForPin(pin);

        Assert.Equal("Stronghold", _selection.SelectedPinLook?.Display);
        Assert.Equal(MarkerNames.Stronghold, pin.Icon);
    }

    [AvaloniaFact]
    public void Name_TypedForAPin_NamesThePinAndShowsItWhenPickedAgain()
    {
        var pin = _services.GetRequiredService<IPinService>().Add(_map.World.Seed, _map.World.Dimension, _spawn);
        _map.Selection = MapSelection.ForPin(pin);
        Assert.Equal(string.Empty, _selection.Name);
        Assert.Equal(MapSelection.PinName, _selection.NamePlaceholder);

        _selection.Name = "Base camp ";
        _map.Selection = null;
        _map.Selection = MapSelection.ForPin(pin);

        Assert.Equal("Base camp", pin.Name);
        Assert.Equal("Base camp", _selection.Name);
        Assert.Equal("Base camp", _map.Selection.Name);
    }

    [AvaloniaFact]
    public void Remove_PickedPin_TakesItAwayAndClosesTheCallout()
    {
        var pins = _services.GetRequiredService<IPinService>();
        var pin = pins.Add(_map.World.Seed, _map.World.Dimension, _spawn);
        _map.Selection = MapSelection.ForPin(pin);

        _selection.RemoveCommand.Execute(null);

        Assert.Empty(pins.GetPins(_map.World.Seed, _map.World.Dimension));
        Assert.Null(_map.Selection);
        Assert.False(_selection.IsOpen);
    }

    [AvaloniaFact]
    public void Selection_Measurement_ShowsItsEndsAndLengthAndTakesAName()
    {
        var measurement = _services.GetRequiredService<IMeasurementService>().Add(_map.World.Seed, _map.World.Dimension, new BlockPos(10, -20), new BlockPos(40, 20));

        _map.Selection = MapSelection.ForMeasurement(measurement);

        Assert.True(_selection.IsOpen);
        Assert.True(_selection.IsNamable);
        Assert.False(_selection.IsPin);
        Assert.Null(_selection.Marker);
        Assert.Equal("From X 10, Z -20 to X 40, Z 20", _selection.PositionText);
        Assert.Equal("50 blocks  ·  X +30, Z +40", _selection.Note);
        Assert.Equal((string.Empty, MapSelection.MeasurementName), (_selection.Name, _selection.NamePlaceholder));
        Assert.Equal(("Name the measurement", "Remove measurement"), (_selection.NameLabel, _selection.RemoveLabel));

        _selection.Name = " Rail line ";

        Assert.Equal("Rail line", measurement.Name);
    }

    [AvaloniaFact]
    public void Remove_PickedMeasurement_TakesItAwayAndClosesTheCallout()
    {
        var measurements = _services.GetRequiredService<IMeasurementService>();
        var measurement = measurements.Add(_map.World.Seed, _map.World.Dimension, new BlockPos(0, 0), new BlockPos(3, 4));
        _map.Selection = MapSelection.ForMeasurement(measurement);

        _selection.RemoveCommand.Execute(null);

        Assert.Empty(measurements.GetMeasurements(_map.World.Seed, _map.World.Dimension));
        Assert.Null(_map.Selection);
        Assert.False(_selection.IsOpen);
    }

    [AvaloniaFact]
    public async Task Selection_EndCity_LoadsItsDetailsAndTheBoxesOfItsPieces()
    {
        _session.Dimension = Dimension.End;
        var position = await FindFirstAsync(StructureType.EndCity);
        var expected = await _computeService.RunAsync(new StructureDetailsJob(_map.World, StructureType.EndCity, position), _priority, TestContext.Current.CancellationToken);

        _map.Selection = CreateStructureSelection(StructureType.EndCity, position);
        Assert.True(_selection.IsLoading);
        await TestWait.UntilAsync(() => !_selection.IsLoading, "The details of the end city were not read in time.");

        var description = _services.GetRequiredService<IStructureDescriptionService>().Describe(expected, _map.World.Version);
        Assert.NotEmpty(expected.Pieces);
        Assert.NotNull(expected.Height);
        Assert.Equal(BlockPosText.ToLocation(position, expected.Height), _selection.PositionText);
        Assert.Contains(", Y ", _selection.PositionText, StringComparison.Ordinal);
        Assert.DoesNotContain("≈", _selection.PositionText, StringComparison.Ordinal);
        Assert.Equal(description, _selection.Details);
        Assert.Contains(_selection.Details, line => line.EndsWith("end ship", StringComparison.Ordinal));
        Assert.Equal(expected.Pieces.Select(piece => piece.Box), _selection.Boxes.TakeLast(expected.Pieces.Length));
        Assert.Empty(GetErrors());
    }

    [AvaloniaFact]
    public async Task Selection_Stronghold_LoadsTheBoxesOfItsRoomsAndWhereItsPortalRoomIs()
    {
        _session.Version = McVersion.V1_21_3;
        var landmarks = await _computeService.RunAsync(new LandmarksJob(_map.World), _priority, TestContext.Current.CancellationToken);

        _map.Selection = MapSelection.ForStronghold(0, _styleService.Stronghold, landmarks.Strongholds[0]);
        await TestWait.UntilAsync(() => !_selection.IsLoading, "The rooms of the stronghold were not read in time.");

        Assert.Equal("Stronghold 1", _selection.Title);
        Assert.True(_selection.Boxes.Count > 10);
        Assert.Contains(_selection.Details, line => line.StartsWith("Portal room at X ", StringComparison.Ordinal));
        Assert.StartsWith("End portal: ", _selection.Details[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Y", _selection.PositionText, StringComparison.Ordinal);
        Assert.Empty(GetErrors());
    }

    [AvaloniaFact]
    public async Task Selection_Mineshaft_LoadsTheBoxesOfItsCorridors()
    {
        var position = await FindFirstAsync(StructureType.Mineshaft, new BlockArea(0, 0, 1024, 1024));

        _map.Selection = CreateStructureSelection(StructureType.Mineshaft, position);
        await TestWait.UntilAsync(() => !_selection.IsLoading, "The corridors of the mineshaft were not read in time.");

        Assert.True(_selection.Boxes.Count > 1);
        Assert.EndsWith(" pieces", _selection.Details[0], StringComparison.Ordinal);
        Assert.Empty(GetErrors());
    }

    [AvaloniaFact]
    public async Task Selection_RuinedPortalTurnedAround_ShowsItsSizeAndOutlinesItsFootprint()
    {
        _session.Version = McVersion.V1_21_3;

        _map.Selection = CreateStructureSelection(StructureType.RuinedPortal, new BlockPos(-896, -544));
        await TestWait.UntilAsync(() => !_selection.IsLoading, "The size of the ruined portal was not read in time.");

        Assert.Contains("Size: 8 × 9 blocks", _selection.Details);
        Assert.Equal([new BlockBox(-895, 0, -544, -888, 0, -536)], _selection.Boxes);
        Assert.Empty(GetErrors());
    }

    [AvaloniaFact]
    public async Task Selection_ChangedWhileDetailsLoad_ShowsOnlyTheLatestMarker()
    {
        _session.Dimension = Dimension.End;
        var position = await FindFirstAsync(StructureType.EndCity);

        _map.Selection = CreateStructureSelection(StructureType.EndCity, position);
        _map.Selection = new MapSelection("End gateway 1", _styleService.GetStructureMarker(StructureType.EndGateway), new BlockPos(96, 0));
        await TestWait.UntilAsync(() => !_selection.IsLoading, "The replaced selection kept loading.");
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal("End gateway 1", _selection.Title);
        Assert.Empty(_selection.Details);
        Assert.Empty(_selection.Boxes);
        Assert.Empty(GetErrors());
    }

    [AvaloniaFact]
    public void Close_OpenCard_ClearsTheSelection()
    {
        _map.Selection = new MapSelection("World spawn", _styleService.Spawn, _spawn);

        _selection.CloseCommand.Execute(null);

        Assert.Null(_map.Selection);
        Assert.False(_selection.IsOpen);
    }

    [AvaloniaFact]
    public void World_Changed_ClearsTheSelection()
    {
        _map.Selection = new MapSelection("World spawn", _styleService.Spawn, _spawn);

        _session.Seed = 263;

        Assert.Null(_map.Selection);
        Assert.False(_selection.IsOpen);
    }

    [AvaloniaFact]
    public void SampleHeight_Changed_KeepsTheSelection()
    {
        _map.Selection = new MapSelection("World spawn", _styleService.Spawn, _spawn);

        _session.SampleHeight += 16;

        Assert.NotNull(_map.Selection);
    }

    private MapSelection CreateStructureSelection(StructureType type, BlockPos position)
        => new(type.ToString(), _styleService.GetStructureMarker(type), position, type);

    private async Task<BlockPos> FindFirstAsync(StructureType type, BlockArea? area = null)
    {
        var request = new StructureAreaRequest(_map.World, type, area ?? _searchArea);
        var found = await _computeService.RunAsync(new StructureAreaJob(request), _priority, TestContext.Current.CancellationToken);
        return found.Positions[0];
    }

    private IEnumerable<string?> GetErrors()
        => ((RecordingNotificationService)_services.GetRequiredService<INotificationService>()).Errors;
}
