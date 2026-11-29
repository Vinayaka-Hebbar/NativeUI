using System.Collections.ObjectModel;
using NativeUI.Xaml;

namespace NativeUI.Controls;

/// <summary>
/// Groups inline text elements into a paragraph block.
/// </summary>
[ContentProperty(nameof(Inlines))]
public class Paragraph : Block
{
    private readonly ObservableCollection<Inline> _inlines = [];

    /// <summary>
    /// Gets the collection of inline elements in this paragraph.
    /// </summary>
    public IList<Inline> Inlines => _inlines;

    internal override UIElement CreateElement(ISyntaxGrammar? defaultGrammar = null)
    {
        Text text = new()
        {
            Class = Class,
            Style = Style
        };
        for (int i = 0; i < _inlines.Count; i++)
        {
            text.Inlines.Add(_inlines[i]);
        }

        return text;
    }
}
