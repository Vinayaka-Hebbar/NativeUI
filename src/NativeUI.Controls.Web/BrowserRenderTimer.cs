using System.Runtime.Versioning;

namespace NativeUI.Controls.Web;

/// <summary>
/// Implements <see cref="IRenderTimer"/> with <c>requestAnimationFrame</c>.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class BrowserRenderTimer : IRenderTimer
{
    private Action<TimeSpan>? _tick;
    private bool _isFrameRequested;

    /// <inheritdoc />
    public Action<TimeSpan>? Tick
    {
        get => _tick;
        set
        {
            _tick = value;
            if (value is not null && !_isFrameRequested)
            {
                _isFrameRequested = true;
                DomInterop.RequestAnimationFrame(OnAnimationFrame);
            }
        }
    }

    private void OnAnimationFrame()
    {
        _isFrameRequested = false;
        if (_tick is not Action<TimeSpan> tick)
        {
            return;
        }

        try
        {
            tick(TimeSpan.FromMilliseconds(AnimationClock.Now));
        }
        finally
        {
            if (_tick is not null && !_isFrameRequested)
            {
                _isFrameRequested = true;
                DomInterop.RequestAnimationFrame(OnAnimationFrame);
            }
        }
    }
}
