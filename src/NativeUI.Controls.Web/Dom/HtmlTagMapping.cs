namespace NativeUI.Controls.Web;

/// <summary>
/// Defines the HTML element created for each control, so DOM creation and generated CSS selectors cannot disagree.
/// A control without an equivalent HTML element is an autonomous custom element named <c>nui-</c> followed by its tag name.
/// </summary>
internal static class HtmlTagMapping
{
    private const string TextTag = "span";
    private const string ContainerTag = "div";
    private const string ButtonTag = "button";
    private const string CanvasTag = "canvas";
    private const string InputTag = "input";
    private const string DialogTag = "dialog";
    private const string ImageTag = "img";
    private const string PortalTag = "nui-portal";
    private const string SwitchTag = "nui-switch";
    private const string RadioGroupItemTag = "nui-radiogroupitem";
    private const string RadioButtonTag = "nui-radiobutton";
    private const string CheckBoxTag = "nui-checkbox";
    private const string ToggleTag = "nui-toggle";
    private const string ToggleGroupTag = "nui-togglegroup";
    private const string ListTag = "nui-list";
    private const string VirtualizedListTag = "nui-virtualizedlist";
    private const string ListItemTag = "nui-listitem";
    private const string TableTag = "nui-table";
    private const string VirtualizedTableTag = "nui-virtualizedtable";
    private const string TableRowTag = "nui-tablerow";
    private const string TableCellTag = "nui-tablecell";
    private const string SeparatorTag = "nui-separator";
    private const string BadgeTag = "nui-badge";
    private const string AvatarTag = "nui-avatar";
    private const string BreadcrumbTag = "nui-breadcrumb";
    private const string BreadcrumbItemTag = "nui-breadcrumbitem";
    private const string ButtonGroupTag = "nui-buttongroup";
    private const string PopoverTag = "nui-popover";
    private const string TooltipTag = "nui-tooltip";
    private const string DropdownMenuTag = "nui-dropdownmenu";
    private const string ContextMenuTag = "nui-contextmenu";
    private const string MenuGroupTag = "nui-menugroup";
    private const string MenuSeparatorTag = "nui-menuseparator";
    private const string MenuItemTag = "nui-menuitem";
    private const string ResizableTag = "nui-resizable";
    private const string ResizablePanelTag = "nui-resizablepanel";
    private const string ResizableHandleTag = "nui-resizablehandle";
    private const string SelectTag = "nui-select";

    /// <summary>
    /// Gets the tag created for <paramref name="element"/>.
    /// </summary>
    public static string GetTag(UIElement element)
    {
        if (element is Resizable) return ResizableTag;
        if (element is ResizablePanel) return ResizablePanelTag;
        if (element is ResizableHandle) return ResizableHandleTag;
        if (element is SplitView) return "nui-splitview";
        if (element is NavigationView) return "nav";
        if (element is NavigationViewItem) return "nui-navitem";
        if (element is NavigationViewItemHeader) return "nui-navitem-header";
        if (element is NavigationViewItemSeparator) return "hr";
        if (element is Sheet) return "nui-sheet";
        if (element is Label) return "label";
        if (element is Form) return "form";
        if (element is Fieldset) return "fieldset";
        if (element is Legend) return "legend";
        if (element is Image) return ImageTag;
        if (element is Svg or Shapes.Shape) return "svg";

        if (element is Text)
        {
            return TextTag;
        }

        if (element is Button)
        {
            return ButtonTag;
        }

        if (element is Input)
        {
            return InputTag;
        }

        if (element is Dialog)
        {
            return DialogTag;
        }

        if (element is Portal)
        {
            return PortalTag;
        }

        if (element is CanvasView)
        {
            return CanvasTag;
        }

        if (element is Switch)
        {
            return SwitchTag;
        }

        if (element is RadioGroupItem)
        {
            return RadioGroupItemTag;
        }

        if (element is RadioButton)
        {
            return RadioButtonTag;
        }

        if (element is CheckBox)
        {
            return CheckBoxTag;
        }

        if (element is Toggle)
        {
            return ToggleTag;
        }

        if (element is ToggleGroup)
        {
            return ToggleGroupTag;
        }

        if (element is List)
        {
            return ListTag;
        }

        if (element is VirtualizedList)
        {
            return VirtualizedListTag;
        }

        if (element is TabControl)
        {
            return "nui-tabcontrol";
        }

        if (element is TabItem)
        {
            return "nui-tabitem";
        }

        if (element is ListItem)
        {
            return ListItemTag;
        }

        if (element is Table)
        {
            return TableTag;
        }

        if (element is VirtualizedTable)
        {
            return VirtualizedTableTag;
        }

        if (element is TableRow)
        {
            return TableRowTag;
        }

        if (element is TableCell)
        {
            return TableCellTag;
        }

        if (element is MenuGroup) return MenuGroupTag;
        if (element is MenuSeparator) return MenuSeparatorTag;
        if (element is CodeBlock) return "code";
        if (element is Textarea) return "textarea";
        if (element is RichTextBlock) return "nui-richtextblock";
        if (element is Accordion) return "nui-accordion";
        if (element is AccordionItem) return "nui-accordionitem";
        if (element is Calendar) return "nui-calendar";
        if (element is DatePicker) return "nui-datepicker";

        if (element is Separator)
        {
            return SeparatorTag;
        }

        if (element is Badge)
        {
            return BadgeTag;
        }

        if (element is Avatar)
        {
            return AvatarTag;
        }

        if (element is Breadcrumb)
        {
            return BreadcrumbTag;
        }

        if (element is BreadcrumbItem)
        {
            return BreadcrumbItemTag;
        }

        if (element is ButtonGroup)
        {
            return ButtonGroupTag;
        }

        if (element is ContextMenu)
        {
            return ContextMenuTag;
        }

        if (element is DropdownMenu)
        {
            return DropdownMenuTag;
        }

        if (element is MenuItem)
        {
            return MenuItemTag;
        }

        if (element is Select)
        {
            return SelectTag;
        }

        if (element is Popover)
        {
            return PopoverTag;
        }

        if (element is Tooltip)
        {
            return TooltipTag;
        }

        return ContainerTag;
    }

    /// <summary>
    /// Gets a selector with the specificity of one type that matches every tag used by instances of <paramref name="type"/>.
    /// </summary>
    public static string GetTagSelector(Type type)
    {
        if (typeof(Image).IsAssignableFrom(type)) return $":is({ImageTag}, svg)";
        if (typeof(Svg).IsAssignableFrom(type) || typeof(Shapes.Shape).IsAssignableFrom(type)) return "svg";

        if (typeof(Text).IsAssignableFrom(type))
        {
            return TextTag;
        }

        if (typeof(Button).IsAssignableFrom(type))
        {
            return ButtonTag;
        }

        if (typeof(CanvasView).IsAssignableFrom(type))
        {
            return CanvasTag;
        }

        if (typeof(Input).IsAssignableFrom(type))
        {
            return InputTag;
        }

        if (typeof(Dialog).IsAssignableFrom(type))
        {
            return DialogTag;
        }

        if (typeof(Portal).IsAssignableFrom(type))
        {
            return PortalTag;
        }

        if (typeof(Switch).IsAssignableFrom(type))
        {
            return SwitchTag;
        }

        if (typeof(RadioGroupItem).IsAssignableFrom(type))
        {
            return RadioGroupItemTag;
        }

        if (typeof(RadioButton).IsAssignableFrom(type))
        {
            return $":is({RadioButtonTag}, {RadioGroupItemTag})";
        }

        if (typeof(CheckBox).IsAssignableFrom(type))
        {
            return CheckBoxTag;
        }

        if (typeof(Toggle).IsAssignableFrom(type))
        {
            return ToggleTag;
        }

        if (typeof(ToggleGroup).IsAssignableFrom(type))
        {
            return ToggleGroupTag;
        }

        if (typeof(List).IsAssignableFrom(type))
        {
            return ListTag;
        }

        if (typeof(VirtualizedList).IsAssignableFrom(type))
        {
            return VirtualizedListTag;
        }

        if (typeof(TabControl).IsAssignableFrom(type))
        {
            return "nui-tabcontrol";
        }

        if (typeof(TabItem).IsAssignableFrom(type))
        {
            return "nui-tabitem";
        }

        if (typeof(ListItem).IsAssignableFrom(type))
        {
            return ListItemTag;
        }

        if (typeof(Table).IsAssignableFrom(type))
        {
            return TableTag;
        }

        if (typeof(VirtualizedTable).IsAssignableFrom(type))
        {
            return VirtualizedTableTag;
        }

        if (typeof(TableRow).IsAssignableFrom(type))
        {
            return TableRowTag;
        }

        if (typeof(TableCell).IsAssignableFrom(type))
        {
            return TableCellTag;
        }

        if (typeof(Resizable).IsAssignableFrom(type)) return ResizableTag;
        if (typeof(ResizablePanel).IsAssignableFrom(type)) return ResizablePanelTag;
        if (typeof(ResizableHandle).IsAssignableFrom(type)) return ResizableHandleTag;
        if (typeof(SplitView).IsAssignableFrom(type)) return "nui-splitview";
        if (typeof(NavigationView).IsAssignableFrom(type)) return "nav";
        if (typeof(NavigationViewItem).IsAssignableFrom(type)) return "nui-navitem";
        if (typeof(NavigationViewItemHeader).IsAssignableFrom(type)) return "nui-navitem-header";
        if (typeof(NavigationViewItemSeparator).IsAssignableFrom(type)) return "hr";
        if (typeof(Sheet).IsAssignableFrom(type)) return "nui-sheet";
        if (typeof(MenuGroup).IsAssignableFrom(type)) return MenuGroupTag;
        if (typeof(MenuSeparator).IsAssignableFrom(type)) return MenuSeparatorTag;
        if (typeof(CodeBlock).IsAssignableFrom(type)) return "code";
        if (typeof(Textarea).IsAssignableFrom(type)) return "textarea";
        if (typeof(RichTextBlock).IsAssignableFrom(type)) return "nui-richtextblock";
        if (typeof(Accordion).IsAssignableFrom(type)) return "nui-accordion";
        if (typeof(AccordionItem).IsAssignableFrom(type)) return "nui-accordionitem";
        if (typeof(Calendar).IsAssignableFrom(type)) return "nui-calendar";
        if (typeof(DatePicker).IsAssignableFrom(type)) return "nui-datepicker";

        if (typeof(Separator).IsAssignableFrom(type))
        {
            return $":is({SeparatorTag}, {MenuSeparatorTag})";
        }

        if (typeof(Badge).IsAssignableFrom(type))
        {
            return BadgeTag;
        }

        if (typeof(Avatar).IsAssignableFrom(type))
        {
            return AvatarTag;
        }

        if (typeof(Breadcrumb).IsAssignableFrom(type))
        {
            return BreadcrumbTag;
        }

        if (typeof(BreadcrumbItem).IsAssignableFrom(type))
        {
            return BreadcrumbItemTag;
        }

        if (typeof(ButtonGroup).IsAssignableFrom(type))
        {
            return ButtonGroupTag;
        }

        if (typeof(ContextMenu).IsAssignableFrom(type))
        {
            return ContextMenuTag;
        }

        if (typeof(DropdownMenu).IsAssignableFrom(type))
        {
            return $":is({DropdownMenuTag}, {ContextMenuTag})";
        }

        if (typeof(MenuItem).IsAssignableFrom(type))
        {
            return MenuItemTag;
        }

        if (typeof(Select).IsAssignableFrom(type))
        {
            return SelectTag;
        }

        if (typeof(Popover).IsAssignableFrom(type))
        {
            return PopoverTag;
        }

        if (typeof(Tooltip).IsAssignableFrom(type))
        {
            return TooltipTag;
        }

        // A base type or interface of Text also covers controls rendered with the container tag.
        return type.IsAssignableFrom(typeof(Text)) ? $":is({TextTag}, {ContainerTag})" : ContainerTag;
    }

    /// <summary>
    /// Gets the tag for a NativeUI element type name such as <c>text</c> or <c>view</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">The name has no known HTML element.</exception>
    public static string GetTagSelector(string elementType)
    {
        return elementType.ToLowerInvariant() switch
        {
            "image" => $":is({ImageTag}, svg)",
            "svg" or "path" or "rectangle" or "ellipse" or "line" or "polygon" or "polyline" => "svg",
            "text" => TextTag,
            "view" or "progressbar" or "radiogroup" => ContainerTag,
            "portal" => PortalTag,
            "dialog" => DialogTag,
            "sheet" => "nui-sheet",
            "resizable" => ResizableTag,
            "resizablepanel" => ResizablePanelTag,
            "resizablehandle" => ResizableHandleTag,
            "splitview" => "nui-splitview",
            "navigationview" => "nav",
            "navigationviewitem" => "nui-navitem",
            "navigationviewitemheader" => "nui-navitem-header",
            "navigationviewitemseparator" => "hr",
            "button" => ButtonTag,
            "canvas" or "canvasview" or "viewport3d" => CanvasTag,
            "input" => InputTag,
            "switch" => SwitchTag,
            "radiogroupitem" => RadioGroupItemTag,
            "radiobutton" => $":is({RadioButtonTag}, {RadioGroupItemTag})",
            "checkbox" => CheckBoxTag,
            "toggle" => ToggleTag,
            "togglegroup" => ToggleGroupTag,
            "list" => ListTag,
            "virtualizedlist" => VirtualizedListTag,
            "listitem" => ListItemTag,
            "tabcontrol" => "nui-tabcontrol",
            "tabitem" => "nui-tabitem",
            "table" => TableTag,
            "virtualizedtable" => VirtualizedTableTag,
            "tablerow" => TableRowTag,
            "tablecell" => TableCellTag,
            "separator" => $":is({SeparatorTag}, {MenuSeparatorTag})",
            "menuseparator" => MenuSeparatorTag,
            "menugroup" => MenuGroupTag,
            "badge" => BadgeTag,
            "avatar" => AvatarTag,
            "breadcrumb" => BreadcrumbTag,
            "breadcrumbitem" => BreadcrumbItemTag,
            "buttongroup" => ButtonGroupTag,
            "dropdownmenu" => $":is({DropdownMenuTag}, {ContextMenuTag})",
            "contextmenu" => ContextMenuTag,
            "menuitem" => MenuItemTag,
            "select" => SelectTag,
            "popover" => PopoverTag,
            "tooltip" => TooltipTag,
            _ => throw new NotSupportedException($"The element type '{elementType}' has no HTML element mapping.")
        };
    }
}
