using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.MacOS;

internal interface INativeTextControl : IDisposable
{
    void Focus();
    void Blur();
    void Place(Rect clip, Rect contentBox, ComputedStyle style, double opacity, double parentHeight);
}
