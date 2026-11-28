using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;
using NativeUI.Css;
using NativeUI.Layout;
using NativeUI.Media.Animation;
using NativeUI.Styling;

namespace NativeUI.Controls.Web;

/// <summary>
/// Mounts a shared control tree into the browser DOM and manages its lifetime.
/// Mount and disposal operations must run on the browser's UI thread.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class HtmlDomRoot : PresentationSource
{
    private const string ThemeAttribute = "data-theme";

    private static int s_lastScopeId;

    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly PointerInputRouter _pointerRouter = new();
    private readonly int _scopeId = ++s_lastScopeId;
    private KeyboardDevice? _keyboard;
    private OverlayManager? _overlayManager;
    private HtmlDomElement? _rootDom;
    private JSObject? _container;
    private JSObject? _rootElement;
    private AdoptedStyleSheet? _styleSheet;
    private IDisposable? _animationRoot;
    private int? _clockRequestId;
    private bool _disposed;

    /// <summary>
    /// Creates a DOM root subscribed to hot reload notifications.
    /// </summary>
    public HtmlDomRoot()
    {
        HotReloadManager.HotReloaded += OnHotReloaded;
    }

    /// <summary>
    /// Gets a task that completes when this root is disposed.
    /// </summary>
    public Task Stopped => _stopped.Task;

    /// <inheritdoc />
    protected internal override bool TryFocus(UIElement element)
    {
        if (element.Handler is not HtmlDomElement peer)
        {
            return false;
        }

        peer.Focus();
        return true;
    }

    /// <inheritdoc />
    protected internal override void Blur(UIElement element)
    {
        (element.Handler as HtmlDomElement)?.Blur();
    }

    /// <inheritdoc />
    protected internal override bool TryScrollTo(UIElement element, Point offset)
    {
        if (element.Handler is not HtmlDomView view)
        {
            return false;
        }

        view.ScrollTo(offset.X, offset.Y);
        return true;
    }

    /// <inheritdoc />
    protected internal override ScrollMetrics? GetScrollMetrics(UIElement element)
    {
        return element.Handler is HtmlDomView view ? view.GetScrollMetrics() : null;
    }

    /// <inheritdoc />
    protected internal override void Animate(UIElement element, string name, AnimationSpec spec, Animation animation)
    {
        if (element.Handler is HtmlDomElement peer)
        {
            peer.Animate(spec, animation);
        }
        else
        {
            animation.Complete();
        }
    }

    /// <inheritdoc />
    internal override void SchedulePortalTransition(Portal portal, TransitionStatus status, Action onComplete)
    {
        if (portal.Handler is not HtmlDomPortal peer)
        {
            onComplete();
            return;
        }

        if (status == TransitionStatus.Starting)
        {
            peer.RequestAnimationFrame(onComplete);
        }
        else
        {
            peer.WaitForAnimations(onComplete);
        }
    }

    /// <inheritdoc />
    protected internal override IDisposable? ObserveBounds(UIElement element)
    {
        return (element.Handler as HtmlDomElement)?.CreateSizeObserver();
    }

    /// <summary>
    /// Mounts the root into a browser container. This type owns DOM references, but does not dispose shared controls.
    /// </summary>
    public void Mount(UIElement root, string containerSelector = "#app")
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(containerSelector);
        Unmount();
        _container = DomInterop.QuerySelector(containerSelector)
            ?? throw new InvalidOperationException($"No DOM container matches '{containerSelector}'.");
        MountCore(root, useBrowserInterop: true);
    }

    /// <summary>
    /// Adopts prerendered DOM nodes under <c>native-ui</c> and applies serialized state and route values before
    /// attaching interactive bindings.
    /// </summary>
    public void Hydrate(
        UIElement root,
        string? stateJson = null,
        IReadOnlyDictionary<string, string>? routeValues = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(root);
        Unmount();

        ApplyHydrationState(root, stateJson, routeValues);

        JSObject? existingRoot = DomInterop.QuerySelector("native-ui");
        if (existingRoot is null)
        {
            Mount(root);
            return;
        }

        try
        {
            _keyboard = InputManager.Current.PrimaryKeyboardDevice;
            _overlayManager = new OverlayManager(root);
            RootVisual = root;
            _animationRoot = AnimationClock.AttachRoot(root);
            root.InvalidateStyle();
            DomInterop.InjectStyleSheet(StyleSheetCss.BaseStyleSheet.Id, StyleSheetCss.BaseStyleSheet.RawCss);
            UpdateStyleSheet();

            _rootElement = existingRoot;
            DomInterop.SetAttribute(_rootElement, StyleSheetCss.ScopeAttribute, _scopeId.ToString(CultureInfo.InvariantCulture));
            DomInterop.SetAttribute(_rootElement, "data-platform", Application.Current.Platform);
            DomInterop.SetPointerDispatcher(_rootElement, OnPointerEvent);
            DomInterop.SetFocusDispatcher(_rootElement, OnFocus);
            DomInterop.SetKeyDispatcher(_rootElement, OnKeyEvent);
            DomInterop.SetResizeDispatcher(_rootElement, OnResize);
            AnimationClock.FrameRequested += OnFrameRequested;
            root.VisualInvalidated += OnVisualInvalidated;
            Application.Current.CurrentThemeChanged += OnCurrentThemeChanged;
            UpdateThemeAttribute();

            _rootDom = AdoptOrCreatePeer(root, _rootElement, 0);
            _rootDom.Attach();
            ScheduleClockTick();
        }
        catch
        {
            Unmount();
            throw;
        }
    }

    internal static void ApplyHydrationState(
        UIElement root,
        string? stateJson,
        IReadOnlyDictionary<string, string>? routeValues)
    {
        object target = root.DataContext ?? root;
        if (!string.IsNullOrWhiteSpace(stateJson))
        {
            using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(stateJson);
            if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                foreach (System.Text.Json.JsonProperty prop in doc.RootElement.EnumerateObject())
                {
                    AssignJsonProperty(target, prop.Name, prop.Value);
                }
            }
        }

        if (routeValues is not null)
        {
            foreach (KeyValuePair<string, string> pair in routeValues)
            {
                AssignStringProperty(target, pair.Key, pair.Value);
            }
        }
    }

    private HtmlDomElement AdoptOrCreatePeer(UIElement element, JSObject parentElement, int childIndex)
    {
        string expectedTag = HtmlTagMapping.GetTag(element);
        JSObject? existing = DomInterop.GetChildElementAt(parentElement, childIndex);
        if (existing is not null &&
            string.Equals(DomInterop.GetTagName(existing), expectedTag, StringComparison.OrdinalIgnoreCase))
        {
            return HtmlDomElement.Create(element, parentElement);
        }

        if (existing is not null)
        {
            DomInterop.WarnConsole($"Hydration mismatch for {element.GetType().Name}: expected <{expectedTag}>, found <{DomInterop.GetTagName(existing)}>.");
            HtmlDomElement replacement = HtmlDomElement.Create(element, parentElement);
            if (replacement.Element is JSObject newEl)
            {
                DomInterop.ReplaceChildElement(parentElement, newEl, existing);
            }

            return replacement;
        }

        HtmlDomElement created = HtmlDomElement.Create(element, parentElement);
        if (created.Element is JSObject el)
        {
            DomInterop.AppendChild(parentElement, el);
        }

        return created;
    }

    private static void AssignJsonProperty(object target, string name, System.Text.Json.JsonElement value)
    {
        System.Reflection.PropertyInfo? prop = target.GetType().GetProperty(
            name,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
        if (prop is null || !prop.CanWrite)
        {
            return;
        }

        object? converted = System.Text.Json.JsonSerializer.Deserialize(value.GetRawText(), prop.PropertyType);
        prop.SetValue(target, converted);
    }

    private static void AssignStringProperty(object target, string name, string value)
    {
        System.Reflection.PropertyInfo? prop = target.GetType().GetProperty(
            name,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
        if (prop is null || !prop.CanWrite)
        {
            return;
        }

        object? converted = prop.PropertyType == typeof(string)
            ? value
            : Convert.ChangeType(value, Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType, CultureInfo.InvariantCulture);
        prop.SetValue(target, converted);
    }

    /// <summary>
    /// Releases DOM elements and subscriptions while leaving the shared controls available for reuse.
    /// </summary>
    public void Unmount()
    {
        using IDisposable? animationRoot = _animationRoot;
        _animationRoot = null;
        try
        {
            Application.Current.CurrentThemeChanged -= OnCurrentThemeChanged;
            AnimationClock.FrameRequested -= OnFrameRequested;
            if (RootVisual is not null)
            {
                RootVisual.VisualInvalidated -= OnVisualInvalidated;
            }

            CancelClockTick();

            // Disconnecting the native-ui element removes its pointer listeners.
            if (_rootElement is not null)
            {
                DomInterop.RemoveElement(_rootElement);
            }

            _styleSheet?.Dispose();
            _styleSheet = null;
            _pointerRouter.Reset();
            _overlayManager?.Dispose();
            RootVisual = null;
            _rootDom?.Dispose();
        }
        finally
        {
            _keyboard = null;
            _overlayManager = null;
            _rootDom = null;
            _rootElement?.Dispose();
            _rootElement = null;
            _container?.Dispose();
            _container = null;
        }
    }

    /// <summary>
    /// Routes one native pointer event to the shared hover state and routed events.
    /// Browser selection and other default actions are unaffected by <see cref="RoutedEventArgs.Handled"/>.
    /// </summary>
    internal void DispatchPointerEvent(in PointerEventData pointerEvent)
    {
        if (_disposed || _rootDom is null || RootVisual is null)
        {
            return;
        }

        UIElement root = RootVisual;
        if (pointerEvent.Kind == PointerEventKind.Press && _keyboard is not null)
        {
            _keyboard.MostRecentInput = FocusState.Pointer;
        }

        UIElement? hoveredElement = pointerEvent.Kind is PointerEventKind.Leave or PointerEventKind.Cancel
            ? null
            : HtmlDomElement.FindByNodeId(pointerEvent.NodeId)?.Source;
        _pointerRouter.UpdateHover(
            hoveredElement,
            pointerEvent.PointerId,
            pointerEvent.Position,
            pointerEvent.Buttons,
            pointerEvent.Modifiers);

        RoutedEvent<PointerEventArgs>? routedEvent = pointerEvent.Kind switch
        {
            PointerEventKind.Press => UIElement.PointerPressedEvent,
            PointerEventKind.Release => UIElement.PointerReleasedEvent,
            PointerEventKind.Move => UIElement.PointerMovedEvent,
            _ => null
        };

        if (pointerEvent.Kind == PointerEventKind.Press)
        {
            _overlayManager?.HandlePointerPressed(hoveredElement);
        }

        if (!ReferenceEquals(RootVisual, root) ||
            (hoveredElement is not null && !root.IsAncestorOf(hoveredElement)))
        {
            return;
        }

        UIElement? captured = InputManager.Current.GetPointerCapture(root, pointerEvent.PointerId);
        if (pointerEvent.Kind == PointerEventKind.Cancel)
        {
            captured?.ReleasePointerCapture(pointerEvent.PointerId);
            return;
        }

        UIElement? inputElement = captured ?? hoveredElement?.GetInputTarget();
        if (routedEvent is not null && inputElement is not null)
        {
            inputElement.RaiseEvent(routedEvent, new PointerEventArgs(
                pointerEvent.PointerId,
                pointerEvent.Position,
                pointerEvent.Buttons,
                pointerEvent.Modifiers,
                pointerEvent.ClickCount));
        }

        if (pointerEvent.Kind == PointerEventKind.Release)
        {
            InputManager.Current.GetPointerCapture(root, pointerEvent.PointerId)?.ReleasePointerCapture(pointerEvent.PointerId);
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (disposing)
        {
            HotReloadManager.HotReloaded -= OnHotReloaded;
            try
            {
                Unmount();
            }
            finally
            {
                _stopped.TrySetResult();
            }
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Mounts the root without creating browser DOM elements.
    /// </summary>
    internal void MountHeadless(UIElement root)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(root);
        Unmount();
        MountCore(root, useBrowserInterop: false);
    }

    private void MountCore(UIElement root, bool useBrowserInterop)
    {
        try
        {
            _keyboard = InputManager.Current.PrimaryKeyboardDevice;
            _overlayManager = new OverlayManager(root);
            RootVisual = root;
            _animationRoot = AnimationClock.AttachRoot(root);
            if (useBrowserInterop)
            {
                root.InvalidateStyle();
                DomInterop.InjectStyleSheet(StyleSheetCss.BaseStyleSheet.Id, StyleSheetCss.BaseStyleSheet.RawCss);
                UpdateStyleSheet();
            }

            if (_container is not null && useBrowserInterop)
            {
                _rootElement = DomInterop.CreateElement("native-ui");
                DomInterop.SetAttribute(_rootElement, StyleSheetCss.ScopeAttribute, _scopeId.ToString(CultureInfo.InvariantCulture));
                DomInterop.SetAttribute(_rootElement, "data-platform", Application.Current.Platform);
                DomInterop.SetPointerDispatcher(_rootElement, OnPointerEvent);
                DomInterop.SetFocusDispatcher(_rootElement, OnFocus);
                DomInterop.SetKeyDispatcher(_rootElement, OnKeyEvent);
                DomInterop.SetResizeDispatcher(_rootElement, OnResize);
                AnimationClock.FrameRequested += OnFrameRequested;
                root.VisualInvalidated += OnVisualInvalidated;

                Application.Current.CurrentThemeChanged += OnCurrentThemeChanged;
                UpdateThemeAttribute();
            }

            _rootDom = HtmlDomElement.Create(root, _rootElement);
            _rootDom.Attach();
            if (_container is not null && _rootElement is not null && _rootDom.Element is JSObject element)
            {
                DomInterop.AppendChild(_rootElement, element);
                DomInterop.AppendChild(_container, _rootElement);
                ScheduleClockTick();
            }
        }
        catch
        {
            Unmount();
            throw;
        }
    }

    /// <summary>
    /// Reads the <c>PointerEventEntry</c> forwarded by the <c>native-ui</c> element and releases its browser reference.
    /// </summary>
    private void OnPointerEvent(JSObject pointerEvent)
    {
        using (pointerEvent)
        {
            DispatchPointerEvent(new PointerEventData
            {
                Kind = (PointerEventKind)pointerEvent.GetPropertyAsInt32("kind"),
                NodeId = pointerEvent.GetPropertyAsInt32("nodeId"),
                PointerId = pointerEvent.GetPropertyAsInt32("pointerId"),
                Position = new Point(pointerEvent.GetPropertyAsDouble("x"), pointerEvent.GetPropertyAsDouble("y")),
                Buttons = (PointerButtons)pointerEvent.GetPropertyAsInt32("buttons"),
                Modifiers = (InputModifiers)pointerEvent.GetPropertyAsInt32("modifiers"),
                ClickCount = pointerEvent.GetPropertyAsInt32("clickCount")
            });
        }
    }

    /// <summary>
    /// Records a browser focus change in the <see cref="KeyboardDevice"/>. The browser owns focus on Web. Focus that matches
    /// <c>:focus-visible</c> counts as keyboard focus, and other focus as pointer focus.
    /// </summary>
    private void OnFocus(int nodeId, bool isFocused, bool isVisible)
    {
        if (_keyboard is null || HtmlDomElement.FindByNodeId(nodeId)?.Source is not UIElement element ||
            !ReferenceEquals(element.VisualRoot, RootVisual))
        {
            return;
        }

        if (isFocused)
        {
            _keyboard.HandleGotFocus(element, isVisible ? FocusState.Keyboard : FocusState.Pointer);
        }
        else
        {
            _keyboard.HandleLostFocus(element);
        }
    }

    /// <summary>
    /// Reads the <c>KeyEventEntry</c> forwarded by the <c>native-ui</c> element, raises the key event on the element that
    /// has focus or on the root, and releases its browser reference.
    /// </summary>
    /// <returns><see langword="true"/> when a handler handled the event, which prevents the browser's default action.</returns>
    private bool OnKeyEvent(JSObject keyEvent)
    {
        using (keyEvent)
        {
            if (_disposed || RootVisual is null)
            {
                return false;
            }

            string key = keyEvent.GetPropertyAsString("key") ?? string.Empty;
            (Key logicalKey, string? text) = MapKey(key);
            InputModifiers modifiers = (InputModifiers)keyEvent.GetPropertyAsInt32("modifiers");
            bool isDown = keyEvent.GetPropertyAsBoolean("isDown");
            KeyEventArgs args = new(
                logicalKey,
                text,
                modifiers,
                keyEvent.GetPropertyAsBoolean("isRepeat"));
            UIElement target = HtmlDomElement.FindByNodeId(keyEvent.GetPropertyAsInt32("nodeId"))?.Source ?? RootVisual;
            if (_keyboard is not null)
            {
                _keyboard.MostRecentInput = FocusState.Keyboard;
            }

            if (isDown && !target.IsEffectivelyEnabled)
            {
                return logicalKey != Key.Tab;
            }

            target.RaiseEvent(isDown ? UIElement.KeyDownEvent : UIElement.KeyUpEvent, args);
            if (args.Handled)
            {
                return true;
            }

            if (isDown && logicalKey == Key.Tab && _keyboard is not null)
            {
                UIElement focused = _keyboard.FocusedElement ?? target;
                if (KeyboardNavigation.HasActiveMode(focused))
                {
                    FocusNavigationDirection direction = modifiers.HasFlag(InputModifiers.Shift)
                        ? FocusNavigationDirection.Previous
                        : FocusNavigationDirection.Next;
                    _keyboard.MoveFocus(RootVisual, direction);
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Maps a DOM <c>KeyboardEvent.key</c> value to a logical key. A single character is <see cref="Key.Character"/>, and
    /// a named key without a <see cref="Key"/> member, such as a modifier key, is <see cref="Key.None"/>.
    /// </summary>
    private static (Key Key, string? Text) MapKey(string key)
    {
        if (key == " ")
        {
            return (Key.Space, key);
        }

        if (key.Length == 1 || (key.Length == 2 && char.IsSurrogatePair(key, 0)))
        {
            return (Key.Character, key);
        }

        return key switch
        {
            "Tab" => (Key.Tab, null),
            "Enter" => (Key.Enter, null),
            "Escape" => (Key.Escape, null),
            "Backspace" => (Key.Backspace, null),
            "Delete" => (Key.Delete, null),
            "Insert" => (Key.Insert, null),
            "ArrowLeft" => (Key.ArrowLeft, null),
            "ArrowUp" => (Key.ArrowUp, null),
            "ArrowRight" => (Key.ArrowRight, null),
            "ArrowDown" => (Key.ArrowDown, null),
            "Home" => (Key.Home, null),
            "End" => (Key.End, null),
            "PageUp" => (Key.PageUp, null),
            "PageDown" => (Key.PageDown, null),
            "ContextMenu" => (Key.ContextMenu, null),
            _ when Enum.TryParse(key, ignoreCase: false, out Key functionKey) && functionKey is >= Key.F1 and <= Key.F12 => (functionKey, null),
            _ => (Key.None, null)
        };
    }

    private static void OnResize(JSObject batch)
    {
        using (batch)
        {
            int length = batch.GetPropertyAsInt32("length");
            for (int i = 0; i < length; i++)
            {
                using JSObject? entry = batch.GetPropertyAsJSObject(i.ToString());
                if (entry is null)
                {
                    continue;
                }

                int nodeId = entry.GetPropertyAsInt32("nodeId");
                double width = entry.GetPropertyAsDouble("width");
                double height = entry.GetPropertyAsDouble("height");
                HtmlDomElement? node = HtmlDomElement.FindByNodeId(nodeId);
                if (node?.Source is UIElement element)
                {
                    Rect current = element.Bounds;
                    element.UpdateRenderedBounds(new Rect(current.X, current.Y, width, height));
                }
            }
        }
    }

    /// <summary>
    /// Requests the next screen refresh for frame targets. The browser runs CSS animations itself, so this root never
    /// attaches as a clock driver and style animations stay off.
    /// </summary>
    private void OnFrameRequested(UIElement root)
    {
        if (ReferenceEquals(root, RootVisual))
        {
            ScheduleClockTick();
        }
    }

    private void ScheduleClockTick()
    {
        if (_disposed || _rootDom is null || RootVisual is null || !AnimationClock.HasActiveAnimations(RootVisual))
        {
            CancelClockTick();
            return;
        }

        _clockRequestId ??= DomInterop.RequestAnimationFrame(OnClockFrame);
    }

    private void CancelClockTick()
    {
        if (_clockRequestId is int requestId)
        {
            DomInterop.CancelAnimationFrame(requestId);
            _clockRequestId = null;
        }
    }

    private void OnVisualInvalidated(object? sender, EventArgs e)
    {
        ScheduleClockTick();
    }

    private void OnClockFrame()
    {
        _clockRequestId = null;
        if (_disposed || _rootDom is null || RootVisual is null)
        {
            return;
        }

        try
        {
            AnimationClock.Tick(RootVisual);
        }
        finally
        {
            ScheduleClockTick();
        }
    }

    private void OnCurrentThemeChanged(object? sender, ThemeChangedEventArgs e)
    {
        RootVisual?.InvalidateStyle();
        UpdateThemeAttribute();
    }

    /// <summary>
    /// Sets <c>data-theme</c> on the <c>native-ui</c> element to <see cref="Application.CurrentTheme"/>.
    /// Compiled color-scheme rules and the base stylesheet select this attribute.
    /// </summary>
    private void UpdateThemeAttribute()
    {
        if (_rootElement is not null)
        {
            DomInterop.SetAttribute(_rootElement, ThemeAttribute, Application.Current.CurrentTheme == Theme.Dark ? "dark" : "light");
        }
    }

    private void OnHotReloaded(Type[]? updatedTypes)
    {
        if (_disposed || RootVisual is null)
        {
            return;
        }

        RootVisual.RecomputeStyle();
        if (_container is not null)
        {
            UpdateStyleSheet();
        }
    }

    /// <summary>
    /// Releases the previous stylesheet only after adopting the current one, which keeps a shared identifier adopted.
    /// </summary>
    private void UpdateStyleSheet()
    {
        AdoptedStyleSheet? previous = _styleSheet;
        _styleSheet = AdoptStyleSheet();
        previous?.Dispose();
    }

    private AdoptedStyleSheet? AdoptStyleSheet()
    {
        if (RootVisual?.StyleResolver is StyleSheet styleSheet)
        {
            return AdoptedStyleSheet.Adopt($"NativeUI.StyleSheet.{_scopeId}", StyleSheetCss.Write(styleSheet, _scopeId));
        }

        // HtmlDomView adopts the stylesheet of a root view.
        if (RootVisual is View { StyleSheet: not null })
        {
            return null;
        }

        return RootVisual is not null && CssStyleRegistry.TryGet(RootVisual.StyleSheetId, out CssStyleSheet? sheet) && sheet is not null
            ? AdoptedStyleSheet.Adopt(sheet.Id, sheet.RawCss)
            : null;
    }
}
