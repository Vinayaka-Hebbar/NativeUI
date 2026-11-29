namespace NativeUI.Markdown;

/// <summary>
/// Visits nodes of a parsed <see cref="MarkdownDocument"/> abstract syntax tree.
/// </summary>
public interface IMarkdownVisitor
{
    /// <summary>Visits the root document node.</summary>
    void VisitDocument(MarkdownDocument node);

    /// <summary>Visits a heading block node.</summary>
    void VisitHeading(MarkdownHeadingBlock node);

    /// <summary>Visits a paragraph block node.</summary>
    void VisitParagraph(MarkdownParagraphBlock node);

    /// <summary>Visits a blockquote block node.</summary>
    void VisitBlockquote(MarkdownBlockquoteBlock node);

    /// <summary>Visits a list item block node.</summary>
    void VisitListItem(MarkdownListItemBlock node);

    /// <summary>Visits a fenced code block node.</summary>
    void VisitCodeBlock(MarkdownCodeBlock node);

    /// <summary>Visits a thematic break block node.</summary>
    void VisitThematicBreak(MarkdownThematicBreakBlock node);

    /// <summary>Visits a table block node.</summary>
    void VisitTable(MarkdownTableBlock node);

    /// <summary>Visits an image block node.</summary>
    void VisitImage(MarkdownImageBlock node);

    /// <summary>Visits a plain text inline node.</summary>
    void VisitText(MarkdownTextInline node);

    /// <summary>Visits an inline code span node.</summary>
    void VisitCodeSpan(MarkdownCodeInline node);

    /// <summary>Visits an emphasis inline node.</summary>
    void VisitEmphasis(MarkdownEmphasisInline node);

    /// <summary>Visits a strong emphasis inline node.</summary>
    void VisitStrong(MarkdownStrongInline node);

    /// <summary>Visits a hyperlink inline node.</summary>
    void VisitLink(MarkdownLinkInline node);
}

/// <summary>
/// Base class for all Markdown abstract syntax tree nodes.
/// </summary>
public abstract class MarkdownNode
{
    /// <summary>Dispatches this node to the specified <paramref name="visitor"/>.</summary>
    public abstract void Accept(IMarkdownVisitor visitor);
}

/// <summary>
/// Base class for block-level Markdown AST nodes.
/// </summary>
public abstract class MarkdownBlockNode : MarkdownNode
{
}

/// <summary>
/// Base class for inline Markdown AST nodes.
/// </summary>
public abstract class MarkdownInlineNode : MarkdownNode
{
}

/// <summary>
/// Represents the root of a parsed Markdown document.
/// </summary>
public sealed class MarkdownDocument : MarkdownNode
{
    /// <summary>Gets the top-level block nodes in the document.</summary>
    public List<MarkdownBlockNode> Blocks { get; } = [];

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitDocument(this);
}

/// <summary>
/// Represents a Markdown ATX heading block.
/// </summary>
public sealed class MarkdownHeadingBlock(int level) : MarkdownBlockNode
{
    /// <summary>Gets the heading level (1 through 6).</summary>
    public int Level { get; } = level;

    /// <summary>Gets the inline nodes inside the heading.</summary>
    public List<MarkdownInlineNode> Inlines { get; } = [];

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitHeading(this);
}

/// <summary>
/// Represents a Markdown paragraph block.
/// </summary>
public sealed class MarkdownParagraphBlock : MarkdownBlockNode
{
    /// <summary>Gets the inline nodes inside the paragraph.</summary>
    public List<MarkdownInlineNode> Inlines { get; } = [];

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitParagraph(this);
}

/// <summary>
/// Represents a Markdown blockquote block.
/// </summary>
public sealed class MarkdownBlockquoteBlock : MarkdownBlockNode
{
    /// <summary>Gets the inline nodes inside the blockquote.</summary>
    public List<MarkdownInlineNode> Inlines { get; } = [];

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitBlockquote(this);
}

/// <summary>
/// Represents a Markdown list item block.
/// </summary>
public sealed class MarkdownListItemBlock(string marker) : MarkdownBlockNode
{
    /// <summary>Gets the rendered list marker prefix.</summary>
    public string Marker { get; } = marker;

    /// <summary>Gets the inline nodes inside the list item.</summary>
    public List<MarkdownInlineNode> Inlines { get; } = [];

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitListItem(this);
}

/// <summary>
/// Represents a fenced Markdown code block.
/// </summary>
public sealed class MarkdownCodeBlock(string? language, string code) : MarkdownBlockNode
{
    /// <summary>Gets the optional language identifier.</summary>
    public string? Language { get; } = language;

    /// <summary>Gets the code content.</summary>
    public string Code { get; } = code;

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitCodeBlock(this);
}

/// <summary>
/// Represents a Markdown thematic break.
/// </summary>
public sealed class MarkdownThematicBreakBlock : MarkdownBlockNode
{
    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitThematicBreak(this);
}

/// <summary>
/// Specifies column alignment in a <see cref="MarkdownTableBlock"/>.
/// </summary>
public enum MarkdownTableAlignment
{
    /// <summary>No explicit alignment.</summary>
    None,

    /// <summary>Left-aligned column.</summary>
    Left,

    /// <summary>Center-aligned column.</summary>
    Center,

    /// <summary>Right-aligned column.</summary>
    Right
}

/// <summary>
/// Represents a GitHub-Flavored Markdown pipe table.
/// </summary>
public sealed class MarkdownTableBlock : MarkdownBlockNode
{
    /// <summary>Gets the column alignments.</summary>
    public List<MarkdownTableAlignment> Alignments { get; } = [];

    /// <summary>Gets the header cells, each containing parsed inline nodes.</summary>
    public List<List<MarkdownInlineNode>> Headers { get; } = [];

    /// <summary>Gets the body rows, each containing cells of parsed inline nodes.</summary>
    public List<List<List<MarkdownInlineNode>>> Rows { get; } = [];

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitTable(this);
}

/// <summary>
/// Represents a standalone Markdown image block (<c>![alt](src)</c>).
/// </summary>
public sealed class MarkdownImageBlock(string altText, string source) : MarkdownBlockNode
{
    /// <summary>Gets the alternate text.</summary>
    public string AltText { get; } = altText;

    /// <summary>Gets the image source URI or resource path.</summary>
    public string Source { get; } = source;

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitImage(this);
}

/// <summary>
/// Represents plain text inside a Markdown block.
/// </summary>
public sealed class MarkdownTextInline(string text) : MarkdownInlineNode
{
    /// <summary>Gets the plain text value.</summary>
    public string Text { get; } = text;

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitText(this);
}

/// <summary>
/// Represents an inline code span.
/// </summary>
public sealed class MarkdownCodeInline(string code) : MarkdownInlineNode
{
    /// <summary>Gets the code text.</summary>
    public string Code { get; } = code;

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitCodeSpan(this);
}

/// <summary>
/// Represents an emphasized inline span.
/// </summary>
public sealed class MarkdownEmphasisInline(string text) : MarkdownInlineNode
{
    /// <summary>Gets the emphasized text.</summary>
    public string Text { get; } = text;

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitEmphasis(this);
}

/// <summary>
/// Represents a strongly emphasized inline span.
/// </summary>
public sealed class MarkdownStrongInline(string text) : MarkdownInlineNode
{
    /// <summary>Gets the strongly emphasized text.</summary>
    public string Text { get; } = text;

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitStrong(this);
}

/// <summary>
/// Represents a Markdown hyperlink inline.
/// </summary>
public sealed class MarkdownLinkInline(string label, Uri navigateUri) : MarkdownInlineNode
{
    /// <summary>Gets the link display label.</summary>
    public string Label { get; } = label;

    /// <summary>Gets the link destination URI.</summary>
    public Uri NavigateUri { get; } = navigateUri;

    /// <inheritdoc />
    public override void Accept(IMarkdownVisitor visitor) => visitor.VisitLink(this);
}
