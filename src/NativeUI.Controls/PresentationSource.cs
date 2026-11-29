using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media.Animation;

namespace NativeUI.Controls;

/// <summary>
/// Specifies when a <see cref="PresentationSource"/> resolves element <see cref="UIElement.ComputedStyle"/> values.
/// </summary>
public enum StyleResolutionMode
{
    /// <summary>
    /// Recomputes styles immediately when invalidated or attached to the visual tree.
    /// </summary>
    Eager,

    /// <summary>
    /// Defers style recomputation until <see cref="UIElement.ComputedStyle"/> or <see cref="UIElement.SelectionStyle"/> is accessed.
    /// </summary>
    Deferred
}

/// <summary>
/// Connects a presented <see cref="UIElement"/> tree to a platform host.
/// </summary>
public abstract class PresentationSource : IDisposable
{
    private static int s_lastNodeId;
    private UIElement? _rootVisual;
    private Theme _requestedTheme = Theme.Default;

    /// <summary>
    /// Initializes a new instance of the <see cref="PresentationSource"/> class.
    /// </summary>
    protected PresentationSource()
    {
        LayoutManager = new LayoutManager(this);
        Dispatcher = Dispatcher.Immediate;
    }

    /// <summary>
    /// Gets the layout queues of the presented tree.
    /// </summary>
    public LayoutManager LayoutManager { get; }

    /// <summary>
    /// Gets the dispatcher that runs every event, layout pass, and frame of the presented tree.
    /// </summary>
    public Dispatcher Dispatcher { get; protected init; }

    /// <summary>
    /// Gets or sets the theme of the presented tree. <see cref="Theme.Default"/> follows the application.
    /// </summary>
    public Theme RequestedTheme
    {
        get => _requestedTheme;
        set
        {
            if (_requestedTheme != value)
            {
                _requestedTheme = value;
                OnRequestedThemeChanged(value);
            }
        }
    }

    /// <summary>
    /// Called when <see cref="RequestedTheme"/> changes.
    /// </summary>
    protected virtual void OnRequestedThemeChanged(Theme theme)
    {
    }

    internal virtual LayoutEngine? LayoutEngine => null;

    /// <summary>
    /// Moves platform focus to the presentation of <paramref name="element"/>, returning whether the platform owns focus for it.
    /// </summary>
    protected internal virtual bool TryFocus(UIElement element) => false;

    /// <summary>
    /// Removes platform focus from the presentation of <paramref name="element"/>.
    /// </summary>
    protected internal virtual void Blur(UIElement element)
    {
    }

    /// <summary>
    /// Scrolls the presentation of <paramref name="element"/> to <paramref name="offset"/>.
    /// </summary>
    protected internal virtual bool TryScrollTo(UIElement element, Point offset) => false;

    /// <summary>
    /// Returns platform-owned scroll metrics for <paramref name="element"/>, or null when managed by the framework.
    /// </summary>
    protected internal virtual ScrollMetrics? GetScrollMetrics(UIElement element) => null;

    /// <summary>
    /// Plays <paramref name="animation"/> on the presentation of <paramref name="element"/>.
    /// </summary>
    protected internal virtual void Animate(UIElement element, string name, AnimationSpec spec, Animation animation) => animation.Complete();

    /// <summary>
    /// Schedules a portal transition on this source.
    /// </summary>
    internal virtual void SchedulePortalTransition(Portal portal, TransitionStatus status, Action onComplete) => onComplete();

    /// <summary>
    /// Starts observing size changes for <paramref name="element"/> on this source when supported.
    /// </summary>
    protected internal virtual IDisposable? ObserveBounds(UIElement element) => null;

    /// <summary>
    /// Converts <paramref name="point"/> from the coordinates of <paramref name="element"/> to the coordinates of
    /// <paramref name="relativeTo"/>.
    /// </summary>
    protected internal virtual Point TranslatePoint(UIElement element, Point point, UIElement relativeTo)
    {
        return TranslatePointByBounds(element, point, relativeTo);
    }

    internal static Point TranslatePointByBounds(UIElement element, Point point, UIElement relativeTo)
    {
        (UIElement elementRoot, double elementX, double elementY) = AccumulateOffsetToRoot(element);
        (UIElement targetRoot, double targetX, double targetY) = AccumulateOffsetToRoot(relativeTo);
        if (!ReferenceEquals(elementRoot, targetRoot))
        {
            throw new InvalidOperationException("The elements have no common root.");
        }

        return new Point(point.X + elementX - targetX, point.Y + elementY - targetY);
    }

    private static (UIElement Root, double X, double Y) AccumulateOffsetToRoot(UIElement element)
    {
        double x = 0;
        double y = 0;
        UIElement current = element;
        while (current.Parent is UIElement parent)
        {
            Rect bounds = current.Bounds;
            x += bounds.X;
            y += bounds.Y;
            current = parent;
        }

        return (current, x, y);
    }

    /// <summary>
    /// Loads the image of <paramref name="image"/> with this source's decoder.
    /// </summary>
    protected internal virtual void LoadImage(Image image)
    {
    }

    /// <summary>
    /// Gets the style resolution policy for elements presented by this source.
    /// </summary>
    protected internal virtual StyleResolutionMode StyleResolutionMode => StyleResolutionMode.Eager;

    /// <summary>
    /// Requests a frame in which this source updates, through <see cref="MediaContext"/>.
    /// </summary>
    protected internal virtual void InvalidateRender()
    {
        MediaContext.Instance.InvalidateRender(this);
    }

    /// <summary>
    /// Schedules <paramref name="callback"/> to run once with the frame time in the next frame.
    /// </summary>
    public void RequestAnimationFrame(Action<TimeSpan> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        Dispatcher.VerifyAccess();
        MediaContext.Instance.RequestAnimationFrame(callback);
    }

    /// <summary>
    /// Starts receiving frames.
    /// </summary>
    protected void StartRendering()
    {
        MediaContext.Instance.AddPresentationSource(this);
    }

    /// <summary>
    /// Stops receiving frames.
    /// </summary>
    protected void StopRendering()
    {
        MediaContext.Instance.RemovePresentationSource(this);
    }

    /// <summary>
    /// Updates and presents this source for the current frame.
    /// </summary>
    internal void RunFrame()
    {
        UpdateFrame();
    }

    /// <summary>
    /// Gets or sets the element this source presents.
    /// </summary>
    public UIElement? RootVisual
    {
        get => _rootVisual;
        protected set
        {
            if (ReferenceEquals(_rootVisual, value))
            {
                return;
            }

            if (value is not null && ReferenceEquals(value.VisualRoot, value))
            {
                throw new InvalidOperationException("The element is already a hosted visual root.");
            }

            if (_rootVisual is UIElement previousRoot)
            {
                _rootVisual = null;
                previousRoot.DetachFromVisualTree(previousRoot, previousRoot.Parent);
                previousRoot.PresentationSource = null;
            }

            if (value is null)
            {
                return;
            }

            _rootVisual = value;
            value.PresentationSource = this;
            value.AttachToVisualTree(value);
        }
    }

    /// <summary>
    /// Returns the source presenting <paramref name="visual"/>, or null when it is not presented.
    /// </summary>
    public static PresentationSource? FromVisual(UIElement visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return visual.VisualRoot?.PresentationSource;
    }

    internal void AssignNodeId(UIElement element)
    {
        if (element.NodeId == 0)
        {
            element.NodeId = Interlocked.Increment(ref s_lastNodeId);
        }
    }

    internal void ReleaseNodeId(UIElement element)
    {
        element.NodeId = 0;
    }

    /// <summary>
    /// Runs one frame in fixed phases: layout, prepaint, render, and accessibility.
    /// </summary>
    protected virtual void UpdateFrame()
    {
        LayoutManager.ExecuteLayoutPass();
        Render();
        UpdateAccessibility();
    }

    /// <summary>
    /// Draws the current frame.
    /// </summary>
    protected virtual void Render()
    {
    }

    /// <summary>
    /// Synchronizes accessibility state after rendering.
    /// </summary>
    protected virtual void UpdateAccessibility()
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases resources owned by this presentation source.
    /// </summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            RootVisual = null;
        }
    }
}
