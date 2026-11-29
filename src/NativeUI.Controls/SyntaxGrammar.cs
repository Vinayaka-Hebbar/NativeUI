namespace NativeUI.Controls;

/// <summary>
/// Categorizes a syntax token produced by an <see cref="ISyntaxGrammar"/>.
/// </summary>
public enum SyntaxTokenKind
{
    /// <summary>Unstyled source text.</summary>
    Plain = 0,

    /// <summary>Language keyword.</summary>
    Keyword = 1,

    /// <summary>String or character literal.</summary>
    String = 2,

    /// <summary>Line or block comment.</summary>
    Comment = 3,

    /// <summary>Numeric literal.</summary>
    Number = 4,

    /// <summary>Type, class, or interface identifier.</summary>
    Type = 5,

    /// <summary>Function or method identifier.</summary>
    Function = 6,

    /// <summary>Operator symbol.</summary>
    Operator = 7,

    /// <summary>Delimiter or punctuation.</summary>
    Punctuation = 8,

    /// <summary>Attribute, annotation, or decorator.</summary>
    Attribute = 9,

    /// <summary>Variable or parameter identifier.</summary>
    Variable = 10
}

/// <summary>
/// Represents a single-line token span relative to the start of the tokenized line.
/// </summary>
/// <param name="Start">The zero-based character offset within the line.</param>
/// <param name="Length">The number of characters in the token.</param>
/// <param name="Kind">The semantic token category.</param>
/// <param name="Scope">An optional grammar-specific scope name.</param>
public readonly record struct SyntaxToken(int Start, int Length, SyntaxTokenKind Kind, string? Scope = null);

/// <summary>
/// Represents the lexer state at a line boundary for incremental <see cref="ISyntaxGrammar"/> tokenization.
/// </summary>
public interface ISyntaxState : IEquatable<ISyntaxState>
{
}

/// <summary>
/// Tokenizes source code one line at a time using an externally supplied grammar.
/// </summary>
public interface ISyntaxGrammar
{
    /// <summary>
    /// Appends tokens for <paramref name="line"/> into <paramref name="tokens"/> and returns the state for the next line.
    /// </summary>
    /// <param name="line">The characters of a single line without line terminators.</param>
    /// <param name="language">The language identifier, or <see langword="null"/> when unspecified.</param>
    /// <param name="previousState">The state returned at the end of the previous line, or <see langword="null"/> at the start.</param>
    /// <param name="tokens">The list that receives line-relative <see cref="SyntaxToken"/> entries.</param>
    /// <returns>The state at the end of <paramref name="line"/>, or <see langword="null"/> when stateless.</returns>
    ISyntaxState? TokenizeLine(ReadOnlySpan<char> line, string? language, ISyntaxState? previousState, List<SyntaxToken> tokens);
}
