using NativeUI.Layout;

namespace NativeUI.Controls;

/// <summary>
/// Manages the measure and arrange queues of one <see cref="PresentationSource"/>.
/// </summary>
public sealed class LayoutManager
{
    /// <summary>
    /// The number of passes one layout run may take before invalidations that never settle are reported as a layout cycle.
    /// </summary>
    private const int LayoutRecursionLimit = 64;

    private static readonly Comparer<UIElement> s_depthComparer = Comparer<UIElement>.Create(CompareDepth);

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
    /// Measures and arranges queued elements for this source, then raises <see cref="LayoutUpdated"/>. Each pass handles
    /// the elements queued when it starts, in depth order. Elements invalidated during a pass, such as by a handler of a
    /// bounds change, are handled by the next pass of the same call.
    /// </summary>
    /// <exception cref="InvalidOperationException">Elements are still invalidated after <see cref="LayoutRecursionLimit"/> passes.</exception>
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
            if (engine is null)
            {
                _measureQueue.Clear();
                _arrangeQueue.Clear();
                return;
            }

            bool updated = false;
            for (int pass = 0; pass < LayoutRecursionLimit && (_measureQueue.Count > 0 || _arrangeQueue.Count > 0); pass++)
            {
                int measureCount = _measureQueue.Count;
                _measureQueue.Sort(0, measureCount, s_depthComparer);
                for (int i = 0; i < measureCount; i++)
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

                _measureQueue.RemoveRange(0, measureCount);

                int arrangeCount = _arrangeQueue.Count;
                _arrangeQueue.Sort(0, arrangeCount, s_depthComparer);
                for (int i = 0; i < arrangeCount; i++)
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

                _arrangeQueue.RemoveRange(0, arrangeCount);
            }

            if (_measureQueue.Count > 0 || _arrangeQueue.Count > 0)
            {
                _measureQueue.Clear();
                _arrangeQueue.Clear();
                throw new InvalidOperationException(
                    $"Layout did not settle after {LayoutRecursionLimit} passes: elements were invalidated during every pass.");
            }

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
