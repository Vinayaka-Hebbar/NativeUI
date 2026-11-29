using NativeUI.Core;

namespace NativeUI.Controls;

/// <summary>
/// Schedules and runs the frames of the presentation sources on the UI thread.
/// </summary>
/// <remarks>
/// Without a <see cref="RenderTimer"/>, an invalidated source updates synchronously.
/// </remarks>
internal sealed class MediaContext
{
    /// <summary>
    /// The maximum number of synchronous updates per invalidation without a render timer.
    /// </summary>
    private const int MaxSynchronousUpdates = 8;

    /// <summary>
    /// The maximum number of render callback rounds in one frame.
    /// </summary>
    private const int InvokeOnRenderCallbackLimit = 153;

    private readonly List<PresentationSource> _sources = [];
    private readonly HashSet<PresentationSource> _invalidSources = [];
    private readonly Stack<List<Action>> _invokeOnRenderCallbackListPool = new();
    private Queue<Action<TimeSpan>> _queuedAnimationFrames = new();
    private Queue<Action<TimeSpan>> _queuedAnimationFramesNext = new();
    private List<Action>? _invokeOnRenderCallbacks;
    private IRenderTimer? _renderTimer;
    private bool _isFrameRequested;
    private bool _isUpdating;

    private MediaContext()
    {
        AnimationClock.FrameRequested += OnFrameRequested;
    }

    /// <summary>
    /// Gets the media context of the UI thread.
    /// </summary>
    public static MediaContext Instance { get; } = new();

    /// <summary>
    /// Gets or sets the platform timer that drives frames.
    /// </summary>
    public IRenderTimer? RenderTimer
    {
        get => _renderTimer;
        set
        {
            Dispatcher.UIThread.VerifyAccess();
            if (_renderTimer is not null)
            {
                _renderTimer.Tick = null;
            }

            _renderTimer = value;
            if (_isFrameRequested && value is not null)
            {
                value.Tick = OnTick;
            }
        }
    }

    /// <summary>
    /// Adds <paramref name="source"/> to the sources that receive frames.
    /// </summary>
    public void AddPresentationSource(PresentationSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Dispatcher.UIThread.VerifyAccess();
        if (!_sources.Contains(source))
        {
            _sources.Add(source);
        }

        if (source.RootVisual is UIElement root && AnimationClock.HasActiveAnimations(root))
        {
            RequestFrame();
        }
    }

    /// <summary>
    /// Removes <paramref name="source"/> from the sources that receive frames.
    /// </summary>
    public void RemovePresentationSource(PresentationSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Dispatcher.UIThread.VerifyAccess();
        _sources.Remove(source);
        _invalidSources.Remove(source);
    }

    /// <summary>
    /// Schedules <paramref name="callback"/> to run once in the next frame, before animations advance.
    /// </summary>
    public void RequestAnimationFrame(Action<TimeSpan> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        Dispatcher.UIThread.VerifyAccess();
        _queuedAnimationFrames.Enqueue(callback);
        RequestFrame();
    }

    /// <summary>
    /// Schedules <paramref name="callback"/> to run once after the invalidated sources update, in the current frame when
    /// called during a frame and otherwise in the next frame.
    /// </summary>
    public void BeginInvokeOnRender(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        Dispatcher.UIThread.VerifyAccess();
        if (_invokeOnRenderCallbacks is null)
        {
            _invokeOnRenderCallbacks = _invokeOnRenderCallbackListPool.Count > 0 ? _invokeOnRenderCallbackListPool.Pop() : [];
        }

        _invokeOnRenderCallbacks.Add(callback);
        if (!_isUpdating)
        {
            RequestFrame();
        }
    }

    /// <summary>
    /// Schedules an update of <paramref name="source"/> for the next frame.
    /// </summary>
    public void InvalidateRender(PresentationSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _invalidSources.Add(source);
        if (_renderTimer is not null)
        {
            RequestFrame();
        }
        else if (!_isUpdating)
        {
            UpdateInvalidSourcesWithoutTimer();
        }
    }

    private void OnFrameRequested(UIElement root)
    {
        foreach (PresentationSource source in _sources)
        {
            if (ReferenceEquals(source.RootVisual, root))
            {
                RequestFrame();
                return;
            }
        }
    }

    private void RequestFrame()
    {
        if (_isFrameRequested)
        {
            return;
        }

        _isFrameRequested = true;
        if (_renderTimer is not null)
        {
            _renderTimer.Tick = OnTick;
        }
    }

    private void OnTick(TimeSpan frameTime)
    {
        _isFrameRequested = false;
        _isUpdating = true;
        try
        {
            Queue<Action<TimeSpan>> animationFrames = _queuedAnimationFrames;
            _queuedAnimationFrames = _queuedAnimationFramesNext;
            _queuedAnimationFramesNext = animationFrames;
            while (animationFrames.TryDequeue(out Action<TimeSpan>? callback))
            {
                callback(frameTime);
            }

            for (int i = 0; i < _sources.Count; i++)
            {
                if (_sources[i].RootVisual is UIElement root)
                {
                    AnimationClock.Tick(root);
                }
            }

            UpdateInvalidSources();
            FireInvokeOnRenderCallbacks();
        }
        finally
        {
            _isUpdating = false;
            if (!_isFrameRequested && _renderTimer is not null)
            {
                if (_queuedAnimationFrames.Count > 0 || _invokeOnRenderCallbacks is not null || _invalidSources.Count > 0 ||
                    HasActiveAnimations())
                {
                    RequestFrame();
                }
                else
                {
                    _renderTimer.Tick = null;
                }
            }
        }
    }

    /// <exception cref="InvalidOperationException">The render callbacks keep scheduling render callbacks.</exception>
    private void FireInvokeOnRenderCallbacks()
    {
        int callbackLoopCount = 0;
        while (_invokeOnRenderCallbacks is List<Action> callbacks)
        {
            callbackLoopCount++;
            if (callbackLoopCount > InvokeOnRenderCallbackLimit)
            {
                throw new InvalidOperationException($"Render callbacks scheduled further render callbacks more than {InvokeOnRenderCallbackLimit} times in one frame.");
            }

            _invokeOnRenderCallbacks = null;
            foreach (Action callback in callbacks)
            {
                callback();
            }

            callbacks.Clear();
            _invokeOnRenderCallbackListPool.Push(callbacks);
        }
    }

    private void UpdateInvalidSources()
    {
        PresentationSource[] sources = [.. _invalidSources];
        _invalidSources.Clear();
        foreach (PresentationSource source in sources)
        {
            source.RunFrame();
        }
    }

    private void UpdateInvalidSourcesWithoutTimer()
    {
        _isUpdating = true;
        try
        {
            for (int update = 0; update < MaxSynchronousUpdates && _invalidSources.Count > 0; update++)
            {
                UpdateInvalidSources();
            }
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private bool HasActiveAnimations()
    {
        foreach (PresentationSource source in _sources)
        {
            if (source.RootVisual is UIElement root && AnimationClock.HasActiveAnimations(root))
            {
                return true;
            }
        }

        return false;
    }
}
