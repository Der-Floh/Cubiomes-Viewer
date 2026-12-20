using Avalonia;
using Avalonia.Controls.Primitives;

namespace Cubiomes_Viewer.Controls;

/// <summary>
/// A settings row that turns an option on or off: its label, an info button when there is a longer explanation to open
/// underneath, and a switch. Clicking anywhere on the row but the info button flips the switch.
/// </summary>
public sealed class SettingSwitch : ToggleButton
{
    public static readonly StyledProperty<string?> HintProperty = AvaloniaProperty.Register<SettingSwitch, string?>(nameof(Hint));

    public static readonly StyledProperty<bool> IsHintOpenProperty = AvaloniaProperty.Register<SettingSwitch, bool>(nameof(IsHintOpen));

    public static readonly StyledProperty<string> HintToggleTipProperty =
        AvaloniaProperty.Register<SettingSwitch, string>(nameof(HintToggleTip), InfoHint.DefaultToggleTip);

    /// <summary>The explanation the info button opens; a row without one has no info button.</summary>
    public string? Hint
    {
        get => GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    /// <summary>Whether the explanation is shown.</summary>
    public bool IsHintOpen
    {
        get => GetValue(IsHintOpenProperty);
        set => SetValue(IsHintOpenProperty, value);
    }

    public string HintToggleTip
    {
        get => GetValue(HintToggleTipProperty);
        set => SetValue(HintToggleTipProperty, value);
    }
}
