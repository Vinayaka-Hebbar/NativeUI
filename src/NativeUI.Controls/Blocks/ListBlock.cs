using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Xaml;

namespace NativeUI.Controls;

/// <summary>
/// Specifies the marker style for a <see cref="ListBlock"/>.
/// </summary>
public enum TextMarkerStyle
{
    /// <summary>No marker.</summary>
    None,

    /// <summary>Bullet disc marker.</summary>
    Disc,

    /// <summary>Decimal numeric marker.</summary>
    Decimal
}

/// <summary>
/// Represents an item inside a <see cref="ListBlock"/>.
/// </summary>
[ContentProperty(nameof(Blocks))]
public class ListBlockItem : BindableObject
{
    private readonly List<Block> _blocks = [];

    /// <summary>
    /// Gets the blocks inside this list item.
    /// </summary>
    public IList<Block> Blocks => _blocks;
}

/// <summary>
/// Displays an ordered or unordered list of <see cref="ListBlockItem"/> elements.
/// </summary>
[ContentProperty(nameof(ListItems))]
public class ListBlock : Block
{
    private readonly List<ListBlockItem> _listItems = [];

    /// <summary>
    /// Identifies the <see cref="MarkerStyle"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<TextMarkerStyle> MarkerStyleProperty =
        BindableProperty.Create<ListBlock, TextMarkerStyle>(nameof(MarkerStyle), defaultValue: TextMarkerStyle.Disc);

    /// <summary>
    /// Identifies the <see cref="StartIndex"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<int> StartIndexProperty =
        BindableProperty.Create<ListBlock, int>(nameof(StartIndex), defaultValue: 1);

    /// <summary>
    /// Gets or sets the marker style for items in this list.
    /// </summary>
    public TextMarkerStyle MarkerStyle
    {
        get => GetValue(MarkerStyleProperty);
        set => SetValue(MarkerStyleProperty, value);
    }

    /// <summary>
    /// Gets or sets the starting number when <see cref="MarkerStyle"/> is <see cref="TextMarkerStyle.Decimal"/>.
    /// </summary>
    public int StartIndex
    {
        get => GetValue(StartIndexProperty);
        set => SetValue(StartIndexProperty, value);
    }

    /// <summary>
    /// Gets the items in this list.
    /// </summary>
    public IList<ListBlockItem> ListItems => _listItems;

    internal override UIElement CreateElement(ISyntaxGrammar? defaultGrammar = null)
    {
        StackPanel listPanel = new()
        {
            Orientation = Orientation.Vertical,
            Spacing = 4,
            Class = Class,
            Style = Style
        };

        for (int i = 0; i < _listItems.Count; i++)
        {
            ListBlockItem item = _listItems[i];
            StackPanel row = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Class = "md-list-item"
            };

            string? marker = MarkerStyle switch
            {
                TextMarkerStyle.Disc => "•",
                TextMarkerStyle.Decimal => $"{StartIndex + i}.",
                _ => null
            };

            if (marker is not null)
            {
                row.Children.Add(new Text { Value = marker });
            }

            StackPanel content = new() { Orientation = Orientation.Vertical, Spacing = 4 };
            for (int b = 0; b < item.Blocks.Count; b++)
            {
                content.Children.Add(item.Blocks[b].CreateElement(defaultGrammar));
            }

            row.Children.Add(content);
            listPanel.Children.Add(row);
        }

        return listPanel;
    }
}
