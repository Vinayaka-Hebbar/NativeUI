using NativeUI.Controls;
using NativeUI.Media;

namespace NativeUI.Markdown;

/// <summary>
/// Visits a <see cref="MarkdownDocument"/> AST and produces a NativeUI <see cref="Document"/> of <see cref="Block"/> elements.
/// </summary>
public sealed class RichTextBlockVisitor(ISyntaxGrammar? grammar = null) : IMarkdownVisitor
{
    private readonly ISyntaxGrammar? _grammar = grammar;
    private IList<Inline>? _currentInlines;

    /// <summary>Gets the generated NativeUI blocks.</summary>
    public List<Block> Blocks { get; } = [];

    /// <summary>Parses <paramref name="markdown"/> and converts it into a NativeUI <see cref="Document"/>.</summary>
    public static Document ToDocument(string markdown, ISyntaxGrammar? grammar = null)
    {
        Document document = new();
        List<Block> blocks = ToBlocks(markdown, grammar);
        for (int i = 0; i < blocks.Count; i++)
        {
            document.Blocks.Add(blocks[i]);
        }

        return document;
    }

    /// <summary>Parses <paramref name="markdown"/> and converts it into NativeUI <see cref="Block"/> instances.</summary>
    public static List<Block> ToBlocks(string markdown, ISyntaxGrammar? grammar = null)
    {
        MarkdownDocument document = MarkdownParser.ParseDocument(markdown);
        RichTextBlockVisitor visitor = new(grammar);
        document.Accept(visitor);
        return visitor.Blocks;
    }

    /// <inheritdoc />
    public void VisitDocument(MarkdownDocument node)
    {
        foreach (MarkdownBlockNode block in node.Blocks)
        {
            block.Accept(this);
        }
    }

    /// <inheritdoc />
    public void VisitHeading(MarkdownHeadingBlock node)
    {
        Paragraph heading = new() { Class = $"md-h{node.Level}" };
        VisitInlines(node.Inlines, heading.Inlines);
        Blocks.Add(heading);
    }

    /// <inheritdoc />
    public void VisitParagraph(MarkdownParagraphBlock node)
    {
        Paragraph paragraph = new() { Class = "md-p" };
        VisitInlines(node.Inlines, paragraph.Inlines);
        Blocks.Add(paragraph);
    }

    /// <inheritdoc />
    public void VisitBlockquote(MarkdownBlockquoteBlock node)
    {
        Paragraph quote = new() { Class = "md-blockquote" };
        VisitInlines(node.Inlines, quote.Inlines);
        Blocks.Add(quote);
    }

    /// <inheritdoc />
    public void VisitListItem(MarkdownListItemBlock node)
    {
        bool isOrdered = node.Marker.Length > 0 && char.IsAsciiDigit(node.Marker[0]);
        TextMarkerStyle markerStyle = isOrdered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc;

        ListBlock list;
        if (Blocks.Count > 0 && Blocks[^1] is ListBlock existing && existing.MarkerStyle == markerStyle)
        {
            list = existing;
        }
        else
        {
            list = new ListBlock { MarkerStyle = markerStyle };
            Blocks.Add(list);
        }

        Paragraph paragraph = new();
        VisitInlines(node.Inlines, paragraph.Inlines);
        ListBlockItem item = new();
        item.Blocks.Add(paragraph);
        list.ListItems.Add(item);
    }

    /// <inheritdoc />
    public void VisitCodeBlock(MarkdownCodeBlock node)
    {
        Blocks.Add(new Code
        {
            Class = "md-code-block",
            Language = node.Language,
            Value = node.Code,
            Grammar = _grammar
        });
    }

    /// <inheritdoc />
    public void VisitThematicBreak(MarkdownThematicBreakBlock node)
    {
        Blocks.Add(new BlockUIContainer
        {
            Child = new Separator { Class = "md-hr" }
        });
    }

    /// <inheritdoc />
    public void VisitTable(MarkdownTableBlock node)
    {
        TableBlock table = new() { Class = "md-table" };

        TableBlockRow headerRow = new() { IsHeader = true };
        for (int c = 0; c < node.Headers.Count; c++)
        {
            Paragraph p = new();
            VisitInlines(node.Headers[c], p.Inlines);
            TableBlockCell cell = new() { Class = "md-th" };
            cell.Blocks.Add(p);
            headerRow.Cells.Add(cell);
        }
        table.Rows.Add(headerRow);

        for (int r = 0; r < node.Rows.Count; r++)
        {
            TableBlockRow row = new();
            List<List<MarkdownInlineNode>> rowCells = node.Rows[r];
            for (int c = 0; c < node.Headers.Count; c++)
            {
                Paragraph p = new();
                if (c < rowCells.Count)
                {
                    VisitInlines(rowCells[c], p.Inlines);
                }

                TableBlockCell cell = new() { Class = "md-td" };
                cell.Blocks.Add(p);
                row.Cells.Add(cell);
            }
            table.Rows.Add(row);
        }

        Blocks.Add(table);
    }

    /// <inheritdoc />
    public void VisitImage(MarkdownImageBlock node)
    {
        Blocks.Add(new ImageBlock
        {
            Class = "md-image",
            AlternateText = node.AltText,
            Source = node.Source
        });
    }

    /// <inheritdoc />
    public void VisitText(MarkdownTextInline node)
    {
        _currentInlines?.Add(new Run { Value = node.Text });
    }

    /// <inheritdoc />
    public void VisitCodeSpan(MarkdownCodeInline node)
    {
        _currentInlines?.Add(new Run
        {
            Value = node.Code,
            Class = "md-inline-code",
            Style = new Style { FontFamily = "monospace" }
        });
    }

    /// <inheritdoc />
    public void VisitEmphasis(MarkdownEmphasisInline node)
    {
        _currentInlines?.Add(new Run
        {
            Value = node.Text,
            Class = "md-em"
        });
    }

    /// <inheritdoc />
    public void VisitStrong(MarkdownStrongInline node)
    {
        _currentInlines?.Add(new Run
        {
            Value = node.Text,
            Class = "md-strong",
            Style = new Style { FontWeight = FontWeight.Bold }
        });
    }

    /// <inheritdoc />
    public void VisitLink(MarkdownLinkInline node)
    {
        if (_currentInlines is null)
        {
            return;
        }

        Hyperlink link = new() { NavigateUri = node.NavigateUri, Class = "md-link" };
        link.Inlines.Add(new Run { Value = node.Label });
        _currentInlines.Add(link);
    }

    private void VisitInlines(List<MarkdownInlineNode> nodes, IList<Inline> target)
    {
        IList<Inline>? previous = _currentInlines;
        _currentInlines = target;
        foreach (MarkdownInlineNode inline in nodes)
        {
            inline.Accept(this);
        }
        _currentInlines = previous;
    }
}
