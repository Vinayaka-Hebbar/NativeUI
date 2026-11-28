using NativeUI.Layout;

namespace NativeUI.Controls;

/// <summary>
/// Connects a presented <see cref="UIElement"/> tree to a platform host.
/// </summary>
public abstract class PresentationSource : IDisposable
{
    private static int s_lastNodeId;
    private UIElement? _rootVisual;

    /// <summary>
    /// Initializes a new instance of the <see cref="PresentationSource"/> class.
    /// </summary>
    protected PresentationSource()
    {
        LayoutManager = new LayoutManager(this);
    }

    /// <summary>
    /// Gets the layout queues of the presented tree.
    /// </summary>
    public LayoutManager LayoutManager { get; }

    internal virtual LayoutEngine? LayoutEngine => null;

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
