using NativeUI.Media;

namespace NativeUI.Layout;

public sealed partial class LayoutEngine
{
    /// <summary>
    /// Measures the in-flow children of <paramref name="node"/> from top to bottom, each at the content width.
    /// </summary>
    private Size MeasureBlock(
        ILayoutNode node,
        double spacing,
        Point contentOrigin,
        double width,
        LayoutConstraints constraints)
    {
        double currentY = contentOrigin.Y;
        double maxWidth = 0;
        int count = 0;
        double effectiveSpacing = double.IsFinite(spacing) ? Math.Max(0, spacing) : 0;
        IReadOnlyList<ILayoutNode> children = node.LayoutChildren;
        for (int i = 0; i < children.Count; i++)
        {
            ILayoutNode child = children[i];
            if (!IsInFlow(child))
            {
                continue;
            }

            if (count > 0)
            {
                currentY += effectiveSpacing;
            }

            Size size = Measure(child, constraints with { AvailableSize = new Size(width, constraints.AvailableSize.Height) });
            Thickness margin = GetState(child).Margin;
            Point borderOrigin = new(contentOrigin.X + margin.Left, currentY + margin.Top);
            GetState(child).VisualOffset = ApplyRelativeOffset(child.ComputedStyle, borderOrigin, new Size(width, constraints.AvailableSize.Height));
            currentY += size.Height + margin.Vertical;
            maxWidth = Math.Max(maxWidth, size.Width + margin.Horizontal);
            count++;
        }

        double usedHeight = Math.Max(0, currentY - contentOrigin.Y);
        JustifyContent justify = node.ComputedStyle.JustifyContent;
        Alignment alignItems = node.ComputedStyle.AlignItems;
        if (count == 0 || (justify == JustifyContent.Start && alignItems == Alignment.Start))
        {
            return new Size(maxWidth, usedHeight);
        }

        double contentHeight = constraints.GetContentHeight(usedHeight);
        double freeHeight = Math.Max(0, contentHeight - usedHeight);
        int itemIndex = 0;
        for (int i = 0; i < children.Count; i++)
        {
            if (!IsInFlow(children[i]))
            {
                continue;
            }

            LayoutState childState = GetState(children[i]);
            double shiftY = ComputeMainAxisOffset(justify, freeHeight, itemIndex, count);
            double shiftX = 0;
            if (double.IsFinite(width) && width > 0)
            {
                double freeWidth = Math.Max(0, width - childState.RenderSize.Width - childState.Margin.Horizontal);
                shiftX = alignItems switch
                {
                    Alignment.Center => freeWidth / 2.0,
                    Alignment.End => freeWidth,
                    _ => 0
                };
            }

            if (shiftX > 0 || shiftY > 0)
            {
                childState.VisualOffset = new Point(childState.VisualOffset.X + shiftX, childState.VisualOffset.Y + shiftY);
            }

            itemIndex++;
        }

        return new Size(maxWidth, usedHeight);
    }
}
