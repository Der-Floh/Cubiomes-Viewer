using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;

using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Service.DensityServ;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>The caption buttons a window draws itself while its content reaches into the title bar, as on Windows.</summary>
public sealed class WindowDecorationsTests
{
    private const double CaptionHeight = 40;
    private const double WorldBarHeight = 57;

    [AvaloniaFact]
    public void Decorations_TheThemeTheWindowFinds_BuildsTheCaptionButtonsWithTheirWindowsRoles()
    {
        var (decorations, parts) = BuildDecorations();

        Assert.Equal(CaptionHeight, decorations.DefaultTitleBarHeight);
        Assert.Equal(WindowDecorationsElementRole.MinimizeButton, RoleOf(parts.Find<Button>("PART_MinimizeButton")));
        Assert.Equal(WindowDecorationsElementRole.MaximizeButton, RoleOf(parts.Find<Button>("PART_MaximizeButton")));
        Assert.Equal(WindowDecorationsElementRole.CloseButton, RoleOf(parts.Find<Button>("PART_CloseButton")));
    }

    [AvaloniaFact]
    public void CaptionButton_InTheCompactDensity_FillsTheHeightOfTheTitleBar()
    {
        var densities = new DensityService();
        densities.Apply(UiDensity.Compact);
        var close = Assert.IsType<Button>(BuildDecorations().Parts.Find<Button>("PART_CloseButton"));
        var button = new Button { Theme = close.Theme };
        button.Classes.AddRange(close.Classes);
        var window = new Window { Content = new StackPanel { Orientation = Orientation.Horizontal, Height = WorldBarHeight, Children = { button } } };
        try
        {
            window.Show();
            HeadlessInput.Render();

            Assert.Equal(WorldBarHeight, button.Bounds.Height);
        }
        finally
        {
            window.Close();
            densities.Apply(AppearanceSettings.DefaultDensity);
        }
    }

    private static (WindowDrawnDecorations Decorations, INameScope Parts) BuildDecorations()
    {
        Assert.True(Application.Current!.TryGetResource(typeof(WindowDrawnDecorations), ThemeVariant.Light, out var found));
        var decorations = new WindowDrawnDecorations { Theme = Assert.IsType<ControlTheme>(found) };
        decorations.ApplyStyling();
        return (decorations, Assert.IsAssignableFrom<IWindowDrawnDecorationsTemplate>(decorations.Template).Build().NameScope);
    }

    private static WindowDecorationsElementRole RoleOf(Button? button)
        => WindowDecorationProperties.GetElementRole(Assert.IsType<Button>(button));
}
