using NativeUI.Controls;

namespace NativeUI.Markdown;

/// <summary>
/// Provides Markdown population helpers for <see cref="RichTextBlock"/>.
/// </summary>
public static class RichTextBlockMarkdownExtensions
{
    /// <summary>
    /// Parses <paramref name="markdown"/> into a <see cref="Document"/> and assigns it to <paramref name="richTextBlock"/>.
    /// </summary>
    public static void SetMarkdown(
        this RichTextBlock richTextBlock,
        string? markdown,
        ISyntaxGrammar? grammar = null)
    {
        ArgumentNullException.ThrowIfNull(richTextBlock);

        if (grammar is not null)
        {
            richTextBlock.SyntaxGrammar = grammar;
        }

        if (string.IsNullOrEmpty(markdown))
        {
            richTextBlock.Document = new Document();
            return;
        }

        richTextBlock.Document = RichTextBlockVisitor.ToDocument(markdown, grammar ?? richTextBlock.SyntaxGrammar);
    }
}
