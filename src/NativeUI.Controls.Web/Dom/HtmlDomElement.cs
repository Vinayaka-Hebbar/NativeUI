using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Media.Animation;
using NativeUI.Styling;

namespace NativeUI.Controls.Web;

/// <summary>
/// Owns a mounted element's DOM reference, property synchronization, and browser operations.
/// Operations must run on the browser's UI thread.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlAttribute(nameof(UIElement.Id), "id")]
[HtmlAttribute(nameof(UIElement.Class), "class", Formatter = typeof(NonEmptyStringFormatter))]
[HtmlAttribute(nameof(UIElement.PartName), StyleSheetCss.PartAttribute)]
public partial class HtmlDomElement : IElementHandler, IDisposable
{
    private static readonly Dictionary<int, HtmlDomElement> s_attachedElements = [];

    private JSObject? _element;
    private HtmlDomElement? _parent;
    private int _nodeId;
    private Style? _inlineStyle;
    private bool _attached;
    private HtmlResizeObserver? _resizeObserver;
    private string _className = string.Empty;
    private string? _text;
    private bool _disposed;
    private Label? _label;

    /// <summary>
    /// Gets the inline <c>display</c> value while the element is visible, or null to leave it to stylesheets.
    /// </summary>
    protected virtual string? VisibleDisplay => null;

    /// <summary>
    /// Gets a value indicating whether this proxy has been disposed.
    /// </summary>
    internal bool IsDisposed => _disposed;

    internal HtmlDomElement(UIElement source, JSObject? element, string tagName)
    {
        Source = source;
        _element = element;
        TagName = tagName;
    }

    /// <summary>
    /// Gets the HTML tag represented by this proxy, such as <c>span</c> or <c>div</c>.
    /// </summary>
    public string TagName { get; private set; }

    /// <summary>
    /// Gets the current CSS class names.
    /// </summary>
    public virtual string ClassName
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _element is not null ? DomInterop.GetClassName(_element) : _className;
        }
    }

    /// <summary>
    /// Gets the current text content.
    /// </summary>
    public string TextContent
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _element is not null ? DomInterop.GetTextContent(_element) : _text ?? string.Empty;
        }
    }

    /// <summary>
    /// Gets an attribute value, or null when the attribute is absent.
    /// </summary>
    public string? GetAttribute(string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (_element is null)
        {
            return null;
        }

        return DomInterop.GetAttribute(_element, name);
    }

    /// <summary>
    /// Gets an inline CSS declaration, or null when it is absent.
    /// </summary>
    public string? GetStyleProperty(string propertyName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        if (_element is null)
        {
            return null;
        }

        string value = DomInterop.GetStyleProperty(_element, propertyName);
        return value.Length == 0 ? null : value;
    }

    internal JSObject? Element => _element;

    /// <summary>Replaces a presentation node while retaining its owning control and DOM position.</summary>
    protected void ReplaceElement(JSObject replacement, string tagName)
    {
        if (_element is null) return;
        _resizeObserver?.Dispose();
        _resizeObserver = null;
        ImageInterop.ReplaceElement(_element, replacement);
        _element.Dispose();
        _element = replacement;
        TagName = tagName;
        if (_nodeId != 0) DomInterop.SetNodeId(replacement, _nodeId);
        if (Source.IsSizeObserved && RootElement is not null)
        {
            _resizeObserver = new HtmlResizeObserver(RootElement, replacement);
            _resizeObserver.Observe();
        }
    }


    /// <summary>
    /// Gets the owning native-ui element, including while this element is detached.
    /// </summary>
    protected JSObject? RootElement { get; private set; }

    /// <summary>
    /// Gets the DOM element of the parent proxy, or null when there is none.
    /// </summary>
    internal JSObject? ParentElement => _parent?._element;

    /// <summary>
    /// Gets the identifier reported for pointer events targeting this element, or zero when it is not attached.
    /// </summary>
    internal int NodeId => _nodeId;

    /// <summary>
    /// Finds an attached element by the identifier reported for a pointer event.
    /// </summary>
    internal static HtmlDomElement? FindByNodeId(int nodeId)
    {
        return s_attachedElements.GetValueOrDefault(nodeId);
    }

    /// <summary>
    /// Gets the shared control whose properties this proxy synchronizes.
    /// </summary>
    protected internal UIElement Source { get; }

    internal static HtmlDomElement Create(UIElement source, JSObject? rootElement)
    {
        if (source.Handler is not null)
        {
            throw new InvalidOperationException("The control already owns a DOM peer.");
        }

        string tagName = HtmlTagMapping.GetTag(source);
        JSObject? element = null;
        if (rootElement is not null)
        {
            element = source switch
            {
                CanvasView => CanvasInterop.CreateElement(),
                Button => DomInterop.CreateButtonElement(),
                Text => DomInterop.CreateTextElement(),
                Input => DomInterop.CreateInputElement(),
                Image => ImageInterop.CreateElement(),
                Svg or Shapes.Shape => ImageInterop.CreateSvgElement(tagName),
                _ => DomInterop.CreateElement(tagName)
            };
        }
        HtmlDomElement proxy = source switch
        {
            Image image => new HtmlDomImage(image, element),
            Svg svg => new HtmlDomVector(svg, element),
            Shapes.Shape shape => new HtmlDomVector(shape, element),
            Viewport3D viewport3D => new HtmlDomViewport3D(viewport3D, element),
            CanvasView canvasView => new HtmlDomCanvas(canvasView, element),
            Button button => new HtmlDomButton(button, element),
            Input input => new HtmlDomInput(input, element),
            Textarea textarea => new HtmlDomTextarea(textarea, element),
            ProgressBar progressBar => new HtmlDomProgressBar(progressBar, element),
            Switch toggleSwitch => new HtmlDomSwitch(toggleSwitch, element, tagName),
            RadioButton radioButton => new HtmlDomRadioButton(radioButton, element, tagName),
            CheckBox checkBox => new HtmlDomCheckBox(checkBox, element, tagName),
            Toggle toggle => new HtmlDomToggle(toggle, element, tagName),
            ToggleGroup toggleGroup => new HtmlDomToggleGroup(toggleGroup, element, tagName),
            ButtonGroup buttonGroup => new HtmlDomButtonGroup(buttonGroup, element, tagName),
            Breadcrumb breadcrumb => new HtmlDomBreadcrumb(breadcrumb, element, tagName),
            BreadcrumbItem breadcrumbItem => new HtmlDomBreadcrumbItem(breadcrumbItem, element, tagName),
            Separator separator => new HtmlDomSeparator(separator, element, tagName),
            Form form => new HtmlDomForm(form, element),
            Fieldset fieldset => new HtmlDomFieldset(fieldset, element),
            Label label => new HtmlDomLabel(label, element),
            Legend legend => new HtmlDomView(legend, element, "legend"),
            MenuItem menuItem => new HtmlDomMenuItem(menuItem, element, tagName),
            MenuGroup menuGroup => new HtmlDomMenuGroup(menuGroup, element, tagName),
            ContextMenu contextMenu => new HtmlDomContextMenu(contextMenu, element, tagName),
            Popover popover => new HtmlDomPopover(popover, element, tagName),
            Tooltip tooltip => new HtmlDomTooltip(tooltip, element, tagName),
            Badge or Avatar => new HtmlDomView((View)source, element, tagName),
            TabControl tabs => new HtmlDomTabControl(tabs, element, tagName),
            TabItem tab => new HtmlDomTabItem(tab, element, tagName),
            AccordionItem accordionItem => new HtmlDomAccordionItem(accordionItem, element, tagName),
            Calendar calendar => new HtmlDomCalendar(calendar, element, tagName),
            DatePicker datePicker => new HtmlDomDatePicker(datePicker, element, tagName),
            Select select => new HtmlDomSelect(select, element, tagName),
            Selector selector => new HtmlDomSelector(selector, element, tagName),
            ListItem listItem => new HtmlDomListItem(listItem, element, tagName),
            TableRow tableRow => new HtmlDomTableRow(tableRow, element, tagName),
            TableCell tableCell => new HtmlDomTableCell(tableCell, element, tagName),
            Resizable resizable => new HtmlDomResizable(resizable, element, tagName),
            ResizablePanel resizablePanel => new HtmlDomResizablePanel(resizablePanel, element, tagName),
            ResizableHandle resizableHandle => new HtmlDomResizableHandle(resizableHandle, element, tagName),
            SplitView splitView => new HtmlDomSplitView(splitView, element, tagName),
            NavigationView navigationView => new HtmlDomNavigationView(navigationView, element, tagName),
            NavigationViewItem navigationViewItem => new HtmlDomNavigationViewItem(navigationViewItem, element, tagName),
            Sheet sheet => new HtmlDomSheet(sheet, element, tagName),
            Dialog dialog => new HtmlDomDialog(dialog, element, tagName),
            Portal portal => new HtmlDomPortal(portal, element, tagName),
            StackPanel stackPanel => new HtmlDomStackPanel(stackPanel, element),
            Grid grid => new HtmlDomGrid(grid, element),
            Text text => new HtmlDomText(text, element),
            View view => new HtmlDomView(view, element),
            _ => new HtmlDomElement(source, element, tagName)
        };

        proxy.RootElement = rootElement;
        return proxy;
    }

    internal void Attach(HtmlDomElement? parent = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_attached)
        {
            throw new InvalidOperationException("The DOM element is already attached.");
        }

        int nodeId = Source.NodeId;
        if (nodeId == 0)
        {
            throw new InvalidOperationException("The element is not attached to a presentation source.");
        }

        if (Source.Handler is not null)
        {
            throw new InvalidOperationException("The control already owns a DOM peer.");
        }

        _parent = parent;
        _nodeId = nodeId;
        Source.Handler = this;
        s_attachedElements[_nodeId] = this;
        if (_element is not null)
        {
            DomInterop.SetNodeId(_element, _nodeId);
        }

        _attached = true;
        UIElement.BoundsProperty.StartObservation(Source);

        Source.PropertyChanged += OnElementPropertyChanged;
        ReplaceInlineStyle();
        Initialize();
    }

    /// <summary>
    /// Sets <see cref="StyleSheetCss.TypeAttribute"/> to the tokens required by the stylesheets applying to this element,
    /// or removes the attribute when they require none.
    /// </summary>
    internal virtual void UpdateTypeTokens()
    {
        SetAttribute(StyleSheetCss.TypeAttribute, StyleSheetCss.GetTypeTokens(Source));
    }

    /// <inheritdoc />
    internal void Animate(AnimationSpec spec, Animation animation)
    {
        if (_element is null)
        {
            animation.Complete();
            return;
        }

        JSObject? handle = null;
        handle = DomInterop.Animate(
            _element,
            spec.Name,
            spec.DurationMilliseconds,
            spec.Easing.ToCssString(),
            spec.Iterations,
            () =>
            {
                handle?.Dispose();
                animation.Complete();
            });

        if (handle is not null)
        {
            animation.SetCancelHandler(() => DomInterop.CancelAnimation(handle));
        }
    }

    /// <summary>
    /// Sets an attribute, or removes it when <paramref name="value"/> is null.
    /// </summary>
    public void SetAttribute(string name, string? value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (_element is null)
        {
            return;
        }

        if (value is null)
        {
            DomInterop.RemoveAttribute(_element, name);
        }
        else
        {
            DomInterop.SetAttribute(_element, name, value);
        }
    }

    /// <summary>
    /// Replaces the space-separated CSS class names.
    /// </summary>
    public virtual void SetClassName(string className)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(className);
        if (_element is null)
        {
            _className = className;
            return;
        }

        DomInterop.SetClassName(_element, className);
        _className = className;
    }

    /// <summary>
    /// Sets an inline CSS property, or removes it when <paramref name="value"/> is null.
    /// </summary>
    public void SetStyleProperty(string propertyName, string? value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        if (_element is null)
        {
            return;
        }

        if (value is null)
        {
            DomInterop.RemoveStyleProperty(_element, propertyName);
        }
        else
        {
            DomInterop.SetStyleProperty(_element, propertyName, value);
        }
    }

    /// <summary>
    /// Replaces the text content of a leaf DOM element.
    /// </summary>
    public void SetTextContent(string text)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(text);
        if (_element is null)
        {
            _text = text;
            return;
        }

        DomInterop.SetTextContent(_element, text);
        _text = text;
    }

    /// <summary>
    /// Appends a child element, moving it from its previous DOM position if necessary.
    /// </summary>
    public void AppendChild(HtmlDomElement child)
    {
        InsertBefore(child, null);
    }

    /// <summary>
    /// Inserts or moves a child before another child, or appends it when <paramref name="reference"/> is null.
    /// </summary>
    public void InsertBefore(HtmlDomElement child, HtmlDomElement? reference)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(child);
        ObjectDisposedException.ThrowIf(child._disposed, child);
        if (reference is not null)
        {
            ObjectDisposedException.ThrowIf(reference._disposed, reference);
        }

        if (reference is not null && !ReferenceEquals(reference._parent, this))
        {
            throw new InvalidOperationException("The reference element is not a child of this element.");
        }

        for (HtmlDomElement? ancestor = this; ancestor is not null; ancestor = ancestor._parent)
        {
            if (ReferenceEquals(ancestor, child))
            {
                throw new InvalidOperationException("A DOM element cannot contain itself or an ancestor.");
            }
        }

        if (_element is not null && child._element is not null && child is not HtmlDomPortal)
        {
            DomInterop.InsertBefore(_element, child._element, reference?._element);
        }

        child._parent = this;

    }

    /// <summary>
    /// Removes a child element from this element without disposing its proxy.
    /// </summary>
    public void RemoveChild(HtmlDomElement child)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(child);
        ObjectDisposedException.ThrowIf(child._disposed, child);
        if (!ReferenceEquals(child._parent, this))
        {
            throw new InvalidOperationException("The element is not a child of this element.");
        }

        if (_element is not null && child._element is not null && child is not HtmlDomPortal)
        {
            DomInterop.RemoveChild(_element, child._element);
        }

        child._parent = null;

    }

    /// <summary>
    /// Unsubscribes property changes, detaches the DOM element, and releases the owned browser reference.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _attached = false;
        Source.PropertyChanged -= OnElementPropertyChanged;
        if (_label is not null)
        {
            _label.PropertyChanged -= OnLabelPropertyChanged;
            _label = null;
        }
        if (_inlineStyle is not null)
        {
            _inlineStyle.PropertyChanged -= OnInlineStyleChanged;
            _inlineStyle = null;
        }

        try
        {
            OnDisposing();
        }
        finally
        {
            ReleaseElement();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases control-specific subscriptions and mounted children before the DOM element is detached.
    /// </summary>
    protected virtual void OnDisposing()
    {
    }

    /// <summary>
    /// Applies initial control values after the DOM element is attached.
    /// </summary>
    protected virtual void Initialize()
    {
        ApplyDeclaredMarkup();
        UpdateValidation();
        UpdateLabeledBy();
        SetClassName(Source.Class.ToString());
        UpdateTypeTokens();
        UpdateVisibility();
        UpdateTabIndex();
        _parent?.ApplyAttachedProperties(this);
    }

    private void UpdateLabeledBy()
    {
        Label? label = Label.GetLabeledBy(Source);
        if (!ReferenceEquals(_label, label))
        {
            if (_label is not null)
            {
                _label.PropertyChanged -= OnLabelPropertyChanged;
            }

            _label = label;
            if (_label is not null)
            {
                _label.PropertyChanged += OnLabelPropertyChanged;
            }
        }

        SetAttribute("aria-labelledby", label?.Id);
    }

    private void OnLabelPropertyChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (ReferenceEquals(args.Property, UIElement.IdProperty))
        {
            UpdateLabeledBy();
        }
    }

    private void UpdateValidation()
    {
        SetAttribute("aria-invalid", Source.States.HasFlag(ElementStates.Invalid) ? "true" : null);
        SetAttribute("data-valid", Source.States.HasFlag(ElementStates.Valid) ? string.Empty : null);
        SetAttribute("data-user-invalid", Source.States.HasFlag(ElementStates.UserInvalid) ? string.Empty : null);
        string errors = Source is IFormControl control ? control.ValidationMessage : string.Empty;
        SetAttribute("aria-description", errors.Length == 0 ? null : errors);
    }

    internal void Focus()
    {
        if (_element is not null)
        {
            DomInterop.Focus(_element);
        }
    }

    internal void Blur()
    {
        if (_element is not null)
        {
            DomInterop.Blur(_element);
        }
    }

    /// <summary>
    /// Applies the attached properties this element's panel declares to <paramref name="child"/>, when the child
    /// attaches and whenever one of its attached properties changes. Elements that are not panels declare none.
    /// </summary>
    internal virtual void ApplyAttachedProperties(HtmlDomElement child)
    {
    }

    /// <summary>
    /// Applies a common property change; derived proxies also handle their control-specific properties.
    /// </summary>
    protected virtual void OnPropertyChanged(BindablePropertyChangedEventArgs args)
    {
        TryApplyDeclaredProperty(args);

        if (ReferenceEquals(args.Property, Validation.HasErrorProperty) || ReferenceEquals(args.Property, Validation.ErrorsProperty) || ReferenceEquals(args.Property, ValidityState.StateProperty))
        {
            UpdateValidation();
        }
        else if (ReferenceEquals(args.Property, Label.LabeledByProperty))
        {
            UpdateLabeledBy();
        }
        else if (ReferenceEquals(args.Property, UIElement.ClassProperty))
        {
            SetClassName(Source.Class.ToString());
        }
        else if (ReferenceEquals(args.Property, UIElement.IsVisibleProperty))
        {
            UpdateVisibility();
        }
        else if (ReferenceEquals(args.Property, UIElement.StyleProperty))
        {
            ReplaceInlineStyle();
        }
        else if (ReferenceEquals(args.Property, UIElement.FocusableProperty) ||
            ReferenceEquals(args.Property, UIElement.TabIndexProperty) ||
            ReferenceEquals(args.Property, KeyboardNavigation.IsTabStopProperty) ||
            ReferenceEquals(args.Property, UIElement.IsEffectivelyEnabledProperty))
        {
            UpdateTabIndex();
        }
        else if (args.Property.IsAttached)
        {
            _parent?.ApplyAttachedProperties(this);
        }
    }

    private void OnElementPropertyChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (_attached)
        {
            OnPropertyChanged(args);
        }
    }

    /// <summary>
    /// Applies <see cref="UIElement.Focusable"/> and <see cref="UIElement.TabIndex"/> to the <c>tabindex</c> attribute. An
    /// <c>&lt;input&gt;</c> or <c>&lt;button&gt;</c> is focusable without the attribute, and gets <c>-1</c> to leave the tab
    /// order while it is not focusable. A disabled element has no <c>tabindex</c>.
    /// </summary>
    protected virtual void UpdateTabIndex()
    {
        bool isNativelyFocusable = TagName is "input" or "button";
        string? tabIndex;
        if (!Source.IsEffectivelyEnabled)
        {
            tabIndex = null;
        }
        else if (!Source.Focusable)
        {
            tabIndex = isNativelyFocusable ? "-1" : null;
        }
        else if (!KeyboardNavigation.GetIsTabStop(Source))
        {
            tabIndex = "-1";
        }
        else if (isNativelyFocusable && Source.TabIndex == 0)
        {
            tabIndex = null;
        }
        else
        {
            tabIndex = Source.TabIndex.ToString(CultureInfo.InvariantCulture);
        }

        SetAttribute("tabindex", tabIndex);
    }

    /// <summary>
    /// Applies <see cref="UIElement.IsVisible"/> to the inline <c>display</c> value.
    /// </summary>
    protected void UpdateVisibility()
    {
        SetStyleProperty("display", Source.IsVisible ? VisibleDisplay : "none");
    }

    private void ReplaceInlineStyle()
    {
        if (_inlineStyle is not null)
        {
            _inlineStyle.PropertyChanged -= OnInlineStyleChanged;
        }

        _inlineStyle = Source.Style;
        if (_inlineStyle is not null)
        {
            _inlineStyle.PropertyChanged += OnInlineStyleChanged;
        }

        UpdateInlineStyle();
    }

    private void OnInlineStyleChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (_attached)
        {
            UpdateInlineStyle();
        }
    }

    private void UpdateInlineStyle()
    {
        foreach ((string property, string? value) in StyleCssDeclarations.Get(_inlineStyle))
        {
            SetStyleProperty(property, value);
        }
    }

    private void ReleaseElement()
    {
        try
        {
            _resizeObserver?.Dispose();
            _resizeObserver = null;

            if (_element is not null)
            {
                DomInterop.RemoveElement(_element);
            }
        }
        finally
        {
            _element?.Dispose();
            if (ReferenceEquals(Source.Handler, this))
            {
                Source.Handler = null;
            }

            s_attachedElements.Remove(_nodeId);
            _nodeId = 0;
            UIElement.BoundsProperty.StopObservation(Source);

            _parent = null;
        }
    }

    internal ResizeObserver? CreateSizeObserver()
    {
        if (_element is null || RootElement is null)
        {
            return null;
        }

        _resizeObserver ??= new HtmlResizeObserver(RootElement, _element);
        _resizeObserver.Observe();
        return _resizeObserver;
    }

    /// <summary>
    /// Gets the rendered bounds of this element in logical coordinates, if available.
    /// </summary>
    public Rect? GetBounds()
    {
        if (_element is not null && _attached)
        {
            using JSObject bounds = DomInterop.GetBounds(_element);
            return new Rect(
                bounds.GetPropertyAsDouble("x"),
                bounds.GetPropertyAsDouble("y"),
                bounds.GetPropertyAsDouble("width"),
                bounds.GetPropertyAsDouble("height"));
        }

        return null;
    }

    internal bool IsObservingSize => Source.IsSizeObserved;
}

internal sealed class HtmlResizeObserver : ResizeObserver
{
    private readonly JSObject _rootElement;
    private readonly JSObject _element;
    private bool _observing;

    public HtmlResizeObserver(JSObject rootElement, JSObject element)
    {
        _rootElement = rootElement;
        _element = element;
    }

    public override void Observe()
    {
        if (_observing)
        {
            return;
        }

        if (OperatingSystem.IsBrowser())
        {
            DomInterop.ObserveResize(_rootElement, _element);
        }

        _observing = true;
    }

    public override void Unobserve()
    {
        if (!_observing)
        {
            return;
        }

        if (OperatingSystem.IsBrowser())
        {
            DomInterop.UnobserveResize(_rootElement, _element);
        }

        _observing = false;
    }

    public override void Dispose()
    {
        Unobserve();
    }
}
