using NativeUI.Controls.Web.Server;
using NativeUI.Sample;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();

app.MapStaticAssets();
app.MapView<GalleryView>(() => new GalleryView());
app.MapView<DashboardView>(() => new DashboardView
{
    Title = "Q4 Sales Dashboard",
    Heading = "Q4 Sales Dashboard",
    Points =
    [
        new SalesPoint { Month = "Oct", Total = "$42,000" },
        new SalesPoint { Month = "Nov", Total = "$58,400" },
        new SalesPoint { Month = "Dec", Total = "$71,900" }
    ]
});
app.MapViews();

app.Run();
