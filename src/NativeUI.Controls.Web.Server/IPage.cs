using System.Text.Json;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Represents a server-prerenderable page with a document title, HTML renderer, and serialized initial state.
/// </summary>
public interface IPage
{
    /// <summary>
    /// Gets the document title rendered into <c>&lt;title&gt;</c>, or <see langword="null"/> if omitted.
    /// </summary>
    string? Title { get; }

    /// <summary>
    /// Writes the prerendered HTML markup for this page into <paramref name="writer"/>.
    /// </summary>
    void Render(TextWriter writer);

    /// <summary>
    /// Writes the serialized state JSON object for client hydration into <paramref name="writer"/>.
    /// </summary>
    void WriteState(Utf8JsonWriter writer);
}
