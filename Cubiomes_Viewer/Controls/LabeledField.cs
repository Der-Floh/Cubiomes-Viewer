using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Cubiomes_Viewer.Controls;

/// <summary>
/// Puts a label on the top edge of the outlined field it holds, as a Material 3 outlined text field shows it, for any field:
/// text, number or drop-down. The label sits on <see cref="LabelBackground"/>, which matches the surface around the field
/// so that the label cuts its outline.
/// </summary>
public sealed class LabeledField : ContentControl
{
    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<LabeledField, string?>(nameof(Label));

    public static readonly StyledProperty<IBrush?> LabelBackgroundProperty = AvaloniaProperty.Register<LabeledField, IBrush?>(nameof(LabelBackground));

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public IBrush? LabelBackground
    {
        get => GetValue(LabelBackgroundProperty);
        set => SetValue(LabelBackgroundProperty, value);
    }
}
