using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace NativeUI.Controls.Web;

/// <summary>
/// Provides minimal browser DOM interoperability via <see cref="JSImportAttribute"/> and <see cref="JSObject"/>.
/// All component lifecycle, Virtual DOM reconciliation, and observable bindings remain in C#.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class DomInterop
{
    /// <summary>
    /// Queries a DOM element in the current document by CSS selector.
    /// </summary>
    [JSImport("querySelector", "nativeui-dom")]
    public static partial JSObject? QuerySelector(string selector);

    /// <summary>
    /// Creates a new HTML DOM element with the specified <paramref name="tagName"/> (<c>"div"</c>, <c>"span"</c>, etc.).
    /// </summary>
    [JSImport("createElement", "nativeui-dom")]
    public static partial JSObject CreateElement(string tagName);

    /// <summary>
    /// Creates a native HTML button.
    /// </summary>
    [JSImport("createElement", "nativeui-button")]
    internal static partial JSObject CreateButtonElement();

    /// <summary>
    /// Creates a native HTML span.
    /// </summary>
    [JSImport("createElement", "nativeui-text")]
    internal static partial JSObject CreateTextElement();

    /// <summary>
    /// Creates a native HTML input.
    /// </summary>
    [JSImport("createElement", "nativeui-input")]
    internal static partial JSObject CreateInputElement();

    /// <summary>
    /// Gets an attribute value, or null when the attribute is absent.
    /// </summary>
    [JSImport("getAttribute", "nativeui-dom")]
    public static partial string? GetAttribute(JSObject element, string name);

    /// <summary>
    /// Gets an inline CSS declaration, or an empty string when it is absent.
    /// </summary>
    [JSImport("getStyleProperty", "nativeui-dom")]
    public static partial string GetStyleProperty(JSObject element, string propertyName);

    /// <summary>
    /// Gets the current text content.
    /// </summary>
    [JSImport("getTextContent", "nativeui-dom")]
    public static partial string GetTextContent(JSObject element);

    /// <summary>
    /// Gets the current CSS class names.
    /// </summary>
    [JSImport("getClassName", "nativeui-dom")]
    public static partial string GetClassName(JSObject element);

    /// <summary>
    /// Sets the <c>textContent</c> property of a DOM element.
    /// </summary>
    [JSImport("setTextContent", "nativeui-dom")]
    public static partial void SetTextContent(JSObject element, string text);

    /// <summary>
    /// Sets the <c>className</c> property of a DOM element.
    /// </summary>
    [JSImport("setClassName", "nativeui-dom")]
    public static partial void SetClassName(JSObject element, string className);

    /// <summary>
    /// Sets an HTML attribute on a DOM element.
    /// </summary>
    [JSImport("setAttribute", "nativeui-dom")]
    public static partial void SetAttribute(JSObject element, string name, string value);

    /// <summary>
    /// Removes an attribute so browser defaults and CSS can apply again.
    /// </summary>
    [JSImport("removeAttribute", "nativeui-dom")]
    public static partial void RemoveAttribute(JSObject element, string name);

    /// <summary>
    /// Sets an inline CSS style property on a DOM element.
    /// </summary>
    [JSImport("setStyleProperty", "nativeui-dom")]
    public static partial void SetStyleProperty(JSObject element, string propertyName, string value);

    /// <summary>
    /// Removes an inline CSS declaration.
    /// </summary>
    [JSImport("removeStyleProperty", "nativeui-dom")]
    public static partial void RemoveStyleProperty(JSObject element, string propertyName);

    /// <summary>
    /// Appends a child DOM element to a parent DOM element.
    /// </summary>
    [JSImport("appendChild", "nativeui-dom")]
    public static partial void AppendChild(JSObject parent, JSObject child);

    /// <summary>
    /// Inserts or moves a child before a reference node, or appends when the reference is null.
    /// </summary>
    [JSImport("insertBefore", "nativeui-dom")]
    public static partial void InsertBefore(JSObject parent, JSObject child, JSObject? reference);

    /// <summary>Reads a child node by its DOM index.</summary>
    [JSImport("getChildAt", "nativeui-dom")]
    public static partial JSObject? GetChildAt(JSObject parent, int index);

    /// <summary>Checks a child's position without replacing or moving it.</summary>
    [JSImport("isChildAt", "nativeui-dom")]
    public static partial bool IsChildAt(JSObject parent, JSObject child, int index);

    /// <summary>Connects native anchor activation to its shared inline event.</summary>
    [JSImport("setHyperlinkHandler", "nativeui-text")]
    public static partial void SetHyperlinkHandler(JSObject element,
        [JSMarshalAs<JSType.Function<JSType.Boolean>>] Func<bool> dispatch);

    /// <summary>Releases a native anchor's activation callback.</summary>
    [JSImport("clearHyperlinkHandler", "nativeui-text")]
    public static partial void ClearHyperlinkHandler(JSObject element);

    /// <summary>
    /// Removes a child DOM element from a parent DOM element.
    /// </summary>
    [JSImport("removeChild", "nativeui-dom")]
    public static partial void RemoveChild(JSObject parent, JSObject child);

    /// <summary>
    /// Detaches an element from its DOM parent.
    /// </summary>
    [JSImport("removeElement", "nativeui-dom")]
    public static partial void RemoveElement(JSObject element);

    /// <summary>
    /// Associates a DOM element with the identifier reported for pointer events targeting it.
    /// </summary>
    [JSImport("setNodeId", "nativeui-root")]
    public static partial void SetNodeId(JSObject element, int nodeId);

    /// <summary>
    /// Scrolls an element to the given offset, which the browser limits to the scrollable range.
    /// </summary>
    [JSImport("scrollTo", "nativeui-dom")]
    public static partial void ScrollTo(JSObject element, double x, double y);

    /// <summary>
    /// Reads an element's <c>scrollLeft</c>, <c>scrollTop</c>, <c>scrollWidth</c>, <c>scrollHeight</c>, <c>clientWidth</c>, and <c>clientHeight</c>.
    /// </summary>
    [JSImport("getScrollMetrics", "nativeui-dom")]
    public static partial JSObject GetScrollMetrics(JSObject element);

    /// <summary>
    /// Invokes <paramref name="dispatch"/> whenever the browser's color scheme preference changes, for the application's lifetime.
    /// </summary>
    [JSImport("observeColorScheme", "nativeui-theme")]
    public static partial void ObserveColorScheme([JSMarshalAs<JSType.Function>] Action dispatch);

    /// <summary>
    /// Gets whether the browser reports a dark color scheme preference.
    /// </summary>
    [JSImport("prefersDarkColorScheme", "nativeui-theme")]
    public static partial bool PrefersDarkColorScheme();

    /// <summary>
    /// Sets the callback that a <c>native-ui</c> element invokes with each forwarded pointer event.
    /// The element adds its delegated listeners when connected and removes them when disconnected.
    /// </summary>
    [JSImport("setPointerDispatcher", "nativeui-root")]
    public static partial void SetPointerDispatcher(
        JSObject root,
        [JSMarshalAs<JSType.Function<JSType.Object>>] Action<JSObject> dispatch);

    /// <summary>Attaches input handling to its native element.</summary>
    [JSImport("observeEvents", "nativeui-input")]
    internal static partial JSObject ObserveInput(JSObject element, [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> dispatch);

    /// <summary>Disconnects the owned input subscription before disposal.</summary>
    [JSImport("unobserveEvents", "nativeui-input")]
    internal static partial void UnobserveInput(JSObject subscription);

    /// <summary>Attaches dialog handling to its native element.</summary>
    [JSImport("observeEvents", "nativeui-dialog")]
    internal static partial JSObject ObserveDialog(JSObject element, [JSMarshalAs<JSType.Function>] Action dispatch);

    /// <summary>Disconnects the owned dialog subscription before disposal.</summary>
    [JSImport("unobserveEvents", "nativeui-dialog")]
    internal static partial void UnobserveDialog(JSObject subscription);

    /// <summary>Attaches scroll handling to its native element.</summary>
    [JSImport("observeScroll", "nativeui-dom")]
    internal static partial JSObject ObserveScroll(JSObject element, [JSMarshalAs<JSType.Function>] Action dispatch);

    /// <summary>Disconnects the owned scroll subscription before disposal.</summary>
    [JSImport("unobserveScroll", "nativeui-dom")]
    internal static partial void UnobserveScroll(JSObject subscription);

    /// <summary>Attaches contextmenu handling to its native element.</summary>
    [JSImport("observeEvents", "nativeui-context-menu")]
    internal static partial JSObject ObserveContextMenu(JSObject element);

    /// <summary>Disconnects the owned contextmenu subscription before disposal.</summary>
    [JSImport("unobserveEvents", "nativeui-context-menu")]
    internal static partial void UnobserveContextMenu(JSObject subscription);

    /// <summary>Attaches an activation callback to one native label.</summary>
    [JSImport("observeEvents", "nativeui-label")]
    internal static partial JSObject ObserveLabel(JSObject element,
        [JSMarshalAs<JSType.Function>] Action dispatch);

    /// <summary>Disconnects the native label subscription before its reference is disposed.</summary>
    [JSImport("unobserveEvents", "nativeui-label")]
    internal static partial void UnobserveLabel(JSObject subscription);

    /// <summary>Attaches native action callbacks to one form.</summary>
    [JSImport("observeEvents", "nativeui-form")]
    internal static partial JSObject ObserveForm(JSObject element,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number>>] Action<int, int> dispatch);

    /// <summary>Disconnects the native form subscription before its reference is disposed.</summary>
    [JSImport("unobserveEvents", "nativeui-form")]
    internal static partial void UnobserveForm(JSObject subscription);

    /// <summary>
    /// Sets the callback that a <c>native-ui</c> element invokes with the node identifier, new state, and
    /// <c>:focus-visible</c> match of each attached element that gains or loses focus. The element adds its listeners
    /// when connected and removes them when disconnected.
    /// </summary>
    [JSImport("setFocusDispatcher", "nativeui-root")]
    public static partial void SetFocusDispatcher(
        JSObject root,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Boolean, JSType.Boolean>>] Action<int, bool, bool> dispatch);

    /// <summary>
    /// Sets the callback that a <c>native-ui</c> element invokes with each key press and release, as a
    /// <c>KeyEventEntry</c>. The element prevents the browser's default action when the callback returns
    /// <see langword="true"/>. The element adds its listeners when connected and removes them when disconnected.
    /// </summary>
    [JSImport("setKeyDispatcher", "nativeui-root")]
    public static partial void SetKeyDispatcher(
        JSObject root,
        [JSMarshalAs<JSType.Function<JSType.Object, JSType.Boolean>>] Func<JSObject, bool> dispatch);

    /// <summary>
    /// Sets the callback that a <c>native-ui</c> element invokes with the node identifier and new bounds of each resized descendant.
    /// </summary>
    [JSImport("setResizeDispatcher", "nativeui-root")]
    public static partial void SetResizeDispatcher(
        JSObject root,
        [JSMarshalAs<JSType.Function<JSType.Object>>] Action<JSObject> dispatch);

    /// <summary>
    /// Observes resize changes on the specified DOM element using <c>ResizeObserver</c>.
    /// </summary>
    [JSImport("observeResize", "nativeui-root")]
    public static partial void ObserveResize(JSObject root, JSObject element);

    /// <summary>
    /// Stops observing resize changes on the specified DOM element.
    /// </summary>
    [JSImport("unobserveResize", "nativeui-root")]
    public static partial void UnobserveResize(JSObject root, JSObject element);

    /// <summary>
    /// Appends <paramref name="element"/> to the <c>native-ui</c> element containing <paramref name="parent"/>,
    /// and returns false when there is none.
    /// </summary>
    [JSImport("mountPortal", "nativeui-portal")]
    public static partial bool MountPortal(JSObject parent, JSObject element);

    /// <summary>
    /// Appends <paramref name="element"/> to <paramref name="parent"/> and shows it in the browser's top layer as a manual
    /// popover, and returns false when <paramref name="parent"/> is not in the document.
    /// </summary>
    [JSImport("showPortal", "nativeui-portal")]
    public static partial bool ShowPortal(JSObject parent, JSObject element, JSObject? source);

    /// <summary>Updates an open popover's native invoker association.</summary>
    [JSImport("setPortalSource", "nativeui-portal")]
    public static partial void SetPortalSource(JSObject element, JSObject? source);

    /// <summary>Observes resize and scroll events affecting a portal arrow.</summary>
    [JSImport("observePortal", "nativeui-portal")]
    public static partial JSObject ObservePortal(JSObject element, JSObject anchor, [JSMarshalAs<JSType.Function>] Action callback);

    /// <summary>Disconnects a portal observer and cancels its pending animation frame.</summary>
    [JSImport("disconnectPortalObserver", "nativeui-portal")]
    public static partial void DisconnectPortalObserver(JSObject observer);

    /// <summary>
    /// Opens a dialog element, as a modal one in the browser's top layer when <paramref name="isModal"/> is true.
    /// </summary>
    [JSImport("showDialog", "nativeui-dialog")]
    public static partial void ShowDialog(JSObject element, bool isModal);

    /// <summary>
    /// Reads the bounds of an element relative to the viewport, as an object with <c>x</c>, <c>y</c>, <c>width</c>, and <c>height</c>.
    /// </summary>
    [JSImport("getBounds", "nativeui-dom")]
    public static partial JSObject GetBounds(JSObject element);

    /// <summary>
    /// Reads the viewport size, as an object with <c>width</c> and <c>height</c>.
    /// </summary>
    [JSImport("getViewportSize", "nativeui-dom")]
    public static partial JSObject GetViewportSize();

    /// <summary>
    /// Plays a <c>@keyframes</c> rule on an element and invokes <paramref name="dispatch"/> when it ends or is cancelled.
    /// Returns a handle for <see cref="CancelAnimation"/>, or null when the browser found no such rule, after invoking the callback.
    /// </summary>
    [JSImport("animate", "nativeui-root")]
    public static partial JSObject? Animate(
        JSObject element,
        string name,
        double durationMilliseconds,
        string easing,
        double iterations,
        [JSMarshalAs<JSType.Function>] Action dispatch);

    /// <summary>
    /// Cancels an animation returned by <see cref="Animate"/>.
    /// </summary>
    [JSImport("cancelAnimation", "nativeui-root")]
    public static partial void CancelAnimation(JSObject animation);

    /// <summary>
    /// Gets the current value of an input element.
    /// </summary>
    [JSImport("getValue", "nativeui-input")]
    public static partial string GetValue(JSObject element);

    /// <summary>
    /// Sets the current value of an input element.
    /// </summary>
    [JSImport("setValue", "nativeui-input")]
    public static partial void SetValue(JSObject element, string value);

    /// <summary>
    /// Moves keyboard focus to an element.
    /// </summary>
    [JSImport("focus", "nativeui-dom")]
    public static partial void Focus(JSObject element);

    /// <summary>
    /// Removes keyboard focus from an element.
    /// </summary>
    [JSImport("blur", "nativeui-dom")]
    public static partial void Blur(JSObject element);

    /// <summary>
    /// Injects or updates a <c>&lt;style&gt;</c> tag in <c>document.head</c> for a compiled <c>CssStyleSheet</c>.
    /// </summary>
    [JSImport("injectStyleSheet", "nativeui-styles")]
    public static partial void InjectStyleSheet(string id, string cssText);

    /// <summary>
    /// Removes a stylesheet added by <see cref="InjectStyleSheet"/>.
    /// </summary>
    [JSImport("removeStyleSheet", "nativeui-styles")]
    public static partial void RemoveStyleSheet(string id);

    /// <summary>
    /// Invokes <paramref name="completed"/> after the transitions and the animations with a finite number of iterations
    /// of <paramref name="element"/> itself end, or at once when it has none.
    /// </summary>
    [JSImport("waitForAnimations", "nativeui-root")]
    public static partial void WaitForAnimations(JSObject element, [JSMarshalAs<JSType.Function>] Action completed);

    /// <summary>
    /// Requests an animation frame and returns its cancellation identifier.
    /// </summary>
    [JSImport("requestAnimationFrame", "nativeui-root")]
    public static partial int RequestAnimationFrame([JSMarshalAs<JSType.Function>] Action dispatch);

    /// <summary>
    /// Cancels a pending animation frame.
    /// </summary>
    [JSImport("cancelAnimationFrame", "nativeui-root")]
    public static partial void CancelAnimationFrame(int requestId);

    [JSImport("getHydrationState", "nativeui-dom")]
    internal static partial string GetHydrationState();

    [JSImport("getCurrentPath", "nativeui-dom")]
    internal static partial string GetCurrentPath();

    [JSImport("getChildElementAt", "nativeui-dom")]
    internal static partial JSObject? GetChildElementAt(JSObject parent, int index);

    [JSImport("getTagName", "nativeui-dom")]
    internal static partial string GetTagName(JSObject element);

    [JSImport("replaceChildElement", "nativeui-dom")]
    internal static partial void ReplaceChildElement(JSObject parent, JSObject newChild, JSObject oldChild);

    [JSImport("warnConsole", "nativeui-dom")]
    internal static partial void WarnConsole(string message);

    /// <summary>
    /// Returns the offset of <paramref name="element"/> relative to <paramref name="relativeTo"/> as an object with
    /// <c>x</c> and <c>y</c>.
    /// </summary>
    [JSImport("getOffset", "nativeui-dom")]
    public static partial JSObject GetOffset(JSObject element, JSObject relativeTo);

    [JSImport("openWindow", "nativeui-window")]
    internal static partial JSObject? OpenWindow(
        string? url,
        string title,
        double width,
        double height,
        [JSMarshalAs<JSType.Function>] Action onClosed);

    [JSImport("getWindowContainer", "nativeui-window")]
    internal static partial JSObject? GetWindowContainer(JSObject handle);

    [JSImport("setWindowTitle", "nativeui-window")]
    internal static partial void SetWindowTitle(JSObject handle, string title);

    [JSImport("closeWindow", "nativeui-window")]
    internal static partial void CloseWindow(JSObject handle);
}
