using NativeUI.Layout;

namespace NativeUI.Controls;

public abstract partial class UIElement : ILayoutNode
{
    private LayoutState? _layoutState;

    internal bool IsMeasureValid => _layoutState?.IsMeasureValid ?? false;

    internal bool IsArrangeValid => _layoutState?.IsArrangeValid ?? false;

    internal bool IsRelayoutBoundary => _layoutState?.IsRelayoutBoundary ?? false;

    internal Rect DescendantBounds => _layoutState?.DescendantBounds ?? default;

    /// <inheritdoc />
    IReadOnlyList<ILayoutNode> ILayoutNode.LayoutChildren => GetLayoutChildren();

    /// <inheritdoc />
    LayoutState? ILayoutNode.LayoutState
    {
        get => _layoutState;
        set => _layoutState = value;
    }

    void ILayoutNode.OnArranged(Rect bounds)
    {
        UpdateRenderedBounds(bounds);
    }

    /// <summary>
    /// Invalidates the measurement of this element and ancestors up to the nearest relayout boundary, then requests a frame.
    /// </summary>
    public void InvalidateMeasure()
    {
        for (UIElement? element = this; element is not null; element = element._parent)
        {
            LayoutState? state = element._layoutState;
            if (state is null || !state.IsMeasureValid)
            {
                break;
            }

            state.InvalidateMeasure();
            if (state.IsRelayoutBoundary || element._parent is null)
            {
                PresentationSource.FromVisual(this)?.LayoutManager.InvalidateMeasure(element);
                MarkAncestorsDirtyDescendant(element._parent);
                break;
            }
        }

        InvalidateVisual();
    }

    /// <summary>
    /// Invalidates the arrangement of this element and ancestors up to the nearest relayout boundary, then requests a frame.
    /// </summary>
    public void InvalidateArrange()
    {
        for (UIElement? element = this; element is not null; element = element._parent)
        {
            LayoutState? state = element._layoutState;
            if (state is null || !state.IsArrangeValid)
            {
                break;
            }

            state.InvalidateArrange();
            if (state.IsRelayoutBoundary || element._parent is null)
            {
                PresentationSource.FromVisual(this)?.LayoutManager.InvalidateArrange(element);
                MarkAncestorsDirtyDescendant(element._parent);
                break;
            }
        }

        InvalidateVisual();
    }

    /// <summary>
    /// Marks <see cref="LayoutState.HasDirtyDescendant"/> up the ancestor chain when invalidation stops at a relayout boundary.
    /// </summary>
    private static void MarkAncestorsDirtyDescendant(UIElement? ancestor)
    {
        for (UIElement? current = ancestor; current is not null; current = current._parent)
        {
            if (current._layoutState is not { HasDirtyDescendant: false } state)
            {
                break;
            }

            state.HasDirtyDescendant = true;
        }
    }

    /// <summary>
    /// Releases the retained layout results of this element and of its descendants, which disposes their text layouts.
    /// </summary>
    internal void ReleaseLayout()
    {
        _layoutState?.ReleaseTextLayout();
        _layoutState = null;
        IReadOnlyList<ILayoutNode> children = GetLayoutChildren();
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is UIElement child)
            {
                child.ReleaseLayout();
            }
        }
    }

    /// <summary>
    /// Returns the child layout nodes for container controls.
    /// </summary>
    protected virtual IReadOnlyList<ILayoutNode> GetLayoutChildren()
    {
        return [];
    }

    private void ReleaseLayoutText()
    {
        _layoutState?.ReleaseTextLayout();
    }
}
