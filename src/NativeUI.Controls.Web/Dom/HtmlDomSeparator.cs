using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="Separator"/> with a custom element that has the ARIA <c>separator</c> role.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlElement(typeof(Separator), "nui-separator", Role = "separator")]
[HtmlAttribute(nameof(Separator.Orientation), "data-orientation", Formatter = typeof(OrientationFormatter))]
[HtmlAttribute(nameof(Separator.Orientation), "aria-orientation", Formatter = typeof(OrientationFormatter))]
public sealed partial class HtmlDomSeparator : HtmlDomElement
{
    internal HtmlDomSeparator(Separator separator, JSObject? element, string tagName)
        : base(separator, element, tagName)
    {
    }
}
