using NativeUI.Controls.MacOS;
using NativeUI.Layout;
using NativeUI.Tests;

namespace NativeUI.Controls.Tests;

internal static class TranslatePointTests
{
    public static void VerifyAncestorsAndSiblings()
    {
        using View root = new();
        View branchA = new();
        View leafA = new();
        View branchB = new();
        View leafB = new();

        root.Children.Add(branchA);
        branchA.Children.Add(leafA);
        root.Children.Add(branchB);
        branchB.Children.Add(leafB);

        root.UpdateRenderedBounds(new Rect(0, 0, 400, 300));
        branchA.UpdateRenderedBounds(new Rect(20, 10, 150, 100));
        leafA.UpdateRenderedBounds(new Rect(5, 8, 60, 24));
        branchB.UpdateRenderedBounds(new Rect(200, 40, 150, 100));
        leafB.UpdateRenderedBounds(new Rect(12, 6, 80, 24));

        Assert.Equal(new Point(3, 4), leafA.TranslatePoint(new Point(3, 4), leafA));
        Assert.Equal(new Point(28, 22), leafA.TranslatePoint(new Point(3, 4), root));
        Assert.Equal(new Point(-184, -24), leafA.TranslatePoint(new Point(3, 4), leafB));
        Assert.Equal(new Point(187, 28), leafB.TranslatePoint(new Point(0, 0), leafA));
    }

    public static void VerifySeparateTreesThrow()
    {
        using View treeA = new();
        View childA = new();
        treeA.Children.Add(childA);

        using View treeB = new();
        View childB = new();
        treeB.Children.Add(childB);

        bool threw = false;
        try
        {
            childA.TranslatePoint(default, childB);
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }

        Assert.True(threw, "Expected TranslatePoint across separate trees to throw InvalidOperationException.");

        using Window window = new() { Content = treeA };
        bool hostedThrew = false;
        try
        {
            childA.TranslatePoint(default, childB);
        }
        catch (InvalidOperationException)
        {
            hostedThrew = true;
        }

        Assert.True(hostedThrew, "Expected hosted TranslatePoint across separate trees to throw InvalidOperationException.");
    }
}
