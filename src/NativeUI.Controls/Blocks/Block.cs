using NativeUI.Core;
using NativeUI.Styling;

namespace NativeUI.Controls;

/// <summary>
/// Provides a base class for block-level elements hosted in a <see cref="Document"/> or <see cref="RichTextBlock"/>.
/// </summary>
public abstract class Block : BindableObject
{
    /// <summary>
    /// Identifies the <see cref="Class"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<StyleClass> ClassProperty =
        BindableProperty.Create<Block, StyleClass>(nameof(Class), StyleClass.Empty);

    /// <summary>
    /// Identifies the <see cref="Style"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<Style?> StyleProperty =
        BindableProperty.Create<Block, Style?>(nameof(Style), defaultValue: null);

    /// <summary>
    /// Gets or sets the CSS class names applied to the rendered element.
    /// </summary>
    public StyleClass Class
    {
        get => GetValue(ClassProperty);
        set => SetValue(ClassProperty, value);
    }

    /// <summary>
    /// Gets or sets the inline style applied to the rendered element.
    /// </summary>
    public Style? Style
    {
        get => GetValue(StyleProperty);
        set => SetValue(StyleProperty, value);
    }

    internal abstract UIElement CreateElement(ISyntaxGrammar? defaultGrammar = null);
}
