using System.Reflection;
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
    /// Maps <typeparamref name="TView"/> at its <c>RouteTemplate</c> using <paramref name="handler"/> to populate view state.
    /// </summary>
    public static RouteHandlerBuilder MapView<TView>(this IEndpointRouteBuilder endpoints, Delegate handler)
        where TView : class, IPage
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(handler);

        string template = GetRouteTemplate(typeof(TView))
            ?? throw new InvalidOperationException($"View '{typeof(TView).FullName}' does not define a RouteTemplate constant.");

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
    /// Maps every routed <see cref="IPage"/> in <paramref name="viewsAssembly"/> (or loaded <c>.Views</c> assemblies)
    /// that was not already mapped by <see cref="MapView{TView}"/>.
    /// </summary>
    public static IEndpointRouteBuilder MapViews(this IEndpointRouteBuilder endpoints, Assembly? viewsAssembly = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        EndpointState state = GetState(endpoints);
        EnsureCssEndpoint(endpoints, state);

        IEnumerable<Assembly> assemblies = viewsAssembly is not null
            ? [viewsAssembly]
            : DiscoverViewsAssemblies();

        foreach (Assembly assembly in assemblies)
        {
            foreach (Type type in assembly.GetExportedTypes())
            {
                if (type.IsAbstract || !typeof(IPage).IsAssignableFrom(type) || state.MappedViews.Contains(type))
                {
                    continue;
                }

                string? template = GetRouteTemplate(type);
                if (template is null)
                {
                    continue;
                }

                state.MappedViews.Add(type);
                endpoints.MapGet(template, async (HttpContext context) =>
                {
                    IPage page = Activator.CreateInstance(type) as IPage
                        ?? throw new InvalidOperationException($"Failed to create page '{type.FullName}'.");
                    await NativeUIDocument.WriteAsync(context, page, state.DocumentOptions).ConfigureAwait(false);
                });
            }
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

    private static string? GetRouteTemplate(Type viewType)
    {
        FieldInfo? field = viewType.GetField("RouteTemplate", BindingFlags.Public | BindingFlags.Static);
        return field?.IsLiteral == true ? field.GetRawConstantValue() as string : null;
    }

    private static IEnumerable<Assembly> DiscoverViewsAssemblies()
    {
        List<Assembly> result = [];
        Assembly? entry = Assembly.GetEntryAssembly();
        if (entry is not null)
        {
            foreach (AssemblyName name in entry.GetReferencedAssemblies())
            {
                if (name.Name is not null && name.Name.EndsWith(".Views", StringComparison.Ordinal))
                {
                    result.Add(Assembly.Load(name));
                }
            }
        }

        return result;
    }

    private sealed class EndpointState
    {
        public HashSet<Type> MappedViews { get; } = [];
        public bool CssMapped { get; set; }
        public NativeUIDocumentOptions DocumentOptions { get; } = new();
    }
}
