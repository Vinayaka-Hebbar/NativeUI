using NativeUI.Controls;

namespace NativeUI.Sample;

/// <summary>
/// Sample view demonstrating <see cref="RichTextBlock"/>, <see cref="CodeBlock"/>, and <see cref="ISyntaxGrammar"/>.
/// </summary>
public partial class RichTextSampleView : View
{
    private sealed record SampleGrammarState(bool InBlockComment) : ISyntaxState
    {
        public bool Equals(ISyntaxState? other) => other is SampleGrammarState s && s.InBlockComment == InBlockComment;
    }

    private sealed class SampleCSharpGrammar : ISyntaxGrammar
    {
        private static readonly HashSet<string> Keywords =
        [
            "public", "class", "record", "static", "void", "return", "var", "new", "string", "int", "if", "else"
        ];

        public ISyntaxState? TokenizeLine(
            ReadOnlySpan<char> line,
            string? language,
            ISyntaxState? previousState,
            List<SyntaxToken> tokens)
        {
            bool inComment = previousState is SampleGrammarState s && s.InBlockComment;
            int i = 0;

            while (i < line.Length)
            {
                if (inComment)
                {
                    int closeOffset = line[i..].IndexOf("*/", StringComparison.Ordinal);
                    if (closeOffset < 0)
                    {
                        tokens.Add(new SyntaxToken(i, line.Length - i, SyntaxTokenKind.Comment));
                        return new SampleGrammarState(true);
                    }

                    int end = i + closeOffset + 2;
                    tokens.Add(new SyntaxToken(i, end - i, SyntaxTokenKind.Comment));
                    i = end;
                    inComment = false;
                    continue;
                }

                if (i + 1 < line.Length && line[i] == '/' && line[i + 1] == '/')
                {
                    tokens.Add(new SyntaxToken(i, line.Length - i, SyntaxTokenKind.Comment));
                    break;
                }

                if (i + 1 < line.Length && line[i] == '/' && line[i + 1] == '*')
                {
                    int closeOffset = line[(i + 2)..].IndexOf("*/", StringComparison.Ordinal);
                    if (closeOffset < 0)
                    {
                        tokens.Add(new SyntaxToken(i, line.Length - i, SyntaxTokenKind.Comment));
                        return new SampleGrammarState(true);
                    }

                    int end = i + 2 + closeOffset + 2;
                    tokens.Add(new SyntaxToken(i, end - i, SyntaxTokenKind.Comment));
                    i = end;
                    continue;
                }

                if (line[i] == '"')
                {
                    int j = i + 1;
                    while (j < line.Length && line[j] != '"')
                    {
                        j++;
                    }

                    int length = j < line.Length ? j - i + 1 : line.Length - i;
                    tokens.Add(new SyntaxToken(i, length, SyntaxTokenKind.String));
                    i += length;
                    continue;
                }

                if (char.IsLetter(line[i]) || line[i] == '_')
                {
                    int j = i + 1;
                    while (j < line.Length && (char.IsLetterOrDigit(line[j]) || line[j] == '_'))
                    {
                        j++;
                    }

                    string word = line[i..j].ToString();
                    if (Keywords.Contains(word))
                    {
                        tokens.Add(new SyntaxToken(i, j - i, SyntaxTokenKind.Keyword));
                    }

                    i = j;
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

            return new SampleGrammarState(false);
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RichTextSampleView"/> class.
    /// </summary>
    public RichTextSampleView()
    {
        InitializeComponent();

        SampleCSharpGrammar grammar = new();

        StandaloneCode.Grammar = grammar;
        StandaloneCode.Code = """
            // Standalone CodeBlock
            public record Point(int X, int Y);
            """;

        CompiledMarkdownPreview.SyntaxGrammar = grammar;
        CompiledMarkdownPreview.Document = new CompiledSampleMardown();
    }
}
