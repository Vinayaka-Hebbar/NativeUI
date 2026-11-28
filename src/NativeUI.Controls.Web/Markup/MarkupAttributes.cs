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
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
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

    public bool IsVoid { get; set; }
}

/// <summary>
/// Declares the property on a control that supplies its HTML text content.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
internal sealed class HtmlContentAttribute : Attribute
{
    public HtmlContentAttribute(string propertyName)
    {
        PropertyName = propertyName;
    }

    public string PropertyName { get; }
}

/// <summary>
/// Declares the items source and item template properties on a templated items control.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
internal sealed class HtmlItemsSourceAttribute : Attribute
{
    public HtmlItemsSourceAttribute(string itemsPropertyName, string templatePropertyName)
    {
        ItemsPropertyName = itemsPropertyName;
        TemplatePropertyName = templatePropertyName;
    }

    public string ItemsPropertyName { get; }

    public string TemplatePropertyName { get; }

    public string? LoadingTemplatePropertyName { get; set; }

    public string? ItemContainerTag { get; set; }

    public string? ItemContainerRole { get; set; }

    public string? ItemContainerPart { get; set; }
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
