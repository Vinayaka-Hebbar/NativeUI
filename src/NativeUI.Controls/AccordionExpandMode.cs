namespace NativeUI.Controls;

/// <summary>
/// Specifies how many <see cref="AccordionItem"/> instances an <see cref="Accordion"/> can keep expanded at once.
/// </summary>
public enum AccordionExpandMode
{
    /// <summary>
    /// Expanding an item collapses any other expanded item.
    /// </summary>
    Single = 0,

    /// <summary>
    /// Multiple items can remain expanded at the same time.
    /// </summary>
    Multiple = 1
}
