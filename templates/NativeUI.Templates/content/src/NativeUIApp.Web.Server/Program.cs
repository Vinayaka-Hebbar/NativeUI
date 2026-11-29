using NativeUI.Controls.Web.Server;
using NativeUIApp;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();

app.MapStaticAssets();
app.MapView<MainView>(() => new MainView());
app.MapViews();

app.Run();
