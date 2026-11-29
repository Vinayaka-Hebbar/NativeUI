using NativeUI.Core;
using NativeUI.Media;
using NativeUI.Styling;

namespace NativeUI.Controls;

/// <summary>
/// Cascades matching rules from ancestor <see cref="View.StyleSheet"/> declarations.
/// </summary>
internal static class ViewStyleResolver
{
    public static ComputedStyle Resolve(IUIElement element, ComputedStyle baseStyle, IStyleResolver? resolver)
    {
        List<(View OwningView, StyleSheet Sheet)>? sheets = null;
        for (IUIElement? current = element; current is not null; current = current.Parent)
        {
            if (current is View { StyleSheet: StyleSheet sheet } view && sheet.HasRules)
            {
                sheets ??= [];
                sheets.Add((view, sheet));
            }
        }

        if (sheets is null)
        {
            return baseStyle;
        }

        sheets.Reverse();

        ComputedStyle computed = baseStyle;
        List<StyleSheet.MatchedStyleRule>? matched = null;
        for (int s = 0; s < sheets.Count; s++)
        {
            (View container, StyleSheet sheet) = sheets[s];
            if (sheet.Rules.Count == 0)
            {
                computed = sheet.ResolveStyle(element);
                continue;
            }

            List<StyleSheet.MatchedStyleRule> sheetMatches = sheet.GetMatchingRules(element, container, s);
            if (sheetMatches.Count > 0)
            {
                if (matched is null)
                {
                    matched = sheetMatches;
                }
                else
                {
                    matched.AddRange(sheetMatches);
                }
            }
        }

        if (matched is null || matched.Count == 0)
        {
            return computed;
        }

        matched.Sort(static (a, b) =>
        {
            int spec = a.Specificity.CompareTo(b.Specificity);
            if (spec != 0)
            {
                return spec;
            }

            int sheet = a.SheetIndex.CompareTo(b.SheetIndex);
            if (sheet != 0)
            {
                return sheet;
            }

            return a.RuleIndex.CompareTo(b.RuleIndex);
        });

        for (int i = 0; i < matched.Count; i++)
        {
            computed = computed.ApplyInline(matched[i].Rule.Style, resolver, element);
        }

        return computed;
    }
}
