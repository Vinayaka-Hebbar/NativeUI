using NativeUI.Layout;

namespace NativeUI.Css;

/// <summary>
/// Represents a compiled CSS <c>justify-content</c> value.
/// </summary>
/// <param name="Justify">The resolved main-axis <see cref="JustifyContent"/> distribution.</param>
public sealed record CssJustifyContentValue(JustifyContent Justify) : CssValue;
