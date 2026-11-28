using NativeUI.Layout;

namespace NativeUI.Controls;

/// <summary>
/// Manages the measure and arrange queues of one <see cref="PresentationSource"/>.
/// </summary>
public sealed class LayoutManager
{
    private readonly PresentationSource _source;
    private readonly List<UIElement> _measureQueue = [];
    private readonly List<UIElement> _arrangeQueue = [];
    private bool _isExecuting;

    internal LayoutManager(PresentationSource source)
    {
        _source = source;
    }

    /// <summary>
    /// Occurs after a layout pass completes with queued work.
    /// </summary>
    public event EventHandler? LayoutUpdated;

    /// <summary>
    /// Queues <paramref name="element"/> for measure in the next layout pass.
    /// </summary>
    public void InvalidateMeasure(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        _measureQueue.Add(element);
    }

    /// <summary>
    /// Queues <paramref name="element"/> for arrange in the next layout pass.
    /// </summary>
    public void InvalidateArrange(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        _arrangeQueue.Add(element);
    }

    /// <summary>
    /// Measures and arranges queued elements for this source, then raises <see cref="LayoutUpdated"/>.
    /// </summary>
    public void ExecuteLayoutPass()
    {
        if (_isExecuting || (_measureQueue.Count == 0 && _arrangeQueue.Count == 0))
        {
            return;
        }

        _isExecuting = true;
        try
        {
            LayoutEngine? engine = _source.LayoutEngine;
            bool updated = false;

            if (engine is not null)
            {
                _measureQueue.Sort(CompareDepth);
                for (int i = 0; i < _measureQueue.Count; i++)
                {
                    UIElement element = _measureQueue[i];
                    LayoutState? state = ((ILayoutNode)element).LayoutState;
                    if (state is null || state.IsMeasureValid || element.IsDisposed ||
                        !ReferenceEquals(PresentationSource.FromVisual(element), _source))
                    {
                        continue;
                    }

                    engine.Measure(element);
                    _arrangeQueue.Add(element);
                    updated = true;
                }

                _arrangeQueue.Sort(CompareDepth);
                for (int i = 0; i < _arrangeQueue.Count; i++)
                {
                    UIElement element = _arrangeQueue[i];
                    LayoutState? state = ((ILayoutNode)element).LayoutState;
                    if (state is null || state.IsArrangeValid || element.IsDisposed ||
                        !ReferenceEquals(PresentationSource.FromVisual(element), _source))
                    {
                        continue;
                    }

                    engine.Arrange(element);
                    updated = true;
                }
            }

            _measureQueue.Clear();
            _arrangeQueue.Clear();

            if (updated)
            {
                LayoutUpdated?.Invoke(this, EventArgs.Empty);
            }
        }
        finally
        {
            _isExecuting = false;
        }
    }

    private static int CompareDepth(UIElement left, UIElement right)
    {
        return GetDepth(left).CompareTo(GetDepth(right));
    }

    private static int GetDepth(UIElement element)
    {
        int depth = 0;
        for (UIElement? current = element.Parent; current is not null; current = current.Parent)
        {
            depth++;
        }

        return depth;
    }
}
