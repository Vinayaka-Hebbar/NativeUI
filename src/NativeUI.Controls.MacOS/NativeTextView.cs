using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.MacOS;

/// <summary>
/// Presents a <see cref="Textarea"/> with an <c>NSTextView</c> inside an <c>NSScrollView</c> placed over the window's
/// rendered image, inside a view that applies ancestor clipping. Operations must run on the AppKit main thread.
/// </summary>
internal sealed class NativeTextView : INativeTextControl
{
    private const string ClassName = "NativeUITextView";
    private const string DarkAppearanceName = "NSAppearanceNameDarkAqua";
    private const string LightAppearanceName = "NSAppearanceNameAqua";

    private static readonly Dictionary<nint, NativeTextView> s_views = [];
    private static nint s_class;
    private static nint s_superclass;

    private readonly Textarea _textarea;
    private readonly Window _window;
    private readonly nint _parentView;
    private readonly nint _clipView;
    private readonly nint _scrollView;
    private readonly nint _textView;
    private readonly nint _placeholderField;
    private ComputedStyle? _appliedStyle;
    private Theme? _appliedTheme;
    private bool _disposed;
    private Label? _label;

    /// <summary>
    /// Creates the native scroll and text views as children of <paramref name="parentView"/>.
    /// </summary>
    public NativeTextView(Textarea textarea, nint parentView, Window window)
    {
        _textarea = textarea;
        _window = window;
        _parentView = parentView;

        _clipView = AppKitInterop.SendMessageViewInit(
            AppKitInterop.SendMessage(AppKitInterop.GetClass("NSView"), AppKitInterop.GetSelector("alloc")),
            AppKitInterop.GetSelector("initWithFrame:"),
            default);
        AppKitInterop.SendMessageVoid(_clipView, AppKitInterop.GetSelector("setClipsToBounds:"), true);

        _scrollView = AppKitInterop.SendMessageViewInit(
            AppKitInterop.SendMessage(AppKitInterop.GetClass("NSScrollView"), AppKitInterop.GetSelector("alloc")),
            AppKitInterop.GetSelector("initWithFrame:"),
            default);

        _textView = AppKitInterop.SendMessageViewInit(
            AppKitInterop.SendMessage(GetTextViewClass(), AppKitInterop.GetSelector("alloc")),
            AppKitInterop.GetSelector("initWithFrame:"),
            default);
        s_views[_textView] = this;

        ConfigureViews();

        _placeholderField = AppKitInterop.SendMessageViewInit(
            AppKitInterop.SendMessage(AppKitInterop.GetClass("NSTextField"), AppKitInterop.GetSelector("alloc")),
            AppKitInterop.GetSelector("initWithFrame:"),
            default);
        ConfigurePlaceholderField();

        AppKitInterop.SendMessageVoid(_scrollView, AppKitInterop.GetSelector("setDocumentView:"), _textView);
        AppKitInterop.SendMessageVoid(_clipView, AppKitInterop.GetSelector("addSubview:"), _placeholderField);
        AppKitInterop.SendMessageVoid(_clipView, AppKitInterop.GetSelector("addSubview:"), _scrollView);
        AppKitInterop.SendMessageVoid(parentView, AppKitInterop.GetSelector("addSubview:"), _clipView);

        UpdateValue();
        UpdatePlaceholder();
        UpdateLabel();
        SetString("setAccessibilityHelp:", _textarea.ValidationMessage);
        UpdateEditable();
        UpdateWrapping();

        _textarea.PropertyChanged += OnTextareaPropertyChanged;
    }

    public void Focus()
    {
        nint window = AppKitInterop.SendMessage(_textView, AppKitInterop.GetSelector("window"));
        if (window != nint.Zero)
        {
            _ = AppKitInterop.SendMessage(window, AppKitInterop.GetSelector("makeFirstResponder:"), _textView);
        }
    }

    public void Blur()
    {
        nint window = AppKitInterop.SendMessage(_textView, AppKitInterop.GetSelector("window"));
        if (window != nint.Zero)
        {
            nint contentView = AppKitInterop.SendMessage(window, AppKitInterop.GetSelector("contentView"));
            _ = AppKitInterop.SendMessage(window, AppKitInterop.GetSelector("makeFirstResponder:"), contentView);
        }
    }

    public void Place(Rect clip, Rect contentBox, ComputedStyle style, double opacity, double parentHeight)
    {
        ApplyStyle(style);

        bool isVisible = clip.Width > 0 && clip.Height > 0;
        AppKitInterop.SendMessageVoid(_clipView, AppKitInterop.GetSelector("setHidden:"), !isVisible);
        if (!isVisible)
        {
            return;
        }

        AppKitInterop.SendMessageVoid(_clipView, AppKitInterop.GetSelector("setAlphaValue:"), opacity);
        AppKitInterop.CGRect clipFrame = AppKitInterop.GetBackingAlignedRect(
            _parentView,
            new AppKitInterop.CGRect(clip.X, parentHeight - clip.Bottom, clip.Width, clip.Height));
        AppKitInterop.SendMessageSetFrame(_clipView, AppKitInterop.GetSelector("setFrame:"), clipFrame);

        AppKitInterop.CGRect scrollFrame = AppKitInterop.GetBackingAlignedRect(
            _parentView,
            new AppKitInterop.CGRect(
                contentBox.X,
                parentHeight - contentBox.Bottom,
                contentBox.Width,
                contentBox.Height));
        AppKitInterop.SendMessageSetFrame(
            _scrollView,
            AppKitInterop.GetSelector("setFrame:"),
            new AppKitInterop.CGRect(
                scrollFrame.Origin.X - clipFrame.Origin.X,
                scrollFrame.Origin.Y - clipFrame.Origin.Y,
                scrollFrame.Size.Width,
                scrollFrame.Size.Height));

        AppKitInterop.SendMessageSetFrame(
            _textView,
            AppKitInterop.GetSelector("setFrame:"),
            new AppKitInterop.CGRect(0, 0, scrollFrame.Size.Width, scrollFrame.Size.Height));

        double placeholderInset = 3;
        AppKitInterop.SendMessageSetFrame(
            _placeholderField,
            AppKitInterop.GetSelector("setFrame:"),
            new AppKitInterop.CGRect(
                scrollFrame.Origin.X - clipFrame.Origin.X + placeholderInset,
                scrollFrame.Origin.Y - clipFrame.Origin.Y,
                Math.Max(0, scrollFrame.Size.Width - placeholderInset),
                scrollFrame.Size.Height));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _textarea.PropertyChanged -= OnTextareaPropertyChanged;
        if (_label is not null)
        {
            _label.VisualInvalidated -= OnLabelInvalidated;
            _label = null;
        }

        InputManager.Current.PrimaryKeyboardDevice.HandleLostFocus(_textarea);

        s_views.Remove(_textView);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setDelegate:"), nint.Zero);
        _ = AppKitInterop.SendMessage(_clipView, AppKitInterop.GetSelector("removeFromSuperview"));
        _ = AppKitInterop.SendMessage(_placeholderField, AppKitInterop.GetSelector("release"));
        _ = AppKitInterop.SendMessage(_textView, AppKitInterop.GetSelector("release"));
        _ = AppKitInterop.SendMessage(_scrollView, AppKitInterop.GetSelector("release"));
        _ = AppKitInterop.SendMessage(_clipView, AppKitInterop.GetSelector("release"));
    }

    private static unsafe nint GetTextViewClass()
    {
        if (s_class != nint.Zero)
        {
            return s_class;
        }

        s_superclass = AppKitInterop.GetClass("NSTextView");
        nint viewClass = AppKitInterop.AllocateClassPair(s_superclass, ClassName, 0);

        delegate* unmanaged[Cdecl]<nint, nint, byte> becomeFirstResponderPtr = &OnBecomeFirstResponder;
        delegate* unmanaged[Cdecl]<nint, nint, nint, void> textDidChangePtr = &OnTextDidChange;
        delegate* unmanaged[Cdecl]<nint, nint, nint, void> textDidEndEditingPtr = &OnTextDidEndEditing;
        delegate* unmanaged[Cdecl]<nint, nint, nint, nint, byte> doCommandPtr = &OnDoCommandBySelector;

        _ = AppKitInterop.ClassAddMethod(viewClass, AppKitInterop.GetSelector("becomeFirstResponder"), (nint)becomeFirstResponderPtr, "c@:");
        _ = AppKitInterop.ClassAddMethod(viewClass, AppKitInterop.GetSelector("textDidChange:"), (nint)textDidChangePtr, "v@:@");
        _ = AppKitInterop.ClassAddMethod(viewClass, AppKitInterop.GetSelector("textDidEndEditing:"), (nint)textDidEndEditingPtr, "v@:@");
        _ = AppKitInterop.ClassAddMethod(viewClass, AppKitInterop.GetSelector("textView:doCommandBySelector:"), (nint)doCommandPtr, "c@:@@:");

        AppKitInterop.RegisterClassPair(viewClass);
        s_class = viewClass;
        return viewClass;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte OnBecomeFirstResponder(nint self, nint cmd)
    {
        AppKitInterop.ObjCSuper super = new(self, s_superclass);
        byte accepted = AppKitInterop.SendSuperMessage(ref super, cmd);
        if (accepted != 0 && s_views.TryGetValue(self, out NativeTextView? view))
        {
            InputManager.Current.PrimaryKeyboardDevice.HandleGotFocus(view._textarea, FocusState.Programmatic);
            view._window.OverlayManager?.HandlePointerPressed(view._textarea);
        }

        return accepted;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte OnDoCommandBySelector(nint self, nint cmd, nint textView, nint selector)
    {
        if (!s_views.TryGetValue(self, out NativeTextView? view))
        {
            return 0;
        }

        bool handled;
        if (selector == AppKitInterop.GetSelector("cancelOperation:"))
        {
            KeyEventArgs args = new(Key.Escape);
            view._textarea.RaiseEvent(UIElement.KeyDownEvent, args);
            handled = args.Handled || view._window.TryCloseModalDialog();
        }
        else if (!view._textarea.AcceptsTab && selector == AppKitInterop.GetSelector("insertTab:"))
        {
            handled = InputManager.Current.PrimaryKeyboardDevice.MoveFocus(view._textarea, FocusNavigationDirection.Next, FocusState.Keyboard);
        }
        else if (!view._textarea.AcceptsTab && selector == AppKitInterop.GetSelector("insertBacktab:"))
        {
            handled = InputManager.Current.PrimaryKeyboardDevice.MoveFocus(view._textarea, FocusNavigationDirection.Previous, FocusState.Keyboard);
        }
        else
        {
            handled = false;
        }

        return handled ? (byte)1 : (byte)0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnTextDidChange(nint self, nint cmd, nint notification)
    {
        if (s_views.TryGetValue(self, out NativeTextView? view))
        {
            ValidityState.MarkUserInteraction(view._textarea);
            view._textarea.Value = view.ReadTextValue();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnTextDidEndEditing(nint self, nint cmd, nint notification)
    {
        if (s_views.TryGetValue(self, out NativeTextView? view))
        {
            InputManager.Current.PrimaryKeyboardDevice.HandleLostFocus(view._textarea);
        }
    }

    private void ConfigureViews()
    {
        AppKitInterop.SendMessageVoid(_scrollView, AppKitInterop.GetSelector("setDrawsBackground:"), false);
        AppKitInterop.SendMessageVoid(_scrollView, AppKitInterop.GetSelector("setHasVerticalScroller:"), true);
        AppKitInterop.SendMessageVoid(_scrollView, AppKitInterop.GetSelector("setHasHorizontalScroller:"), false);
        AppKitInterop.SendMessageVoid(_scrollView, AppKitInterop.GetSelector("setAutohidesScrollers:"), true);

        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setDrawsBackground:"), false);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setRichText:"), false);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setVerticallyResizable:"), true);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setDelegate:"), _textView);
    }

    private void ConfigurePlaceholderField()
    {
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setBezeled:"), false);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setBordered:"), false);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setDrawsBackground:"), false);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setEditable:"), false);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setSelectable:"), false);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setRefusesFirstResponder:"), true);

        nint cell = AppKitInterop.SendMessage(_placeholderField, AppKitInterop.GetSelector("cell"));
        AppKitInterop.SendMessageVoid(cell, AppKitInterop.GetSelector("setWraps:"), true);
        AppKitInterop.SendMessageVoid(cell, AppKitInterop.GetSelector("setUsesSingleLineMode:"), false);
    }

    private void UpdateLabel()
    {
        Label? label = Label.GetLabeledBy(_textarea);
        if (!ReferenceEquals(_label, label))
        {
            if (_label is not null)
            {
                _label.VisualInvalidated -= OnLabelInvalidated;
            }

            _label = label;
            if (_label is not null)
            {
                _label.VisualInvalidated += OnLabelInvalidated;
            }
        }

        SetString("setAccessibilityLabel:", Label.GetAccessibleName(_textarea));
    }

    private void OnLabelInvalidated(object? sender, EventArgs args)
    {
        SetString("setAccessibilityLabel:", Label.GetAccessibleName(_textarea));
    }

    private void OnTextareaPropertyChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (ReferenceEquals(args.Property, Textarea.ValueProperty))
        {
            UpdateValue();
        }
        else if (ReferenceEquals(args.Property, Validation.ErrorsProperty) ||
            ReferenceEquals(args.Property, ValidityState.StateProperty) ||
            ReferenceEquals(args.Property, Textarea.RequiredErrorMessageProperty))
        {
            SetString("setAccessibilityHelp:", _textarea.ValidationMessage);
        }
        else if (ReferenceEquals(args.Property, Label.LabeledByProperty))
        {
            UpdateLabel();
        }
        else if (ReferenceEquals(args.Property, Textarea.IsReadOnlyProperty) ||
            ReferenceEquals(args.Property, UIElement.IsEffectivelyEnabledProperty))
        {
            UpdateEditable();
        }
        else if (ReferenceEquals(args.Property, Textarea.TextWrappingProperty))
        {
            UpdateWrapping();
        }
        else if (ReferenceEquals(args.Property, Textarea.PlaceholderProperty))
        {
            UpdatePlaceholder();
        }
    }

    private string ReadTextValue()
    {
        nint value = AppKitInterop.SendMessage(_textView, AppKitInterop.GetSelector("string"));
        return Marshal.PtrToStringUTF8(AppKitInterop.SendMessage(value, AppKitInterop.GetSelector("UTF8String"))) ?? string.Empty;
    }

    private void UpdateValue()
    {
        string value = _textarea.Value ?? string.Empty;
        if (ReadTextValue() != value)
        {
            SetString("setString:", value);
        }

        UpdatePlaceholder();
    }

    private void UpdatePlaceholder()
    {
        string placeholder = _textarea.Placeholder ?? string.Empty;
        nint text = AppKitInterop.CreateNSString(placeholder);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setStringValue:"), text);
        _ = AppKitInterop.SendMessage(text, AppKitInterop.GetSelector("release"));

        bool hidePlaceholder = !string.IsNullOrEmpty(_textarea.Value) || string.IsNullOrEmpty(placeholder);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setHidden:"), hidePlaceholder);
    }

    private void UpdateEditable()
    {
        bool enabled = _textarea.IsEffectivelyEnabled;
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setEditable:"), enabled && !_textarea.IsReadOnly);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setSelectable:"), enabled);
    }

    private void UpdateWrapping()
    {
        bool wrap = _textarea.TextWrapping != TextWrapping.NoWrap;
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setHorizontallyResizable:"), !wrap);
        AppKitInterop.SendMessageVoid(_scrollView, AppKitInterop.GetSelector("setHasHorizontalScroller:"), !wrap);
        nint container = AppKitInterop.SendMessage(_textView, AppKitInterop.GetSelector("textContainer"));
        if (container != nint.Zero)
        {
            AppKitInterop.SendMessageVoid(container, AppKitInterop.GetSelector("setWidthTracksTextView:"), wrap);
        }
    }

    private void SetString(string selector, string value)
    {
        nint text = AppKitInterop.CreateNSString(value);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector(selector), text);
        _ = AppKitInterop.SendMessage(text, AppKitInterop.GetSelector("release"));
    }

    private void ApplyStyle(ComputedStyle style)
    {
        Theme theme = Application.Current.CurrentTheme;
        if (_appliedStyle == style && _appliedTheme == theme)
        {
            return;
        }

        _appliedStyle = style;
        _appliedTheme = theme;

        (byte red, byte green, byte blue, byte alpha) = (style.TextColor ?? Colors.Black).ToSrgbBytes();
        nint textColor = AppKitInterop.SendMessageColor(
            AppKitInterop.GetClass("NSColor"),
            AppKitInterop.GetSelector("colorWithSRGBRed:green:blue:alpha:"),
            red / 255.0,
            green / 255.0,
            blue / 255.0,
            alpha / 255.0);
        nint font = CreateFont(style);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setTextColor:"), textColor);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setFont:"), font);

        nint appearanceName = AppKitInterop.CreateNSString(theme == Theme.Dark ? DarkAppearanceName : LightAppearanceName);
        nint appearance = AppKitInterop.SendMessage(
            AppKitInterop.GetClass("NSAppearance"),
            AppKitInterop.GetSelector("appearanceNamed:"),
            appearanceName);
        AppKitInterop.SendMessageVoid(_textView, AppKitInterop.GetSelector("setAppearance:"), appearance);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setFont:"), font);
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setAppearance:"), appearance);
        nint placeholderColor = AppKitInterop.SendMessage(
            AppKitInterop.GetClass("NSColor"),
            AppKitInterop.GetSelector("placeholderTextColor"));
        AppKitInterop.SendMessageVoid(_placeholderField, AppKitInterop.GetSelector("setTextColor:"), placeholderColor);
        _ = AppKitInterop.SendMessage(appearanceName, AppKitInterop.GetSelector("release"));
    }

    private static nint CreateFont(ComputedStyle style)
    {
        if (!string.IsNullOrEmpty(style.FontFamily))
        {
            nint family = AppKitInterop.CreateNSString(style.FontFamily);
            nint manager = AppKitInterop.SendMessage(AppKitInterop.GetClass("NSFontManager"), AppKitInterop.GetSelector("sharedFontManager"));
            nint font = AppKitInterop.SendMessageFontWithFamily(
                manager,
                AppKitInterop.GetSelector("fontWithFamily:traits:weight:size:"),
                family,
                0,
                GetFontManagerWeight(style.FontWeight),
                style.FontSize);
            _ = AppKitInterop.SendMessage(family, AppKitInterop.GetSelector("release"));
            if (font != nint.Zero)
            {
                return font;
            }
        }

        return AppKitInterop.SendMessageSystemFont(
            AppKitInterop.GetClass("NSFont"),
            AppKitInterop.GetSelector("systemFontOfSize:weight:"),
            style.FontSize,
            GetSystemFontWeight(style.FontWeight));
    }

    private static long GetFontManagerWeight(FontWeight weight)
    {
        return weight switch
        {
            FontWeight.Thin => 2,
            FontWeight.Light => 3,
            FontWeight.Medium => 6,
            FontWeight.SemiBold => 8,
            FontWeight.Bold => 9,
            FontWeight.ExtraBold => 10,
            FontWeight.Black => 11,
            _ => 5
        };
    }

    private static double GetSystemFontWeight(FontWeight weight)
    {
        return weight switch
        {
            FontWeight.Thin => -0.6,
            FontWeight.Light => -0.4,
            FontWeight.Medium => 0.23,
            FontWeight.SemiBold => 0.3,
            FontWeight.Bold => 0.4,
            FontWeight.ExtraBold => 0.56,
            FontWeight.Black => 0.62,
            _ => 0
        };
    }
}
