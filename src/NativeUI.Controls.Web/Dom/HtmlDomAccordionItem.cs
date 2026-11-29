using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes an <see cref="AccordionItem"/> with its <c>data-open</c>/<c>data-closed</c> attributes and WAI-ARIA
/// <c>trigger</c>/<c>content</c> disclosure relationships.
/// </summary>
[SupportedOSPlatform("browser")]
public sealed class HtmlDomAccordionItem : HtmlDomView
{
    private readonly AccordionItem _item;

    internal HtmlDomAccordionItem(AccordionItem item, JSObject? element, string tagName)
        : base(item, element, tagName)
    {
        _item = item;
    }

    /// <inheritdoc />
    protected override void Initialize()
    {
        base.Initialize();
        UpdateState();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(BindablePropertyChangedEventArgs args)
    {
        base.OnPropertyChanged(args);
        if (ReferenceEquals(args.Property, AccordionItem.IsExpandedProperty) ||
            ReferenceEquals(args.Property, UIElement.IsEffectivelyEnabledProperty) ||
            ReferenceEquals(args.Property, UIElement.IdProperty))
        {
            UpdateState();
        }
    }

    private void UpdateState()
    {
        SetAttribute("data-open", _item.GetAttribute("data-open"));
        SetAttribute("data-closed", _item.GetAttribute("data-closed"));

        string triggerId = $"{_item.Id ?? $"nui-accordion-{NodeId}"}-trigger";
        string contentId = $"{_item.Id ?? $"nui-accordion-{NodeId}"}-content";

        if (_item.Trigger?.Handler is HtmlDomElement trigger)
        {
            trigger.SetAttribute("id", triggerId);
            trigger.SetAttribute("role", "button");
            trigger.SetAttribute("aria-expanded", _item.IsExpanded ? "true" : "false");
            trigger.SetAttribute("aria-controls", contentId);
            trigger.SetAttribute("aria-disabled", _item.IsEffectivelyEnabled ? null : "true");
        }

        if (_item.ContentHost?.Handler is HtmlDomElement content)
        {
            content.SetAttribute("id", contentId);
            content.SetAttribute("role", "region");
            content.SetAttribute("aria-labelledby", triggerId);
        }
    }
}
