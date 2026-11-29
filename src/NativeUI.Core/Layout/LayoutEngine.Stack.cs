using NativeUI.Media;

namespace NativeUI.Layout;

public sealed partial class LayoutEngine
{
    /// <summary>
    /// Returns the logical pixels between adjacent children of <paramref name="stack"/>. A positive
    /// <see cref="IStackLayoutNode.Spacing"/> overrides the computed <c>gap</c>.
    /// </summary>
    private static double GetStackSpacing(IStackLayoutNode stack)
    {
        double spacing = stack.Spacing > 0 ? stack.Spacing : stack.ComputedStyle.Gap;
        return double.IsFinite(spacing) ? Math.Max(0, spacing) : 0;
    }

    /// <summary>
    /// Measures the in-flow children of <paramref name="stack"/> from left to right, each at its maximum content width
    /// without a limit, so that its text never wraps, then shifts them to match <see cref="IStackLayoutNode.HorizontalAlignment"/>
    /// and <see cref="ComputedStyle.AlignItems"/>.
    /// </summary>
    private Size MeasureHorizontalStack(
        IStackLayoutNode stack,
        Point contentOrigin,
        double width,
        LayoutConstraints constraints)
    {
        int count = 0;
        double currentX = contentOrigin.X;
        double maxHeight = 0;
        double spacing = GetStackSpacing(stack);
        IReadOnlyList<ILayoutNode> children = stack.LayoutChildren;
        for (int i = 0; i < children.Count; i++)
        {
            ILayoutNode child = children[i];
            if (!IsInFlow(child))
            {
                continue;
            }

            if (count > 0)
            {
                currentX += spacing;
            }

            Size size = Measure(child, constraints with
            {
                AvailableSize = new Size(double.PositiveInfinity, constraints.AvailableSize.Height),
                IsFixedWidth = false
            });
            LayoutState childState = GetState(child);
            Thickness margin = childState.Margin;
            Point borderOrigin = new(currentX + margin.Left, contentOrigin.Y + margin.Top);
            childState.VisualOffset = ApplyRelativeOffset(child.ComputedStyle, borderOrigin, new Size(width, constraints.AvailableSize.Height));
            count++;
            currentX += size.Width + margin.Horizontal;
            maxHeight = Math.Max(maxHeight, size.Height + margin.Vertical);
        }

        double usedWidth = Math.Max(0, currentX - contentOrigin.X);
        double freeWidth = Math.Max(0, width - usedWidth);
        JustifyContent justify = stack.ComputedStyle.JustifyContent;
        Alignment alignItems = stack.ComputedStyle.AlignItems;
        double contentHeight = constraints.GetContentHeight(maxHeight);
        if (stack.HorizontalAlignment != Alignment.Start || justify != JustifyContent.Start || (alignItems != Alignment.Start && contentHeight > 0))
        {
            int itemIndex = 0;
            for (int i = 0; i < children.Count; i++)
            {
                if (!IsInFlow(children[i]))
                {
                    continue;
                }

                double shiftX = stack.HorizontalAlignment switch
                {
                    Alignment.End => freeWidth,
                    Alignment.Center => freeWidth / 2.0,
                    _ => ComputeMainAxisOffset(justify, freeWidth, itemIndex, count)
                };

                LayoutState childState = GetState(children[i]);
                double freeHeight = Math.Max(0, contentHeight - childState.RenderSize.Height - childState.Margin.Vertical);
                double shiftY = alignItems switch
                {
                    Alignment.Center => freeHeight / 2.0,
                    Alignment.End => freeHeight,
                    _ => 0
                };

                childState.VisualOffset = new Point(childState.VisualOffset.X + shiftX, childState.VisualOffset.Y + shiftY);
                itemIndex++;
            }
        }

        return new Size(usedWidth, maxHeight);
    }

    private static double ComputeMainAxisOffset(JustifyContent justify, double freeSpace, int index, int count)
    {
        if (freeSpace <= 0 || count <= 0)
        {
            return 0;
        }

        return justify switch
        {
            JustifyContent.Center => freeSpace / 2.0,
            JustifyContent.End => freeSpace,
            JustifyContent.SpaceBetween => count > 1 ? freeSpace * index / (count - 1) : 0,
            JustifyContent.SpaceAround => freeSpace * (index + 0.5) / count,
            JustifyContent.SpaceEvenly => freeSpace * (index + 1) / (count + 1),
            _ => 0
        };
    }
}
