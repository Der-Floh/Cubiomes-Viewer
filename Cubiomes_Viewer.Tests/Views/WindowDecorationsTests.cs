using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>The caption buttons a window draws itself while its content reaches into the title bar, as on Windows.</summary>
public sealed class WindowDecorationsTests
{
    private const double CaptionHeight = 40;

    [AvaloniaFact]
    public void Decorations_TheThemeTheWindowFinds_BuildsTheCaptionButtonsWithTheirWindowsRoles()
    {
        Assert.True(Application.Current!.TryGetResource(typeof(WindowDrawnDecorations), ThemeVariant.Light, out var found));
        var decorations = new WindowDrawnDecorations { Theme = Assert.IsType<ControlTheme>(found) };
        decorations.ApplyStyling();

        var built = Assert.IsAssignableFrom<IWindowDrawnDecorationsTemplate>(decorations.Template).Build();

        Assert.Equal(CaptionHeight, decorations.DefaultTitleBarHeight);
        Assert.Equal(WindowDecorationsElementRole.MinimizeButton, RoleOf(built.NameScope.Find<Button>("PART_MinimizeButton")));
        Assert.Equal(WindowDecorationsElementRole.MaximizeButton, RoleOf(built.NameScope.Find<Button>("PART_MaximizeButton")));
        Assert.Equal(WindowDecorationsElementRole.CloseButton, RoleOf(built.NameScope.Find<Button>("PART_CloseButton")));
    }

    private static WindowDecorationsElementRole RoleOf(Button? button)
        => WindowDecorationProperties.GetElementRole(Assert.IsType<Button>(button));
}
