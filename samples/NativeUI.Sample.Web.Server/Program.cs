using Microsoft.Extensions.Primitives;
using NativeUI.Controls.Web.Server;
using NativeUI.Core;
using NativeUI.Sample;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();

app.MapGet("/_nativeui/styles.css", async (HttpContext context) =>
{
    context.Response.ContentType = "text/css; charset=utf-8";
    HtmlRenderer.RenderStyleSheet(context.Response.BodyWriter);
    await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
});

app.MapGet("/", async (HttpContext context) =>
{
    GalleryViewModel viewModel = new();
    if (context.Request.Query.TryGetValue("page", out StringValues pageQuery) &&
        pageQuery.ToString() is { Length: > 0 } pageName)
    {
        foreach (NavigationItemViewModel item in viewModel.NavigationItems)
        {
            if (string.Equals(item.Tag, pageName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(item.Name, pageName, StringComparison.OrdinalIgnoreCase))
            {
                viewModel.SelectedPage = item;
                break;
            }
        }
    }

    using GalleryView view = new()
    {
        DataContext = viewModel
    };

    Theme? theme = null;
    if (context.Request.Query.TryGetValue("theme", out StringValues themeQuery))
    {
        string value = themeQuery.ToString();
        if (string.Equals(value, "dark", StringComparison.OrdinalIgnoreCase))
        {
            theme = Theme.Dark;
        }
        else if (string.Equals(value, "light", StringComparison.OrdinalIgnoreCase))
        {
            theme = Theme.Light;
        }
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    HtmlRenderer.RenderDocument(
        view,
        context.Response.BodyWriter,
        new HtmlDocumentOptions { Title = "NativeUI SSR Sample", Theme = theme });
    await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
});

app.Run();
