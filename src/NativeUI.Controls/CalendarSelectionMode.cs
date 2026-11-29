namespace NativeUI.Controls;

/// <summary>
/// Specifies how dates can be selected in a <see cref="Calendar"/>.
/// </summary>
public enum CalendarSelectionMode
{
    /// <summary>
    /// At most one date can be selected at a time.
    /// </summary>
    Single = 0,

    /// <summary>
    /// Multiple individual dates can be selected.
    /// </summary>
    Multiple = 1,

    /// <summary>
    /// A contiguous range of dates can be selected.
    /// </summary>
    Range = 2
}
