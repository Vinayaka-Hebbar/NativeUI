using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Styling;

namespace NativeUI.Controls;

/// <summary>
/// Displays a block of source code with optional external <see cref="ISyntaxGrammar"/> highlighting.
/// </summary>
public class CodeBlock : Control
{
    private Text _content = null!;

    /// <summary>
    /// Identifies the <see cref="Code"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string> CodeProperty =
        BindableProperty.Create<CodeBlock, string>(
            nameof(Code),
            defaultValue: string.Empty,
            propertyChanged: static (owner, _, _) => owner.UpdateCode());

    /// <summary>
    /// Identifies the <see cref="Language"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string?> LanguageProperty =
        BindableProperty.Create<CodeBlock, string?>(
            nameof(Language),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.UpdateCode());

    /// <summary>
    /// Identifies the <see cref="Grammar"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<ISyntaxGrammar?> GrammarProperty =
        BindableProperty.Create<CodeBlock, ISyntaxGrammar?>(
            nameof(Grammar),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.UpdateCode());

    static CodeBlock()
    {
        FocusableProperty.OverrideMetadata<CodeBlock>(false);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CodeBlock"/> class.
    /// </summary>
    public CodeBlock()
    {
        UpdateCode();
    }

    /// <inheritdoc />
    public override string TagName => "codeblock";

    /// <summary>
    /// Gets or sets the source code text displayed in the block.
    /// </summary>
    public string Code
    {
        get => GetValue(CodeProperty);
        set => SetValue(CodeProperty, value);
    }

    /// <summary>
    /// Gets or sets the language identifier passed to <see cref="Grammar"/>.
    /// </summary>
    public string? Language
    {
        get => GetValue(LanguageProperty);
        set => SetValue(LanguageProperty, value);
    }

    /// <summary>
    /// Gets or sets the external grammar used to tokenize <see cref="Code"/>.
    /// </summary>
    public ISyntaxGrammar? Grammar
    {
        get => GetValue(GrammarProperty);
        set => SetValue(GrammarProperty, value);
    }

    internal Text ContentText => _content;

    /// <inheritdoc />
    protected override void BuildTemplate()
    {
        OverflowX = Overflow.Auto;
        _content = DefinePart("content", new Text
        {
            Style = new Style
            {
                FontFamily = "monospace",
                WhiteSpace = WhiteSpace.Pre
            }
        });
        Children.Add(_content);
    }

    private void UpdateCode()
    {
        _content.Inlines.Clear();
        string code = Code ?? string.Empty;
        if (code.Length == 0)
        {
            return;
        }

        if (Grammar is not ISyntaxGrammar grammar)
        {
            _content.Inlines.Add(new Run { Value = code });
            return;
        }

        List<SyntaxToken> tokens = [];
        ISyntaxState? state = null;
        int lineStart = 0;

        while (lineStart <= code.Length)
        {
            int newlineIndex = code.IndexOf('\n', lineStart);
            int lineEnd = newlineIndex >= 0 ? newlineIndex : code.Length;
            int contentEnd = lineEnd > lineStart && code[lineEnd - 1] == '\r' ? lineEnd - 1 : lineEnd;

            tokens.Clear();
            ReadOnlySpan<char> lineSpan = code.AsSpan(lineStart, contentEnd - lineStart);
            state = grammar.TokenizeLine(lineSpan, Language, state, tokens);
            AppendLineRuns(code, lineStart, contentEnd - lineStart, tokens);

            if (newlineIndex < 0)
            {
                break;
            }

            _content.Inlines.Add(new Run { Value = "\n" });
            lineStart = newlineIndex + 1;
        }
    }

    private void AppendLineRuns(string code, int lineOffset, int lineLength, List<SyntaxToken> tokens)
    {
        int cursor = 0;
        for (int i = 0; i < tokens.Count; i++)
        {
            SyntaxToken token = tokens[i];
            int start = Math.Clamp(token.Start, 0, lineLength);
            int end = Math.Clamp(token.Start + token.Length, start, lineLength);
            if (start > cursor)
            {
                _content.Inlines.Add(new Run { Value = code.Substring(lineOffset + cursor, start - cursor) });
            }

            if (end > start)
            {
                Run run = new() { Value = code.Substring(lineOffset + start, end - start) };
                if (GetTokenClass(token.Kind) is string tokenClass)
                {
                    run.Class = tokenClass;
                }

                _content.Inlines.Add(run);
            }

            cursor = Math.Max(cursor, end);
        }

        if (cursor < lineLength)
        {
            _content.Inlines.Add(new Run { Value = code.Substring(lineOffset + cursor, lineLength - cursor) });
        }
    }

    private static string? GetTokenClass(SyntaxTokenKind kind)
    {
        return kind switch
        {
            SyntaxTokenKind.Keyword => "token-keyword",
            SyntaxTokenKind.String => "token-string",
            SyntaxTokenKind.Comment => "token-comment",
            SyntaxTokenKind.Number => "token-number",
            SyntaxTokenKind.Type => "token-type",
            SyntaxTokenKind.Function => "token-function",
            SyntaxTokenKind.Operator => "token-operator",
            SyntaxTokenKind.Punctuation => "token-punctuation",
            SyntaxTokenKind.Attribute => "token-attribute",
            SyntaxTokenKind.Variable => "token-variable",
            _ => null
        };
    }
}
