using NativeUI.Core;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Configures document metadata and stylesheet links written by <see cref="HtmlRenderer"/>.
/// </summary>
public sealed class HtmlDocumentOptions
{
    /// <summary>
    /// Gets or sets the document <c>&lt;title&gt;</c> text.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Gets or sets the stylesheet URL linked from <c>&lt;head&gt;</c>. Defaults to <c>/_nativeui/styles.css</c>.
    /// </summary>
    public string StyleSheetHref { get; set; } = "/_nativeui/styles.css";

    /// <summary>
    /// Gets or sets the initial theme written as <c>data-theme</c> on <c>&lt;native-ui&gt;</c>.
    /// </summary>
    public Theme? Theme { get; set; }

    /// <summary>
    /// Gets or sets an optional script URL included at the end of <c>&lt;body&gt;</c> for interactive server updates.
    /// </summary>
    public string? ScriptHref { get; set; }

    /// <summary>
    /// Gets or sets an optional server session identifier written as <c>data-session-id</c> on <c>&lt;native-ui&gt;</c>.
    /// </summary>
    public string? SessionId { get; set; }
}
