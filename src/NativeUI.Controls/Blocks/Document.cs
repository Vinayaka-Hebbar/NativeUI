using System.Collections.ObjectModel;
using NativeUI.Core;
using NativeUI.Xaml;

namespace NativeUI.Controls;

/// <summary>
/// Represents a structured flow document of <see cref="Block"/> elements that can be displayed by a
/// <see cref="RichTextBlock"/>.
/// </summary>
[ContentProperty(nameof(Blocks))]
public class Document : BindableObject
{
    private readonly ObservableCollection<Block> _blocks = [];

    /// <summary>
    /// Gets the collection of blocks in this document.
    /// </summary>
    public IList<Block> Blocks => _blocks;

    internal ObservableCollection<Block> ObservableBlocks => _blocks;
}
