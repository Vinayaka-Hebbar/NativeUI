using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Maps NativeUI SSR and interactive WebSocket endpoints onto an ASP.NET Core application.
/// </summary>
public static class NativeUIEndpointRouteBuilderExtensions
{
    private const string DefaultStyleSheetHref = "/_nativeui/styles.css";
    private const string DefaultScriptHref = "/_content/NativeUI.Controls.Web.Server/nativeui-server.js";

    private static readonly byte[] SessionExpiredPayload = "[3]"u8.ToArray();

    /// <summary>
    /// Maps the NativeUI SSR document route, compiled stylesheet, static client script, and interactive WebSocket endpoint.
    /// </summary>
    public static IEndpointRouteBuilder MapNativeUI(
        this WebApplication app,
        Func<HttpContext, UIElement> createRoot,
        string pattern = "/",
        HtmlDocumentOptions? options = null,
        ServerSessionOptions? sessionOptions = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(createRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        app.UseWebSockets();
        app.MapStaticAssets();

        ServerSessionOptions resolvedOptions = sessionOptions ?? new ServerSessionOptions();
        ServerSessionStore sessionStore = new(resolvedOptions);
        app.Lifetime.ApplicationStopping.Register(() => _ = sessionStore.DisposeAsync());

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
                ScriptHref = scriptHref,
                SessionId = Guid.NewGuid().ToString("N")
            };

            context.Response.ContentType = "text/html; charset=utf-8";
            HtmlRenderer.RenderDocument(root, context.Response.BodyWriter, renderOptions);
            await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
        });

        app.Map("/_nativeui/ws", async (HttpContext context) =>
        {
            await RunWebSocketSessionAsync(
                context,
                createRoot,
                sessionStore,
                resolvedOptions,
                app.Lifetime.ApplicationStopping);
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
        ServerSessionStore sessionStore,
        ServerSessionOptions options,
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

        string? sessionId = context.Request.Query.TryGetValue("sessionId", out StringValues idValues)
            ? idValues.ToString()
            : null;
        long lastBatchId = context.Request.Query.TryGetValue("lastBatchId", out StringValues batchValues) &&
            long.TryParse(batchValues.ToString(), out long parsedBatchId)
            ? parsedBatchId
            : 0;

        ServerSession? session;
        if (!sessionStore.TryTake(sessionId, out session))
        {
            if (lastBatchId > 0)
            {
                try
                {
                    await socket.SendAsync(SessionExpiredPayload, WebSocketMessageType.Text, true, token);
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Session expired.", token);
                }
                catch (OperationCanceledException)
                {
                }
                catch (WebSocketException)
                {
                }

                return;
            }

            string resolvedId = string.IsNullOrWhiteSpace(sessionId) ? Guid.NewGuid().ToString("N") : sessionId;
            session = new ServerSession(resolvedId, createRoot(context), options);
        }

        try
        {
            await session.RunConnectionAsync(socket, lastBatchId, token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            if (appStopping.IsCancellationRequested || socket.CloseStatus == WebSocketCloseStatus.NormalClosure)
            {
                await session.DisposeAsync();
            }
            else
            {
                sessionStore.Park(session);
            }
        }
    }
}
