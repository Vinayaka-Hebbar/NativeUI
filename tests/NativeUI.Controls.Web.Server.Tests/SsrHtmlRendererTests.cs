using System.IO;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using NativeUI.Controls.Web.Server;
using NativeUI.Tests;

return TestRunner.RunSuite("NativeUI.Controls.Web.Server.Tests",
[
    ("NativeUIDocument writes HTML5 shell, title, view markup, serialized state, and module script", DocumentWritesMarkupAndState)
]);

static void DocumentWritesMarkupAndState()
{
    DefaultHttpContext context = new();
    using MemoryStream body = new();
    context.Response.Body = body;

    TestPrerenderView view = new() { Title = "Dashboard <Q4>", Heading = "Sales <Q4>" };
    NativeUIDocument.WriteAsync(context, view).GetAwaiter().GetResult();

    body.Position = 0;
    using StreamReader reader = new(body);
    string html = reader.ReadToEnd();

    Assert.True(html.Contains("<!doctype html>", StringComparison.Ordinal));
    Assert.True(html.Contains("<title>Dashboard &lt;Q4&gt;</title>", StringComparison.Ordinal));
    Assert.True(html.Contains("<link rel=\"stylesheet\" href=\"/_nativeui/nativeui.css\">", StringComparison.Ordinal));
    Assert.True(html.Contains("<native-ui><nui-view>Sales &lt;Q4&gt;</nui-view></native-ui>", StringComparison.Ordinal));
    Assert.True(html.Contains("<script type=\"application/json\" id=\"nativeui-state\">{\"Heading\":\"Sales \\u003CQ4\\u003E\"}</script>", StringComparison.Ordinal));
    Assert.True(html.Contains("<script type=\"module\" src=\"/_content/NativeUI.Controls.Web/nativeui.js\"></script>", StringComparison.Ordinal));
}

file sealed class TestPrerenderView : IPage
{
    public string? Title { get; set; }
    public string? Heading { get; set; }

    public void Render(TextWriter writer)
    {
        writer.Write("<nui-view>");
        if (Heading is not null)
        {
            writer.Write(System.Net.WebUtility.HtmlEncode(Heading));
        }

        writer.Write("</nui-view>");
    }

    public void WriteState(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        if (Heading is not null)
        {
            writer.WriteString("Heading", Heading);
        }

        writer.WriteEndObject();
    }
}
