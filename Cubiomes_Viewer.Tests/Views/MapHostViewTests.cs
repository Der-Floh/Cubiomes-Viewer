using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Cubiomes_Viewer.Controls;
using Cubiomes_Viewer.Controls.Map;
using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Engine.Data.Colors;
using Cubiomes_Viewer.Engine.Data.Compute;
using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Data.Maps;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Service.ComputeServ;
using Cubiomes_Viewer.Engine.Service.MeasurementServ;
using Cubiomes_Viewer.Engine.Service.PinServ;
using Cubiomes_Viewer.Engine.Service.StructureServ;
using Cubiomes_Viewer.Engine.Service.TileServ;
using Cubiomes_Viewer.Extensions;
using Cubiomes_Viewer.Service.MapStyleServ;
using Cubiomes_Viewer.Tests.Controls;
using Cubiomes_Viewer.ViewModels;
using Cubiomes_Viewer.Views;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Views;

public sealed class MapHostViewTests : IDisposable
{
    private const int ViewSize = 256;
    private const int MenuViewWidth = 960;
    private const int MenuViewHeight = 720;
    private const int MenuClickLeft = 16;
    private const int MenuClickTop = 16;
    private const int BytesPerPixel = 4;
    private const int DragDistance = 40;
    private const int PinOffset = 40;
    private const string CalloutTitleClass = "callout-title";
    private const string LegendTitleClass = "legend-title";
    private static readonly Point _center = new(ViewSize / 2, ViewSize / 2);

    private readonly ServiceProvider _services = TestServices.Create();
    private readonly MapViewModel _map;
    private readonly WorldSession _session;
    private readonly MapHostView _host;
    private readonly Window _window;

    public MapHostViewTests()
    {
        _session = _services.GetRequiredService<WorldSession>();
        _session.Seed = 262;
        _map = _services.GetRequiredService<MapViewModel>();
        _map.SmoothMotion = false;
        _host = _services.GetRequiredService<MapHostView>();
        _window = new Window { Width = ViewSize, Height = ViewSize, Content = _host };
        _window.Show();
        KeepTheMapControlsOffTheDrawnMap();
    }

    /// <summary>The floating map controls would cover a quarter of this small map, whose pixels the tests read.</summary>
    private void KeepTheMapControlsOffTheDrawnMap() => _host.GetVisualDescendants().OfType<MapControlsView>().Single().IsVisible = false;

    public void Dispose()
    {
        _window.Close();
        _services.Dispose();
    }

    [AvaloniaFact]
    public async Task Click_OnTheSpawnMarker_PicksItDrawsItLargerAndShowsItsCalloutAboveIt()
    {
        var styleService = _services.GetRequiredService<IMapStyleService>();
        var spawn = await ShowSpawnAtTheCenterAsync();
        var pixels = GetMapView().GetPixelGrid();
        var beyondTheNormalBadge = (int)(_center.X + styleService.GetMarkerSize(pixels) / 2 + 2);
        var unpicked = FramePixels.Read(CaptureFrame(), beyondTheNormalBadge, (int)_center.Y);

        Click(_center);
        var frame = CaptureFrame();

        Assert.Equal(new MapSelection("World spawn", styleService.Spawn, spawn), _map.Selection);
        var title = GetCalloutTitle();
        Assert.True(title.IsEffectivelyVisible);
        Assert.Equal("World spawn", title.Text);
        Assert.NotEqual(unpicked, FramePixels.Read(frame, beyondTheNormalBadge, (int)_center.Y));

        var callout = GetCallout().Bounds;
        Assert.True(callout.Bottom <= _center.Y - styleService.GetMarkerSize(pixels, SelectionLayer.Magnification) / 2 - CalloutPlacement.Gap + 0.5, $"The callout reaches down to {callout.Bottom}.");
        Assert.InRange(callout.Center.X, _center.X - 1, _center.X + 1);
    }

    [AvaloniaFact]
    public async Task ChestsExpander_Clicked_ListsTheChestsAndKeepsTheTopOfTheCallout()
    {
        (_window.Width, _window.Height) = (MenuViewWidth, MenuViewHeight);
        _map.ShowChestLoot = true;
        var selection = _services.GetRequiredService<SelectionViewModel>();
        var styleService = _services.GetRequiredService<IMapStyleService>();
        var shipwreck = await FindFirstAsync(StructureType.Shipwreck);
        ShowAtTheCenter(shipwreck);
        _map.Selection = MapSelection.ForStructure("Shipwreck", styleService.GetStructureMarker(StructureType.Shipwreck), shipwreck, StructureType.Shipwreck);
        await TestWait.UntilAsync(() => !selection.IsLoading && !selection.ChestLoot.IsLoading, "The shipwreck was not read in time.");
        HeadlessInput.Render();
        var callout = GetCallout();
        var before = callout.Bounds;

        HeadlessInput.Click(callout.GetVisualDescendants().OfType<ToggleButton>().First(button => button.Classes.Contains("expander")));

        Assert.True(selection.ChestLoot.IsExpanded);
        Assert.True(callout.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("chest-list")).IsEffectivelyVisible);
        Assert.True(callout.Bounds.Height > before.Height, "The callout did not grow.");
        Assert.Equal(before.Top, callout.Bounds.Top, 0.5);
    }

    [AvaloniaFact]
    public async Task PickedStronghold_WhileStrongholdsAreHidden_IsDrawnUntilTheMapIsClickedBeside()
    {
        var styleService = _services.GetRequiredService<IMapStyleService>();
        var stronghold = await ShowFirstStrongholdAtTheCenterAsync();
        (_map.ShowStrongholds, _map.ShowSpawn, _map.VisibleStructures) = (false, false, new HashSet<StructureType>());
        var hidden = CaptureAroundTheCenter();

        _map.Selection = MapSelection.ForStronghold(0, styleService.Stronghold, stronghold);
        var picked = CaptureAroundTheCenter();
        Click(new Point(ViewSize / 4, ViewSize * 3 / 4));
        Dispatcher.UIThread.RunJobs();

        var changed = hidden.Zip(picked).Count(pair => pair.First != pair.Second);
        Assert.True(changed > hidden.Length / 2, $"Only {changed} of {hidden.Length} pixels around the stronghold changed when it was picked.");
        Assert.Null(_map.Selection);
        Assert.Equal(hidden, CaptureAroundTheCenter());
    }

    [AvaloniaFact]
    public async Task Click_BesideTheMarkers_ClosesTheCallout()
    {
        await ShowSpawnAtTheCenterAsync();
        Click(_center);
        var beside = new Point(ViewSize / 4, ViewSize * 3 / 4);
        Assert.Null(_host.GetVisualDescendants().OfType<MapView>().Single().HitTestMarker(beside));

        Click(beside);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(_map.Selection);
        Assert.False(GetCalloutTitle().IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task PinToggle_ThenAClick_PutsAPinOnTheClickedBlockAndPicksIt()
    {
        var spawn = await ShowSpawnAtTheCenterAsync();
        _map.IsPlacingPin = true;

        Click(new Point(_center.X + PinOffset, _center.Y + PinOffset));
        var frame = CaptureFrame();

        var pin = Assert.Single(_services.GetRequiredService<IPinService>().GetPins(_map.World.Seed, _map.World.Dimension));
        Assert.Equal(new BlockPos(spawn.X + PinOffset, spawn.Z + PinOffset), new BlockPos(pin.X, pin.Z));
        Assert.False(_map.IsPlacingPin);
        Assert.Same(pin, _map.Selection?.Pin);
        Assert.Equal(MapSelection.PinName, GetCalloutTitle().Text);

        var styleService = _services.GetRequiredService<IMapStyleService>();
        var bounds = styleService.GetPinBounds(new Point(_center.X + PinOffset + 1, _center.Y + PinOffset + 1), SelectionLayer.Magnification);
        var headCenter = new Point(bounds.Center.X, bounds.Top + bounds.Width / 2);
        Assert.Equal(ToRgb(styleService.PlainPin.Fill), FramePixels.Read(frame, (int)(headCenter.X + bounds.Width * 0.42), (int)headCenter.Y));
        Assert.Equal(new RgbColor(255, 255, 255), FramePixels.Read(frame, (int)(headCenter.X + bounds.Width * 0.2), (int)headCenter.Y));
    }

    [AvaloniaFact]
    public async Task Click_OnAPin_PicksIt()
    {
        await ShowSpawnAtTheCenterAsync();
        _map.IsPlacingPin = true;
        Click(new Point(_center.X + PinOffset, _center.Y + PinOffset));
        _map.Selection = null;

        var tip = new Point(_center.X + PinOffset + 0.5, _center.Y + PinOffset + 0.5);
        var head = _services.GetRequiredService<IMapStyleService>().GetPinBounds(tip);
        Click(new Point(head.Center.X, head.Top + head.Width / 2));

        Assert.NotNull(_map.Selection?.Pin);
    }

    [AvaloniaFact]
    public async Task Drag_OnThePickedPin_MovesThePinInsteadOfTheMap()
    {
        var spawn = await ShowSpawnAtTheCenterAsync();
        _map.IsPlacingPin = true;
        Click(new Point(_center.X + PinOffset, _center.Y + PinOffset));
        var pin = Assert.IsType<MapPin>(_map.Selection?.Pin);
        var camera = _map.Camera;
        var tip = new Point(_center.X + PinOffset + 0.5, _center.Y + PinOffset + 0.5);
        var bounds = _services.GetRequiredService<IMapStyleService>().GetPinBounds(tip, SelectionLayer.Magnification);
        var grab = new Point(bounds.Center.X, bounds.Top + bounds.Width / 2);
        var drop = new Point(grab.X + DragDistance, grab.Y);

        _window.MouseDown(grab, MouseButton.Left);
        _window.MouseMove(drop);
        _window.MouseUp(drop, MouseButton.Left);

        Assert.Equal(camera, _map.Camera);
        Assert.Equal((spawn.X + PinOffset + DragDistance, spawn.Z + PinOffset), (pin.X, pin.Z));
        Assert.Same(pin, _map.Selection?.Pin);
        Assert.Equal(new BlockPos(pin.X, pin.Z), _map.Selection?.Position);
    }

    [AvaloniaFact]
    public async Task Drag_OnAPinThatIsNotPicked_MovesTheMap()
    {
        var spawn = await ShowSpawnAtTheCenterAsync();
        _map.IsPlacingPin = true;
        Click(new Point(_center.X + PinOffset, _center.Y + PinOffset));
        var pin = Assert.IsType<MapPin>(_map.Selection?.Pin);
        _map.Selection = null;
        var tip = new Point(_center.X + PinOffset + 0.5, _center.Y + PinOffset + 0.5);
        var head = _services.GetRequiredService<IMapStyleService>().GetPinBounds(tip);
        var grab = new Point(head.Center.X, head.Top + head.Width / 2);

        _window.MouseDown(grab, MouseButton.Left);
        _window.MouseMove(new Point(grab.X + DragDistance, grab.Y));
        _window.MouseUp(new Point(grab.X + DragDistance, grab.Y), MouseButton.Left);

        Assert.Equal(spawn.X - DragDistance, _map.Camera.CenterX);
        Assert.Equal((spawn.X + PinOffset, spawn.Z + PinOffset), (pin.X, pin.Z));
    }

    [AvaloniaFact]
    public void Click_OnAGroupOfPins_ZoomsInUntilTheyComeApart()
    {
        var pins = _services.GetRequiredService<IPinService>();
        pins.Add(_session.Seed, _session.Dimension, new BlockPos(0, 0));
        pins.Add(_session.Seed, _session.Dimension, new BlockPos(40, 0));
        _map.Camera = new MapCamera(20.5, 0.5, 4);
        Dispatcher.UIThread.RunJobs();
        var head = _services.GetRequiredService<IMapStyleService>().GetPinBounds(_center);

        Click(new Point(head.Center.X, head.Top + head.Width / 2));

        Assert.Null(_map.Selection);
        Assert.Equal((20.5, 0.5), (_map.Camera.CenterX, _map.Camera.CenterZ));
        Assert.InRange(_map.Camera.BlocksPerPixel, 0.25, 2);
    }

    [AvaloniaFact]
    public void Click_OnAPinOfAGroupZoomedInOn_PicksThePin()
    {
        var pins = _services.GetRequiredService<IPinService>();
        pins.Add(_session.Seed, _session.Dimension, new BlockPos(0, 0));
        var far = pins.Add(_session.Seed, _session.Dimension, new BlockPos(40, 0));
        _map.Camera = new MapCamera(40.5, 0.5, 0.25);
        Dispatcher.UIThread.RunJobs();
        var head = _services.GetRequiredService<IMapStyleService>().GetPinBounds(_center);

        Click(new Point(head.Center.X, head.Top + head.Width / 2));

        Assert.Same(far, _map.Selection?.Pin);
    }

    [AvaloniaFact]
    public void DoubleClick_OnTheMap_ZoomsInOnTheBlockUnderThePointer()
    {
        var spot = new Point(_center.X + PinOffset, _center.Y - PinOffset);
        _map.Camera = new MapCamera(3.3, -5.7, 8);
        Dispatcher.UIThread.RunJobs();
        var block = GetMapView().GetBlockAt(spot);

        Click(spot);
        Click(spot);

        Assert.Equal(4, _map.Camera.BlocksPerPixel);
        Assert.Equal(block, GetMapView().GetBlockAt(spot));
    }

    [AvaloniaFact]
    public void DoubleClick_WithShift_ZoomsOut()
    {
        var spot = new Point(_center.X - PinOffset, _center.Y + PinOffset);
        _map.Camera = new MapCamera(3.3, -5.7, 8);
        Dispatcher.UIThread.RunJobs();
        var block = GetMapView().GetBlockAt(spot);

        for (var click = 0; click < 2; click++)
        {
            _window.MouseDown(spot, MouseButton.Left, RawInputModifiers.Shift);
            _window.MouseUp(spot, MouseButton.Left, RawInputModifiers.Shift);
        }

        Assert.Equal(16, _map.Camera.BlocksPerPixel);
        Assert.Equal(block, GetMapView().GetBlockAt(spot));
    }

    [AvaloniaFact]
    public void PinToggle_On_ShowsACrosshairOverTheMap()
    {
        var map = _host.GetVisualDescendants().OfType<MapView>().Single();

        _map.IsPlacingPin = true;
        Assert.NotNull(map.Cursor);

        _map.IsPlacingPin = false;
        Assert.Null(map.Cursor);
    }

    [AvaloniaFact]
    public async Task Drag_StartedOnAMarker_MovesTheMapWithoutPickingTheMarker()
    {
        var spawn = await ShowSpawnAtTheCenterAsync();

        _window.MouseDown(_center, MouseButton.Left);
        _window.MouseMove(new Point(_center.X + DragDistance, _center.Y));
        _window.MouseUp(new Point(_center.X + DragDistance, _center.Y), MouseButton.Left);

        Assert.Null(_map.Selection);
        Assert.Equal(spawn.X - DragDistance, _map.Camera.CenterX);
    }

    [AvaloniaFact]
    public async Task RightClick_DuringADrag_NeitherPicksAMarkerNorEndsTheDrag()
    {
        var spawn = await ShowSpawnAtTheCenterAsync();

        _window.MouseDown(_center, MouseButton.Left);
        _window.MouseDown(_center, MouseButton.Right, RawInputModifiers.LeftMouseButton);
        _window.MouseUp(_center, MouseButton.Right, RawInputModifiers.LeftMouseButton);
        _window.MouseMove(new Point(_center.X + DragDistance, _center.Y), RawInputModifiers.LeftMouseButton);
        _window.MouseUp(new Point(_center.X + DragDistance, _center.Y), MouseButton.Left);

        Assert.Null(_map.Selection);
        Assert.Equal(spawn.X - DragDistance, _map.Camera.CenterX);
    }

    [AvaloniaFact]
    public async Task RightDrag_OnTheMap_MovesTheMapAndOpensNoMenu()
    {
        var spawn = await ShowSpawnAtTheCenterAsync();

        _window.MouseDown(_center, MouseButton.Right);
        _window.MouseMove(new Point(_center.X + DragDistance, _center.Y), RawInputModifiers.RightMouseButton);
        _window.MouseUp(new Point(_center.X + DragDistance, _center.Y), MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(spawn.X - DragDistance, _map.Camera.CenterX);
        Assert.False(Assert.IsType<MenuFlyout>(GetMapView().ContextFlyout).IsOpen, "The menu opened.");
        Assert.Null(_map.Selection);
    }

    [AvaloniaFact]
    public async Task RightClick_OnTheMap_PointsTheContextMenuAtTheClickedBlock()
    {
        var spawn = await ShowSpawnAtTheCenterAsync();
        var position = new Point(_center.X + 10, _center.Y + 20);

        _window.MouseDown(position, MouseButton.Right);
        _window.MouseUp(position, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        var menu = _services.GetRequiredService<MapMenuViewModel>();
        Assert.Equal(new BlockPos(spawn.X + 10, spawn.Z + 20), menu.Position);
        Assert.Null(_map.Selection);
    }

    [AvaloniaFact]
    public void RightClick_OnTheMap_GivesItTheKeyboardFocus()
    {
        var map = _host.GetVisualDescendants().OfType<MapView>().Single();
        Assert.False(map.IsFocused);

        _window.MouseDown(_center, MouseButton.Right);

        Assert.True(map.IsFocused);
    }

    [AvaloniaFact]
    public void Escape_WhileMeasuring_EndsTheMeasurement()
    {
        Click(_center);
        _map.MeasureStart = new BlockPos(0, 0);

        _window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);

        Assert.False(_map.IsMeasuring);
    }

    [AvaloniaFact]
    public void DeleteKey_WithAPinPicked_RemovesItButNotWhileItsNameIsTyped()
    {
        var pins = _services.GetRequiredService<IPinService>();
        ShowAtTheCenter(new BlockPos(0, 0));
        _map.IsPlacingPin = true;
        Click(_center);
        HeadlessInput.Render();
        var nameBox = GetCallout().GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains(CalloutTitleClass));

        nameBox.Focus();
        _window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        Assert.Single(pins.GetPins(262, Dimension.Overworld));

        GetMapView().Focus();
        _window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);

        Assert.Empty(pins.GetPins(262, Dimension.Overworld));
        Assert.Null(_map.Selection);
    }

    [AvaloniaFact]
    public void BackspaceKey_WithAMeasurementPicked_RemovesIt()
    {
        var measurements = _services.GetRequiredService<IMeasurementService>();
        var measurement = measurements.Add(262, Dimension.Overworld, new BlockPos(-80, 0), new BlockPos(80, 0));
        ShowAtTheCenter(new BlockPos(0, 0));
        Click(new Point(_center.X + 50, _center.Y + 1));
        Assert.Equal(MapSelection.ForMeasurement(measurement), _map.Selection);

        _window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);

        Assert.Empty(measurements.GetMeasurements(262, Dimension.Overworld));
        Assert.Null(_map.Selection);
    }

    [AvaloniaFact]
    public void DeleteKey_WithAStructurePicked_KeepsIt()
    {
        var marker = _services.GetRequiredService<IMapStyleService>().Spawn;
        GetMapView().Focus();
        _map.Selection = new MapSelection("World spawn", marker, new BlockPos(0, 0));

        _window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);

        Assert.NotNull(_map.Selection);
    }

    [AvaloniaFact]
    public void Click_WhileMeasuring_KeepsTheLineAndPicksIt()
    {
        ShowAtTheCenter(new BlockPos(0, 0));
        _map.MeasureStart = new BlockPos(0, 0);

        Click(new Point(_center.X + 30, _center.Y + 40));
        HeadlessInput.Render();

        Assert.False(_map.IsMeasuring);
        var measurement = Assert.Single(_services.GetRequiredService<IMeasurementService>().GetMeasurements(262, Dimension.Overworld));
        Assert.Equal((new BlockPos(0, 0), new BlockPos(30, 40)), (measurement.Start, measurement.End));
        Assert.Equal(MapSelection.ForMeasurement(measurement), _map.Selection);
        Assert.True(GetCallout().GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains(CalloutTitleClass)).IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void Click_OnAKeptMeasurement_PicksItAndDrawsItInTheSelectionColour()
    {
        var styleService = _services.GetRequiredService<IMapStyleService>();
        var measurement = _services.GetRequiredService<IMeasurementService>().Add(262, Dimension.Overworld, new BlockPos(-80, 0), new BlockPos(80, 0));
        ShowAtTheCenter(new BlockPos(0, 0));
        var onTheLine = new Point(_center.X + 50, _center.Y + 1);
        var row = (int)_center.Y;
        Assert.Equal(ToRgb(styleService.MeasureColor), FramePixels.Read(CaptureFrame(), (int)onTheLine.X, row));

        Click(onTheLine);

        Assert.Equal(MapSelection.ForMeasurement(measurement), _map.Selection);
        Assert.Equal(ToRgb(styleService.SelectionColor), FramePixels.Read(CaptureFrame(), (int)onTheLine.X, row));

        Click(new Point(_center.X + 50, _center.Y + 40));
        Assert.Null(_map.Selection);
    }

    [AvaloniaFact]
    public void RightClick_WhileMeasuring_EndsTheMeasurementWithoutOpeningTheMenu()
    {
        ShowAtTheCenter(new BlockPos(0, 0));
        _map.MeasureStart = new BlockPos(0, 0);
        var point = new Point(_center.X + 30, _center.Y + 40);

        _window.MouseDown(point, MouseButton.Right);
        _window.MouseUp(point, MouseButton.Right);
        HeadlessInput.Render();

        Assert.False(_map.IsMeasuring);
        Assert.False(Assert.IsType<MenuFlyout>(GetMapView().ContextFlyout).IsOpen, "The menu opened.");
        Assert.Empty(_services.GetRequiredService<IMeasurementService>().GetMeasurements(262, Dimension.Overworld));
    }

    [AvaloniaFact]
    public void Spot_Picked_DrawsItsPinOnItsBlockAndPlacesTheCalloutWithItsBadgeBesideIt()
    {
        var styleService = _services.GetRequiredService<IMapStyleService>();
        var block = new BlockPos(100, -50);
        ShowAtTheCenter(block);
        var look = styleService.GetPinLook(MarkerNames.Of(Dimension.Overworld));

        var spot = MapSelection.ForSpot("From the Overworld", block, "Overworld X 800, Z -400", styleService.GetDimensionMarker(Dimension.Overworld), look);
        _map.Selection = spot;
        var frame = CaptureFrame();

        var pin = new SelectionLayer(styleService, new MeasurePainter(styleService)).GetMarkerBounds(GetMapView().Viewport, GetMapView().GetPixelGrid(), spot);
        Assert.Equal(styleService.GetPinBounds(new Point(_center.X + 0.5, _center.Y + 0.5)), pin);
        var head = new Point(pin.Center.X, pin.Top + pin.Width / 2);
        Assert.Equal(ToRgb(look.Fill), FramePixels.Read(frame, (int)(head.X + pin.Width * 0.42), (int)head.Y));
        Assert.True(GetCallout().GetVisualDescendants().OfType<MarkerBadge>().Single().IsEffectivelyVisible);

        var callout = GetCallout().Bounds;
        Assert.False(callout.Intersects(pin), $"The callout {callout} covers the pin {pin}.");
        Assert.Equal("From the Overworld", GetCalloutTitle().Text);
    }

    [AvaloniaFact]
    public void ContextMenu_OpenInTheNether_ClosesTheMenuAndMarksTheBlock()
    {
        var menu = OpenContextMenu(new BlockPos(800, -400));

        HeadlessInput.Click(_window.GetVisualDescendants().OfType<MenuItem>().Single(item => Equals(item.Header, "Open in the Nether (100, -50)")));

        Assert.Equal(Dimension.Nether, _session.Dimension);
        Assert.Equal(new MapCamera(100.5, -49.5, 1), _map.Camera);
        var styleService = _services.GetRequiredService<IMapStyleService>();
        Assert.Equal(MapSelection.ForSpot("From the Overworld", new BlockPos(100, -50), "Overworld X 800, Z -400", styleService.GetDimensionMarker(Dimension.Overworld),
            styleService.GetPinLook(MarkerNames.Of(Dimension.Overworld))), _map.Selection);
        Assert.False(menu.IsOpen, "The menu stayed open.");
    }

    [AvaloniaFact]
    public async Task ContextMenu_FindNearestVillage_ClosesTheMenuAndPicksTheVillageItFound()
    {
        var menu = OpenContextMenu(new BlockPos(800, -400));

        HeadlessInput.Click(_window.GetVisualDescendants().OfType<MenuItem>().Single(item => Equals(item.Header, "Find nearest structure")));
        var village = _window.GetVisualDescendants().OfType<MenuItem>().Single(item => Equals(item.Header, "Village"));
        Assert.Same(_services.GetRequiredService<IMapStyleService>().GetStructureMarker(StructureType.Village), Assert.IsType<MarkerBadgeView>(village.Icon).DataContext);
        village.BringIntoView();
        HeadlessInput.Render();
        HeadlessInput.Click(village);

        Assert.False(menu.IsOpen, "The menu stayed open.");
        var nearest = _services.GetRequiredService<NearestSearchViewModel>();
        await TestWait.UntilAsync(() => !nearest.IsRunning && _map.Selection is not null, "The village was not found in time.");
        Assert.Equal(StructureType.Village, _map.Selection?.Structure);
        Assert.EndsWith("blocks from 800, -400", _map.Selection?.Note, StringComparison.Ordinal);
        Assert.False(_host.GetVisualDescendants().OfType<NearestSearchView>().Single().GetVisualDescendants().OfType<Border>().First().IsVisible);
    }

    [AvaloniaFact]
    public void JumpTo_DuringAFlight_EndsTheFlightAtTheJump()
    {
        _map.SmoothMotion = true;
        ShowAtTheCenter(new BlockPos(0, 0));

        _map.GoTo(5000, 5000);
        HeadlessInput.Render();
        _map.JumpTo(new BlockPos(-300, 200));
        HeadlessInput.Render();
        HeadlessInput.Render();

        Assert.Equal(new MapCamera(-299.5, 200.5, 1), _map.Camera);
    }

    [AvaloniaFact]
    public void ZoomLimit_LoweredDuringAFlight_KeepsTheFlightWithinIt()
    {
        const double StartBlocksPerPixel = 64;
        _map.SmoothMotion = true;
        _map.Camera = new MapCamera(0, 0, StartBlocksPerPixel);
        HeadlessInput.Render();

        _map.ZoomOut();
        HeadlessInput.Render();
        _session.Dimension = Dimension.End;
        _session.Layer = LayerMode.Height;
        HeadlessInput.Render();
        HeadlessInput.Render();

        var limit = TileMetrics.For(_map.World, _map.Layer).MaxBlocksPerPixel;
        Assert.Equal(LayerMode.Height, _map.Layer);
        Assert.True(limit < StartBlocksPerPixel, "The End's heights must zoom out less far than the flight starts.");
        Assert.True(_map.Camera.BlocksPerPixel <= limit, $"The flight went out to {_map.Camera.BlocksPerPixel} blocks per pixel.");
    }

    [AvaloniaFact]
    public void Wheel_TurnedToZoomInWithShift_LowersTheYLevelByABiomeCellInsteadOfZooming()
    {
        _session.SampleHeight = 64;
        var camera = _map.Camera;

        _window.MouseWheel(_center, new Vector(0, 1), RawInputModifiers.Shift);

        Assert.Equal(64 - Constants.SampleHeightWheelStep, _session.SampleHeight);
        Assert.Equal(camera, _map.Camera);
    }

    [AvaloniaFact]
    public void Wheel_TurnedToZoomOutWithShiftAsAHorizontalWheel_RaisesTheYLevelUpToTheHighest()
    {
        _session.SampleHeight = Constants.MaxSampleHeight - 1;

        _window.MouseWheel(_center, new Vector(-1, 0), RawInputModifiers.Shift);

        Assert.Equal(Constants.MaxSampleHeight, _session.SampleHeight);
    }

    [AvaloniaFact]
    public void Wheel_WithShiftInSmallTurns_MovesTheYLevelOnceTheyAddUpToANotch()
    {
        _session.SampleHeight = 64;

        _window.MouseWheel(_center, new Vector(0, 0.5), RawInputModifiers.Shift);
        var afterHalf = _session.SampleHeight;
        _window.MouseWheel(_center, new Vector(0, 0.5), RawInputModifiers.Shift);

        Assert.Equal(64, afterHalf);
        Assert.Equal(64 - Constants.SampleHeightWheelStep, _session.SampleHeight);
    }

    [AvaloniaFact]
    public void Wheel_WithoutShift_ZoomsAndKeepsTheYLevel()
    {
        _session.SampleHeight = 64;
        var blocksPerPixel = _map.Camera.BlocksPerPixel;

        _window.MouseWheel(_center, new Vector(0, 1));

        Assert.True(_map.Camera.BlocksPerPixel < blocksPerPixel);
        Assert.Equal(64, _session.SampleHeight);
    }

    [AvaloniaFact]
    public async Task Hover_OverALayerOfNumbers_ShowsItsValueAndItsLegend()
    {
        _session.Layer = LayerMode.Continentalness;
        _map.Camera = new MapCamera(0, 0, 1);
        Dispatcher.UIThread.RunJobs();
        var tileService = _services.GetRequiredService<IMapTileService>();
        var content = MapContent.For(_map.World, LayerMode.Continentalness, _map.SampleHeight, octaves: 0);
        await TestWait.UntilAsync(() => tileService.TryGetCachedValue(content, 0, 0, out _), "The continentalness tile was not generated in time.");

        _window.MouseMove(_center);

        var legendTitle = _host.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains(LegendTitleClass));
        Assert.StartsWith("Continentalness -1.", _map.HoverText, StringComparison.Ordinal);
        Assert.True(legendTitle.IsEffectivelyVisible);
        Assert.Equal("Continentalness", legendTitle.Text);
    }

    [AvaloniaFact]
    public async Task HeightStyle_ChangedToGrayscale_RepaintsTheLoadedTilesWithoutColour()
    {
        _session.Layer = LayerMode.Height;
        _map.ShowGrid = false;
        _map.Camera = new MapCamera(0, 0, 1);
        Dispatcher.UIThread.RunJobs();
        var tileService = _services.GetRequiredService<IMapTileService>();
        var content = MapContent.For(_map.World, LayerMode.Height, _map.SampleHeight, octaves: 0);
        await TestWait.UntilAsync(() => tileService.TryGetCachedValue(content, 8, 8, out _) && tileService.PendingCount == 0, "The height tiles were not generated in time.");

        var coloured = CapturePixel(ViewSize / 2 + 8, ViewSize / 2 + 8);
        _map.HeightStyle = HeightStyle.Grayscale;
        var gray = CapturePixel(ViewSize / 2 + 8, ViewSize / 2 + 8);

        Assert.False(coloured.Red == coloured.Green && coloured.Green == coloured.Blue, $"The height colour is {coloured}.");
        Assert.True(gray.Red == gray.Green && gray.Green == gray.Blue, $"The grayscale pixel is {gray}.");
    }

    [AvaloniaFact]
    public async Task BiomeRelief_SwitchedOnThenOff_ShadesTheBiomesOnceTheirHeightsLoadAndRestoresThem()
    {
        _map.ShowGrid = false;
        _map.Camera = new MapCamera(0, 0, 1);
        Dispatcher.UIThread.RunJobs();
        var tileService = _services.GetRequiredService<IMapTileService>();
        var biomes = MapContent.For(_map.World, LayerMode.Biomes, _map.SampleHeight, octaves: 0);
        await TestWait.UntilAsync(() => tileService.TryGetCachedBiome(biomes, 8, 8, out _) && tileService.PendingCount == 0, "The biome tiles were not generated in time.");
        var flat = CaptureSpreadPixels();

        _map.BiomeRelief = true;
        var heights = MapContent.For(_map.World, LayerMode.Height, 0, octaves: 0);
        await TestWait.UntilAsync(() => tileService.TryGetCachedValue(heights, 8, 8, out _) && tileService.PendingCount == 0, "The height tiles were not generated in time.");
        var shaded = CaptureSpreadPixels();
        _map.BiomeRelief = false;
        var restored = CaptureSpreadPixels();

        var changed = flat.Zip(shaded).Count(pair => pair.First != pair.Second);
        Assert.True(changed > flat.Length / 10, $"Relief changed {changed} of {flat.Length} pixels.");
        Assert.Equal(flat, restored);
        Assert.Equal(0, tileService.PendingCount);
    }

    [AvaloniaFact]
    public async Task StructurePotential_OverABiomeWithoutTheStructure_DimsItWithoutNewTiles()
    {
        _map.ShowGrid = false;
        _map.Camera = new MapCamera(0, 0, 1);
        Dispatcher.UIThread.RunJobs();
        var tileService = _services.GetRequiredService<IMapTileService>();
        var content = MapContent.For(_map.World, LayerMode.Biomes, _map.SampleHeight, octaves: 0);
        await TestWait.UntilAsync(() => tileService.TryGetCachedBiome(content, 8, 8, out _) && tileService.PendingCount == 0, "The biome tiles were not generated in time.");
        var coloured = CapturePixel(ViewSize / 2 + 8, ViewSize / 2 + 8);

        _session.Layer = LayerMode.StructurePotential;
        var dimmed = CapturePixel(ViewSize / 2 + 8, ViewSize / 2 + 8);

        Assert.Equal(0, tileService.PendingCount);
        Assert.False(coloured.Red == coloured.Green && coloured.Green == coloured.Blue, $"The mushroom fields are {coloured}.");
        Assert.True(dimmed.Red == dimmed.Green && dimmed.Green == dimmed.Blue, $"The dimmed pixel is {dimmed}.");
        Assert.StartsWith("Mushroom Fields", _map.HoverText.Length > 0 ? _map.HoverText : HoverAtTheCenter(), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Click_OnAnEndGateway_PicksItWhileGatewayLinksAreShown()
    {
        _session.Dimension = Dimension.End;
        var gateway = await ShowFirstGatewayAtTheCenterAsync();

        Click(_center);
        Assert.Equal("End gateway 1", _map.Selection?.Name);
        Assert.Equal(gateway.Position, _map.Selection?.Position);

        _map.Selection = null;
        _map.ShowGatewayLinks = false;
        Click(_center);
        Assert.Null(_map.Selection);
    }

    private void Click(Point position)
    {
        _window.MouseDown(position, MouseButton.Left);
        _window.MouseUp(position, MouseButton.Left);
    }

    private async Task<BlockPos> ShowSpawnAtTheCenterAsync()
    {
        var landmarkService = _services.GetRequiredService<IWorldLandmarkService>();
        await TestWait.UntilAsync(() => landmarkService.TryGetLandmarks(_map.World, out _), "The landmarks were not found in time.");
        landmarkService.TryGetLandmarks(_map.World, out var landmarks);

        var spawn = Assert.NotNull(landmarks?.Spawn);
        ShowAtTheCenter(spawn);
        return spawn;
    }

    private async Task<BlockPos> ShowFirstStrongholdAtTheCenterAsync()
    {
        var landmarkService = _services.GetRequiredService<IWorldLandmarkService>();
        await TestWait.UntilAsync(() => landmarkService.TryGetLandmarks(_map.World, out _), "The landmarks were not found in time.");
        landmarkService.TryGetLandmarks(_map.World, out var landmarks);

        Assert.NotNull(landmarks);
        var stronghold = landmarks.Strongholds[0];
        ShowAtTheCenter(stronghold);
        return stronghold;
    }

    /// <summary>The colours of the square of pixels a normal marker covers in the middle of the view.</summary>
    private RgbColor[] CaptureAroundTheCenter()
    {
        var half = (int)(_services.GetRequiredService<IMapStyleService>().GetMarkerSize(GetMapView().GetPixelGrid()) / 2);
        using var frame = CaptureFrame();
        return [.. Enumerable.Range(-half, 2 * half).SelectMany(dy => Enumerable.Range(-half, 2 * half).Select(dx => FramePixels.Read(frame, (int)_center.X + dx, (int)_center.Y + dy)))];
    }

    private async Task<EndGateway> ShowFirstGatewayAtTheCenterAsync()
    {
        var gatewayService = _services.GetRequiredService<IEndGatewayService>();
        await TestWait.UntilAsync(() => gatewayService.TryGetGateways(_map.World, out _), "The end gateways were not found in time.");
        gatewayService.TryGetGateways(_map.World, out var gateways);

        Assert.NotNull(gateways);
        var gateway = gateways.Gateways[0];
        ShowAtTheCenter(gateway.Position);
        return gateway;
    }

    private async Task<BlockPos> FindFirstAsync(StructureType type)
    {
        var request = new StructureAreaRequest(_map.World, type, new BlockArea(-2048, -2048, 4096, 4096));
        var found = await _services.GetRequiredService<IComputeService>().RunAsync(new StructureAreaJob(request), new JobPriority(JobPriorityClass.Interactive), TestContext.Current.CancellationToken);
        return found.Positions[0];
    }

    private void ShowAtTheCenter(BlockPos position)
    {
        _map.Camera = new MapCamera(position.X, position.Z, 1);
        Dispatcher.UIThread.RunJobs();
    }

    private (int Red, int Green, int Blue) CapturePixel(int x, int y)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = _window.CaptureRenderedFrame();
        return ReadPixel(Assert.IsType<WriteableBitmap>(frame, exactMatch: false), x, y);
    }

    private string HoverAtTheCenter()
    {
        _window.MouseMove(new Point(_center.X + 8, _center.Y + 8));
        return _map.HoverText;
    }

    private WriteableBitmap CaptureFrame()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        return Assert.IsType<WriteableBitmap>(_window.CaptureRenderedFrame(), exactMatch: false);
    }

    /// <summary>The colours of a grid of pixels spread evenly over the view.</summary>
    private RgbColor[] CaptureSpreadPixels()
    {
        const int Step = 16;
        using var frame = CaptureFrame();
        return [.. Enumerable.Range(0, ViewSize / Step).SelectMany(row => Enumerable.Range(0, ViewSize / Step).Select(column => FramePixels.Read(frame, column * Step + Step / 2, row * Step + Step / 2)))];
    }

    private TextBlock GetCalloutTitle()
        => _host.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains(CalloutTitleClass));

    private SelectionCalloutView GetCallout() => _host.GetVisualDescendants().OfType<SelectionCalloutView>().Single();

    private MapView GetMapView() => _host.GetVisualDescendants().OfType<MapView>().Single();

    /// <summary>Right-clicks a block near the top left of a window large enough for the whole menu and its submenus, and returns the open menu.</summary>
    private MenuFlyout OpenContextMenu(BlockPos block)
    {
        (_window.Width, _window.Height) = (MenuViewWidth, MenuViewHeight);
        HeadlessInput.Render();
        var point = new Point(MenuClickLeft, MenuClickTop);
        var map = GetMapView();
        _map.Camera = new MapCamera(block.X - (point.X - map.Bounds.Width / 2), block.Z - (point.Y - map.Bounds.Height / 2), 1);
        HeadlessInput.Render();
        Assert.Equal(block, map.GetBlockAt(point));

        _window.MouseDown(point, MouseButton.Right);
        _window.MouseUp(point, MouseButton.Right);
        HeadlessInput.Render();

        var menu = Assert.IsType<MenuFlyout>(map.ContextFlyout);
        Assert.True(menu.IsOpen, "The menu did not open.");
        return menu;
    }

    private static RgbColor ToRgb(Avalonia.Media.IBrush brush) => ToRgb(Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(brush).Color);

    private static RgbColor ToRgb(Avalonia.Media.Color color) => new(color.R, color.G, color.B);

    private static (int Red, int Green, int Blue) ReadPixel(WriteableBitmap bitmap, int x, int y)
    {
        using var buffer = bitmap.Lock();
        var offset = y * buffer.RowBytes + x * BytesPerPixel;
        var first = Marshal.ReadByte(buffer.Address, offset);
        var green = Marshal.ReadByte(buffer.Address, offset + 1);
        var third = Marshal.ReadByte(buffer.Address, offset + 2);

        return buffer.Format == PixelFormat.Bgra8888 ? (third, green, first) : (first, green, third);
    }
}
