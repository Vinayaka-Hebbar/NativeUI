using NativeUI.Core;
using NativeUI.Xaml;

namespace NativeUI.Controls;

/// <summary>
/// Hosts an arbitrary <see cref="UIElement"/> as a block inside a <see cref="Document"/> or <see cref="RichTextBlock"/>.
/// </summary>
[ContentProperty(nameof(Child))]
public class BlockUIContainer : Block
{
    /// <summary>
    /// Identifies the <see cref="Child"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<UIElement?> ChildProperty =
        BindableProperty.Create<BlockUIContainer, UIElement?>(nameof(Child), defaultValue: null);

    /// <summary>
    /// Gets or sets the hosted UI element.
    /// </summary>
    public UIElement? Child
    {
        get => GetValue(ChildProperty);
        set => SetValue(ChildProperty, value);
    }

    internal override UIElement CreateElement(ISyntaxGrammar? defaultGrammar = null)
    {
        UIElement element = Child ?? new View();
        if (element is CodeBlock codeBlock && codeBlock.Grammar is null && defaultGrammar is not null)
        {
            codeBlock.Grammar = defaultGrammar;
        }

        return element;
    }
}
