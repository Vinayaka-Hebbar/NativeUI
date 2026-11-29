using NativeUI.Controls.MacOS;
using NativeUIApp;

MainViewModel viewModel = new();
MainView view = new()
{
    DataContext = viewModel
};

using Window window = new()
{
    Title = "NativeUIApp",
    Width = 960,
    Height = 680,
    Content = view
};

MacOSHost host = new();
host.Run(window);
