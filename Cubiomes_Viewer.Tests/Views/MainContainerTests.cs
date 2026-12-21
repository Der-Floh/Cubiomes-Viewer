using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Cubiomes_Viewer.Service.UiZoomServ;
using Cubiomes_Viewer.Service.WindowServ;
using Cubiomes_Viewer.ViewModels;
using Cubiomes_Viewer.Views;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>The single map view moving between the main window and a window of its own, as on the desktop.</summary>
public sealed class MainContainerTests : IDisposable
{
    private const double CaptionSpaceOnScreen = 146;
    private const int PhoneWidth = 412;
    private const int PhoneHeight = 860;

    private readonly ServiceProvider _services;
    private readonly MainViewModel _main;
    private readonly MapHostView _map;
    private readonly Window _window;

    public MainContainerTests()
    {
        var services = new ServiceCollection();
        App.ConfigureServices(services);
        TestServices.UseIsolatedPlatform(services);
        services.AddSingleton<IWindowService>(new DesktopWindows());
        _services = services.BuildServiceProvider();

        _main = _services.GetRequiredService<MainViewModel>();
        _window = new Window { Width = 1280, Height = 800, Content = _services.GetRequiredService<MainContainer>() };
        _window.Show();
        HeadlessInput.Render();
        _map = _window.GetVisualDescendants().OfType<MapHostView>().Single();
    }

    public void Dispose()
    {
        _window.Close();
        _services.Dispose();
    }

    [AvaloniaFact]
    public async Task MouseSideButtons_StepBackAndForwardThroughTheJumpsWhileTheSidePanelStaysOpen()
    {
        await _main.Initialization;
        _main.Map.SmoothMotion = false;
        _main.SelectedPanelIndex = 0;
        var start = _main.Map.Camera.CenterX;
        _main.Map.GoTo(3000, 0);
        Dispatcher.UIThread.RunJobs();
        var spot = new Point(_window.Width - 100, _window.Height / 2);

        _window.MouseDown(spot, MouseButton.XButton1);
        _window.MouseUp(spot, MouseButton.XButton1);
        var back = _main.Map.Camera.CenterX;
        _window.MouseDown(spot, MouseButton.XButton2);
        _window.MouseUp(spot, MouseButton.XButton2);

        Assert.Equal(Math.Floor(start), Math.Floor(back));
        Assert.Equal(3000, Math.Floor(_main.Map.Camera.CenterX));
        Assert.True(_main.IsPanelOpen);
    }

    [AvaloniaFact]
    public async Task AltArrows_StepBackAndForwardThroughTheJumps()
    {
        await _main.Initialization;
        _main.Map.SmoothMotion = false;
        _main.Map.GoTo(0, 3000);
        Dispatcher.UIThread.RunJobs();

        _window.KeyPress(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft, null);
        var back = _main.Map.Camera.CenterZ;
        _window.KeyPress(Key.Right, RawInputModifiers.Alt, PhysicalKey.ArrowRight, null);

        Assert.NotEqual(3000, Math.Floor(back));
        Assert.Equal(3000, Math.Floor(_main.Map.Camera.CenterZ));
    }

    [AvaloniaFact]
    public void Undocked_TheMapMovesIntoAWindowOfItsOwnAndBackAgain()
    {
        Assert.True(_main.CanUndockMap);
        Assert.Same(_window, TopLevel.GetTopLevel(_map));

        _main.ToggleMapWindowCommand.Execute(null);
        HeadlessInput.Render();
        var mapWindow = Assert.IsType<MapWindow>(TopLevel.GetTopLevel(_map));

        _main.ToggleMapWindowCommand.Execute(null);
        HeadlessInput.Render();

        Assert.Same(_window, TopLevel.GetTopLevel(_map));
        Assert.False(mapWindow.IsVisible);
        Assert.Equal("Open the map in its own window", _main.MapWindowLabel);
    }

    [AvaloniaFact]
    public void UiZoom_Doubled_ScalesTheShellsAndFallsBackToTheCompactOneWhenThePanelsNoLongerFit()
    {
        var zoom = _services.GetRequiredService<IUiZoomService>();
        var desktop = _window.GetVisualDescendants().OfType<DesktopShellView>().Single();
        var mobile = _window.GetVisualDescendants().OfType<MobileShellView>().Single();
        Assert.True(desktop.IsVisible);

        zoom.Apply(200);
        HeadlessInput.Render();

        var scale = Assert.IsType<ScaleTransform>(_window.GetVisualDescendants().OfType<LayoutTransformControl>().First().LayoutTransform);
        Assert.Equal((2.0, 2.0), (scale.ScaleX, scale.ScaleY));
        Assert.True(mobile.IsVisible);
        Assert.False(desktop.IsVisible);

        zoom.Apply(100);
        HeadlessInput.Render();

        Assert.True(desktop.IsVisible);
        Assert.False(mobile.IsVisible);
    }

    [AvaloniaFact]
    public void UiZoom_Raised_ScalesTheOpenListOfAComboBoxToo()
    {
        _services.GetRequiredService<IUiZoomService>().Apply(150);
        HeadlessInput.Render();
        var combo = _window.GetVisualDescendants().OfType<ComboBox>().First(box => box.IsEffectivelyVisible);

        combo.IsDropDownOpen = true;
        HeadlessInput.Render();

        var item = Assert.IsAssignableFrom<Control>(combo.ContainerFromIndex(0));
        Assert.Equal(1.5, item.TransformToVisual(_window)?.M11);
        combo.IsDropDownOpen = false;
    }

    [AvaloniaFact]
    public void MapControls_FloatOnTheMapAndMoveWithItIntoItsWindow()
    {
        var controls = _map.GetVisualDescendants().OfType<MapControlsView>().Single();
        var worldBar = _window.GetVisualDescendants().OfType<WorldBarView>().Single();
        var inMainWindow = TopLevel.GetTopLevel(controls);

        _main.ToggleMapWindowCommand.Execute(null);
        HeadlessInput.Render();

        Assert.Same(_window, inMainWindow);
        Assert.IsType<MapWindow>(TopLevel.GetTopLevel(controls));
        Assert.DoesNotContain(worldBar.GetVisualDescendants().OfType<Button>(), button => button.Command == _main.Map.ZoomInCommand);
    }

    [AvaloniaFact]
    public void MainWindow_DrawsItsOwnTitleBarOnlyOnWindows()
        => Assert.Equal(OperatingSystem.IsWindows(), _services.GetRequiredService<MainWindow>().ExtendClientAreaToDecorationsHint);

    [AvaloniaFact]
    public void CaptionSpace_AtALargerInterfaceSize_KeepsTheWidthTheCaptionButtonsTakeOnScreen()
    {
        _window.Classes.Add(MainWindow.TitleBarClass);
        _services.GetRequiredService<IUiZoomService>().Apply(150);
        HeadlessInput.Render();

        var space = _window.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("caption-space") && border.IsEffectivelyVisible);

        Assert.Equal(CaptionSpaceOnScreen, space.Bounds.Width * 1.5, tolerance: 1);
    }

    [AvaloniaFact]
    public void CaptionButtons_WorldBarOnOneRow_TakeItsHeight()
    {
        DrawTitleBar();

        var groups = WorldBarGroups();

        Assert.Single(groups.Select(group => group.Top).Distinct());
        Assert.Equal(VisibleWorldBar().Bounds.Height, _window.ExtendClientAreaTitleBarHeightHint, tolerance: 1);
    }

    [AvaloniaFact]
    public void CaptionButtons_WorldBarWrappedAtALargerInterfaceSize_CoverItsFirstRowOnly()
    {
        _services.GetRequiredService<IUiZoomService>().Apply(150);
        DrawTitleBar();

        var groups = WorldBarGroups();
        var firstRowTop = groups.Min(group => group.Top);
        var firstRowBottom = groups.Where(group => group.Top == firstRowTop).Max(group => group.Bottom);
        var secondRowTop = groups.Where(group => group.Top > firstRowTop).Min(group => group.Top);

        Assert.InRange(_window.ExtendClientAreaTitleBarHeightHint, firstRowBottom, secondRowTop);
    }

    [AvaloniaFact]
    public void CaptionButtons_UnderTheSystemTitleBar_KeepTheirOwnHeight()
    {
        HeadlessInput.Render();

        Assert.Equal(-1, _window.ExtendClientAreaTitleBarHeightHint);
    }

    [AvaloniaFact]
    public void MapControls_OnAPhone_StayAboveTheOpenPanel()
    {
        (_window.Width, _window.Height) = (PhoneWidth, PhoneHeight);
        _main.SelectedPanelIndex = 0;
        HeadlessInput.Render();

        var controls = _map.GetVisualDescendants().OfType<MapControlsView>().Single();
        var sheet = _window.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("sheet"));
        var controlsBottom = controls.TranslatePoint(new Point(0, controls.Bounds.Height), _window)!.Value.Y;
        var sheetTop = sheet.TranslatePoint(new Point(0, 0), _window)!.Value.Y;

        Assert.True(sheet.IsEffectivelyVisible, "The panel did not open as a sheet.");
        Assert.True(controlsBottom <= sheetTop, $"The map controls reach down to {controlsBottom}, under the sheet from {sheetTop}.");
    }

    [AvaloniaFact]
    public void Undocked_TheMapWindowShowsTheStatusStripOfTheMainWindow()
    {
        _main.ToggleMapWindowCommand.Execute(null);
        HeadlessInput.Render();
        var mapWindow = Assert.IsType<MapWindow>(TopLevel.GetTopLevel(_map));

        var strip = mapWindow.GetVisualDescendants().OfType<StatusBarView>().Single();

        Assert.Same(_main.StatusBar, strip.DataContext);
        Assert.Same(_main.StatusBar, _window.GetVisualDescendants().OfType<StatusBarView>().Single().DataContext);
    }

    [AvaloniaFact]
    public void MapWindow_ClosedByTheUser_BringsTheMapBack()
    {
        _main.ToggleMapWindowCommand.Execute(null);
        HeadlessInput.Render();
        var mapWindow = Assert.IsType<MapWindow>(TopLevel.GetTopLevel(_map));

        mapWindow.Close();
        HeadlessInput.Render();

        Assert.False(_main.IsMapUndocked);
        Assert.Same(_window, TopLevel.GetTopLevel(_map));
    }

    [AvaloniaFact]
    public void MainWindow_Closed_ClosesTheMapWindowToo()
    {
        _main.ToggleMapWindowCommand.Execute(null);
        HeadlessInput.Render();
        var mapWindow = Assert.IsType<MapWindow>(TopLevel.GetTopLevel(_map));

        _window.Close();

        Assert.False(mapWindow.IsVisible);
    }

    private void DrawTitleBar()
    {
        _window.ExtendClientAreaToDecorationsHint = true;
        _window.Classes.Add(MainWindow.TitleBarClass);
        HeadlessInput.Render();
    }

    private WorldBarView VisibleWorldBar() => _window.GetVisualDescendants().OfType<WorldBarView>().Single(view => view.IsEffectivelyVisible);

    /// <summary>The top and bottom of each group of fields in the visible world bar, in the window.</summary>
    private List<(double Top, double Bottom)> WorldBarGroups()
        => [.. VisibleWorldBar().GetVisualDescendants().OfType<WrapPanel>().Where(panel => panel.Classes.Contains("toolbar-group"))
            .Select(group => (group.TranslatePoint(default, _window)!.Value.Y, group.TranslatePoint(new Point(0, group.Bounds.Height), _window)!.Value.Y))];

    private sealed class DesktopWindows : IWindowService
    {
        public bool HasWindows => true;
    }
}
