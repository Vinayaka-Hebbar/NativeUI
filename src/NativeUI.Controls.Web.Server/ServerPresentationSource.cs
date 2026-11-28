using System.Collections.Specialized;
using System.ComponentModel;
using System.Text;
using System.Text.Json;
using NativeUI.Core;
using NativeUI.Controls.Web;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Presents a <see cref="UIElement"/> tree on a server session and emits incremental DOM mutation batches over a transport.
/// </summary>
public sealed class ServerPresentationSource : PresentationSource
{
    private readonly Dictionary<int, UIElement> _nodes = [];
    private readonly MemoryStream _batchBuffer = new();
    private Utf8JsonWriter? _batchWriter;
    private int _mutationCount;
    private int _nextSvgNodeId;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerPresentationSource"/> class for <paramref name="root"/>.
    /// </summary>
    public ServerPresentationSource(UIElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        Application.Current.CurrentThemeChanged += OnCurrentThemeChanged;
        RootVisual = root;
        MountSubtree(root, parentId: 0, insertIndex: -1);
    }

    /// <summary>
    /// Occurs when one or more DOM mutations have been queued and are ready to flush.
    /// </summary>
    public event EventHandler? BatchReady;

    internal int GetNodeId(UIElement element) => element.NodeId;

    /// <summary>
    /// Serializes and clears all pending DOM mutations as a UTF-8 JSON array, or returns an empty array when none are queued.
    /// </summary>
    public byte[] TakePendingBatch()
    {
        if (_mutationCount == 0 || _batchWriter is null)
        {
            return [];
        }

        _batchWriter.WriteEndArray();
        _batchWriter.Flush();
        byte[] result = _batchBuffer.ToArray();
        _batchWriter.Dispose();
        _batchWriter = null;
        _batchBuffer.SetLength(0);
        _mutationCount = 0;
        return result;
    }

    /// <summary>
    /// Dispatches a serialized browser event (<c>click</c> or <c>input</c>) to the target control in this session.
    /// </summary>
    public void DispatchClientEvent(ReadOnlySpan<byte> utf8Json)
    {
        using JsonDocument document = JsonDocument.Parse(utf8Json.ToArray());
        JsonElement root = document.RootElement;
        if (!root.TryGetProperty("type", out JsonElement typeElement) ||
            !root.TryGetProperty("nodeId", out JsonElement idElement) ||
            !idElement.TryGetInt32(out int nodeId) ||
            !_nodes.TryGetValue(nodeId, out UIElement? target))
        {
            return;
        }

        string? eventType = typeElement.GetString();
        if (eventType == "click")
        {
            HandleClick(target);
        }
        else if (eventType == "input" &&
                 target is Input input &&
                 root.TryGetProperty("value", out JsonElement valueElement))
        {
            input.Value = valueElement.GetString() ?? string.Empty;
        }
    }

    /// <inheritdoc />
    protected internal override bool TryFocus(UIElement element)
    {
        if (element.NodeId == 0 || !_nodes.ContainsKey(element.NodeId))
        {
            return false;
        }

        WriteMutation("focus", element.NodeId);
        NotifyBatchReady();
        return true;
    }

    /// <inheritdoc />
    protected internal override void Blur(UIElement element)
    {
        if (element.NodeId != 0 && _nodes.ContainsKey(element.NodeId))
        {
            WriteMutation("blur", element.NodeId);
            NotifyBatchReady();
        }
    }

    /// <inheritdoc />
    protected internal override void InvalidateRender()
    {
        NotifyBatchReady();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Application.Current.CurrentThemeChanged -= OnCurrentThemeChanged;
            foreach (UIElement element in _nodes.Values.ToArray())
            {
                if (element.Handler is ServerElementHandler handler)
                {
                    handler.Dispose();
                }
            }

            _nodes.Clear();
            _batchWriter?.Dispose();
            _batchWriter = null;
            _batchBuffer.Dispose();
        }

        base.Dispose(disposing);
    }

    private void OnCurrentThemeChanged(object? sender, ThemeChangedEventArgs e)
    {
        WriteStringMutation("attr", 0, "data-theme", e.NewTheme == Theme.Dark ? "dark" : "light");
        NotifyBatchReady();
    }

    private static void HandleClick(UIElement target)
    {
        for (UIElement? current = target; current is not null; current = current.Parent)
        {
            switch (current)
            {
                case Button button:
                    button.PerformClick();
                    return;
                case NavigationViewItem navItem:
                    navItem.PerformClick();
                    return;
                case CheckBox checkBox:
                    checkBox.PerformClick();
                    return;
                case RadioButton radioButton:
                    radioButton.PerformClick();
                    return;
                case Switch toggleSwitch:
                    toggleSwitch.IsChecked = !toggleSwitch.IsChecked;
                    return;
                case Toggle toggle:
                    toggle.IsPressed = !toggle.IsPressed;
                    return;
                case Selector:
                    target.RaiseEvent(
                        UIElement.PointerPressedEvent,
                        new PointerEventArgs(1, default, PointerButtons.Primary, InputModifiers.None, 1));
                    return;
            }
        }
    }

    private void MountSubtree(UIElement element, int parentId, int insertIndex)
    {
        if (element.Handler is not null)
        {
            return;
        }

        int nodeId = element.NodeId;
        _nodes[nodeId] = element;
        string tag = HtmlTagMapping.GetTag(element);
        WriteCreate(nodeId, tag);

        ServerElementHandler handler = new(this, element);
        element.Handler = handler;
        HtmlAttributeMapping.WriteElement(element, handler);
        handler.WriteInitialContent();

        if (element is Shapes.Shape or Svg)
        {
            MountVector(element, nodeId);
        }

        if (insertIndex >= 0)
        {
            WriteInsert(parentId, nodeId, insertIndex);
        }
        else
        {
            WriteAppend(parentId, nodeId);
        }

        if (element is View view)
        {
            for (int i = 0; i < view.Children.Count; i++)
            {
                MountSubtree(view.Children[i], nodeId, -1);
            }
        }
    }

    private void MountVector(UIElement element, int nodeId)
    {
        if (SvgDomBuilder.CreateControlSnapshot(element) is not SvgNode definition)
        {
            return;
        }

        SvgDomBuilder.VisitAttributeChanges(null, definition, string.Empty, true, (name, value) =>
        {
            if (value is not null)
            {
                WriteStringMutation("attr", nodeId, name, value);
            }
        });

        for (int i = 0; i < definition.Children.Length; i++)
        {
            MountSvgNode(definition.Children[i], nodeId);
        }
    }

    private void MountSvgNode(SvgNode node, int parentId)
    {
        int id = --_nextSvgNodeId;
        if (node.Kind == SvgNodeKind.TextRun)
        {
            WriteCreateSvg(id, "#text", node.Text);
            WriteAppend(parentId, id);
            return;
        }

        WriteCreateSvg(id, SvgDomBuilder.Tag(node), node.Text.Length > 0 ? node.Text : null);
        SvgDomBuilder.VisitAttributeChanges(null, node, string.Empty, false, (name, value) =>
        {
            if (value is not null)
            {
                WriteStringMutation("attr", id, name, value);
            }
        });
        WriteAppend(parentId, id);
        for (int i = 0; i < node.Children.Length; i++)
        {
            MountSvgNode(node.Children[i], id);
        }
    }

    private void WriteCreateSvg(int nodeId, string tag, string? text)
    {
        Utf8JsonWriter writer = EnsureWriter();
        writer.WriteStartArray();
        writer.WriteStringValue("createSvg");
        writer.WriteNumberValue(nodeId);
        writer.WriteStringValue(tag);
        if (text is not null)
        {
            writer.WriteStringValue(text);
        }

        writer.WriteEndArray();
        _mutationCount++;
    }

    private void UnmountSubtree(UIElement element)
    {
        if (element is View view)
        {
            for (int i = 0; i < view.Children.Count; i++)
            {
                UnmountSubtree(view.Children[i]);
            }
        }

        int nodeId = element.NodeId;
        if (element.Handler is ServerElementHandler handler)
        {
            handler.Dispose();
        }

        if (nodeId != 0)
        {
            _nodes.Remove(nodeId);
            WriteMutation("remove", nodeId);
        }
    }

    private Utf8JsonWriter EnsureWriter()
    {
        if (_batchWriter is null)
        {
            _batchBuffer.SetLength(0);
            _batchWriter = new Utf8JsonWriter(_batchBuffer);
            _batchWriter.WriteStartArray();
        }

        return _batchWriter;
    }

    private void WriteCreate(int nodeId, string tag)
    {
        Utf8JsonWriter writer = EnsureWriter();
        writer.WriteStartArray();
        writer.WriteStringValue("create");
        writer.WriteNumberValue(nodeId);
        writer.WriteStringValue(tag);
        writer.WriteEndArray();
        _mutationCount++;
    }

    private void WriteAppend(int parentId, int childId)
    {
        Utf8JsonWriter writer = EnsureWriter();
        writer.WriteStartArray();
        writer.WriteStringValue("append");
        writer.WriteNumberValue(parentId);
        writer.WriteNumberValue(childId);
        writer.WriteEndArray();
        _mutationCount++;
    }

    private void WriteInsert(int parentId, int childId, int index)
    {
        Utf8JsonWriter writer = EnsureWriter();
        writer.WriteStartArray();
        writer.WriteStringValue("insert");
        writer.WriteNumberValue(parentId);
        writer.WriteNumberValue(childId);
        writer.WriteNumberValue(index);
        writer.WriteEndArray();
        _mutationCount++;
    }

    private void WriteMutation(string kind, int nodeId)
    {
        Utf8JsonWriter writer = EnsureWriter();
        writer.WriteStartArray();
        writer.WriteStringValue(kind);
        writer.WriteNumberValue(nodeId);
        writer.WriteEndArray();
        _mutationCount++;
    }

    private void WriteStringMutation(string kind, int nodeId, string name, string? value)
    {
        Utf8JsonWriter writer = EnsureWriter();
        writer.WriteStartArray();
        writer.WriteStringValue(kind);
        writer.WriteNumberValue(nodeId);
        writer.WriteStringValue(name);
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
        _mutationCount++;
    }

    private void WriteTextMutation(int nodeId, string? text)
    {
        Utf8JsonWriter writer = EnsureWriter();
        writer.WriteStartArray();
        writer.WriteStringValue("text");
        writer.WriteNumberValue(nodeId);
        writer.WriteStringValue(text ?? string.Empty);
        writer.WriteEndArray();
        _mutationCount++;
    }

    private void NotifyBatchReady()
    {
        if (_mutationCount > 0)
        {
            BatchReady?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class ServerElementHandler : IElementHandler, IHtmlWriter, IDisposable
    {
        private readonly ServerPresentationSource _source;
        private readonly UIElement _element;
        private readonly int _nodeId;
        private bool _disposed;

        public ServerElementHandler(ServerPresentationSource source, UIElement element)
        {
            _source = source;
            _element = element;
            _nodeId = element.NodeId;
            _element.PropertyChanged += OnPropertyChanged;
            if (_element is View view && view.Children is INotifyCollectionChanged children)
            {
                children.CollectionChanged += OnChildrenChanged;
            }
        }

        public void WriteInitialContent()
        {
            if (_element is Text text)
            {
                _source.WriteTextMutation(_nodeId, text.Value);
            }
            else if (_element is Button button && button.Children.Count == 0 && !string.IsNullOrEmpty(button.Text))
            {
                _source.WriteTextMutation(_nodeId, button.Text);
            }
        }

        public void SetAttribute(string name, string? value)
        {
            if (!_disposed)
            {
                _source.WriteStringMutation("attr", _nodeId, name, value);
            }
        }

        public void SetStyleProperty(string propertyName, string? value)
        {
            if (!_disposed)
            {
                _source.WriteStringMutation("style", _nodeId, propertyName, value);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _element.PropertyChanged -= OnPropertyChanged;
            if (_element is View view && view.Children is INotifyCollectionChanged children)
            {
                children.CollectionChanged -= OnChildrenChanged;
            }

            if (ReferenceEquals(_element.Handler, this))
            {
                _element.Handler = null;
            }
        }

        private void OnPropertyChanged(object? sender, BindablePropertyChangedEventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            HtmlAttributeMapping.WriteElement(_element, this);
            if (_element is Text text && ReferenceEquals(e.Property, Text.ValueProperty))
            {
                _source.WriteTextMutation(_nodeId, text.Value);
            }
            else if (_element is Button button && button.Children.Count == 0 && ReferenceEquals(e.Property, Button.TextProperty))
            {
                _source.WriteTextMutation(_nodeId, button.Text);
            }

            _source.NotifyBatchReady();
        }

        private void OnChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            if (e.OldItems is not null)
            {
                foreach (UIElement oldChild in e.OldItems)
                {
                    _source.UnmountSubtree(oldChild);
                }
            }

            if (e.NewItems is not null)
            {
                int index = e.NewStartingIndex;
                foreach (UIElement newChild in e.NewItems)
                {
                    _source.MountSubtree(newChild, _nodeId, index >= 0 ? index++ : -1);
                }
            }

            _source.NotifyBatchReady();
        }
    }
}
