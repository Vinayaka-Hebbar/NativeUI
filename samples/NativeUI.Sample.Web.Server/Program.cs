using NativeUI.Controls.Web.Server;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();

app.MapStaticAssets();
app.MapViews();

app.Run();
