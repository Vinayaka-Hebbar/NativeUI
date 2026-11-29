using NativeUI.Graphics.Skia;
using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Tests;

namespace NativeUI.Controls.Tests;

internal static class JustifyContentLayoutTests
{
    public static void VerticalView_CenterJustifyAndAlign_CentersChildInBothAxes()
    {
        View child = new() { Style = new Style { Width = WidthValue.Pixels(100), Height = HeightValue.Pixels(60) } };
        View root = new()
        {
            Style = new Style
            {
                Width = WidthValue.Pixels(400),
                Height = HeightValue.Pixels(300),
                AlignItems = Alignment.Center,
                JustifyContent = JustifyContent.Center
            }
        };
        root.Children.Add(child);

        new LayoutEngine(SkiaTextShaper.Shared).ComputeLayout(root, new Size(400, 300));

        LayoutState childState = ((ILayoutNode)child).LayoutState!;
        Assert.True(Math.Abs(childState.BorderBox.X - 150) < 0.001, $"Expected X=150, got {childState.BorderBox.X}");
        Assert.True(Math.Abs(childState.BorderBox.Y - 120) < 0.001, $"Expected Y=120, got {childState.BorderBox.Y}");
    }

    public static void HorizontalStack_JustifyContent_DistributesFreeWidth()
    {
        (JustifyContent Justify, double ExpectedX1, double ExpectedX2)[] cases =
        [
            (JustifyContent.Start, 0, 100),
            (JustifyContent.Center, 100, 200),
            (JustifyContent.End, 200, 300),
            (JustifyContent.SpaceBetween, 0, 300),
            (JustifyContent.SpaceAround, 50, 250),
            (JustifyContent.SpaceEvenly, 200.0 / 3.0, 200.0 / 3.0 + 100.0 + 200.0 / 3.0)
        ];

        foreach ((JustifyContent justify, double expectedX1, double expectedX2) in cases)
        {
            View first = new() { Style = new Style { Width = WidthValue.Pixels(100), Height = HeightValue.Pixels(40) } };
            View second = new() { Style = new Style { Width = WidthValue.Pixels(100), Height = HeightValue.Pixels(40) } };
            StackPanel stack = new()
            {
                Orientation = Orientation.Horizontal,
                Style = new Style
                {
                    Width = WidthValue.Pixels(400),
                    Height = HeightValue.Pixels(100),
                    JustifyContent = justify
                }
            };
            stack.Children.Add(first);
            stack.Children.Add(second);

            new LayoutEngine(SkiaTextShaper.Shared).ComputeLayout(stack, new Size(400, 100));

            double actualX1 = ((ILayoutNode)first).LayoutState!.BorderBox.X;
            double actualX2 = ((ILayoutNode)second).LayoutState!.BorderBox.X;
            Assert.True(Math.Abs(actualX1 - expectedX1) < 0.001, $"{justify} X1: expected {expectedX1}, got {actualX1}");
            Assert.True(Math.Abs(actualX2 - expectedX2) < 0.001, $"{justify} X2: expected {expectedX2}, got {actualX2}");
        }
    }
}
