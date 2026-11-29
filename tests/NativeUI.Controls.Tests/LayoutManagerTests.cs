using NativeUI.Controls.MacOS;
using NativeUI.Layout;
using NativeUI.Media.Animation;
using NativeUI.Tests;
using SkiaSharp;

namespace NativeUI.Controls.Tests;

internal static class LayoutManagerTests
{
    public static void VerifyRelayoutBoundaryStopsInvalidation()
    {
        IRenderTimer? previousTimer = MediaContext.Instance.RenderTimer;
        MediaContext.Instance.RenderTimer = new DeferredRenderTimer();
        try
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
        finally
        {
            MediaContext.Instance.RenderTimer = previousTimer;
        }
    }

    public static void VerifyExecuteLayoutPassSkipsDetachedAndRedundantDescendants()
    {
        IRenderTimer? previousTimer = MediaContext.Instance.RenderTimer;
        MediaContext.Instance.RenderTimer = new DeferredRenderTimer();
        try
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
        finally
        {
            MediaContext.Instance.RenderTimer = previousTimer;
        }
    }

    public static void VerifyPrepaintPublishesBoundsAndDescendantBounds()
    {
        using StackPanel root = new();
        View container = new() { Width = 100, Height = 50 };
        View overflowingChild = new() { Width = 220, Height = 120 };
        container.Children.Add(overflowingChild);

        View clippedContainer = new() { Width = 100, Height = 50, ClipToBounds = true };
        View clippedChild = new() { Width = 220, Height = 120 };
        clippedContainer.Children.Add(clippedChild);

        root.Children.Add(container);
        root.Children.Add(clippedContainer);

        using Window window = new() { Width = 400, Height = 300, Content = root };
        using SKImage? frame = window.RenderFrame();

        Assert.Equal(100, container.Bounds.Width);
        Assert.Equal(50, container.Bounds.Height);
        Assert.Equal(220, container.DescendantBounds.Width);
        Assert.Equal(120, container.DescendantBounds.Height);

        Assert.Equal(100, clippedContainer.Bounds.Width);
        Assert.Equal(50, clippedContainer.Bounds.Height);
        Assert.Equal(100, clippedContainer.DescendantBounds.Width);
        Assert.Equal(50, clippedContainer.DescendantBounds.Height);
    }

    public static void VerifyFramePhasesOrder()
    {
        List<string> phases = [];
        using TestSource source = new(phases);
        source.RunFrame();
        Assert.Equal("render,accessibility", string.Join(',', phases));
    }

    public static void VerifyDescendantBoundsHitTestingAndLastHitCache()
    {
        using StackPanel root = new() { Width = 400, Height = 300 };
        View first = new() { Width = 100, Height = 50 };
        View second = new() { Width = 100, Height = 50 };
        root.Children.Add(first);
        root.Children.Add(second);

        int firstMoves = 0;
        int secondMoves = 0;
        first.PointerMoved += (_, _) => firstMoves++;
        second.PointerMoved += (_, _) => secondMoves++;

        using Window window = new() { Width = 400, Height = 300, Content = root };
        using SKImage? frame = window.RenderFrame();

        // Hit first twice (second hit exercises _lastHitElement fast path).
        window.HandlePointerMoved(new Point(20, 20), isPressed: false);
        window.HandlePointerMoved(new Point(25, 25), isPressed: false);
        Assert.Equal(2, firstMoves);
        Assert.Equal(0, secondMoves);

        // Move to second.
        window.HandlePointerMoved(new Point(20, 70), isPressed: false);
        Assert.Equal(1, secondMoves);
    }

    private sealed class TestSource(List<string> phases) : PresentationSource
    {
        protected override void Render()
        {
            phases.Add("render");
        }

        protected override void UpdateAccessibility()
        {
            phases.Add("accessibility");
        }
    }

    private sealed class DeferredRenderTimer : IRenderTimer
    {
        public Action<TimeSpan>? Tick { get; set; }
    }
}
