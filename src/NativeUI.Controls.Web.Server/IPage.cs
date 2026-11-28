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

/// <summary>
/// Represents a server-prerenderable <see cref="IPage"/> with a compile-time route template.
/// </summary>
public interface IRoutedPage : IPage
{
    /// <summary>
    /// Gets the ASP.NET Core route template for this page.
    /// </summary>
    static abstract string RouteTemplate { get; }
}

/// <summary>
/// Describes a compiled routed page registered by a generated views assembly.
/// </summary>
public sealed record PageRoute(Type ViewType, string Template, Func<IPage> Factory);

/// <summary>
/// Stores compile-time registered <see cref="PageRoute"/> entries from loaded views assemblies.
/// </summary>
public static class NativeUIPageRegistry
{
    private static readonly Lock s_gate = new();
    private static readonly List<PageRoute> s_routes = [];

    /// <summary>
    /// Registers compiled page routes for discovery by <c>MapViews</c>.
    /// </summary>
    public static void Register(IEnumerable<PageRoute> routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        lock (s_gate)
        {
            s_routes.AddRange(routes);
        }
    }

    internal static IReadOnlyList<PageRoute> GetRoutes()
    {
        lock (s_gate)
        {
            return [.. s_routes];
        }
    }
}
