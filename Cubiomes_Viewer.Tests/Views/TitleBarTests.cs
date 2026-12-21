using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;

using Cubiomes_Viewer.ViewModels;
using Cubiomes_Viewer.Views;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>The world bar as the title bar of the Windows app: its controls take their clicks and its free space moves the window.</summary>
public sealed class TitleBarTests : IDisposable
{
    private const int DesktopWidth = 1280;
    private const int NarrowerWidth = 1200;
    private const int WindowHeight = 300;
    private const double CaptionButtonsWidth = 3 * 46;

    private readonly ServiceProvider _services = TestServices.Create();
    private readonly WorldBarView _bar;
    private readonly Window _window;

    public TitleBarTests()
    {
        _bar = new WorldBarView { DataContext = _services.GetRequiredService<WorldBarViewModel>() };
        _window = new Window { Width = DesktopWidth, Height = WindowHeight, Classes = { MainWindow.TitleBarClass }, Content = _bar };
        _window.Show();
        HeadlessInput.Render();
    }

    public void Dispose()
    {
        _window.Close();
        _services.Dispose();
    }

    [AvaloniaFact]
    public void Controls_TakeTheirClicks_WhileTheRestOfTheBarMovesTheWindow()
    {
        var controls = _bar.GetVisualDescendants().OfType<Control>().Where(IsClickable).ToList();

        Assert.NotEmpty(controls);
        Assert.All(controls, control => Assert.Equal(WindowDecorationsElementRole.User, RoleAt(control)));
        Assert.Equal(WindowDecorationsElementRole.TitleBar, RoleAt(Find<Border>("world-bar")));
        Assert.Equal(WindowDecorationsElementRole.TitleBar, RoleAt(Find<TextBlock>("app-name")));
    }

    [AvaloniaFact]
    public void TitleBar_ShowsTheAppAndKeepsTheFieldsOnOneRowClearOfTheCaptionButtons()
    {
        var groups = Groups();

        Assert.True(Find<Image>("app-icon").IsEffectivelyVisible);
        Assert.True(Find<TextBlock>("app-name").IsEffectivelyVisible);
        Assert.True(Find<Border>("caption-space").Bounds.Width >= CaptionButtonsWidth);
        Assert.Single(groups.Select(group => group.Bounds.Y).Distinct());
        Assert.All(groups, group => Assert.True(RightEdge(group) <= DesktopWidth - CaptionButtonsWidth, $"A group reaches to {RightEdge(group)}."));
    }

    [AvaloniaFact]
    public void AppName_StandsRightNextToTheLogoBeforeTheFields()
    {
        var iconRight = RightEdge(Find<Image>("app-icon"));
        var name = Find<TextBlock>("app-name");
        var fieldsLeft = Groups().Min(LeftEdge);

        Assert.InRange(LeftEdge(name) - iconRight, 0, 16);
        Assert.True(RightEdge(name) <= fieldsLeft, $"The name reaches to {RightEdge(name)}, over the fields from {fieldsLeft}.");
    }

    [AvaloniaFact]
    public void NarrowerWindow_CutsTheAppNameShortBeforeTheFieldsWrap()
    {
        var fullWidth = Find<TextBlock>("app-name").Bounds.Width;

        _window.Width = NarrowerWidth;
        HeadlessInput.Render();

        Assert.True(Find<TextBlock>("app-name").Bounds.Width < fullWidth, "The name kept its full width.");
        Assert.Single(Groups().Select(group => group.Bounds.Y).Distinct());
    }

    [AvaloniaFact]
    public void SystemTitleBar_LeavesTheBarWithoutTheAppAndTheRoom()
    {
        _window.Classes.Remove(MainWindow.TitleBarClass);
        HeadlessInput.Render();

        Assert.False(Find<Image>("app-icon").IsEffectivelyVisible);
        Assert.False(Find<TextBlock>("app-name").IsEffectivelyVisible);
        Assert.False(Find<Border>("caption-space").IsEffectivelyVisible);
    }

    private static bool IsClickable(Control control) => control is Button or TextBox or ComboBox or NumericUpDown;

    /// <summary>The role the window gives a press on the visual: the first role set on it or on the visuals around it.</summary>
    private static WindowDecorationsElementRole RoleAt(Visual visual)
        => visual.GetSelfAndVisualAncestors().Select(WindowDecorationProperties.GetElementRole).FirstOrDefault(role => role != WindowDecorationsElementRole.None);

    private double LeftEdge(Control control) => control.TranslatePoint(new Point(0, 0), _window)!.Value.X;

    private double RightEdge(Control control) => control.TranslatePoint(new Point(control.Bounds.Width, 0), _window)!.Value.X;

    private List<WrapPanel> Groups() => [.. _bar.GetVisualDescendants().OfType<WrapPanel>().Where(panel => panel.Classes.Contains("toolbar-group"))];

    private T Find<T>(string className) where T : Control
        => _bar.GetVisualDescendants().OfType<T>().Single(control => control.Classes.Contains(className));
}
