namespace NativeUI.Controls;

/// <summary>
/// Specifies whether text wraps when it reaches the edge of a multi-line text control.
/// </summary>
public enum TextWrapping
{
    /// <summary>
    /// Line-breaking occurs if a line overflows beyond the available width.
    /// </summary>
    Wrap = 0,

    /// <summary>
    /// No line-breaking occurs; long lines scroll horizontally.
    /// </summary>
    NoWrap = 1
}
