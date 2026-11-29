namespace NativeUI.Layout;

/// <summary>
/// Identifies how children are distributed along the main axis of a container.
/// </summary>
public enum JustifyContent
{
    /// <summary>
    /// Packs children toward the start of the main axis.
    /// </summary>
    Start,

    /// <summary>
    /// Centers children along the main axis.
    /// </summary>
    Center,

    /// <summary>
    /// Packs children toward the end of the main axis.
    /// </summary>
    End,

    /// <summary>
    /// Distributes children evenly with the first at the start and the last at the end.
    /// </summary>
    SpaceBetween,

    /// <summary>
    /// Distributes children evenly with equal space around each child.
    /// </summary>
    SpaceAround,

    /// <summary>
    /// Distributes children evenly with equal space between every pair of children and the edges.
    /// </summary>
    SpaceEvenly
}
