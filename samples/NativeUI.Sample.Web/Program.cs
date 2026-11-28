using NativeUI.Controls;
using NativeUI.Controls.Web;
using NativeUI.Sample;

WebHost.MapViews(NativeUIRoutes.Entries);
WebHost.MapView("/", static () => new GalleryView { DataContext = new GalleryViewModel() });

await WebHost.HydrateAsync();
