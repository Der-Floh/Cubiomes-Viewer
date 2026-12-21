namespace Cubiomes_Viewer.Controls;

/// <summary>How a child of a <see cref="TitleBarPanel"/> takes its room.</summary>
public enum TitleBarPart
{
    /// <summary>Laid out from the left, in order, with the room it needs.</summary>
    Content,

    /// <summary>Laid out in order like content, but only in the room the other children leave.</summary>
    Title,

    /// <summary>Laid out at the right end.</summary>
    Trailing,
}
