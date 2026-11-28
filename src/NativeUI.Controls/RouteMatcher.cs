namespace NativeUI.Controls;

/// <summary>
/// Splits request paths into normalized segments for compile-time generated route matching.
/// </summary>
public static class RouteMatcher
{
    /// <summary>
    /// Splits <paramref name="path"/> into unescaped-ready URL segments, ignoring any query string.
    /// </summary>
    public static string[] SplitPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        int query = path.IndexOf('?');
        if (query >= 0)
        {
            path = path.Substring(0, query);
        }

        return path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    }
}
