using System.Text;

namespace NativeUI.Markdown;

/// <summary>
/// Parses Markdown text into a <see cref="MarkdownDocument"/> abstract syntax tree.
/// </summary>
public static class MarkdownParser
{

    /// <summary>
    /// Parses Markdown into a <see cref="MarkdownDocument"/> abstract syntax tree.
    /// </summary>
    public static MarkdownDocument ParseDocument(string markdown)
    {
        MarkdownDocument document = new();
        if (string.IsNullOrEmpty(markdown))
        {
            return document;
        }

        SpanLineScanner scanner = new(markdown.AsSpan());

        while (scanner.TryReadLine(out ReadOnlySpan<char> rawLine))
        {
            ReadOnlySpan<char> trimmed = rawLine.Trim();
            if (trimmed.IsEmpty)
            {
                continue;
            }

            if (TryParseFenceStart(trimmed, out char fenceChar, out int fenceLength, out ReadOnlySpan<char> languageSpan))
            {
                string? language = languageSpan.IsEmpty ? null : languageSpan.ToString();
                StringBuilder code = new();

                while (scanner.TryReadLine(out ReadOnlySpan<char> codeLine))
                {
                    if (IsFenceEnd(codeLine.Trim(), fenceChar, fenceLength))
                    {
                        break;
                    }

                    if (code.Length > 0)
                    {
                        code.Append('\n');
                    }

                    code.Append(codeLine);
                }

                document.Blocks.Add(new MarkdownCodeBlock(language, code.ToString()));
                continue;
            }

            if (IsThematicBreak(trimmed))
            {
                document.Blocks.Add(new MarkdownThematicBreakBlock());
                continue;
            }

            int headingLevel = CountHeadingLevel(trimmed);
            if (headingLevel > 0)
            {
                MarkdownHeadingBlock heading = new(headingLevel);
                ParseInlines(trimmed[(headingLevel + 1)..].TrimStart(), heading.Inlines);
                document.Blocks.Add(heading);
                continue;
            }

            if (TryParseBlockquoteLine(trimmed, out ReadOnlySpan<char> quoteFirstLine))
            {
                StringBuilder quoteText = new();
                quoteText.Append(quoteFirstLine);

                while (scanner.TryPeekLine(out ReadOnlySpan<char> nextRaw))
                {
                    ReadOnlySpan<char> nextTrimmed = nextRaw.Trim();
                    if (!TryParseBlockquoteLine(nextTrimmed, out ReadOnlySpan<char> nextQuoteLine))
                    {
                        break;
                    }

                    scanner.AdvancePeeked();
                    if (quoteText.Length > 0 && !nextQuoteLine.IsEmpty)
                    {
                        quoteText.Append(' ');
                    }

                    quoteText.Append(nextQuoteLine);
                }

                MarkdownBlockquoteBlock quote = new();
                ParseInlines(quoteText.ToString().AsSpan(), quote.Inlines);
                document.Blocks.Add(quote);
                continue;
            }

            if (TryParseUnorderedListItem(trimmed, out ReadOnlySpan<char> itemText))
            {
                MarkdownListItemBlock item = new("• ");
                ParseInlines(itemText, item.Inlines);
                document.Blocks.Add(item);
                continue;
            }

            if (TryParseOrderedListItem(trimmed, out ReadOnlySpan<char> prefix, out ReadOnlySpan<char> orderedText))
            {
                MarkdownListItemBlock item = new(prefix.ToString());
                ParseInlines(orderedText, item.Inlines);
                document.Blocks.Add(item);
                continue;
            }

            if (TryParseTable(trimmed, ref scanner, out MarkdownTableBlock? table))
            {
                document.Blocks.Add(table!);
                continue;
            }

            if (TryParseImageBlock(trimmed, out string altText, out string imageSource))
            {
                document.Blocks.Add(new MarkdownImageBlock(altText, imageSource));
                continue;
            }

            StringBuilder paragraphText = new();
            paragraphText.Append(trimmed);

            while (scanner.TryPeekLine(out ReadOnlySpan<char> nextRaw))
            {
                ReadOnlySpan<char> nextTrimmed = nextRaw.Trim();
                if (IsBlockBoundary(nextTrimmed))
                {
                    break;
                }

                scanner.AdvancePeeked();
                paragraphText.Append(' ').Append(nextTrimmed);
            }

            MarkdownParagraphBlock paragraph = new();
            ParseInlines(paragraphText.ToString().AsSpan(), paragraph.Inlines);
            document.Blocks.Add(paragraph);
        }

        return document;
    }

    private static void ParseInlines(ReadOnlySpan<char> text, List<MarkdownInlineNode> inlines)
    {
        int i = 0;
        StringBuilder plain = new();

        void FlushPlain()
        {
            if (plain.Length > 0)
            {
                inlines.Add(new MarkdownTextInline(plain.ToString()));
                plain.Clear();
            }
        }

        while (i < text.Length)
        {
            char current = text[i];

            if (current == '\\' && i + 1 < text.Length)
            {
                plain.Append(text[i + 1]);
                i += 2;
                continue;
            }

            if (current == '`')
            {
                int closeOffset = text[(i + 1)..].IndexOf('`');
                if (closeOffset > 0)
                {
                    int close = i + 1 + closeOffset;
                    FlushPlain();
                    inlines.Add(new MarkdownCodeInline(text[(i + 1)..close].ToString()));
                    i = close + 1;
                    continue;
                }
            }

            if (current == '*' && i + 1 < text.Length && text[i + 1] == '*')
            {
                int closeOffset = text[(i + 2)..].IndexOf("**", StringComparison.Ordinal);
                if (closeOffset > 0)
                {
                    int close = i + 2 + closeOffset;
                    FlushPlain();
                    inlines.Add(new MarkdownStrongInline(text[(i + 2)..close].ToString()));
                    i = close + 2;
                    continue;
                }
            }

            if (current == '*' || current == '_')
            {
                int closeOffset = text[(i + 1)..].IndexOf(current);
                if (closeOffset > 0)
                {
                    int close = i + 1 + closeOffset;
                    FlushPlain();
                    inlines.Add(new MarkdownEmphasisInline(text[(i + 1)..close].ToString()));
                    i = close + 1;
                    continue;
                }
            }

            if (current == '[')
            {
                int closeBracketOffset = text[(i + 1)..].IndexOf(']');
                if (closeBracketOffset > 0)
                {
                    int closeBracket = i + 1 + closeBracketOffset;
                    if (closeBracket + 1 < text.Length && text[closeBracket + 1] == '(')
                    {
                        int closeParenOffset = text[(closeBracket + 2)..].IndexOf(')');
                        if (closeParenOffset > 0)
                        {
                            int closeParen = closeBracket + 2 + closeParenOffset;
                            ReadOnlySpan<char> label = text[(i + 1)..closeBracket];
                            ReadOnlySpan<char> url = text[(closeBracket + 2)..closeParen];
                            if (Uri.TryCreate(url.ToString(), UriKind.Absolute, out Uri? uri))
                            {
                                FlushPlain();
                                inlines.Add(new MarkdownLinkInline(label.ToString(), uri));
                                i = closeParen + 1;
                                continue;
                            }
                        }
                    }
                }
            }

            plain.Append(current);
            i++;
        }

        FlushPlain();
    }

    private static bool IsBlockBoundary(ReadOnlySpan<char> trimmed)
    {
        return trimmed.IsEmpty ||
               TryParseFenceStart(trimmed, out _, out _, out _) ||
               CountHeadingLevel(trimmed) > 0 ||
               TryParseBlockquoteLine(trimmed, out _) ||
               IsThematicBreak(trimmed) ||
               TryParseUnorderedListItem(trimmed, out _) ||
               TryParseOrderedListItem(trimmed, out _, out _) ||
               TryParseImageBlock(trimmed, out _, out _);
    }

    private static bool TryParseFenceStart(
        ReadOnlySpan<char> trimmed,
        out char fenceChar,
        out int fenceLength,
        out ReadOnlySpan<char> language)
    {
        fenceChar = '\0';
        fenceLength = 0;
        language = default;

        if (trimmed.Length < 3)
        {
            return false;
        }

        char candidate = trimmed[0];
        if (candidate is not ('`' or '~'))
        {
            return false;
        }

        int count = 0;
        while (count < trimmed.Length && trimmed[count] == candidate)
        {
            count++;
        }

        if (count < 3)
        {
            return false;
        }

        ReadOnlySpan<char> info = trimmed[count..].Trim();
        if (candidate == '`' && info.Contains('`'))
        {
            return false;
        }

        fenceChar = candidate;
        fenceLength = count;
        language = info;
        return true;
    }

    private static bool IsFenceEnd(ReadOnlySpan<char> trimmed, char fenceChar, int minLength)
    {
        if (trimmed.Length < minLength || trimmed[0] != fenceChar)
        {
            return false;
        }

        int count = 0;
        while (count < trimmed.Length && trimmed[count] == fenceChar)
        {
            count++;
        }

        return count >= minLength && trimmed[count..].IsWhiteSpace();
    }

    private static bool TryParseBlockquoteLine(ReadOnlySpan<char> trimmed, out ReadOnlySpan<char> content)
    {
        if (trimmed.Length >= 1 && trimmed[0] == '>')
        {
            content = trimmed.Length > 1 && trimmed[1] == ' ' ? trimmed[2..] : trimmed[1..];
            return true;
        }

        content = default;
        return false;
    }

    private static int CountHeadingLevel(ReadOnlySpan<char> trimmed)
    {
        int count = 0;
        while (count < trimmed.Length && count < 6 && trimmed[count] == '#')
        {
            count++;
        }

        return count > 0 && count < trimmed.Length && trimmed[count] == ' ' ? count : 0;
    }

    private static bool IsThematicBreak(ReadOnlySpan<char> trimmed)
    {
        if (trimmed.Length < 3)
        {
            return false;
        }

        char marker = trimmed[0];
        if (marker is not ('-' or '*' or '_'))
        {
            return false;
        }

        int markerCount = 1;
        for (int i = 1; i < trimmed.Length; i++)
        {
            if (trimmed[i] == marker)
            {
                markerCount++;
            }
            else if (trimmed[i] != ' ')
            {
                return false;
            }
        }

        return markerCount >= 3;
    }

    private static bool TryParseUnorderedListItem(ReadOnlySpan<char> trimmed, out ReadOnlySpan<char> text)
    {
        if (trimmed.Length > 2 &&
            (trimmed[0] is '-' or '*' or '+') &&
            trimmed[1] == ' ')
        {
            text = trimmed[2..];
            return true;
        }

        text = default;
        return false;
    }

    private static bool TryParseTable(
        ReadOnlySpan<char> headerLine,
        ref SpanLineScanner scanner,
        out MarkdownTableBlock? table)
    {
        table = null;
        if (!headerLine.Contains('|') || !scanner.TryPeekLine(out ReadOnlySpan<char> separatorRaw))
        {
            return false;
        }

        ReadOnlySpan<char> separatorLine = separatorRaw.Trim();
        List<string> headerCells = SplitTableRow(headerLine);
        if (headerCells.Count == 0 || !TryParseTableAlignments(separatorLine, headerCells.Count, out List<MarkdownTableAlignment> alignments))
        {
            return false;
        }

        scanner.AdvancePeeked();
        table = new MarkdownTableBlock();
        table.Alignments.AddRange(alignments);

        for (int c = 0; c < headerCells.Count; c++)
        {
            List<MarkdownInlineNode> cellInlines = [];
            ParseInlines(headerCells[c].AsSpan(), cellInlines);
            table.Headers.Add(cellInlines);
        }

        while (scanner.TryPeekLine(out ReadOnlySpan<char> rowRaw))
        {
            ReadOnlySpan<char> rowTrimmed = rowRaw.Trim();
            if (rowTrimmed.IsEmpty || !rowTrimmed.Contains('|'))
            {
                break;
            }

            scanner.AdvancePeeked();
            List<string> rowCells = SplitTableRow(rowTrimmed);
            List<List<MarkdownInlineNode>> row = new(headerCells.Count);
            for (int c = 0; c < headerCells.Count; c++)
            {
                List<MarkdownInlineNode> cellInlines = [];
                if (c < rowCells.Count)
                {
                    ParseInlines(rowCells[c].AsSpan(), cellInlines);
                }

                row.Add(cellInlines);
            }

            table.Rows.Add(row);
        }

        return true;
    }

    private static List<string> SplitTableRow(ReadOnlySpan<char> line)
    {
        if (line.StartsWith('|'))
        {
            line = line[1..];
        }

        if (line.EndsWith('|'))
        {
            line = line[..^1];
        }

        List<string> cells = [];
        int start = 0;
        for (int i = 0; i <= line.Length; i++)
        {
            if (i == line.Length || (line[i] == '|' && (i == 0 || line[i - 1] != '\\')))
            {
                cells.Add(line[start..i].Trim().ToString());
                start = i + 1;
            }
        }

        return cells;
    }

    private static bool TryParseTableAlignments(
        ReadOnlySpan<char> separatorLine,
        int expectedColumns,
        out List<MarkdownTableAlignment> alignments)
    {
        alignments = [];
        if (!separatorLine.Contains('|'))
        {
            return false;
        }

        List<string> cells = SplitTableRow(separatorLine);
        if (cells.Count != expectedColumns)
        {
            return false;
        }

        for (int i = 0; i < cells.Count; i++)
        {
            ReadOnlySpan<char> cell = cells[i].AsSpan().Trim();
            if (cell.IsEmpty)
            {
                return false;
            }

            bool leftColon = cell[0] == ':';
            bool rightColon = cell[^1] == ':';
            int start = leftColon ? 1 : 0;
            int end = rightColon ? cell.Length - 1 : cell.Length;
            if (end - start < 3)
            {
                return false;
            }

            for (int k = start; k < end; k++)
            {
                if (cell[k] != '-')
                {
                    return false;
                }
            }

            alignments.Add((leftColon, rightColon) switch
            {
                (true, true) => MarkdownTableAlignment.Center,
                (true, false) => MarkdownTableAlignment.Left,
                (false, true) => MarkdownTableAlignment.Right,
                _ => MarkdownTableAlignment.None
            });
        }

        return true;
    }

    private static bool TryParseImageBlock(ReadOnlySpan<char> trimmed, out string altText, out string source)
    {
        altText = string.Empty;
        source = string.Empty;
        if (trimmed.Length < 5 || trimmed[0] != '!' || trimmed[1] != '[')
        {
            return false;
        }

        int closeBracketOffset = trimmed[2..].IndexOf(']');
        if (closeBracketOffset < 0)
        {
            return false;
        }

        int closeBracket = 2 + closeBracketOffset;
        if (closeBracket + 1 >= trimmed.Length || trimmed[closeBracket + 1] != '(' || trimmed[^1] != ')')
        {
            return false;
        }

        ReadOnlySpan<char> url = trimmed[(closeBracket + 2)..^1].Trim();
        if (url.IsEmpty)
        {
            return false;
        }

        altText = trimmed[2..closeBracket].ToString();
        source = url.ToString();
        return true;
    }

    private static bool TryParseOrderedListItem(
        ReadOnlySpan<char> trimmed,
        out ReadOnlySpan<char> prefix,
        out ReadOnlySpan<char> text)
    {
        int i = 0;
        while (i < trimmed.Length && char.IsAsciiDigit(trimmed[i]))
        {
            i++;
        }

        if (i > 0 && i + 1 < trimmed.Length && trimmed[i] == '.' && trimmed[i + 1] == ' ')
        {
            prefix = trimmed[..(i + 2)];
            text = trimmed[(i + 2)..];
            return true;
        }

        prefix = default;
        text = default;
        return false;
    }

    private ref struct SpanLineScanner
    {
        private readonly ReadOnlySpan<char> _source;
        private int _position;
        private int _peekNextPosition;

        public SpanLineScanner(ReadOnlySpan<char> source)
        {
            _source = source;
            _position = 0;
            _peekNextPosition = 0;
        }

        public bool TryReadLine(out ReadOnlySpan<char> line)
        {
            if (!TryReadLineAt(_position, out line, out int nextPosition))
            {
                return false;
            }

            _position = nextPosition;
            _peekNextPosition = nextPosition;
            return true;
        }

        public bool TryPeekLine(out ReadOnlySpan<char> line)
        {
            return TryReadLineAt(_position, out line, out _peekNextPosition);
        }

        public void AdvancePeeked()
        {
            _position = _peekNextPosition;
        }

        private bool TryReadLineAt(int start, out ReadOnlySpan<char> line, out int nextPosition)
        {
            if (start >= _source.Length)
            {
                line = default;
                nextPosition = start;
                return false;
            }

            ReadOnlySpan<char> remaining = _source[start..];
            int newlineIndex = remaining.IndexOfAny('\r', '\n');
            if (newlineIndex < 0)
            {
                line = remaining;
                nextPosition = _source.Length;
                return true;
            }

            line = remaining[..newlineIndex];
            int advance = newlineIndex + 1;
            if (remaining[newlineIndex] == '\r' &&
                advance < remaining.Length &&
                remaining[advance] == '\n')
            {
                advance++;
            }

            nextPosition = start + advance;
            return true;
        }
    }
}
