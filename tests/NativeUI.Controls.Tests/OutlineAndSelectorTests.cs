using NativeUI.Controls.MacOS;
using NativeUI.Core;
using NativeUI.Css;
using NativeUI.Media;
using NativeUI.Styling;
using NativeUI.Tests;

namespace NativeUI.Controls.Tests;

internal static class OutlineAndSelectorTests
{
    public static void VerifyCssOutlineAndStyleProperties()
    {
        CssStyleSheet sheet = new(
            "OutlineTest",
            string.Empty,
            [
                new CssRule(
                    CssSelector.Class("ring"),
                    new Dictionary<string, CssValue>
                    {
                        ["outline"] = new CssOutlineValue(false, new CssLengthValue(2, CssLengthUnit.Px), new CssColorValue(Color.FromSrgb(37, 99, 235))),
                        ["outline-offset"] = new CssLengthValue(3, CssLengthUnit.Px)
                    }),
                new CssRule(
                    CssSelector.Class("ring").State(ElementStates.Disabled),
                    new Dictionary<string, CssValue>
                    {
                        ["outline"] = new CssOutlineValue(true, null, null)
                    })
            ]);

        using View root = new() { StyleSheet = sheet };
        Button button = new() { Class = "ring" };
        root.Children.Add(button);
        using Window window = new() { Content = root, Width = 200, Height = 100 };

        window.RenderFrame()?.Dispose();
        Assert.Equal(2.0, button.ComputedStyle.OutlineWidth);
        Assert.Equal(3.0, button.ComputedStyle.OutlineOffset);
        Assert.Equal(Color.FromSrgb(37, 99, 235), button.ComputedStyle.OutlineColor!.Value);

        button.IsEnabled = false;
        window.RenderFrame()?.Dispose();
        Assert.Equal(0.0, button.ComputedStyle.OutlineWidth);
    }

    public static void VerifyBucketedStyleSheetResolution()
    {
        StyleSheet sheet = new();
        sheet.Rules.Add(new StyleRule(
            CssSelector.Type("button"),
            new Style { FontSize = 15 }));
        sheet.Rules.Add(new StyleRule(
            CssSelector.Class("primary"),
            new Style { OutlineWidth = 2, OutlineOffset = 1 }));
        sheet.Rules.Add(new StyleRule(
            CssSelector.Type("button").Part("label"),
            new Style { FontWeight = FontWeight.Bold }));

        Button button = new() { Class = "primary" };
        ComputedStyle resolved = sheet.ResolveStyle(button);
        Assert.Equal(15.0, resolved.FontSize);
        Assert.Equal(2.0, resolved.OutlineWidth);
        Assert.Equal(1.0, resolved.OutlineOffset);

        sheet.Rules.Add(new StyleRule(
            CssSelector.Class("primary"),
            new Style { OutlineWidth = 4 }));
        ComputedStyle updated = sheet.ResolveStyle(button);
        Assert.Equal(4.0, updated.OutlineWidth);
    }
}
