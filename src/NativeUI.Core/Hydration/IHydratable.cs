using System.Text.Json;

namespace NativeUI.Core;

/// <summary>
/// Applies serialized server hydration state and route values to a view without reflection.
/// </summary>
public interface IHydratable
{
    /// <summary>
    /// Applies JSON state and route values to this view or its <c>DataContext</c>.
    /// </summary>
    void ApplyHydrationState(JsonElement state, IReadOnlyDictionary<string, string>? routeValues);
}
