using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Runs a shared control tree in the browser DOM.
/// The application runs inside .NET WebAssembly; HTTP hosting is provided by external tooling.
/// </summary>
public static class WebHost
{
    private static readonly Dictionary<string, Func<UIElement>> s_routes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Maps a route template to a view factory for client-side hydration.
    /// </summary>
    public static void MapView(string route, Func<UIElement> factory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(route);
        ArgumentNullException.ThrowIfNull(factory);
        s_routes[route] = factory;
    }

    /// <summary>
    /// Registers compile-time discovered routes that were not explicitly mapped via <see cref="MapView"/>.
    /// </summary>
    public static void MapViews(IReadOnlyList<(string Template, Func<UIElement> Factory)> routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        foreach ((string template, Func<UIElement> factory) in routes)
        {
            s_routes.TryAdd(template, factory);
        }
    }

    /// <summary>
    /// Hydrates the view matching the current browser path from registered routes.
    /// </summary>
    public static Task HydrateAsync()
    {
        if (!OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("Run this application with the WebAssembly SDK in a browser.");
        }

        string path = DomInterop.GetCurrentPath();
        if (!s_routes.TryGetValue(path, out Func<UIElement>? factory) &&
            !s_routes.TryGetValue("/", out factory))
        {
            throw new InvalidOperationException($"No view mapped for route '{path}'.");
        }

        UIElement root = factory();
        return HydrateAsync(root);
    }

    /// <summary>
    /// Mounts the UI and keeps the application's entry point alive.
    /// </summary>
    /// <exception cref="PlatformNotSupportedException">The application is not running in a browser.</exception>
    public static Task RunAsync(UIElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (!OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("Run this application with the WebAssembly SDK in a browser.");
        }

        if (Application.Current is not WebApplication)
        {
            _ = new WebApplication { MainView = root as IView };
        }

        HtmlDomRoot domRoot = new();
        domRoot.Mount(root);
        return domRoot.Stopped;
    }

    /// <summary>
    /// Hydrates a prerendered page in the browser DOM for <typeparamref name="TApplication"/>.
    /// </summary>
    public static Task HydrateAsync<TApplication>(
        Func<string, (UIElement? View, IReadOnlyDictionary<string, string>? RouteValues)>? routeResolver = null)
        where TApplication : WebApplication, new()
    {
        if (!OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("Run this application with the WebAssembly SDK in a browser.");
        }

        TApplication app = new();
        string path = DomInterop.GetCurrentPath();
        string stateJson = DomInterop.GetHydrationState();

        UIElement? root = null;
        IReadOnlyDictionary<string, string>? routeValues = null;
        if (routeResolver is not null)
        {
            (root, routeValues) = routeResolver(path);
        }

        root ??= app.MainView as UIElement
            ?? throw new InvalidOperationException("No view resolved for hydration.");

        HtmlDomRoot domRoot = new();
        domRoot.Hydrate(root, stateJson, routeValues);
        return domRoot.Stopped;
    }

    /// <summary>
    /// Hydrates <paramref name="root"/> over the prerendered DOM in the current document.
    /// </summary>
    public static Task HydrateAsync(UIElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (!OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("Run this application with the WebAssembly SDK in a browser.");
        }

        if (Application.Current is not WebApplication)
        {
            _ = new WebApplication { MainView = root as IView };
        }

        HtmlDomRoot domRoot = new();
        domRoot.Hydrate(root, DomInterop.GetHydrationState());
        return domRoot.Stopped;
    }
}
