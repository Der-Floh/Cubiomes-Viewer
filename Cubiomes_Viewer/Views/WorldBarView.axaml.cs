using Avalonia;
using Avalonia.Controls;

namespace Cubiomes_Viewer.Views;

/// <summary>
/// The seed, version, dimension and height of the world on the map. Where the window draws its own title bar, the bar is
/// the title bar, and the window's caption buttons take the height of its first row on screen, whatever the density and
/// interface size.
/// </summary>
public sealed partial class WorldBarView : UserControl
{
    public WorldBarView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LayoutUpdated += OnLayoutUpdated;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LayoutUpdated -= OnLayoutUpdated;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLayoutUpdated(object? sender, EventArgs e) => FitCaptionButtonsToFirstRow();

    private void FitCaptionButtonsToFirstRow()
    {
        if (IsEffectivelyVisible
            && TopLevel.GetTopLevel(this) is Window { ExtendClientAreaToDecorationsHint: true } window
            && this.TranslatePoint(default, window) is { } top
            && this.TranslatePoint(new Point(0, FirstRowHeight()), window) is { } bottom)
            window.ExtendClientAreaTitleBarHeightHint = bottom.Y - top.Y;
    }

    /// <summary>The height of the bar down to the end of its first row of fields, with the padding and border below it.</summary>
    private double FirstRowHeight()
    {
        var groups = Groups.Children.Where(group => group.IsVisible).ToList();
        if (groups.Count == 0)
            return Bounds.Height;

        var firstRowTop = groups.Min(group => group.Bounds.Top);
        var firstRowBottom = groups.Where(group => group.Bounds.Top == firstRowTop).Max(group => group.Bounds.Bottom);
        return Groups.TranslatePoint(new Point(0, firstRowBottom), this) is { } rowEnd
            ? Math.Min(Bounds.Height, rowEnd.Y + Bar.Padding.Bottom + Bar.BorderThickness.Bottom)
            : Bounds.Height;
    }
}
