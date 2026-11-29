using NativeUI.Controls;
using NativeUI.Layout;
using Xunit;

namespace NativeUI.Controls.Tests;

public class JustifyContentLayoutTests
{
    [Fact]
    public void VerticalView_CenterJustifyAndAlign_CentersChildInBothAxes()
    {
        View child = new() { Style = new Style { Width = WidthValue.Pixels(100), Height = HeightValue.Pixels(60) } };
        View root = new()
        {
            Style = new Style
            {
                Width = WidthValue.Pixels(400),
                Height = WidthValue.Pixels(300),
                AlignItems = Alignment.Center,
                JustifyContent = JustifyContent.Center
            }
        };
        root.Children.Add(child);

        LayoutEngine engine = new();
        engine.Measure(root, new LayoutConstraints(new Size(400, 300), IsFixedWidth: true, IsFixedHeight: true));

        LayoutState childState = engine.GetState(child);
        Assert.Equal(150, childState.VisualOffset.X, precision: 3);
        Assert.Equal(120, childState.VisualOffset.Y, precision: 3);
    }

    [Theory]
    [InlineData(JustifyContent.Start, 0, 100)]
    [InlineData(JustifyContent.Center, 100, 200)]
    [InlineData(JustifyContent.End, 200, 300)]
    [InlineData(JustifyContent.SpaceBetween, 0, 300)]
    [InlineData(JustifyContent.SpaceAround, 50, 250)]
    [InlineData(JustifyContent.SpaceEvenly, 66.6667, 233.3333)]
    public void HorizontalStack_JustifyContent_DistributesFreeWidth(JustifyContent justify, double expectedX1, double expectedX2)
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

        LayoutEngine engine = new();
        engine.Measure(stack, new LayoutConstraints(new Size(400, 100), IsFixedWidth: true, IsFixedHeight: true));

        Assert.Equal(expectedX1, engine.GetState(first).VisualOffset.X, precision: 3);
        Assert.Equal(expectedX2, engine.GetState(second).VisualOffset.X, precision: 3);
    }
}
