using NativeUI.Core;
using NativeUI.Media;
using NativeUI.Media.Animation;
using NativeUI.Styling;

namespace NativeUI.Css;

/// <summary>
/// Implements <see cref="IStyleResolver"/> using compiled <see cref="CssStyleSheet"/> instances from <see cref="CssStyleRegistry"/>.
/// Evaluates <c>:root</c> variables and <c>@media (prefers-color-scheme)</c> rules for the effective <see cref="Theme"/>.
/// </summary>
public sealed class CssStyleResolver : IStyleResolver
{
    /// <summary>
    /// Gets the shared stateless <see cref="CssStyleResolver"/> instance.
    /// </summary>
    public static CssStyleResolver Instance { get; } = new();

    /// <inheritdoc />
    public ComputedStyle ResolveStyle(IUIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        CssStyleSheet? sheet = ResolveSheet(element.StyleSheetId);
        ComputedStyle computed;
        if (sheet is not null)
        {
            computed = sheet.ComputeStyle(element);
        }
        else
        {
            computed = ComputedStyle.CreateInitial(element);
        }

        if (element.Class is CompiledStyleClass compiled)
        {
            IReadOnlyList<string> compiledClasses = compiled.CompiledNames;
            for (int i = 0; i < compiledClasses.Count; i++)
            {
                if (StyleSheetRegistry.TryGetByClass(compiledClasses[i], out StyleSheet? compiledSheet))
                {
                    computed = compiledSheet.ApplyTo(element, computed);
                }
            }
        }

        return computed;
    }

    /// <inheritdoc />
    public SelectionStyle ResolveSelectionStyle(IUIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        CssStyleSheet? sheet = ResolveSheet(element.StyleSheetId);
        return sheet?.ComputeSelectionStyle(element) ?? element.Parent?.SelectionStyle ?? SelectionStyle.Default;
    }

    /// <inheritdoc />
    public Color? ResolveColor(ThemeValue<Color> colorValue, IUIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        CssStyleSheet? sheet = ResolveSheet(element.StyleSheetId);
        if (sheet is not null)
        {
            CssColorSchemeCondition scheme = ToColorSchemeCondition(Application.Current.CurrentTheme);
            CssVariables variables = sheet.CreateScopedVariables(element, scheme);
            return variables.ResolveColor(colorValue);
        }

        return colorValue.HasValue ? colorValue.Value : null;
    }

    /// <inheritdoc />
    public IReadOnlyList<AnimationKeyframe>? ResolveKeyframes(string name, IUIElement element)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(element);

        CssStyleSheet? sheet = ResolveSheet(element.StyleSheetId);
        if (sheet is null)
        {
            return null;
        }

        return sheet.ResolveKeyframes(name, element);
    }

    private static CssColorSchemeCondition ToColorSchemeCondition(Theme theme)
    {
        return theme == Theme.Dark
            ? CssColorSchemeCondition.Dark
            : CssColorSchemeCondition.Light;
    }

    private static CssStyleSheet? ResolveSheet(string? scopeName)
    {
        if (!string.IsNullOrWhiteSpace(scopeName) && CssStyleRegistry.TryGet(scopeName, out CssStyleSheet? matched))
        {
            return matched;
        }

        foreach (CssStyleSheet candidate in CssStyleRegistry.GetAll())
        {
            return candidate;
        }

        return null;
    }
}
