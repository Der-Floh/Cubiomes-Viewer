using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>A disabled button keeps its label readable, dimmed as far as Material 3 dims it and no further.</summary>
public sealed class DisabledButtonTests : IDisposable
{
    private const double DisabledLabelOpacity = 0.38;
    private const string Label = "Search";

    private readonly StackPanel _panel = new();
    private readonly Window _window;

    public DisabledButtonTests()
    {
        _window = new Window { Width = 320, Height = 200, Content = _panel };
        _window.Show();
    }

    public void Dispose() => _window.Close();

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("outlined")]
    [InlineData("text")]
    public void DisabledButton_ShowsItsLabelAtTheDisabledOpacity(string? emphasis)
        => Assert.Equal(DisabledLabelOpacity, LabelOpacity(Show(new Button { Content = Label }, emphasis)), 2);

    [AvaloniaTheory]
    [InlineData("outlined")]
    [InlineData("text")]
    public void DisabledDropDownButton_ShowsItsLabelAtTheDisabledOpacity(string emphasis)
        => Assert.Equal(DisabledLabelOpacity, LabelOpacity(Show(new DropDownButton { Content = Label }, emphasis)), 2);

    private Control Show(Control button, string? emphasis)
    {
        if (emphasis is not null)
            button.Classes.Add(emphasis);
        button.IsEnabled = false;
        _panel.Children.Add(button);
        HeadlessInput.Render();
        return button;
    }

    private static double LabelOpacity(Control button)
    {
        var label = button.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == Label);
        return label.GetSelfAndVisualAncestors().TakeWhile(visual => visual != button.GetVisualParent()).Aggregate(1.0, (opacity, visual) => opacity * visual.Opacity);
    }
}
