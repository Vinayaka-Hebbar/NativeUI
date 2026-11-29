using NativeUI.Media;

namespace NativeUI.Layout;

/// <summary>
/// Provides layout inputs for an element participating in <see cref="LayoutEngine"/>.
/// </summary>
public interface ILayoutNode
{
    /// <summary>
    /// Gets a value indicating whether the element participates in layout and rendering.
    /// </summary>
    bool IsVisible { get; }

    /// <summary>
    /// Gets the resolved <see cref="ComputedStyle"/> for the element.
    /// </summary>
    ComputedStyle ComputedStyle { get; }

    /// <summary>
    /// Gets the child layout nodes of this element.
    /// </summary>
    IReadOnlyList<ILayoutNode> LayoutChildren { get; }

    /// <summary>
    /// Gets or sets the retained desktop layout results of the element. Only <see cref="LayoutEngine"/> allocates it.
    /// </summary>
    internal LayoutState? LayoutState { get; set; }

    /// <summary>
    /// Gets a value indicating whether descendants are clipped to this node's bounds.
    /// </summary>
    internal bool ClipsToBounds => false;

    /// <summary>
    /// Notifies the node after arrangement completes with its resolved bounds.
    /// </summary>
    internal void OnArranged(Rect bounds) { }
}

/// <summary>
/// Calculates CSS box-model geometry (<c>margin</c>, <c>padding</c>, <c>width</c>, <c>height</c>,
/// block/vertical flow, and text measurement) for a tree of <see cref="ILayoutNode"/> elements.
/// </summary>
/// <remarks>
/// Layout runs in two passes. <c>Measure</c> resolves the size of each node and the flow offsets of its children. It does
/// not depend on where the node is placed. <c>Arrange</c> positions out-of-flow children and applies scrolling and sticky
/// offsets. The results are retained in the <see cref="LayoutState"/> of each node.
/// </remarks>
public sealed partial class LayoutEngine
{
    private readonly ITextMeasurer _textMeasurer;
    private AnchorLayout? _anchorLayout;
    private ILayoutNode? _currentRoot;
    private IReadOnlyList<ILayoutNode> _currentPrecedingTrees = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="LayoutEngine"/> class.
    /// </summary>
    public LayoutEngine(ITextMeasurer textMeasurer)
    {
        ArgumentNullException.ThrowIfNull(textMeasurer);
        _textMeasurer = textMeasurer;
    }

    /// <summary>
    /// Computes layout for <paramref name="root"/> within <paramref name="viewport"/>.
    /// </summary>
    public void ComputeLayout(ILayoutNode root, Size viewport)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (!root.IsVisible)
        {
            return;
        }

        ComputeLayout(root, viewport, []);
    }

    /// <summary>Computes a tree using preceding top-layer trees as additional anchor sources.</summary>
    /// <param name="root">The tree being laid out.</param>
    /// <param name="viewport">The viewport in logical pixels.</param>
    /// <param name="precedingTrees">The main tree and any lower portal trees in the same window.</param>
    public void ComputeLayout(ILayoutNode root, Size viewport, IReadOnlyList<ILayoutNode> precedingTrees)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(precedingTrees);
        if (!root.IsVisible)
        {
            return;
        }

        Size size = new(Math.Max(0, viewport.Width), Math.Max(0, viewport.Height));
        LayoutConstraints constraints = new(size);
        LayoutState state = GetState(root);
        if (precedingTrees.Count == 0 && root is not IPortalLayoutNode && state.CanReuseLayout(constraints))
        {
            return;
        }

        _currentRoot = root;
        _currentPrecedingTrees = precedingTrees;
        try
        {
            if (root is IPortalLayoutNode { Anchor: not null } portal)
            {
                PlaceAnchoredRoot(portal, constraints.Viewport);
            }
            else
            {
                Measure(root, constraints);
                Thickness margin = state.Margin;
                state.VisualOffset = new Point(margin.Left, margin.Top);
                state.Bounds = new Rect(state.VisualOffset.X, state.VisualOffset.Y, state.RenderSize.Width, state.RenderSize.Height);
                if (!state.IsArrangeValid || state.HasDirtyDescendant)
                {
                    Rect viewportBounds = new(0, 0, constraints.Viewport.Width, constraints.Viewport.Height);
                    Arrange(root, state.VisualOffset, viewportBounds, constraints.Viewport);
                }
            }

            _anchorLayout?.Complete(constraints.Viewport);
        }
        finally
        {
            _anchorLayout = null;
            _currentRoot = null;
            _currentPrecedingTrees = [];
        }
    }

    private static LayoutState GetState(ILayoutNode node)
    {
        return node.LayoutState ??= new LayoutState();
    }

    /// <summary>
    /// Resolves the border-box size of <paramref name="node"/> and the flow offsets of its children, or returns the retained
    /// size when the node and <paramref name="constraints"/> are unchanged since the last pass. The result does not depend
    /// on where the node is placed.
    /// </summary>
    private Size Measure(ILayoutNode node, LayoutConstraints constraints)
    {
        LayoutState state = GetState(node);
        if (state.CanReuseMeasure(constraints))
        {
            return state.DesiredSize;
        }

        return Measure(node, constraints, ResolveBoxConstraints(node, constraints));
    }

    private BoxConstraints ResolveBoxConstraints(ILayoutNode node, LayoutConstraints constraints)
    {
        ComputedStyle style = node.ComputedStyle;
        Size available = constraints.AvailableSize;
        Thickness margin = style.Margin.Resolve(available.Width);
        Thickness insets = style.GetContentInsets(available.Width);
        double width = ResolveBorderWidth(node, available.Width, available.Height, margin, insets, constraints.IsFixedWidth);
        double? height = ResolveSpecifiedHeight(style, available.Height)
            ?? (style.Height.IsAuto && constraints.IsFixedHeight ? available.Height : null);
        (Size minimum, Size maximum) = ResolveSizeLimits(style, available);
        return new BoxConstraints(width, height, minimum, maximum, margin);
    }

    private static (Size Minimum, Size Maximum) ResolveSizeLimits(ComputedStyle style, Size available)
    {
        Size minimum = new(
            style.MinWidth is WidthValue minWidth ? ResolveWidthLimit(minWidth, available.Width) ?? 0 : 0,
            style.MinHeight is HeightValue minHeight ? ResolveHeight(minHeight, available.Height) ?? 0 : 0);
        Size maximum = new(
            style.MaxWidth is WidthValue maxWidth ? ResolveWidthLimit(maxWidth, available.Width) ?? double.PositiveInfinity : double.PositiveInfinity,
            style.MaxHeight is HeightValue maxHeight ? ResolveHeight(maxHeight, available.Height) ?? double.PositiveInfinity : double.PositiveInfinity);
        return (minimum, maximum);
    }

    private Size Measure(ILayoutNode node, LayoutConstraints constraints, BoxConstraints box)
    {
        LayoutState state = GetState(node);
        if (state.CanReuseMeasure(constraints, box))
        {
            return state.DesiredSize;
        }

        ComputedStyle style = node.ComputedStyle;
        state.IsMeasureValid = false;
        state.IsRelayoutBoundary = (constraints.IsFixedWidth || style.Width.IsPixels) && (constraints.IsFixedHeight || style.Height.IsPixels);
        state.InvalidateArrange();
        state.PreviousConstraints = constraints;
        state.PreviousBoxConstraints = box;
        Thickness margin = box.Margin;
        Thickness insets = style.GetContentInsets(constraints.AvailableSize.Width);
        state.Margin = margin;
        state.ContentInsets = insets;
        Size availableSize = constraints.AvailableSize;
        double borderWidth = box.ConstrainWidth(box.Width);
        double contentWidth = Math.Max(0, borderWidth - insets.Horizontal);
        double? specifiedHeight = box.Height is double definiteHeight ? box.ConstrainHeight(definiteHeight) : null;

        if (node is IIntrinsicSize intrinsic)
        {
            return MeasureIntrinsic(state, intrinsic, style, insets, availableSize, borderWidth, contentWidth, specifiedHeight, box);
        }

        if (node is ITextSource { Text: not null } source)
        {
            return MeasureText(state, source, style, insets, borderWidth, contentWidth, availableSize.Height, specifiedHeight, box);
        }

        double? contentDefiniteHeight = specifiedHeight is double height ? Math.Max(0, height - insets.Vertical) : null;
        double borderInset = style.BorderWidth * 2;
        double paddingBoxWidth = Math.Max(0, borderWidth - borderInset);
        Point contentOrigin = new(insets.Left, insets.Top);
        LayoutConstraints childConstraints = constraints with
        {
            AvailableSize = new Size(contentWidth, contentDefiniteHeight ?? double.PositiveInfinity),
            ContainingBlock = style.IsPositioned ? new Size(paddingBoxWidth, 0) : constraints.ContainingBlock,
            IsFixedWidth = true,
            IsFixedHeight = false
        };

        Size content = node switch
        {
            IGridLayoutNode grid => MeasureGrid(grid, contentOrigin, contentWidth, contentDefiniteHeight, childConstraints),
            IResizableLayoutNode resizable => MeasureResizable(resizable, contentOrigin, contentWidth, contentDefiniteHeight, childConstraints),
            IStackLayoutNode { Orientation: Orientation.Horizontal } stack => MeasureHorizontalStack(stack, contentOrigin, contentWidth, childConstraints),
            IStackLayoutNode stack => MeasureBlock(stack, GetStackSpacing(stack), contentOrigin, contentWidth, childConstraints),
            _ => MeasureBlock(node, 0, contentOrigin, contentWidth, childConstraints)
        };

        double borderHeight = specifiedHeight ?? box.ConstrainHeight(content.Height + insets.Vertical);
        Size outOfFlowContainingBlock = style.IsPositioned
            ? new Size(paddingBoxWidth, Math.Max(0, borderHeight - borderInset))
            : constraints.ContainingBlock;
        MeasureOutOfFlowChildren(node, childConstraints with { ContainingBlock = outOfFlowContainingBlock });

        state.Extent = new Size(content.Width, content.Height);
        state.ReleaseTextLayout();
        return Complete(state, new Size(borderWidth, borderHeight));
    }

    /// <summary>
    /// Records the result of a measure pass in <paramref name="state"/>.
    /// </summary>
    private static Size Complete(LayoutState state, Size size)
    {
        state.DesiredSize = size;
        state.RenderSize = size;
        state.IsMeasureValid = true;
        state.HasDirtyDescendant = false;
        return size;
    }

    internal void Measure(ILayoutNode node)
    {
        if (node.LayoutState is LayoutState state)
        {
            Measure(node, state.PreviousConstraints);
        }
    }

    internal void Arrange(ILayoutNode node)
    {
        if (node.LayoutState is LayoutState state)
        {
            Arrange(node, state.ArrangeOrigin, state.ContainingBlock, state.PreviousConstraints.Viewport);
        }
    }

    /// <summary>
    /// Positions out-of-flow children, applies scrolling and sticky offsets, and arranges all children. The
    /// <paramref name="origin"/> is the absolute position of the border box of <paramref name="node"/>, and
    /// <paramref name="containingBlock"/> is the absolute rectangle that non-positioned descendants inherit.
    /// </summary>
    private void Arrange(ILayoutNode node, Point origin, Rect containingBlock, Size viewport)
    {
        LayoutState state = GetState(node);
        state.ArrangeOrigin = origin;
        state.ContainingBlock = containingBlock;
        state.IsArrangeValid = true;
        state.HasDirtyDescendant = false;
        _anchorLayout?.Record(node, new Rect(origin.X, origin.Y, state.RenderSize.Width, state.RenderSize.Height));
        if (!LaysOutChildren(node))
        {
            state.DescendantBounds = state.BorderBox;
            node.OnArranged(state.Bounds);
            return;
        }

        ComputedStyle style = node.ComputedStyle;
        Size size = state.DesiredSize;
        double borderWidth = style.BorderWidth;
        Rect paddingBox = new(
            origin.X + borderWidth,
            origin.Y + borderWidth,
            Math.Max(0, size.Width - (borderWidth * 2)),
            Math.Max(0, size.Height - (borderWidth * 2)));
        Rect outOfFlowContainingBlock = style.IsPositioned ? paddingBox : containingBlock;

        IReadOnlyList<ILayoutNode> children = node.LayoutChildren;
        for (int i = 0; i < children.Count; i++)
        {
            ILayoutNode child = children[i];
            if (IsInFlow(child))
            {
                LayoutState childState = GetState(child);
                childState.Bounds = new Rect(childState.VisualOffset.X, childState.VisualOffset.Y, childState.RenderSize.Width, childState.RenderSize.Height);
            }
            else if (IsPositionedOutOfFlow(child))
            {
                ArrangeOutOfFlowChild(child, GetContainingBlock(child, outOfFlowContainingBlock, viewport), origin);
            }
        }

        Point scrollOffset = ArrangeScrollContainer(node, state);
        Rect inFlowContainingBlock = style.IsPositioned
            ? new Rect(paddingBox.X - scrollOffset.X, paddingBox.Y - scrollOffset.Y, paddingBox.Width, 0)
            : containingBlock;

        for (int i = 0; i < children.Count; i++)
        {
            ILayoutNode child = children[i];
            if (IsInFlow(child))
            {
                ArrangeChild(child, origin, inFlowContainingBlock, viewport);
            }
            else if (IsPositionedOutOfFlow(child))
            {
                Rect block = GetContainingBlock(child, outOfFlowContainingBlock, viewport);
                if (HasAnchorPositioning(child.ComputedStyle))
                {
                    DeferAnchoredChild(child, block, origin, scrollOffset);
                }
                else
                {
                    ArrangeChild(child, origin, block, viewport);
                }
            }
        }

        Rect borderBox = state.BorderBox;
        if (style.ClipsOverflow || node.ClipsToBounds)
        {
            state.DescendantBounds = borderBox;
            node.OnArranged(state.Bounds);
            return;
        }

        Rect descendantBounds = borderBox;
        for (int i = 0; i < children.Count; i++)
        {
            ILayoutNode child = children[i];
            if (child.IsVisible && child.LayoutState is LayoutState childState)
            {
                descendantBounds = descendantBounds.Union(childState.DescendantBounds);
            }
        }

        state.DescendantBounds = descendantBounds;
        node.OnArranged(state.Bounds);
    }

    /// <summary>
    /// Translates <paramref name="node"/> and its laid-out descendants by <paramref name="deltaX"/> and <paramref name="deltaY"/>.
    /// </summary>
    internal static void Translate(ILayoutNode node, double deltaX, double deltaY, bool moveBounds = false)
    {
        if (deltaX == 0 && deltaY == 0)
        {
            return;
        }

        if (node.LayoutState is LayoutState state)
        {
            state.ArrangeOrigin = state.ArrangeOrigin.Translate(deltaX, deltaY);
            state.DescendantBounds = state.DescendantBounds.Offset(deltaX, deltaY);
            if (moveBounds)
            {
                state.Bounds = state.Bounds.Offset(deltaX, deltaY);
                node.OnArranged(state.Bounds);
            }
        }

        IReadOnlyList<ILayoutNode> children = node.LayoutChildren;
        for (int i = 0; i < children.Count; i++)
        {
            Translate(children[i], deltaX, deltaY);
        }
    }

    /// <summary>
    /// Orders <paramref name="children"/> for CSS painting: positioned children with a negative z-index, children that are
    /// not positioned, then the remaining positioned children. <c>relative</c>, <c>absolute</c>, and <c>fixed</c> children
    /// are positioned. Positioned children are ordered by z-index, and keep their tree order within one z-index.
    /// </summary>
    internal static IReadOnlyList<ILayoutNode> OrderForPainting(IReadOnlyList<ILayoutNode> children)
    {
        List<ILayoutNode> ordered = new(children.Count);
        int belowEnd = 0;
        int notPositionedEnd = 0;

        for (int i = 0; i < children.Count; i++)
        {
            ILayoutNode child = children[i];
            if (!IsPositioned(child))
            {
                ordered.Insert(notPositionedEnd, child);
                notPositionedEnd++;
                continue;
            }

            if (child.ComputedStyle.ZIndex < 0)
            {
                InsertByZIndex(ordered, 0, belowEnd, child);
                belowEnd++;
                notPositionedEnd++;
            }
            else
            {
                InsertByZIndex(ordered, notPositionedEnd, ordered.Count, child);
            }
        }

        return ordered;
    }

    /// <summary>
    /// Inserts <paramref name="child"/> into <paramref name="ordered"/> within <c>[start, end)</c> in ascending z-index,
    /// keeping tree order for equal z-index values.
    /// </summary>
    private static void InsertByZIndex(List<ILayoutNode> ordered, int start, int end, ILayoutNode child)
    {
        int zIndex = child.ComputedStyle.ZIndex;
        int index = end;
        while (index > start && ordered[index - 1].ComputedStyle.ZIndex > zIndex)
        {
            index--;
        }

        ordered.Insert(index, child);
    }

    private static bool IsPositioned(ILayoutNode node)
    {
        return node.IsVisible && node is not IPortalLayoutNode && node.ComputedStyle.IsPositioned;
    }

    private void ArrangeChild(ILayoutNode child, Point parentOrigin, Rect containingBlock, Size viewport)
    {
        Rect bounds = GetState(child).Bounds;
        Arrange(child, parentOrigin.Translate(bounds.X, bounds.Y), containingBlock, viewport);
    }

    /// <summary>
    /// Returns the border-box width of <paramref name="node"/> within <paramref name="availableWidth"/>, clamped to its
    /// <see cref="ComputedStyle.MinWidth"/> and <see cref="ComputedStyle.MaxWidth"/>.
    /// </summary>
    private double ResolveBorderWidth(ILayoutNode node, double availableWidth, double availableHeight, Thickness margin, Thickness insets, bool isFixedWidth)
    {
        ComputedStyle style = node.ComputedStyle;
        double fillWidth = Math.Max(0, availableWidth - margin.Horizontal);
        double width;
        if (style.Width.IsAuto && node is IIntrinsicSize intrinsic)
        {
            Size natural = intrinsic.GetIntrinsicSize(new Size(fillWidth, double.PositiveInfinity));
            double naturalWidth = ResolveHeight(style.Height, availableHeight) is double h && natural.Height > 0 ? Math.Max(0, h - insets.Vertical) * natural.Width / natural.Height : natural.Width;
            width = Math.Min(fillWidth, naturalWidth + insets.Horizontal);
        }
        else
        {
            width = style.Width switch
            {
                { IsPixels: true } pixels => pixels.Value,
                { IsPercent: true } percent when double.IsFinite(availableWidth) => Math.Max(0, availableWidth * percent.Value / 100.0),
                { IsFitContent: true } => Math.Min(MeasureMaxContentWidth(node), fillWidth),
                _ => isFixedWidth ? fillWidth : Math.Min(MeasureMaxContentWidth(node), fillWidth)
            };
        }

        return ClampWidth(style, width, availableWidth);
    }

    /// <summary>
    /// Clamps a border-box <paramref name="width"/> to the minimum and maximum width of <paramref name="style"/>. A
    /// percentage resolves against <paramref name="containingWidth"/> and is ignored when that width is not finite. The
    /// minimum wins over the maximum.
    /// </summary>
    private static double ClampWidth(ComputedStyle style, double width, double containingWidth)
    {
        if (style.MaxWidth is WidthValue maxWidth && ResolveWidthLimit(maxWidth, containingWidth) is double max)
        {
            width = Math.Min(width, max);
        }

        if (style.MinWidth is WidthValue minWidth && ResolveWidthLimit(minWidth, containingWidth) is double min)
        {
            width = Math.Max(width, min);
        }

        return width;
    }

    private static double? ResolveWidthLimit(WidthValue limit, double containingWidth)
    {
        return limit switch
        {
            { IsPixels: true } pixels => pixels.Value,
            { IsPercent: true } percent when double.IsFinite(containingWidth) => Math.Max(0, containingWidth * percent.Value / 100.0),
            _ => null
        };
    }

    /// <summary>
    /// Clamps a border-box <paramref name="height"/> to the minimum and maximum height of <paramref name="style"/>. A
    /// percentage resolves against <paramref name="containingHeight"/> and is ignored when that height is not finite. The
    /// minimum wins over the maximum.
    /// </summary>
    private static double ClampHeight(ComputedStyle style, double height, double containingHeight)
    {
        if (style.MaxHeight is HeightValue maxHeight && ResolveHeight(maxHeight, containingHeight) is double max)
        {
            height = Math.Min(height, max);
        }

        if (style.MinHeight is HeightValue minHeight && ResolveHeight(minHeight, containingHeight) is double min)
        {
            height = Math.Max(height, min);
        }

        return height;
    }

    /// <summary>
    /// Returns the border-box height that does not depend on content, or null when content determines it. As in CSS, an
    /// out-of-flow element with both vertical offsets and no height fills <paramref name="availableHeight"/> between them.
    /// </summary>
    private static double? ResolveSpecifiedHeight(ComputedStyle style, double availableHeight)
    {
        if (ResolveHeight(style.Height, availableHeight) is double height)
        {
            return ClampHeight(style, height, availableHeight);
        }

        return style.IsOutOfFlow && !style.Top.IsAuto && !style.Bottom.IsAuto ? ClampHeight(style, availableHeight, availableHeight) : null;
    }

    /// <summary>
    /// Returns the border-box height that <paramref name="value"/> specifies: its length in pixels, or its percentage of
    /// <paramref name="availableHeight"/> when that height is definite. Returns null when content determines the height,
    /// which includes a percentage of an indefinite height.
    /// </summary>
    private static double? ResolveHeight(HeightValue value, double availableHeight)
    {
        return value switch
        {
            { IsPixels: true } pixels => pixels.Value,
            { IsPercent: true } percent when double.IsFinite(availableHeight) => Math.Max(0, availableHeight * percent.Value / 100.0),
            _ => null
        };
    }

    /// <summary>
    /// Returns whether <paramref name="node"/> takes part in the normal flow of its parent.
    /// </summary>
    private static bool IsInFlow(ILayoutNode node)
    {
        return node.IsVisible && !node.ComputedStyle.IsOutOfFlow;
    }

    /// <summary>
    /// Returns whether the parent of <paramref name="node"/> positions it against a containing block. Portals are excluded
    /// because the host lays each one out as its own root.
    /// </summary>
    private static bool IsPositionedOutOfFlow(ILayoutNode node)
    {
        return node.IsVisible && node is not IPortalLayoutNode && node.ComputedStyle.IsOutOfFlow;
    }

    /// <summary>
    /// Returns whether the parent of <paramref name="node"/> places it, either in normal flow or against a containing block.
    /// </summary>
    private static bool IsArranged(ILayoutNode node)
    {
        return IsInFlow(node) || IsPositionedOutOfFlow(node);
    }

    /// <summary>
    /// Returns whether <paramref name="node"/> lays out child nodes, which leaf text and intrinsically sized nodes do not.
    /// </summary>
    private static bool LaysOutChildren(ILayoutNode node)
    {
        return node is not IIntrinsicSize && node is not ITextSource { Text: not null };
    }

}
