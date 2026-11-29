namespace NativeUI.Controls;

/// <summary>
/// Defines a platform timer that ticks on the UI thread once per display refresh.
/// </summary>
internal interface IRenderTimer
{
    /// <summary>
    /// Gets or sets the callback that receives the frame time on each tick. A <see langword="null"/> value stops the timer.
    /// </summary>
    Action<TimeSpan>? Tick { get; set; }
}
