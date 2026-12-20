using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

using Cubiomes_Viewer.Controls;

using Material3.Avalonia.Controls;

namespace Cubiomes_Viewer.Tests.Controls;

/// <summary>A settings row with a switch, clicked the way a user does.</summary>
public sealed class SettingSwitchTests : IDisposable
{
    private const string Hint = "Shades the biomes darker where the terrain is low.";

    private readonly SettingSwitch _row = new() { Content = "Shade the biome map by terrain height", Hint = Hint };
    private readonly Window _window;

    public SettingSwitchTests()
    {
        _window = new Window { Width = 320, Height = 200, Content = new StackPanel { Margin = new(16), Children = { _row } } };
        _window.Show();
        HeadlessInput.Render();
    }

    public void Dispose() => _window.Close();

    [AvaloniaFact]
    public void Row_Clicked_FlipsTheSwitch()
    {
        HeadlessInput.Click(_row);

        Assert.True(_row.IsChecked);
        Assert.True(Switch().IsChecked);

        HeadlessInput.Click(_row);

        Assert.False(_row.IsChecked);
        Assert.False(Switch().IsChecked);
    }

    [AvaloniaFact]
    public void InfoButton_Clicked_OpensTheHintAndLeavesTheSwitch()
    {
        HeadlessInput.Click(InfoButton());

        Assert.True(_row.IsHintOpen);
        Assert.False(_row.IsChecked);
        Assert.True(HintText().IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void Row_WithoutAHint_HasNoInfoButton()
    {
        _row.Hint = null;
        HeadlessInput.Render();

        Assert.False(InfoButton().IsEffectivelyVisible);
    }

    private ToggleSwitch Switch() => _row.GetVisualDescendants().OfType<ToggleSwitch>().Single();

    private IconToggleButton InfoButton() => _row.GetVisualDescendants().OfType<IconToggleButton>().Single();

    private TextBlock HintText() => _row.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == Hint);
}
