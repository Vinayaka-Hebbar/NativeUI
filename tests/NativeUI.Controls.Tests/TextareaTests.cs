using NativeUI.Controls.MacOS;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Tests;

namespace NativeUI.Controls.Tests;

internal static class TextareaTests
{
    public static void VerifyPropertiesAndValidation()
    {
        using Textarea textarea = new()
        {
            Placeholder = "Write notes",
            Rows = 4,
            AcceptsTab = true,
            TextWrapping = TextWrapping.NoWrap,
            Required = true
        };

        Assert.Equal("textarea", textarea.TagName);
        Assert.Equal(4, textarea.Rows);
        Assert.True(textarea.AcceptsTab);
        Assert.Equal(TextWrapping.NoWrap, textarea.TextWrapping);
        Assert.False(textarea.CheckValidity());
        Assert.True(textarea.Validity.ValueMissing);

        textarea.Value = "Line 1\nLine 2";
        Assert.True(textarea.CheckValidity());
        Assert.False(textarea.Validity.ValueMissing);

        textarea.IsReadOnly = true;
        Assert.False(textarea.WillValidate);
        Assert.True(textarea.CheckValidity());
    }

    public static void VerifyFormResetAndMacOSWindowPlacement()
    {
        Textarea textarea = new()
        {
            Value = "Initial",
            Rows = 3
        };
        textarea.CaptureInitialValue();
        textarea.Value = "Edited";
        Assert.Equal("Edited", textarea.Value);

        textarea.Reset();
        Assert.Equal("Initial", textarea.Value);

        string measured = ((ITextSource)textarea).Text ?? string.Empty;
        Assert.Equal(3, measured.Split('\n').Length);

        using Window window = new()
        {
            Width = 400,
            Height = 300,
            Content = textarea
        };
        Assert.Same(textarea, window.Content!);
        Assert.True(textarea.Focusable);
        Assert.True(textarea.AcceptsTextInput);
    }
}
