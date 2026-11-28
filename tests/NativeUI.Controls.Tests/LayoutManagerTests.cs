using NativeUI.Controls.MacOS;
using NativeUI.Tests;
using SkiaSharp;

namespace NativeUI.Controls.Tests;

internal static class LayoutManagerTests
{
    public static void VerifyRelayoutBoundaryStopsInvalidation()
    {
        using StackPanel root = new();
        View boundary = new() { Width = 200, Height = 100 };
        Text leaf = new() { Value = "Initial" };
        boundary.Children.Add(leaf);
        root.Children.Add(boundary);

        using Window window = new() { Width = 400, Height = 300, Content = root };
        using SKImage? frame = window.RenderFrame();

        Assert.True(boundary.IsRelayoutBoundary);
        Assert.False(leaf.IsRelayoutBoundary);
        Assert.True(root.IsMeasureValid);

        int layoutUpdatedCount = 0;
        window.LayoutManager.LayoutUpdated += (_, _) => layoutUpdatedCount++;

        leaf.Value = "Updated";
        Assert.False(leaf.IsMeasureValid);
        Assert.False(boundary.IsMeasureValid);
        Assert.True(root.IsMeasureValid);

        // Second invalidation while already invalid does not re-queue.
        leaf.InvalidateMeasure();
        Assert.True(root.IsMeasureValid);

        window.LayoutManager.ExecuteLayoutPass();
        Assert.Equal(1, layoutUpdatedCount);
        Assert.True(leaf.IsMeasureValid);
        Assert.True(leaf.IsArrangeValid);
        Assert.True(boundary.IsMeasureValid);
        Assert.True(boundary.IsArrangeValid);

        // An empty pass does not raise LayoutUpdated.
        window.LayoutManager.ExecuteLayoutPass();
        Assert.Equal(1, layoutUpdatedCount);
    }

    public static void VerifyExecuteLayoutPassSkipsDetachedAndRedundantDescendants()
    {
        using StackPanel root = new();
        View parent = new();
        Text child = new() { Value = "Child" };
        Text detached = new() { Value = "Detached" };
        parent.Children.Add(child);
        root.Children.Add(parent);
        root.Children.Add(detached);

        using Window window = new() { Width = 400, Height = 300, Content = root };
        using SKImage? frame = window.RenderFrame();

        // Queue child first (deeper), then parent (shallower), then detach detached.
        child.InvalidateMeasure();
        parent.InvalidateMeasure();
        detached.InvalidateMeasure();
        root.Children.Remove(detached);

        int layoutUpdatedCount = 0;
        window.LayoutManager.LayoutUpdated += (_, _) => layoutUpdatedCount++;

        window.LayoutManager.ExecuteLayoutPass();
        Assert.Equal(1, layoutUpdatedCount);
        Assert.True(parent.IsMeasureValid);
        Assert.True(child.IsMeasureValid);
        Assert.True(child.IsArrangeValid);
        Assert.False(detached.IsMeasureValid);
    }
}
