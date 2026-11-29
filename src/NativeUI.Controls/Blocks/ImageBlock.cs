using NativeUI.Core;
using NativeUI.Media;
using NativeUI.Xaml;

namespace NativeUI.Controls;

/// <summary>
/// Displays an image block inside a <see cref="Document"/> or <see cref="RichTextBlock"/>.
/// </summary>
[ContentProperty(nameof(Source))]
public class ImageBlock : Block
{
    /// <summary>
    /// Identifies the <see cref="Source"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<ImageSource?> SourceProperty =
        BindableProperty.Create<ImageBlock, ImageSource?>(nameof(Source), defaultValue: null);

    /// <summary>
    /// Identifies the <see cref="AlternateText"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string?> AlternateTextProperty =
        BindableProperty.Create<ImageBlock, string?>(nameof(AlternateText), defaultValue: null);

    /// <summary>
    /// Identifies the <see cref="Stretch"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<Stretch> StretchProperty =
        BindableProperty.Create<ImageBlock, Stretch>(nameof(Stretch), defaultValue: Stretch.Uniform);

    /// <summary>
    /// Gets or sets the image source.
    /// </summary>
    public ImageSource? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>
    /// Gets or sets the alternate text for the image.
    /// </summary>
    public string? AlternateText
    {
        get => GetValue(AlternateTextProperty);
        set => SetValue(AlternateTextProperty, value);
    }

    /// <summary>
    /// Gets or sets how the image is stretched to fill its bounds.
    /// </summary>
    public Stretch Stretch
    {
        get => GetValue(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    internal override UIElement CreateElement(ISyntaxGrammar? defaultGrammar = null)
    {
        return new Image
        {
            Class = Class,
            Style = Style,
            Source = Source,
            Stretch = Stretch
        };
    }
}
