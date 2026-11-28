using System.Buffers;
using System.Collections.Specialized;
using System.Text.Json;
using NativeUI.Core;
using NativeUI.Controls.Web;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Presents a <see cref="UIElement"/> tree on a server session and emits typed, diffed DOM mutation batches.
/// </summary>
public sealed class ServerPresentationSource : PresentationSource
{
    private readonly PointerInputRouter _pointerRouter = new();
    private readonly OverlayManager _overlayManager;
    private readonly ArrayBufferWriter<byte> _batchBuffer = new();
    private readonly Utf8JsonWriter _batchWriter;
    private ServerElementNode?[] _nodes = new ServerElementNode?[32];
    private int _nextId;
    private int _mutationCount;
    private bool _isDispatching;
    private bool _flushScheduled;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerPresentationSource"/> class for <paramref name="root"/>.
    /// </summary>
    public ServerPresentationSource(UIElement root, IDispatcher? dispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        Dispatcher = dispatcher ?? root.Dispatcher ?? ImmediateDispatcher.Instance;
        _overlayManager = new OverlayManager(root);
        _batchWriter = new Utf8JsonWriter(_batchBuffer);
        Application.Current.CurrentThemeChanged += OnCurrentThemeChanged;
        RootVisual = root;
        ApplyThemeAttribute(ResolveEffectiveTheme(RequestedTheme));
        MountSubtree(root, parentId: 0, insertIndex: -1);
    }

    /// <summary>
    /// Occurs when a coalesced batch of DOM mutations is ready to flush.
    /// </summary>
    public event EventHandler? BatchReady;

    /// <summary>
    /// Occurs when the browser acknowledges receipt of a render batch.
    /// </summary>
    public event Action<long>? BatchAcknowledged;

    internal int GetNodeId(UIElement element)
    {
        return element.Handler is ServerElementNode node && ReferenceEquals(node.Source, this)
            ? node.Id
            : 0;
    }

    /// <summary>
    /// Returns the pending UTF-8 JSON mutation batch and resets the buffer for reuse.
    /// </summary>
    public ReadOnlyMemory<byte> TakePendingBatch()
    {
        _flushScheduled = false;
        if (_mutationCount == 0)
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        _batchWriter.WriteEndArray();
        _batchWriter.Flush();
        _mutationCount = 0;
        return _batchBuffer.WrittenMemory;
    }

    /// <summary>
    /// Marshals and dispatches a serialized browser event onto the session dispatcher.
    /// </summary>
    public void DispatchClientEvent(ReadOnlySpan<byte> utf8Json)
    {
        if (_disposed)
        {
            return;
        }

        if (Dispatcher.CheckAccess())
        {
            DispatchClientEventCore(utf8Json);
            return;
        }

        byte[] copy = utf8Json.ToArray();
        Dispatcher.Invoke(() => DispatchClientEventCore(copy));
    }

    /// <inheritdoc />
    protected internal override bool TryFocus(UIElement element)
    {
        int id = GetNodeId(element);
        if (id == 0)
        {
            return false;
        }

        WriteIdMutation(RenderTreeEditType.Focus, id);
        ScheduleFlush();
        return true;
    }

    /// <inheritdoc />
    protected internal override void Blur(UIElement element)
    {
        int id = GetNodeId(element);
        if (id != 0)
        {
            WriteIdMutation(RenderTreeEditType.Blur, id);
            ScheduleFlush();
        }
    }

    /// <inheritdoc />
    protected internal override bool TryScrollTo(UIElement element, Point offset)
    {
        int id = GetNodeId(element);
        if (id == 0)
        {
            return false;
        }

        WriteScrollToMutation(id, offset.X, offset.Y);
        ScheduleFlush();
        return true;
    }

    /// <inheritdoc />
    protected internal override ScrollMetrics? GetScrollMetrics(UIElement element)
    {
        int id = GetNodeId(element);
        return id > 0 && id < _nodes.Length ? _nodes[id]?.ScrollMetrics : null;
    }

    /// <inheritdoc />
    protected internal override void InvalidateRender()
    {
        ScheduleFlush();
    }

    /// <inheritdoc />
    protected override void OnRequestedThemeChanged(Theme theme)
    {
        if (_disposed)
        {
            return;
        }

        ApplyThemeAttribute(ResolveEffectiveTheme(theme));
        ScheduleFlush();
    }

    private void OnCurrentThemeChanged(object? sender, ThemeChangedEventArgs e)
    {
        if (_disposed || RequestedTheme != Theme.Default)
        {
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (!_disposed && RequestedTheme == Theme.Default)
            {
                ApplyThemeAttribute(e.NewTheme);
                ScheduleFlush();
            }
        });
    }

    private void ApplyThemeAttribute(Theme theme)
    {
        WriteKeyMutation(RenderTreeEditType.SetAttribute, 0, "data-theme", theme == Theme.Dark ? "dark" : "light");
    }

    private static Theme ResolveEffectiveTheme(Theme requestedTheme)
    {
        return requestedTheme == Theme.Default ? Application.Current.CurrentTheme : requestedTheme;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            Application.Current.CurrentThemeChanged -= OnCurrentThemeChanged;
            _overlayManager.Dispose();
            for (int i = 1; i <= _nextId; i++)
            {
                if (_nodes[i] is ServerElementNode node)
                {
                    node.Dispose();
                    _nodes[i] = null;
                }
            }

            _batchWriter.Dispose();
        }

        base.Dispose(disposing);
    }

    private void DispatchClientEventCore(ReadOnlySpan<byte> utf8Json)
    {
        if (_disposed)
        {
            return;
        }

        using JsonDocument document = JsonDocument.Parse(utf8Json.ToArray());
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array ||
            root.GetArrayLength() < 2 ||
            !root[0].TryGetInt32(out int rawType))
        {
            return;
        }

        ClientMessageType messageType = (ClientMessageType)rawType;
        if (messageType == ClientMessageType.BatchAcknowledged)
        {
            if (root[1].TryGetInt64(out long batchId))
            {
                BatchAcknowledged?.Invoke(batchId);
            }

            return;
        }

        if (!root[1].TryGetInt32(out int nodeId) ||
            nodeId < 0 ||
            nodeId >= _nodes.Length)
        {
            return;
        }

        ServerElementNode? node = nodeId == 0 ? null : _nodes[nodeId];
        UIElement? target = nodeId == 0 ? RootVisual : node?.Element;
        if (target is null || !target.IsVisibleInTree)
        {
            return;
        }

        if (messageType != ClientMessageType.ScrollChanged && !target.IsEffectivelyEnabled)
        {
            return;
        }

        _isDispatching = true;
        try
        {
            switch (messageType)
            {
                case ClientMessageType.PointerEvent when root.GetArrayLength() >= 7 &&
                                                       root[2].TryGetInt32(out int rawKind) &&
                                                       root[3].TryGetDouble(out double x) &&
                                                       root[4].TryGetDouble(out double y) &&
                                                       root[5].TryGetInt32(out int rawButtons) &&
                                                       root[6].TryGetInt32(out int rawModifiers):
                    DispatchPointerEvent(
                        target,
                        (ServerPointerKind)rawKind,
                        new Point(x, y),
                        (PointerButtons)rawButtons,
                        (InputModifiers)rawModifiers);
                    break;

                case ClientMessageType.TextInput when node is not null &&
                                                    root.GetArrayLength() >= 3 &&
                                                    target is Input { IsReadOnly: false } input &&
                                                    root[2].ValueKind == JsonValueKind.String:
                    node.ApplyClientValue(input, root[2].GetString() ?? string.Empty);
                    break;

                case ClientMessageType.ScrollChanged when node is not null &&
                                                        root.GetArrayLength() >= 8 &&
                                                        target is View view:
                    node.ScrollMetrics = new ScrollMetrics(
                        new Point(ReadDouble(root[2]), ReadDouble(root[3])),
                        new Size(ReadDouble(root[4]), ReadDouble(root[5])),
                        new Size(ReadDouble(root[6]), ReadDouble(root[7])));
                    view.NotifyPlatformScrolled();
                    break;
            }
        }
        finally
        {
            _isDispatching = false;
        }

        if (_mutationCount > 0)
        {
            BatchReady?.Invoke(this, EventArgs.Empty);
        }
    }

    private void DispatchPointerEvent(
        UIElement target,
        ServerPointerKind kind,
        Point position,
        PointerButtons buttons,
        InputModifiers modifiers)
    {
        if (kind == ServerPointerKind.Leave)
        {
            _pointerRouter.UpdateHover(null, 1, position, buttons, modifiers);
            return;
        }

        if (kind == ServerPointerKind.Down)
        {
            _overlayManager.HandlePointerPressed(target);
        }

        _pointerRouter.UpdateHover(target, 1, position, buttons, modifiers);

        RoutedEvent<PointerEventArgs>? routedEvent = kind switch
        {
            ServerPointerKind.Down => UIElement.PointerPressedEvent,
            ServerPointerKind.Up => UIElement.PointerReleasedEvent,
            ServerPointerKind.Move => UIElement.PointerMovedEvent,
            _ => null
        };

        if (routedEvent is not null)
        {
            target.RaiseEvent(routedEvent, new PointerEventArgs(1, position, buttons, modifiers, 1));
        }
    }

    private static double ReadDouble(JsonElement element)
    {
        return element.TryGetDouble(out double value) ? value : 0;
    }

    private int AllocateId()
    {
        int id = ++_nextId;
        if (id >= _nodes.Length)
        {
            Array.Resize(ref _nodes, _nodes.Length * 2);
        }

        return id;
    }

    private void MountSubtree(UIElement element, int parentId, int insertIndex)
    {
        if (element.Handler is not null)
        {
            return;
        }

        int id = AllocateId();
        ServerElementNode node = new(this, element, id);
        _nodes[id] = node;
        element.Handler = node;

        WriteCreate(RenderTreeEditType.CreateElement, id, HtmlTagMapping.GetTag(element), text: null);
        node.SyncChanges();

        if (insertIndex >= 0)
        {
            WriteInsert(parentId, id, insertIndex);
        }
        else
        {
            WriteAppend(parentId, id);
        }

        if (element is Shapes.Shape or Svg)
        {
            node.SyncVector();
        }

        if (element is View view)
        {
            for (int i = 0; i < view.Children.Count; i++)
            {
                UIElement child = view.Children[i];
                node.MountedChildren.Add(child);
                MountSubtree(child, id, -1);
            }
        }
    }

    private void UnmountSubtree(UIElement element)
    {
        if (element.Handler is not ServerElementNode node || !ReferenceEquals(node.Source, this))
        {
            return;
        }

        for (int i = 0; i < node.MountedChildren.Count; i++)
        {
            UnmountSubtree(node.MountedChildren[i]);
        }

        for (int i = 0; i < node.SvgChildIds.Count; i++)
        {
            WriteIdMutation(RenderTreeEditType.RemoveNode, node.SvgChildIds[i]);
        }

        int id = node.Id;
        node.Dispose();
        if (id > 0 && id < _nodes.Length)
        {
            _nodes[id] = null;
        }

        WriteIdMutation(RenderTreeEditType.RemoveNode, id);
    }

    private void MountSvgNode(SvgNode node, int parentId, List<int> ownedIds)
    {
        int id = AllocateId();
        ownedIds.Add(id);
        if (node.Kind == SvgNodeKind.TextRun)
        {
            WriteCreate(RenderTreeEditType.CreateSvgElement, id, "#text", node.Text);
            WriteAppend(parentId, id);
            return;
        }

        WriteCreate(RenderTreeEditType.CreateSvgElement, id, SvgDomBuilder.Tag(node), node.Text.Length > 0 ? node.Text : null);
        SvgDomBuilder.VisitAttributeChanges(null, node, string.Empty, false, (name, value) =>
        {
            if (value is not null)
            {
                WriteKeyMutation(RenderTreeEditType.SetAttribute, id, name, value);
            }
        });
        WriteAppend(parentId, id);
        for (int i = 0; i < node.Children.Length; i++)
        {
            MountSvgNode(node.Children[i], id, ownedIds);
        }
    }

    private Utf8JsonWriter BeginMutation()
    {
        if (_mutationCount == 0)
        {
            _batchBuffer.Clear();
            _batchWriter.Reset(_batchBuffer);
            _batchWriter.WriteStartArray();
        }

        _mutationCount++;
        return _batchWriter;
    }

    private void WriteCreate(RenderTreeEditType type, int id, string tag, string? text)
    {
        Utf8JsonWriter writer = BeginMutation();
        writer.WriteStartArray();
        writer.WriteNumberValue((int)type);
        writer.WriteNumberValue(id);
        writer.WriteStringValue(tag);
        if (text is not null)
        {
            writer.WriteStringValue(text);
        }

        writer.WriteEndArray();
    }

    private void WriteAppend(int parentId, int childId)
    {
        Utf8JsonWriter writer = BeginMutation();
        writer.WriteStartArray();
        writer.WriteNumberValue((int)RenderTreeEditType.AppendChild);
        writer.WriteNumberValue(parentId);
        writer.WriteNumberValue(childId);
        writer.WriteEndArray();
    }

    private void WriteInsert(int parentId, int childId, int index)
    {
        Utf8JsonWriter writer = BeginMutation();
        writer.WriteStartArray();
        writer.WriteNumberValue((int)RenderTreeEditType.InsertChild);
        writer.WriteNumberValue(parentId);
        writer.WriteNumberValue(childId);
        writer.WriteNumberValue(index);
        writer.WriteEndArray();
    }

    private void WriteIdMutation(RenderTreeEditType type, int id)
    {
        Utf8JsonWriter writer = BeginMutation();
        writer.WriteStartArray();
        writer.WriteNumberValue((int)type);
        writer.WriteNumberValue(id);
        writer.WriteEndArray();
    }

    private void WriteKeyMutation(RenderTreeEditType type, int id, string key, string? value)
    {
        Utf8JsonWriter writer = BeginMutation();
        writer.WriteStartArray();
        writer.WriteNumberValue((int)type);
        writer.WriteNumberValue(id);
        writer.WriteStringValue(key);
        if (value is not null)
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
    }

    private void WriteTextMutation(int id, string text)
    {
        Utf8JsonWriter writer = BeginMutation();
        writer.WriteStartArray();
        writer.WriteNumberValue((int)RenderTreeEditType.SetText);
        writer.WriteNumberValue(id);
        writer.WriteStringValue(text);
        writer.WriteEndArray();
    }

    private void WriteScrollToMutation(int id, double x, double y)
    {
        Utf8JsonWriter writer = BeginMutation();
        writer.WriteStartArray();
        writer.WriteNumberValue((int)RenderTreeEditType.ScrollTo);
        writer.WriteNumberValue(id);
        writer.WriteNumberValue(x);
        writer.WriteNumberValue(y);
        writer.WriteEndArray();
    }

    private void WriteShowPortalMutation(int id, int anchorId, int arrowId, double arrowPadding)
    {
        Utf8JsonWriter writer = BeginMutation();
        writer.WriteStartArray();
        writer.WriteNumberValue((int)RenderTreeEditType.ShowPortal);
        writer.WriteNumberValue(id);
        writer.WriteNumberValue(anchorId);
        writer.WriteNumberValue(arrowId);
        writer.WriteNumberValue(arrowPadding);
        writer.WriteEndArray();
    }

    private void ScheduleFlush()
    {
        if (_disposed || _isDispatching || _flushScheduled || _mutationCount == 0)
        {
            return;
        }

        _flushScheduled = true;
        Dispatcher.Invoke(() =>
        {
            _flushScheduled = false;
            if (!_disposed && _mutationCount > 0)
            {
                BatchReady?.Invoke(this, EventArgs.Empty);
            }
        });
    }

    private sealed class ServerElementNode : IElementHandler, IDisposable
    {
        private readonly Dictionary<string, string> _attrs = [];
        private readonly Dictionary<string, string> _styles = [];
        private readonly Dictionary<string, string> _nextAttrs = [];
        private readonly Dictionary<string, string> _nextStyles = [];
        private string? _lastText;
        private SvgNode? _lastSvg;
        private bool _lastPortalOpen;
        private int _lastPortalAnchorId;
        private bool _suppressValueEcho;
        private bool _disposed;

        public ServerElementNode(ServerPresentationSource source, UIElement element, int id)
        {
            Source = source;
            Element = element;
            Id = id;

            Element.PropertyChanged += OnPropertyChanged;
            if (Element is Shapes.Shape or Svg)
            {
                Element.VisualInvalidated += OnVisualInvalidated;
            }

            if (Element is View view && view.Children is INotifyCollectionChanged children)
            {
                children.CollectionChanged += OnChildrenChanged;
            }
        }

        public ServerPresentationSource Source { get; }
        public UIElement Element { get; }
        public int Id { get; }
        public List<UIElement> MountedChildren { get; } = [];
        public List<int> SvgChildIds { get; } = [];
        public ScrollMetrics? ScrollMetrics { get; set; }

        public void ApplyClientValue(Input input, string value)
        {
            _attrs["value"] = value;
            _suppressValueEcho = true;
            try
            {
                input.Value = value;
            }
            finally
            {
                _suppressValueEcho = false;
            }
        }

        public void SyncChanges()
        {
            _nextAttrs.Clear();
            _nextStyles.Clear();
            DiffWriter collector = new(_nextAttrs, _nextStyles);
            HtmlAttributeMapping.WriteElement(Element, collector);
            if (_suppressValueEcho && _attrs.TryGetValue("value", out string? echoed))
            {
                _nextAttrs["value"] = echoed;
            }

            foreach (KeyValuePair<string, string> pair in _attrs)
            {
                if (!_nextAttrs.ContainsKey(pair.Key))
                {
                    Source.WriteKeyMutation(RenderTreeEditType.RemoveAttribute, Id, pair.Key, null);
                }
            }

            foreach (KeyValuePair<string, string> pair in _nextAttrs)
            {
                if (!_attrs.TryGetValue(pair.Key, out string? prev) || prev != pair.Value)
                {
                    Source.WriteKeyMutation(RenderTreeEditType.SetAttribute, Id, pair.Key, pair.Value);
                }
            }

            foreach (KeyValuePair<string, string> pair in _styles)
            {
                if (!_nextStyles.ContainsKey(pair.Key))
                {
                    Source.WriteKeyMutation(RenderTreeEditType.RemoveStyle, Id, pair.Key, null);
                }
            }

            foreach (KeyValuePair<string, string> pair in _nextStyles)
            {
                if (!_styles.TryGetValue(pair.Key, out string? prev) || prev != pair.Value)
                {
                    Source.WriteKeyMutation(RenderTreeEditType.SetStyle, Id, pair.Key, pair.Value);
                }
            }

            _attrs.Clear();
            foreach (KeyValuePair<string, string> pair in _nextAttrs)
            {
                _attrs[pair.Key] = pair.Value;
            }

            _styles.Clear();
            foreach (KeyValuePair<string, string> pair in _nextStyles)
            {
                _styles[pair.Key] = pair.Value;
            }

            string? textContent = Element switch
            {
                Text text => text.Value ?? string.Empty,
                Button button when button.Children.Count == 0 => button.Text ?? string.Empty,
                _ => null
            };
            if (textContent is not null && textContent != _lastText)
            {
                _lastText = textContent;
                Source.WriteTextMutation(Id, textContent);
            }

            if (Element is Portal portal)
            {
                int anchorId = portal.Anchor is UIElement anchor ? Source.GetNodeId(anchor) : 0;
                if (portal.IsOpen && (!_lastPortalOpen || _lastPortalAnchorId != anchorId))
                {
                    (UIElement? arrow, double arrowPadding) = portal.TemplatedParent switch
                    {
                        Popover popover => (popover.ArrowPart, popover.ArrowPadding),
                        Tooltip tooltip => (tooltip.ArrowPart, tooltip.ArrowPadding),
                        _ => (null, 0.0)
                    };
                    int arrowId = arrow is not null ? Source.GetNodeId(arrow) : 0;
                    Source.WriteShowPortalMutation(Id, anchorId, arrowId, arrowPadding);
                }
                else if (!portal.IsOpen && _lastPortalOpen)
                {
                    Source.WriteIdMutation(RenderTreeEditType.HidePortal, Id);
                }

                _lastPortalOpen = portal.IsOpen;
                _lastPortalAnchorId = anchorId;
            }
        }

        public void SyncVector()
        {
            if (SvgDomBuilder.CreateControlSnapshot(Element) is not SvgNode definition)
            {
                return;
            }

            SvgDomBuilder.VisitAttributeChanges(_lastSvg, definition, string.Empty, true, (name, value) =>
            {
                if (value is null)
                {
                    Source.WriteKeyMutation(RenderTreeEditType.RemoveAttribute, Id, name, null);
                }
                else
                {
                    Source.WriteKeyMutation(RenderTreeEditType.SetAttribute, Id, name, value);
                }
            });

            if (_lastSvg is null || !_lastSvg.Children.AsSpan().SequenceEqual(definition.Children.AsSpan()))
            {
                for (int i = 0; i < SvgChildIds.Count; i++)
                {
                    Source.WriteIdMutation(RenderTreeEditType.RemoveNode, SvgChildIds[i]);
                }

                SvgChildIds.Clear();
                for (int i = 0; i < definition.Children.Length; i++)
                {
                    Source.MountSvgNode(definition.Children[i], Id, SvgChildIds);
                }
            }

            _lastSvg = definition;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Element.PropertyChanged -= OnPropertyChanged;
            if (Element is Shapes.Shape or Svg)
            {
                Element.VisualInvalidated -= OnVisualInvalidated;
            }

            if (Element is View view && view.Children is INotifyCollectionChanged children)
            {
                children.CollectionChanged -= OnChildrenChanged;
            }

            if (ReferenceEquals(Element.Handler, this))
            {
                Element.Handler = null;
            }

            MountedChildren.Clear();
            SvgChildIds.Clear();
        }

        private void OnPropertyChanged(object? sender, BindablePropertyChangedEventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            SyncChanges();
            if (Element is Shapes.Shape or Svg)
            {
                SyncVector();
            }

            Source.ScheduleFlush();
        }

        private void OnVisualInvalidated(object? sender, EventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            SyncVector();
            Source.ScheduleFlush();
        }

        private void OnChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (_disposed || Element is not View view)
            {
                return;
            }

            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                for (int i = 0; i < MountedChildren.Count; i++)
                {
                    Source.UnmountSubtree(MountedChildren[i]);
                }

                MountedChildren.Clear();
                for (int i = 0; i < view.Children.Count; i++)
                {
                    UIElement child = view.Children[i];
                    MountedChildren.Add(child);
                    Source.MountSubtree(child, Id, -1);
                }

                Source.ScheduleFlush();
                return;
            }

            if (e.OldItems is not null)
            {
                foreach (UIElement oldChild in e.OldItems)
                {
                    MountedChildren.Remove(oldChild);
                    Source.UnmountSubtree(oldChild);
                }
            }

            if (e.NewItems is not null)
            {
                int index = e.NewStartingIndex;
                foreach (UIElement newChild in e.NewItems)
                {
                    int insertAt = index >= 0 && index <= MountedChildren.Count ? index : MountedChildren.Count;
                    MountedChildren.Insert(insertAt, newChild);
                    Source.MountSubtree(newChild, Id, index >= 0 ? index++ : -1);
                }
            }

            Source.ScheduleFlush();
        }

        private sealed class DiffWriter(Dictionary<string, string> attrs, Dictionary<string, string> styles) : IHtmlWriter
        {
            public void SetAttribute(string name, string? value)
            {
                if (value is not null)
                {
                    attrs[name] = value;
                }
            }

            public void SetStyleProperty(string propertyName, string? value)
            {
                if (!string.IsNullOrEmpty(value))
                {
                    styles[propertyName] = value;
                }
            }
        }
    }
}
