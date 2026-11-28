using Microsoft.Extensions.Primitives;
using NativeUI.Controls;
using NativeUI.Controls.Web.Server;
using NativeUI.Sample;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();

app.MapNativeUI(
    CreateRoot,
    options: new HtmlDocumentOptions { Title = "NativeUI SSR Sample" });

app.Run();

static UIElement CreateRoot(HttpContext context)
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

    return new GalleryView { DataContext = viewModel };
}
