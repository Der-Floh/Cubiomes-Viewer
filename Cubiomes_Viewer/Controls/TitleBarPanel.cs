using Avalonia;
using Avalonia.Controls;

namespace Cubiomes_Viewer.Controls;

/// <summary>
/// Lays out a title bar in a row: its children from the left in order, and trailing ones at the right end. The title
/// takes only the room the others leave, so that it is cut short before content such as a wrapping row of fields has to
/// wrap.
/// </summary>
public sealed class TitleBarPanel : Panel
{
    public static readonly AttachedProperty<TitleBarPart> PartProperty =
        AvaloniaProperty.RegisterAttached<TitleBarPanel, Control, TitleBarPart>("Part");

    static TitleBarPanel() => AffectsParentMeasure<TitleBarPanel>(PartProperty);

    public static TitleBarPart GetPart(Control control) => control.GetValue(PartProperty);

    public static void SetPart(Control control, TitleBarPart value) => control.SetValue(PartProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        var remainingWidth = availableSize.Width;
        var desired = new Size();
        foreach (var child in InMeasureOrder())
        {
            child.Measure(new Size(Math.Max(0, remainingWidth), availableSize.Height));
            remainingWidth -= child.DesiredSize.Width;
            desired = new Size(desired.Width + child.DesiredSize.Width, Math.Max(desired.Height, child.DesiredSize.Height));
        }

        return desired;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = 0.0;
        var right = finalSize.Width;
        foreach (var child in Children)
        {
            var width = child.DesiredSize.Width;
            if (GetPart(child) == TitleBarPart.Trailing)
            {
                right -= width;
                child.Arrange(new Rect(right, 0, width, finalSize.Height));
            }
            else
            {
                child.Arrange(new Rect(left, 0, width, finalSize.Height));
                left += width;
            }
        }

        return finalSize;
    }

    private IEnumerable<Control> InMeasureOrder()
        => Children.Where(child => GetPart(child) == TitleBarPart.Trailing)
            .Concat(Children.Where(child => GetPart(child) == TitleBarPart.Content))
            .Concat(Children.Where(child => GetPart(child) == TitleBarPart.Title));
}
