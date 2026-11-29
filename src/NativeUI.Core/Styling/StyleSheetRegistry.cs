using System.Diagnostics.CodeAnalysis;

namespace NativeUI.Styling;

/// <summary>
/// Registers compile-time generated <see cref="StyleSheet"/> instances scoped by owning type and CSS class name.
/// </summary>
public static class StyleSheetRegistry
{
    private static readonly Lock s_gate = new();
    private static readonly Dictionary<Type, List<StyleSheet>> s_byOwner = [];
    private static Dictionary<string, StyleSheet> s_byClass = new(StringComparer.Ordinal);
    private static StyleSheet[] s_snapshot = [];

    /// <summary>
    /// Registers a compiled <see cref="StyleSheet"/> for <typeparamref name="TOwner"/> and <paramref name="className"/>.
    /// </summary>
    public static void Register<TOwner>(string className, StyleSheet sheet)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(className);
        ArgumentNullException.ThrowIfNull(sheet);

        lock (s_gate)
        {
            Dictionary<string, StyleSheet> nextByClass = new(s_byClass, StringComparer.Ordinal)
            {
                [className] = sheet
            };
            s_byClass = nextByClass;

            Type ownerType = typeof(TOwner);
            if (!s_byOwner.TryGetValue(ownerType, out List<StyleSheet>? ownerSheets))
            {
                ownerSheets = [];
                s_byOwner[ownerType] = ownerSheets;
            }

            if (!ownerSheets.Contains(sheet))
            {
                ownerSheets.Add(sheet);
            }

            s_snapshot = [.. nextByClass.Values];
        }
    }

    /// <summary>
    /// Attempts to retrieve the compiled <see cref="StyleSheet"/> registered for <paramref name="className"/>.
    /// </summary>
    public static bool TryGetByClass(string className, [NotNullWhen(true)] out StyleSheet? sheet)
    {
        Dictionary<string, StyleSheet> byClass = s_byClass;
        if (byClass.Count == 0)
        {
            sheet = null;
            return false;
        }

        return byClass.TryGetValue(className, out sheet);
    }

    /// <summary>
    /// Returns a snapshot of all registered compiled <see cref="StyleSheet"/> instances.
    /// </summary>
    public static IReadOnlyList<StyleSheet> GetAll() => s_snapshot;
}
