namespace NativeUI.Css;

/// <summary>
/// Represents a compiled CSS <c>outline</c> or <c>outline-style</c> value.
/// </summary>
/// <param name="IsNone">Whether the outline is suppressed.</param>
/// <param name="Width">The outline width, or <see langword="null"/> when unspecified.</param>
/// <param name="Color">The outline color, or <see langword="null"/> when unspecified.</param>
public sealed record CssOutlineValue(bool IsNone, CssValue? Width, CssValue? Color) : CssValue;
