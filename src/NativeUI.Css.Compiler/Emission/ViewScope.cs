namespace NativeUI.Css.Compiler;

/// <summary>
/// Creates the scope that identifies the elements of one view type on Web. The CSS compiler writes it into the browser
/// CSS of the view's stylesheet, and the server views generator writes it on the root element of the prerendered view.
/// </summary>
/// <remarks>
/// This file is compiled into <c>NativeUI.Css.Compiler</c> and linked into <c>NativeUI.Web.Compiler</c>, so both produce
/// the same scope for the same view.
/// </remarks>
internal static class ViewScope
{
    /// <summary>
    /// Returns the scope of the view type <paramref name="viewTypeName"/> in the assembly <paramref name="assemblyName"/>:
    /// <c>v</c> followed by the 32-bit FNV-1a hash of both names as eight lowercase hexadecimal digits. The same names
    /// always produce the same scope.
    /// </summary>
    public static string Create(string assemblyName, string viewTypeName)
    {
        uint hash = 2166136261;
        foreach (char character in assemblyName + "/" + viewTypeName)
        {
            hash = unchecked((hash ^ character) * 16777619);
        }

        return "v" + hash.ToString("x8", System.Globalization.CultureInfo.InvariantCulture);
    }
}
