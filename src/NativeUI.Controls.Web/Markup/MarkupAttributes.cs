namespace NativeUI.Controls.Web;

/// <summary>
/// Specifies the CSS unit appended when formatting a numeric property declaration.
/// </summary>
internal enum CssUnit
{
    None = 0,
    Pixel = 1,
    Percent = 2
}

/// <summary>
/// Declares the HTML tag name and optional default ARIA role for a Web DOM peer.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
internal sealed class HtmlElementAttribute : Attribute
{
    public HtmlElementAttribute(Type elementType, string tagName)
    {
        ElementType = elementType;
        TagName = tagName;
    }

    public Type ElementType { get; }

    public string TagName { get; }

    public string? Role { get; set; }
}

/// <summary>
/// Declares a mapping from a control property to an HTML attribute.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
internal sealed class HtmlAttributeAttribute : Attribute
{
    public HtmlAttributeAttribute(string propertyName, string attributeName)
    {
        PropertyName = propertyName;
        AttributeName = attributeName;
    }

    public string PropertyName { get; }

    public string AttributeName { get; }

    public object? When { get; set; }

    public string? Value { get; set; }

    public Type? Formatter { get; set; }
}

/// <summary>
/// Declares a mapping from a control property to an inline CSS property.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
internal sealed class CssPropertyAttribute : Attribute
{
    public CssPropertyAttribute(string propertyName, string cssName, CssUnit unit = CssUnit.None)
    {
        PropertyName = propertyName;
        CssName = cssName;
        Unit = unit;
    }

    public string PropertyName { get; }

    public string CssName { get; }

    public CssUnit Unit { get; }

    public Type? Formatter { get; set; }
}

/// <summary>
/// Declares a mapping from a control property to an inline CSS custom property.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
internal sealed class CssCustomPropertyAttribute : Attribute
{
    public CssCustomPropertyAttribute(string propertyName, string cssName, CssUnit unit = CssUnit.None)
    {
        PropertyName = propertyName;
        CssName = cssName;
        Unit = unit;
    }

    public string PropertyName { get; }

    public string CssName { get; }

    public CssUnit Unit { get; }

    public Type? Formatter { get; set; }
}
