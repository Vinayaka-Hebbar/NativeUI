using NativeUI.Controls.Web.Server;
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
    using GalleryView view = new()
    {
        DataContext = viewModel
    };

    context.Response.ContentType = "text/html; charset=utf-8";
    HtmlRenderer.RenderDocument(view, context.Response.BodyWriter, new HtmlDocumentOptions { Title = "NativeUI SSR Sample" });
    await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
});

app.Run();
