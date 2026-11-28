namespace NativeUI.Controls;

/// <summary>
/// Declares the URL route template for a navigable <see cref="View"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class RouteAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RouteAttribute"/> class with <paramref name="template"/>.
    /// </summary>
    public RouteAttribute(string template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        Template = template;
    }

    /// <summary>
    /// Gets the ASP.NET Core route template for this view.
    /// </summary>
    public string Template { get; }
}
