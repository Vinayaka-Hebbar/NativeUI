using NativeUI.Controls.Web;
using NativeUIApp;

WebHost.MapView("/", static () => new MainView { DataContext = new MainViewModel() });

await WebHost.HydrateAsync();
