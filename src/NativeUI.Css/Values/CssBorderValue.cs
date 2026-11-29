namespace NativeUI.Css;

/// <summary>
/// Represents a compiled CSS <c>border</c> shorthand value.
/// </summary>
public sealed record CssBorderValue(bool IsNone, CssValue? Width, CssValue? Color) : CssValue;
