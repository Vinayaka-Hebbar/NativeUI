using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace NativeUI.Controls.MacOS;

/// <summary>
/// Implements <see cref="IRenderTimer"/> using a macOS screen display link on the main run loop.
/// </summary>
internal sealed class MacOSRenderTimer : IRenderTimer, IDisposable
{
    private const string TargetClassName = "NativeUIRenderTimerTarget";
    private const string FiredSelectorName = "displayLinkFired:";

    private static readonly Dictionary<nint, MacOSRenderTimer> s_targets = [];
    private static nint s_targetClass;

    private nint _target;
    private nint _displayLink;
    private Action<TimeSpan>? _tick;
    private bool _disposed;

    private MacOSRenderTimer(nint target, nint displayLink)
    {
        _target = target;
        _displayLink = displayLink;
        s_targets[target] = this;
    }

    /// <inheritdoc />
    public Action<TimeSpan>? Tick
    {
        get => _tick;
        set
        {
            _tick = value;
            if (_displayLink != nint.Zero)
            {
                AppKitInterop.SendMessageVoid(_displayLink, AppKitInterop.GetSelector("setPaused:"), value is null);
            }
        }
    }

    /// <summary>
    /// Creates a render timer driven by the display link of the main screen.
    /// </summary>
    /// <returns>The render timer, or <see langword="null"/> when the system has no screen display link.</returns>
    public static MacOSRenderTimer? Create()
    {
        nint target = CreateTarget();
        nint displayLink = AppKitInterop.CreateScreenDisplayLink(target, AppKitInterop.GetSelector(FiredSelectorName));
        if (displayLink == nint.Zero)
        {
            _ = AppKitInterop.SendMessage(target, AppKitInterop.GetSelector("release"));
            return null;
        }

        return new MacOSRenderTimer(target, displayLink);
    }

    /// <summary>
    /// Releases the display link and Objective-C target.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tick = null;

        if (_displayLink != nint.Zero)
        {
            _ = AppKitInterop.SendMessage(_displayLink, AppKitInterop.GetSelector("invalidate"));
            _ = AppKitInterop.SendMessage(_displayLink, AppKitInterop.GetSelector("release"));
            _displayLink = nint.Zero;
        }

        if (_target != nint.Zero)
        {
            s_targets.Remove(_target);
            _ = AppKitInterop.SendMessage(_target, AppKitInterop.GetSelector("release"));
            _target = nint.Zero;
        }
    }

    private static unsafe nint CreateTarget()
    {
        if (s_targetClass == nint.Zero)
        {
            nint targetClass = AppKitInterop.AllocateClassPair(AppKitInterop.GetClass("NSObject"), TargetClassName, 0);
            delegate* unmanaged[Cdecl]<nint, nint, nint, void> firedPtr = &OnDisplayLinkFired;
            _ = AppKitInterop.ClassAddMethod(targetClass, AppKitInterop.GetSelector(FiredSelectorName), (nint)firedPtr, "v@:@");
            AppKitInterop.RegisterClassPair(targetClass);
            s_targetClass = targetClass;
        }

        return AppKitInterop.SendMessage(
            AppKitInterop.SendMessage(s_targetClass, AppKitInterop.GetSelector("alloc")),
            AppKitInterop.GetSelector("init"));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDisplayLinkFired(nint self, nint cmd, nint displayLink)
    {
        if (s_targets.TryGetValue(self, out MacOSRenderTimer? timer) && timer._tick is Action<TimeSpan> tick)
        {
            tick(TimeSpan.FromMilliseconds(AnimationClock.Now));
        }
    }
}
