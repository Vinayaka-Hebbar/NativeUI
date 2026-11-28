using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Maps NativeUI SSR and interactive WebSocket endpoints onto an ASP.NET Core application.
/// </summary>
public static class NativeUIEndpointRouteBuilderExtensions
{
    private const string DefaultStyleSheetHref = "/_nativeui/styles.css";
    private const string DefaultScriptHref = "/_content/NativeUI.Controls.Web.Server/nativeui-server.js";

    /// <summary>
    /// Maps the NativeUI SSR document route, compiled stylesheet, static client script, and interactive WebSocket endpoint.
    /// </summary>
    public static IEndpointRouteBuilder MapNativeUI(
        this WebApplication app,
        Func<HttpContext, UIElement> createRoot,
        string pattern = "/",
        HtmlDocumentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(createRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        app.UseWebSockets();
        app.MapStaticAssets();

        string styleSheetHref = ResolveHref(options?.StyleSheetHref, DefaultStyleSheetHref);
        string scriptHref = ResolveHref(options?.ScriptHref, DefaultScriptHref);

        app.MapGet(styleSheetHref, async (HttpContext context) =>
        {
            context.Response.ContentType = "text/css; charset=utf-8";
            HtmlRenderer.RenderStyleSheet(context.Response.BodyWriter);
            await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
        });

        app.MapGet(pattern, async (HttpContext context) =>
        {
            using UIElement root = createRoot(context);
            HtmlDocumentOptions renderOptions = new()
            {
                Title = options?.Title,
                Theme = options?.Theme,
                StyleSheetHref = styleSheetHref,
                ScriptHref = scriptHref
            };

            context.Response.ContentType = "text/html; charset=utf-8";
            HtmlRenderer.RenderDocument(root, context.Response.BodyWriter, renderOptions);
            await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
        });

        app.Map("/_nativeui/ws", async (HttpContext context) =>
        {
            await RunWebSocketSessionAsync(context, createRoot, app.Lifetime.ApplicationStopping);
        });

        return app;
    }

    private static string ResolveHref(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        return value;
    }

    private static async Task RunWebSocketSessionAsync(
        HttpContext context,
        Func<HttpContext, UIElement> createRoot,
        CancellationToken appStopping)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, appStopping);
        CancellationToken token = linked.Token;

        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
        using UIElement root = createRoot(context);
        using ServerPresentationSource source = new(root);

        try
        {
            ReadOnlyMemory<byte> initialBatch = source.TakePendingBatch();
            if (!initialBatch.IsEmpty)
            {
                await socket.SendAsync(initialBatch, WebSocketMessageType.Text, true, token);
            }

            byte[] buffer = new byte[4096];
            while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, token);
                    break;
                }

                if (result.MessageType == WebSocketMessageType.Text && result.Count > 0)
                {
                    source.DispatchClientEvent(buffer.AsSpan(0, result.Count));
                    ReadOnlyMemory<byte> batch = source.TakePendingBatch();
                    if (!batch.IsEmpty)
                    {
                        await socket.SendAsync(batch, WebSocketMessageType.Text, true, token);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
    }
}
