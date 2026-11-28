namespace NativeUI.Css;

/// <summary>
/// Records a compiled CSS stylesheet's identifier and source file path at the assembly level.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class CssStyleSheetAttribute(string id, string filePath) : Attribute
{
    /// <summary>
    /// Gets the stylesheet identifier.
    /// </summary>
    public string Id { get; } = id;

    /// <summary>
    /// Gets the source CSS file path.
    /// </summary>
    public string FilePath { get; } = filePath;
}
