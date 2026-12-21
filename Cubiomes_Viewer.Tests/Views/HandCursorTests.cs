using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;

using Cubiomes_Viewer.Controls;
using Cubiomes_Viewer.Service.WindowServ;
using Cubiomes_Viewer.ViewModels;
using Cubiomes_Viewer.Views;

using Material3.Avalonia.Controls;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>
/// Every control a user can click shows the hand cursor, in each panel of both layouts and in the menus and lists that open.
/// A disabled control shows the arrow.
/// </summary>
public sealed class HandCursorTests : IDisposable
{
    private const int DesktopWidth = 1280;
    private const int CompactWidth = 400;
    private const int WindowHeight = 800;
    private const int PanelCount = 5;
    private const string HandCursor = nameof(StandardCursorType.Hand);

    private readonly ServiceProvider _services;
    private readonly MainViewModel _main;
    private Window? _window;

    public HandCursorTests()
    {
        var services = new ServiceCollection();
        App.ConfigureServices(services);
        TestServices.UseIsolatedPlatform(services);
        services.AddSingleton<IWindowService>(new DesktopWindows());
        _services = services.BuildServiceProvider();
        _main = _services.GetRequiredService<MainViewModel>();
    }

    public void Dispose()
    {
        _window?.Close();
        _services.Dispose();
    }

    [AvaloniaTheory]
    [InlineData(DesktopWidth)]
    [InlineData(CompactWidth)]
    public async Task EveryPanel_ItsClickableControlsShowTheHandCursor(int width)
    {
        var window = await OpenAsync(width);
        var withoutHand = new List<string>();

        for (var panel = 0; panel < PanelCount; panel++)
        {
            _main.SelectedPanelIndex = panel;
            HeadlessInput.Render();
            withoutHand.AddRange(WithoutHand(window));
        }

        Assert.Empty(withoutHand.Distinct());
    }

    [AvaloniaFact]
    public async Task MapMenu_ItsItemsAndSubMenusShowTheHandCursor()
    {
        var window = await OpenAsync(DesktopWidth);
        var map = window.GetVisualDescendants().OfType<MapView>().Single();

        Assert.IsType<MenuFlyout>(map.ContextFlyout).ShowAt(map);
        HeadlessInput.Render();
        var withSubMenu = window.GetVisualDescendants().OfType<MenuItem>().FirstOrDefault(item => item.IsEnabled && item.ItemCount > 0);
        withSubMenu?.IsSubMenuOpen = true;
        HeadlessInput.Render();

        Assert.NotEmpty(window.GetVisualDescendants().OfType<MenuItem>());
        Assert.Empty(WithoutHand(window));
    }

    [AvaloniaFact]
    public async Task DropDownList_ItsItemsShowTheHandCursor()
    {
        var window = await OpenAsync(DesktopWidth);
        var combo = window.GetVisualDescendants().OfType<ComboBox>().First(box => box.IsEffectivelyVisible);

        combo.IsDropDownOpen = true;
        HeadlessInput.Render();

        Assert.NotEmpty(window.GetVisualDescendants().OfType<ComboBoxItem>());
        Assert.Empty(WithoutHand(window));
        combo.IsDropDownOpen = false;
    }

    private async Task<Window> OpenAsync(int width)
    {
        _window = new Window { Width = width, Height = WindowHeight, Content = _services.GetRequiredService<MainContainer>() };
        _window.Show();
        HeadlessInput.Render();
        await _main.Initialization;
        HeadlessInput.Render();
        return _window;
    }

    private static IEnumerable<string> WithoutHand(Window window)
        => window.GetVisualDescendants()
            .OfType<Control>()
            .Where(IsClickable)
            .Where(control => control.IsEffectivelyEnabled)
            .Where(control => control.Cursor?.ToString() != HandCursor)
            .Select(Describe);

    /// <summary>
    /// Buttons of every kind (toggles, check boxes, switches, chips, setting rows and drop-down buttons included), the
    /// buttons of number boxes, drop-down lists and their items, list items, tabs, menu items and the headers of expandable
    /// rows. The arrows that scroll a list or menu keep the arrow cursor, as on every platform.
    /// </summary>
    private static bool IsClickable(Control control)
        => control switch
        {
            RepeatButton => control.GetVisualAncestors().OfType<ButtonSpinner>().Any(),
            Button or ComboBox or ComboBoxItem or ListBoxItem or TabItem or MenuItem => !control.GetVisualAncestors().OfType<ScrollBar>().Any(),
            Border { Name: ExpandableSettingItem.PartHeader } => control.TemplatedParent is ExpandableSettingItem,
            _ => false,
        };

    private static string Describe(Control control)
    {
        var owner = control.GetVisualAncestors().OfType<UserControl>().FirstOrDefault()?.GetType().Name ?? "the window";
        var classes = control.Classes.Count > 0 ? "." + string.Join('.', control.Classes) : string.Empty;
        var text = control switch
        {
            ContentControl { Content: string content } => content,
            HeaderedSelectingItemsControl { Header: string header } => header,
            _ => control.Name,
        };
        return $"{control.GetType().Name}{classes} \"{text}\" in {owner}: {control.Cursor?.ToString() ?? "no cursor"}";
    }

    private sealed class DesktopWindows : IWindowService
    {
        public bool HasWindows => true;
    }
}
