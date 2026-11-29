namespace NativeUI.Xaml;

/// <summary>
/// Associates a string member-path property with a compiled selector property populated by the XAML compiler.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MemberPathTargetAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of <see cref="MemberPathTargetAttribute"/>.
    /// </summary>
    public MemberPathTargetAttribute(string selectorProperty, string? templateProperty = null)
    {
        SelectorProperty = selectorProperty;
        TemplateProperty = templateProperty;
    }

    /// <summary>
    /// Gets the name of the selector property that receives the compiled accessor.
    /// </summary>
    public string SelectorProperty { get; }

    /// <summary>
    /// Gets the optional property element name whose <c>DataTemplate</c> supplies the item type.
    /// </summary>
    public string? TemplateProperty { get; }
}
