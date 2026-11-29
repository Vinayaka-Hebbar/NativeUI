using NativeUI.Controls.Web;
using NativeUIApp;

WebHost.MapViews(NativeUIRoutes.Entries);
WebHost.MapView("/", static () => new MainView { DataContext = new MainViewModel() });

await WebHost.HydrateAsync();
