using System.Collections.Immutable;
using System.Collections.ObjectModel;
using NativeUI.Core;
using NativeUI.Media;
using NativeUI.Media.Animation;

namespace NativeUI.Styling;

/// <summary>
/// Builds a <see cref="StyleSelector"/> from strongly typed element types, classes, states, and descendants.
/// </summary>
public sealed class SelectorBuilder
{
    private readonly List<CompoundSelector> _ancestors = [];
    private Type? _type;
    private ImmutableArray<string>.Builder _classes = ImmutableArray.CreateBuilder<string>();
    private ElementStates _states;
    private string? _partName;
    private ElementStates _partStates;

    internal SelectorBuilder()
    {
    }

    /// <summary>
    /// Requires the element to be or derive from <typeparamref name="TElement"/>.
    /// </summary>
    public SelectorBuilder Type<TElement>()
        where TElement : IUIElement
    {
        _type = typeof(TElement);
        return this;
    }

    /// <summary>
    /// Requires the element to have the class <paramref name="name"/>.
    /// </summary>
    public SelectorBuilder Class(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _classes.Add(name);
        return this;
    }

    /// <summary>
    /// Requires the pointer to be over the element or one of its descendants.
    /// </summary>
    public SelectorBuilder Hover()
    {
        _states |= ElementStates.Hover;
        return this;
    }

    /// <summary>
    /// Requires the element to be in a pressed/active state.
    /// </summary>
    public SelectorBuilder Pressed()
    {
        _states |= ElementStates.Pressed;
        return this;
    }

    /// <summary>
    /// Requires the element to be disabled.
    /// </summary>
    public SelectorBuilder Disabled()
    {
        _states |= ElementStates.Disabled;
        return this;
    }

    /// <summary>
    /// Requires the element to have keyboard/input focus.
    /// </summary>
    public SelectorBuilder Focus()
    {
        _states |= ElementStates.Focus;
        return this;
    }

    /// <summary>
    /// Requires the element to have all of the specified <paramref name="states"/>.
    /// </summary>
    public SelectorBuilder State(ElementStates states)
    {
        _states |= states;
        return this;
    }

    /// <summary>
    /// Makes the selector match the template part named <paramref name="name"/> of the element described so far, while the
    /// part has <paramref name="states"/>.
    /// </summary>
    public SelectorBuilder Part(string name, ElementStates states = ElementStates.None)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _partName = name;
        _partStates = states;
        return this;
    }

    /// <summary>
    /// Makes the selector match a descendant described by <paramref name="descendant"/> of the element described so far.
    /// </summary>
    /// <exception cref="InvalidOperationException">The selector already selects a template part.</exception>
    public SelectorBuilder Descendant(Func<SelectorBuilder, SelectorBuilder> descendant)
    {
        ArgumentNullException.ThrowIfNull(descendant);
        if (_partName is not null)
        {
            throw new InvalidOperationException("A template part cannot have descendants in a selector.");
        }

        StyleSelector selector = descendant(new SelectorBuilder()).Build();
        _ancestors.Add(CreateCompound());
        _ancestors.AddRange(selector.Ancestors);
        _type = selector.Subject.ClrType;
        _classes = selector.Subject.Classes.ToBuilder();
        _states = selector.Subject.RequiredStates;
        _partName = selector.PartName;
        _partStates = selector.PartStates;
        return this;
    }

    internal StyleSelector Build()
    {
        return new StyleSelector(CreateCompound(), [.. _ancestors], partName: _partName, partStates: _partStates);
    }

    private CompoundSelector CreateCompound()
    {
        return new CompoundSelector(null, _classes.ToImmutable(), _states, clrType: _type);
    }
}

/// <summary>
/// Completes a <see cref="StyleRule"/> by assigning the style applied to its selector's matches.
/// </summary>
public sealed class StyleRuleBuilder
{
    private readonly StyleSelector _target;

    internal StyleRuleBuilder(StyleSelector target)
    {
        _target = target;
    }

    /// <summary>
    /// Creates the rule that applies <paramref name="style"/> to elements matching the selector.
    /// </summary>
    public StyleRule Style(IStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        return new StyleRule(_target, style);
    }
}

/// <summary>
/// Represents one rule of a <see cref="StyleSheet"/>: a selector and the values applied to its matches.
/// </summary>
public sealed class StyleRule
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StyleRule"/> class from a compiled selector.
    /// </summary>
    public StyleRule(StyleSelector target, IStyle style)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(style);

        Target = target;
        Style = style;
    }

    /// <summary>
    /// Gets the selector that determines which elements this rule matches.
    /// </summary>
    public StyleSelector Target { get; }

    /// <summary>
    /// Gets the values applied to matching elements. Null values leave lower-priority values in effect.
    /// </summary>
    public IStyle Style { get; }

    /// <summary>
    /// Starts a rule from a strongly typed selector.
    /// </summary>
    public static StyleRuleBuilder Selector(Func<SelectorBuilder, SelectorBuilder> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return new StyleRuleBuilder(selector(new SelectorBuilder()).Build());
    }

    /// <summary>
    /// Starts a rule from a selector string such as <c>"text.title:hover"</c>.
    /// </summary>
    /// <param name="selectorText">The space-separated selector string.</param>
    public static StyleRuleBuilder Selector(string selectorText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selectorText);
        return new StyleRuleBuilder(StyleSelector.Parse(selectorText));
    }
}

/// <summary>
/// Resolves styles from rules defined in C#, without CSS. Matching rules apply by ascending specificity and then
/// rule order, followed by the element's inline style. Assign it to an element's or window's <c>StyleResolver</c>;
/// changes to <see cref="Rules"/> or to a rule's style apply the next time affected elements recompute their styles.
/// </summary>
public class StyleSheet : IStyleResolver
{
    private readonly RuleCollection _rules = [];
    private int _indexedVersion = -1;
    private Dictionary<string, List<IndexedRule>>? _partBuckets;
    private Dictionary<string, List<IndexedRule>>? _classBuckets;
    private Dictionary<string, List<IndexedRule>>? _typeBuckets;
    private List<IndexedRule>? _universalRules;

    /// <summary>
    /// Gets the rules in this stylesheet.
    /// </summary>
    public IList<StyleRule> Rules => _rules;

    /// <summary>Gets whether this stylesheet contains rules, including rules stored by derived implementations.</summary>
    public virtual bool HasRules => _rules.Count > 0;

    /// <inheritdoc />
    public virtual ComputedStyle ResolveStyle(IUIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        ComputedStyle computed = ComputedStyle.CreateInitial(element);
        if (_rules.Count == 0)
        {
            return computed;
        }

        return ApplyMatchedRules(element, computed);
    }

    /// <summary>
    /// Applies any rules in this stylesheet that match <paramref name="element"/> onto <paramref name="computed"/>.
    /// </summary>
    public ComputedStyle ApplyTo(IUIElement element, ComputedStyle computed)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (_rules.Count == 0)
        {
            return computed;
        }

        return ApplyMatchedRules(element, computed);
    }

    private ComputedStyle ApplyMatchedRules(IUIElement element, ComputedStyle computed)
    {
        List<MatchedStyleRule> matched = GetMatchingRules(element);
        if (matched.Count == 0)
        {
            return computed;
        }

        matched.Sort(static (a, b) =>
        {
            int specificity = a.Specificity.CompareTo(b.Specificity);
            return specificity != 0 ? specificity : a.RuleIndex.CompareTo(b.RuleIndex);
        });

        for (int i = 0; i < matched.Count; i++)
        {
            computed = computed.ApplyInline(matched[i].Rule.Style);
        }

        return computed;
    }

    internal List<MatchedStyleRule> GetMatchingRules(IUIElement element, IUIElement? container = null, int sheetIndex = 0)
    {
        EnsureIndex();
        List<MatchedStyleRule> matched = [];

        if (_partBuckets is not null &&
            element.PartName is string partName &&
            _partBuckets.TryGetValue(partName, out List<IndexedRule>? partRules))
        {
            MatchBucket(partRules, element, container, sheetIndex, matched);
        }

        if (_classBuckets is not null)
        {
            IReadOnlyList<string> classes = element.Classes;
            for (int i = 0; i < classes.Count; i++)
            {
                if (_classBuckets.TryGetValue(classes[i], out List<IndexedRule>? classRules))
                {
                    MatchBucket(classRules, element, container, sheetIndex, matched);
                }
            }
        }

        if (_typeBuckets is not null &&
            _typeBuckets.TryGetValue(element.TagName, out List<IndexedRule>? typeRules))
        {
            MatchBucket(typeRules, element, container, sheetIndex, matched);
        }

        if (_universalRules is not null)
        {
            MatchBucket(_universalRules, element, container, sheetIndex, matched);
        }

        return matched;
    }

    private static void MatchBucket(
        List<IndexedRule> bucket,
        IUIElement element,
        IUIElement? container,
        int sheetIndex,
        List<MatchedStyleRule> matched)
    {
        for (int i = 0; i < bucket.Count; i++)
        {
            IndexedRule entry = bucket[i];
            if (entry.Rule.Target.Matches(element, container))
            {
                matched.Add(new MatchedStyleRule(entry.Rule, entry.Rule.Target.Specificity, sheetIndex, entry.Index));
            }
        }
    }

    private void EnsureIndex()
    {
        if (_indexedVersion == _rules.Version)
        {
            return;
        }

        _partBuckets?.Clear();
        _classBuckets?.Clear();
        _typeBuckets?.Clear();
        _universalRules?.Clear();

        for (int i = 0; i < _rules.Count; i++)
        {
            StyleRule rule = _rules[i];
            StyleSelector selector = rule.Target;
            IndexedRule entry = new(rule, i);

            if (!selector.IsWhere && selector.PartName is string partName)
            {
                _partBuckets ??= new Dictionary<string, List<IndexedRule>>(StringComparer.Ordinal);
                AddToBucket(_partBuckets, partName, entry);
            }
            else if (!selector.IsWhere && !selector.Subject.Classes.IsDefaultOrEmpty)
            {
                _classBuckets ??= new Dictionary<string, List<IndexedRule>>(StringComparer.Ordinal);
                AddToBucket(_classBuckets, selector.Subject.Classes[0], entry);
            }
            else if (!selector.IsWhere &&
                selector.Subject.ElementType is string elementType &&
                elementType != "*")
            {
                _typeBuckets ??= new Dictionary<string, List<IndexedRule>>(StringComparer.OrdinalIgnoreCase);
                AddToBucket(_typeBuckets, elementType, entry);
            }
            else
            {
                _universalRules ??= [];
                _universalRules.Add(entry);
            }
        }

        _indexedVersion = _rules.Version;
    }

    private static void AddToBucket(Dictionary<string, List<IndexedRule>> buckets, string key, IndexedRule entry)
    {
        if (!buckets.TryGetValue(key, out List<IndexedRule>? list))
        {
            list = [];
            buckets[key] = list;
        }

        list.Add(entry);
    }

    private readonly record struct IndexedRule(StyleRule Rule, int Index);

    internal readonly record struct MatchedStyleRule(StyleRule Rule, SelectorSpecificity Specificity, int SheetIndex, int RuleIndex);

    private sealed class RuleCollection : Collection<StyleRule>
    {
        public int Version { get; private set; }

        protected override void InsertItem(int index, StyleRule item)
        {
            base.InsertItem(index, item);
            Version++;
        }

        protected override void SetItem(int index, StyleRule item)
        {
            base.SetItem(index, item);
            Version++;
        }

        protected override void RemoveItem(int index)
        {
            base.RemoveItem(index);
            Version++;
        }

        protected override void ClearItems()
        {
            base.ClearItems();
            Version++;
        }
    }

    /// <inheritdoc />
    public virtual SelectionStyle ResolveSelectionStyle(IUIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.Parent?.SelectionStyle ?? SelectionStyle.Default;
    }

    /// <inheritdoc />
    public virtual Color? ResolveColor(ThemeValue<Color> colorValue, IUIElement element)
    {
        return colorValue.HasValue ? colorValue.Value : null;
    }

    /// <inheritdoc />
    public virtual IReadOnlyList<AnimationKeyframe>? ResolveKeyframes(string name, IUIElement element)
    {
        return null;
    }
}
