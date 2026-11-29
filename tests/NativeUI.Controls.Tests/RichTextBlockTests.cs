using NativeUI.Controls;
using NativeUI.Markdown;

namespace NativeUI.Controls.Tests;

internal static class RichTextBlockTests
{
    private sealed record CommentState(bool InBlockComment) : ISyntaxState
    {
        public bool Equals(ISyntaxState? other) => other is CommentState s && s.InBlockComment == InBlockComment;
    }

    private sealed class TestGrammar : ISyntaxGrammar
    {
        public ISyntaxState? TokenizeLine(
            ReadOnlySpan<char> line,
            string? language,
            ISyntaxState? previousState,
            List<SyntaxToken> tokens)
        {
            bool inComment = previousState is CommentState s && s.InBlockComment;
            int i = 0;

            while (i < line.Length)
            {
                if (inComment)
                {
                    int closeOffset = line[i..].IndexOf("*/", StringComparison.Ordinal);
                    if (closeOffset < 0)
                    {
                        tokens.Add(new SyntaxToken(i, line.Length - i, SyntaxTokenKind.Comment));
                        return new CommentState(true);
                    }

                    int end = i + closeOffset + 2;
                    tokens.Add(new SyntaxToken(i, end - i, SyntaxTokenKind.Comment));
                    i = end;
                    inComment = false;
                    continue;
                }

                if (i + 1 < line.Length && line[i] == '/' && line[i + 1] == '*')
                {
                    int closeOffset = line[(i + 2)..].IndexOf("*/", StringComparison.Ordinal);
                    if (closeOffset < 0)
                    {
                        tokens.Add(new SyntaxToken(i, line.Length - i, SyntaxTokenKind.Comment));
                        return new CommentState(true);
                    }

                    int end = i + 2 + closeOffset + 2;
                    tokens.Add(new SyntaxToken(i, end - i, SyntaxTokenKind.Comment));
                    i = end;
                    continue;
                }

                if (line[i..].StartsWith("return", StringComparison.Ordinal))
                {
                    tokens.Add(new SyntaxToken(i, 6, SyntaxTokenKind.Keyword));
                    i += 6;
                    continue;
                }

                if (char.IsAsciiDigit(line[i]))
                {
                    int j = i + 1;
                    while (j < line.Length && char.IsAsciiDigit(line[j]))
                    {
                        j++;
                    }

                    tokens.Add(new SyntaxToken(i, j - i, SyntaxTokenKind.Number));
                    i = j;
                    continue;
                }

                i++;
            }

            return new CommentState(false);
        }
    }

    public static void Run()
    {
        TestCodeBlockStatefulGrammar();
        TestRichTextBlockDirectBlocks();
        TestRichTextBlockMarkdownAstAndVisitor();
    }

    private static void TestCodeBlockStatefulGrammar()
    {
        CodeBlock codeBlock = new()
        {
            Language = "csharp",
            Grammar = new TestGrammar(),
            Code = "/* start\n   end */\nreturn 42;"
        };

        List<Run> runs = codeBlock.ContentText.Inlines.OfType<Run>().ToList();
        Assert(runs.Any(r => r.Value == "/* start" && r.Class.Contains("token-comment")), "Expected first comment line run.");
        Assert(runs.Any(r => r.Value == "   end */" && r.Class.Contains("token-comment")), "Expected second comment line run via ISyntaxState.");
        Assert(runs.Any(r => r.Value == "return" && r.Class.Contains("token-keyword")), "Expected keyword run.");
        Assert(runs.Any(r => r.Value == "42" && r.Class.Contains("token-number")), "Expected number run.");
    }

    private static void TestRichTextBlockDirectBlocks()
    {
        RichTextBlock richText = new();
        Paragraph paragraph = new();
        paragraph.Inlines.Add(new Run { Value = "Hello " });
        paragraph.Inlines.Add(new Run { Value = "World" });
        richText.Blocks.Add(paragraph);

        CodeBlock code = new() { Language = "txt", Code = "line 1" };
        richText.Blocks.Add(new BlockUIContainer { Child = code });

        Assert(richText.BlocksPanel.Children.Count == 2, "Expected 2 rendered block children.");
        Assert(richText.BlocksPanel.Children[0] is Text, "Expected Paragraph to render as Text.");
        Assert(richText.BlocksPanel.Children[1] == code, "Expected BlockUIContainer child to be hosted directly.");
    }

    private static void TestRichTextBlockMarkdownAstAndVisitor()
    {
        RichTextBlock richText = new();
        richText.SetMarkdown("""
                # Title

                Hello **bold** and *italic* with `code` and [docs](https://example.com).

                > Quote line 1
                > Quote line 2

                - Bullet item
                1. Ordered item

                ---

                | Name | Value |
                | :--- | :--- |
                | `CodeBlock` | `<code>` |

                ![Logo](https://example.com/logo.png)

                ```csharp
                return 7;
                ```
                """, new TestGrammar());

        Assert(richText.Blocks.Count == 9, $"Expected 9 blocks, got {richText.Blocks.Count}.");
        Assert(richText.Document is not null, "Expected Document to be populated.");
        Assert(richText.Blocks[0] is Paragraph h1 && h1.Class.Contains("md-h1"), "Expected md-h1 heading.");

        Paragraph p = (Paragraph)richText.Blocks[1];
        Assert(p.Inlines.OfType<Run>().Any(r => r.Value == "bold" && r.Class.Contains("md-strong")), "Expected bold run.");
        Assert(p.Inlines.OfType<Run>().Any(r => r.Value == "italic" && r.Class.Contains("md-em")), "Expected italic run.");
        Assert(p.Inlines.OfType<Run>().Any(r => r.Value == "code" && r.Class.Contains("md-inline-code")), "Expected inline code run.");
        Assert(p.Inlines.OfType<Hyperlink>().Any(l => l.NavigateUri?.ToString() == "https://example.com/"), "Expected hyperlink.");

        Paragraph quote = (Paragraph)richText.Blocks[2];
        Assert(quote.Class.Contains("md-blockquote"), "Expected blockquote class.");
        Assert(quote.Inlines.OfType<Run>().Any(r => r.Value.Contains("Quote line 1 Quote line 2", StringComparison.Ordinal)), "Expected joined multi-line blockquote.");

        Assert(richText.Blocks[3] is ListBlock ul && ul.MarkerStyle == TextMarkerStyle.Disc && ul.ListItems.Count == 1, "Expected unordered ListBlock.");
        Assert(richText.Blocks[4] is ListBlock ol && ol.MarkerStyle == TextMarkerStyle.Decimal && ol.ListItems.Count == 1, "Expected ordered ListBlock.");
        Assert(richText.Blocks[5] is BlockUIContainer hr && hr.Child is Separator, "Expected Separator for thematic break.");

        Assert(richText.Blocks[6] is TableBlock table && table.Rows.Count == 2 && table.Rows[0].IsHeader, "Expected TableBlock with header and body row.");
        Assert(richText.Blocks[7] is ImageBlock img && img.AlternateText == "Logo" && img.Source is not null, "Expected ImageBlock.");

        Assert(richText.Blocks[8] is Code code && code.Language == "csharp" && code.Grammar is not null, "Expected Code block with grammar.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
