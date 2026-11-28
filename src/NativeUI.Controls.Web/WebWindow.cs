using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Controls;
using NativeUI.Core;
using NativeUI.Layout;

namespace NativeUI.Controls.Web;

/// <summary>
/// Hosts a secondary <see cref="IView"/> in a browser popup window opened via <c>window.open</c>.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebWindow : IWindow
{
    private readonly JSObject _windowHandle;
    private readonly HtmlDomRoot? _domRoot;
    private string _title;
    private bool _closed;

    public WebWindow(IView content, string title, Size size)
    {
        ArgumentNullException.ThrowIfNull(content);
        Content = content;
        _title = title ?? string.Empty;

        _windowHandle = DomInterop.OpenWindow(_title, size.Width, size.Height, OnPopupClosed)
            ?? throw new InvalidOperationException("The browser blocked opening a new window.");

        JSObject container = DomInterop.GetWindowContainer(_windowHandle)
            ?? throw new InvalidOperationException("The opened window container is not available.");

        if (content is UIElement root)
        {
            _domRoot = new HtmlDomRoot();
            _domRoot.Mount(root, container);
        }
    }

    public string Title
    {
        get => _title;
        set
        {
            _title = value ?? string.Empty;
            if (!_closed)
            {
                DomInterop.SetWindowTitle(_windowHandle, _title);
            }
        }
    }

    public IView? Content { get; }

    public event EventHandler? Closed;

    public void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _domRoot?.Dispose();
        DomInterop.CloseWindow(_windowHandle);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    private void OnPopupClosed()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _domRoot?.Dispose();
        Closed?.Invoke(this, EventArgs.Empty);
    }
}
