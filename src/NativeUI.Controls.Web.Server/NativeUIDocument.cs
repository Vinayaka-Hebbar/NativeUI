using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Configures stylesheet and script URLs written by <see cref="NativeUIDocument"/>.
/// </summary>
public sealed class NativeUIDocumentOptions
{
    /// <summary>
    /// Gets or sets the stylesheet URL linked in <c>&lt;head&gt;</c>. Defaults to <c>/_nativeui/nativeui.css</c>.
    /// </summary>
    public string StyleSheetHref { get; set; } = "/_nativeui/nativeui.css";

    /// <summary>
    /// Gets or sets the WebAssembly boot module URL written at the end of <c>&lt;body&gt;</c>. Defaults to
    /// <c>/_content/NativeUI.Controls.Web/nativeui.js</c>.
    /// </summary>
    public string ScriptHref { get; set; } = "/_content/NativeUI.Controls.Web/nativeui.js";
}

/// <summary>
/// Writes a complete HTML5 prerendered document for an <see cref="IPage"/>, including its serialized state and
/// WebAssembly boot script.
/// </summary>
public static class NativeUIDocument
{
    /// <summary>
    /// Writes the HTML5 prerendered document for <paramref name="page"/> to <paramref name="context"/>.
    /// </summary>
    public static async Task WriteAsync(HttpContext context, IPage page, NativeUIDocumentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(page);

        NativeUIDocumentOptions resolved = options ?? new NativeUIDocumentOptions();

        using StringWriter bodyWriter = new();
        page.Render(bodyWriter);

        using MemoryStream stateStream = new();
        using (Utf8JsonWriter jsonWriter = new(stateStream))
        {
            page.WriteState(jsonWriter);
            jsonWriter.Flush();
        }

        string stateJson = Encoding.UTF8.GetString(stateStream.GetBuffer(), 0, (int)stateStream.Length);

        StringBuilder html = new();
        html.Append("<!doctype html><html><head><meta charset=\"utf-8\">");
        if (!string.IsNullOrEmpty(page.Title))
        {
            html.Append("<title>").Append(WebUtility.HtmlEncode(page.Title)).Append("</title>");
        }

        html.Append("<link rel=\"stylesheet\" href=\"").Append(WebUtility.HtmlEncode(resolved.StyleSheetHref)).Append("\">");
        html.Append("</head><body><native-ui>");
        html.Append(bodyWriter);
        html.Append("</native-ui><script>(function(){var e=document.querySelector('native-ui');if(e&&!e.hasAttribute('data-theme')){e.setAttribute('data-theme',matchMedia('(prefers-color-scheme:dark)').matches?'dark':'light');}})();</script><script type=\"application/json\" id=\"nativeui-state\">");
        html.Append(stateJson);
        html.Append("</script><script type=\"module\" src=\"").Append(WebUtility.HtmlEncode(resolved.ScriptHref)).Append("\"></script></body></html>");

        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(html.ToString(), Encoding.UTF8, context.RequestAborted).ConfigureAwait(false);
    }
}
