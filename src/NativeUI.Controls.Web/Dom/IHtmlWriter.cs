namespace NativeUI.Controls.Web;

/// <summary>
/// Receives HTML attributes and inline CSS properties for an element.
/// </summary>
internal interface IHtmlWriter
{
    void SetAttribute(string name, string? value);

    void SetStyleProperty(string propertyName, string? value);
}
