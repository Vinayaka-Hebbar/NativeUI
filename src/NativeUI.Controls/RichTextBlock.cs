using System.Collections.Specialized;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Xaml;

namespace NativeUI.Controls;

/// <summary>
/// Displays a <see cref="Document"/> or structured <see cref="Blocks"/> with optional external
/// <see cref="SyntaxGrammar"/> forwarding for code blocks.
/// </summary>
[ContentProperty(nameof(Blocks))]
public class RichTextBlock : Control
{
    private StackPanel _blocksPanel = null!;
    private Document? _activeDocument;

    /// <summary>
    /// Identifies the <see cref="Document"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<Document?> DocumentProperty =
        BindableProperty.Create<RichTextBlock, Document?>(
            nameof(Document),
            defaultValue: null,
            propertyChanged: static (owner, oldDoc, newDoc) => owner.OnDocumentChanged(oldDoc, newDoc));

    /// <summary>
    /// Identifies the <see cref="SyntaxGrammar"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<ISyntaxGrammar?> SyntaxGrammarProperty =
        BindableProperty.Create<RichTextBlock, ISyntaxGrammar?>(
            nameof(SyntaxGrammar),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.OnSyntaxGrammarChanged());

    static RichTextBlock()
    {
        FocusableProperty.OverrideMetadata<RichTextBlock>(false);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RichTextBlock"/> class.
    /// </summary>
    public RichTextBlock()
    {
        Document = new Document();
    }

    /// <inheritdoc />
    public override string TagName => "richtextblock";

    /// <summary>
    /// Gets or sets the <see cref="Document"/> displayed by this control.
    /// </summary>
    public Document? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>
    /// Gets the collection of blocks in the active <see cref="Document"/>.
    /// </summary>
    public IList<Block> Blocks
    {
        get
        {
            Document? doc = Document;
            if (doc is null)
            {
                doc = new Document();
                Document = doc;
            }

            return doc.Blocks;
        }
    }

    /// <summary>
    /// Gets or sets the external grammar forwarded to <see cref="CodeBlock"/> instances.
    /// </summary>
    public ISyntaxGrammar? SyntaxGrammar
    {
        get => GetValue(SyntaxGrammarProperty);
        set => SetValue(SyntaxGrammarProperty, value);
    }

    internal StackPanel BlocksPanel => _blocksPanel;

    /// <inheritdoc />
    protected override void BuildTemplate()
    {
        _blocksPanel = DefinePart("blocks", new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 });
        Children.Add(_blocksPanel);
    }

    private void OnDocumentChanged(Document? oldDoc, Document? newDoc)
    {
        if (oldDoc is not null)
        {
            oldDoc.ObservableBlocks.CollectionChanged -= OnBlocksCollectionChanged;
        }

        _activeDocument = newDoc;
        RebuildAllBlocks();

        if (newDoc is not null)
        {
            newDoc.ObservableBlocks.CollectionChanged += OnBlocksCollectionChanged;
        }
    }

    private void OnSyntaxGrammarChanged()
    {
        ISyntaxGrammar? grammar = SyntaxGrammar;
        for (int i = 0; i < _blocksPanel.Children.Count; i++)
        {
            ApplyGrammarRecursive(_blocksPanel.Children[i], grammar);
        }
    }

    private static void ApplyGrammarRecursive(UIElement element, ISyntaxGrammar? grammar)
    {
        if (element is CodeBlock codeBlock)
        {
            codeBlock.Grammar = grammar;
            return;
        }

        if (element is View view)
        {
            for (int i = 0; i < view.Children.Count; i++)
            {
                ApplyGrammarRecursive(view.Children[i], grammar);
            }
        }
    }

    private void RebuildAllBlocks()
    {
        ClearHostedElements();
        if (_activeDocument is null)
        {
            return;
        }

        ISyntaxGrammar? grammar = SyntaxGrammar;
        IList<Block> blocks = _activeDocument.Blocks;
        for (int i = 0; i < blocks.Count; i++)
        {
            _blocksPanel.Children.Add(blocks[i].CreateElement(grammar));
        }
    }

    private void OnBlocksCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (args.Action == NotifyCollectionChangedAction.Reset)
        {
            RebuildAllBlocks();
            return;
        }

        if (args.OldItems is not null)
        {
            for (int i = 0; i < args.OldItems.Count; i++)
            {
                int index = args.OldStartingIndex;
                if (index >= 0 && index < _blocksPanel.Children.Count)
                {
                    UIElement oldElement = _blocksPanel.Children[index];
                    _blocksPanel.Children.RemoveAt(index);
                    oldElement.Dispose();
                }
            }
        }

        if (args.NewItems is not null)
        {
            ISyntaxGrammar? grammar = SyntaxGrammar;
            for (int i = 0; i < args.NewItems.Count; i++)
            {
                if (args.NewItems[i] is Block block)
                {
                    UIElement element = block.CreateElement(grammar);
                    _blocksPanel.Children.Insert(Math.Min(args.NewStartingIndex + i, _blocksPanel.Children.Count), element);
                }
            }
        }
    }

    private void ClearHostedElements()
    {
        for (int i = _blocksPanel.Children.Count - 1; i >= 0; i--)
        {
            UIElement element = _blocksPanel.Children[i];
            _blocksPanel.Children.RemoveAt(i);
            ReleaseInlinesRecursive(element);
            element.Dispose();
        }
    }

    private static void ReleaseInlinesRecursive(UIElement element)
    {
        if (element is Text text)
        {
            text.Inlines.Clear();
            return;
        }

        if (element is View view)
        {
            for (int i = 0; i < view.Children.Count; i++)
            {
                ReleaseInlinesRecursive(view.Children[i]);
            }
        }
    }
}
