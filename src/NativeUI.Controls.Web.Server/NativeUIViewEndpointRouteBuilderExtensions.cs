using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Maps prerendered NativeUI views and compiled stylesheets onto ASP.NET Core endpoints.
/// </summary>
public static class NativeUIViewEndpointRouteBuilderExtensions
{
    private static readonly ConditionalWeakTable<IEndpointRouteBuilder, EndpointState> s_states = new();

    /// <summary>
    /// Maps <typeparamref name="TView"/> at its <c>RouteTemplate</c> using an AOT-safe <paramref name="factory"/>.
    /// </summary>
    public static IEndpointConventionBuilder MapView<TView>(this IEndpointRouteBuilder endpoints, Func<TView> factory)
        where TView : class, IRoutedPage
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(factory);

        string template = TView.RouteTemplate;
        EndpointState state = GetState(endpoints);
        EnsureCssEndpoint(endpoints, state);
        state.MappedViews.Add(typeof(TView));

        return endpoints.MapGet(template, async (HttpContext context) =>
        {
            TView page = factory();
            await NativeUIDocument.WriteAsync(context, page, state.DocumentOptions).ConfigureAwait(false);
        });
    }

    /// <summary>
    /// Maps <typeparamref name="TView"/> at its <c>RouteTemplate</c> using <paramref name="handler"/> to populate view state.
    /// </summary>
    [RequiresUnreferencedCode("Minimal API Delegate handlers perform reflection on handler parameters and return values.")]
    [RequiresDynamicCode("Minimal API Delegate handlers may require runtime code generation.")]
    public static RouteHandlerBuilder MapView<TView>(this IEndpointRouteBuilder endpoints, Delegate handler)
        where TView : class, IRoutedPage
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(handler);

        string template = TView.RouteTemplate;
        EndpointState state = GetState(endpoints);
        EnsureCssEndpoint(endpoints, state);
        state.MappedViews.Add(typeof(TView));

        return endpoints.MapGet(template, handler)
            .AddEndpointFilter(async (filterContext, next) =>
            {
                object? result = await next(filterContext).ConfigureAwait(false);
                if (result is IPage page)
                {
                    await NativeUIDocument.WriteAsync(filterContext.HttpContext, page, state.DocumentOptions).ConfigureAwait(false);
                    return Results.Empty;
                }

                return result;
            });
    }

    /// <summary>
    /// Maps every compile-time registered <see cref="PageRoute"/> that was not already mapped by <see cref="MapView{TView}(IEndpointRouteBuilder, Func{TView})"/>.
    /// </summary>
    public static IEndpointRouteBuilder MapViews(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        EndpointState state = GetState(endpoints);
        EnsureCssEndpoint(endpoints, state);

        foreach (PageRoute route in NativeUIPageRegistry.GetRoutes())
        {
            if (state.MappedViews.Contains(route.ViewType))
            {
                continue;
            }

            state.MappedViews.Add(route.ViewType);
            endpoints.MapGet(route.Template, async (HttpContext context) =>
            {
                IPage page = route.Factory();
                await NativeUIDocument.WriteAsync(context, page, state.DocumentOptions).ConfigureAwait(false);
            });
        }

        return endpoints;
    }

    private static EndpointState GetState(IEndpointRouteBuilder endpoints)
    {
        return s_states.GetOrCreateValue(endpoints);
    }

    private static void EnsureCssEndpoint(IEndpointRouteBuilder endpoints, EndpointState state)
    {
        if (state.CssMapped)
        {
            return;
        }

        state.CssMapped = true;
        string cssPath = Path.Combine(AppContext.BaseDirectory, "nativeui.css");
        byte[] cssBytes = File.Exists(cssPath) ? File.ReadAllBytes(cssPath) : [];
        string hash = Convert.ToHexStringLower(SHA256.HashData(cssBytes))[..8];
        string href = cssBytes.Length > 0 ? $"/_nativeui/nativeui.{hash}.css" : "/_nativeui/nativeui.css";
        state.DocumentOptions.StyleSheetHref = href;

        endpoints.MapGet(href, async (HttpContext context) =>
        {
            context.Response.ContentType = "text/css; charset=utf-8";
            await context.Response.Body.WriteAsync(cssBytes, context.RequestAborted).ConfigureAwait(false);
        });
    }

    private sealed class EndpointState
    {
        public HashSet<Type> MappedViews { get; } = [];
        public bool CssMapped { get; set; }
        public NativeUIDocumentOptions DocumentOptions { get; } = new();
    }
}
