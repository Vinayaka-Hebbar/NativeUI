using NativeUI.Controls.MacOS;
using NativeUI.Tests;

namespace NativeUI.Controls.Tests;

internal static class PresentationSourceTests
{
    public static void VerifyRootVisualAndFromVisual()
    {
        using View root = new();
        Text child = new() { Value = "Item" };
        root.Children.Add(child);

        Assert.Null(PresentationSource.FromVisual(root));
        Assert.Null(PresentationSource.FromVisual(child));

        using Window window = new();
        Assert.True(window is PresentationSource);
        Assert.Null(window.RootVisual);

        window.Content = root;
        Assert.Same(root, window.RootVisual!);
        Assert.Same(window, PresentationSource.FromVisual(root)!);
        Assert.Same(window, PresentationSource.FromVisual(child)!);

        bool rejected = false;
        try
        {
            using Window otherWindow = new() { Content = root };
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }

        Assert.True(rejected, "Expected attaching an already hosted root visual to fail.");

        window.Content = null;
        Assert.Null(window.RootVisual);
        Assert.Null(PresentationSource.FromVisual(root));
        Assert.Null(PresentationSource.FromVisual(child));

        window.Content = root;
        window.Dispose();
        Assert.Null(window.RootVisual);
        Assert.Null(PresentationSource.FromVisual(root));
        Assert.Null(PresentationSource.FromVisual(child));
    }

    public static void VerifyNodeIdAssignmentAndMonotonicity()
    {
        using View root = new();
        Text child = new() { Value = "First" };
        root.Children.Add(child);

        Assert.Equal(0, root.NodeId);
        Assert.Equal(0, child.NodeId);

        using Window window = new() { Content = root };
        int rootId = root.NodeId;
        int firstChildId = child.NodeId;
        Assert.True(rootId > 0);
        Assert.True(firstChildId > rootId);

        root.Children.Remove(child);
        Assert.Equal(0, child.NodeId);

        root.Children.Add(child);
        int secondChildId = child.NodeId;
        Assert.True(secondChildId > firstChildId);

        window.Content = null;
        Assert.Equal(0, root.NodeId);
        Assert.Equal(0, child.NodeId);
    }
}
