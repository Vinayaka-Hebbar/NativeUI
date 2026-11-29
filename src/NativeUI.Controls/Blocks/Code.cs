using NativeUI.Core;
using NativeUI.Xaml;

namespace NativeUI.Controls;

/// <summary>
/// Displays a block of source code inside a <see cref="Document"/> or <see cref="RichTextBlock"/>.
/// </summary>
[ContentProperty(nameof(Value))]
public class Code : Block
{
    /// <summary>
    /// Identifies the <see cref="Value"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string> ValueProperty =
        BindableProperty.Create<Code, string>(nameof(Value), defaultValue: string.Empty);

    /// <summary>
    /// Identifies the <see cref="Language"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string?> LanguageProperty =
        BindableProperty.Create<Code, string?>(nameof(Language), defaultValue: null);

    /// <summary>
    /// Identifies the <see cref="Grammar"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<ISyntaxGrammar?> GrammarProperty =
        BindableProperty.Create<Code, ISyntaxGrammar?>(nameof(Grammar), defaultValue: null);

    /// <summary>
    /// Gets or sets the source code text.
    /// </summary>
    public string Value
    {
        get => GetValue(ValueProperty) ?? string.Empty;
        set => SetValue(ValueProperty, value);
    }

    /// <summary>
    /// Gets or sets the language identifier passed to the syntax grammar.
    /// </summary>
    public string? Language
    {
        get => GetValue(LanguageProperty);
        set => SetValue(LanguageProperty, value);
    }

    /// <summary>
    /// Gets or sets the external syntax grammar for this code block.
    /// </summary>
    public ISyntaxGrammar? Grammar
    {
        get => GetValue(GrammarProperty);
        set => SetValue(GrammarProperty, value);
    }

    internal override UIElement CreateElement(ISyntaxGrammar? defaultGrammar = null)
    {
        return new CodeBlock
        {
            Class = Class,
            Style = Style,
            Language = Language,
            Grammar = Grammar ?? defaultGrammar,
            Code = Value
        };
    }
}
