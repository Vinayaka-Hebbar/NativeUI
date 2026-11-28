using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Runs a shared control tree in the browser DOM.
/// The application runs inside .NET WebAssembly; HTTP hosting is provided by external tooling.
/// </summary>
public static class WebHost
{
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
