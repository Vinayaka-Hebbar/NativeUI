using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

[SupportedOSPlatform("browser")]
internal static class HtmlLabeledBy
{
    internal static void UpdateLabeledBy(
         HtmlDomElement target, ref Label? trackedLabel, EventHandler<BindablePropertyChangedEventArgs> handler)
    {
        Label? label = Label.GetLabeledBy(target.Source);
        target.SetAttribute("aria-labelledby", label?.Id);
        if (ReferenceEquals(trackedLabel, label))
        {
            return;
        }

        ClearLabeledBy(ref trackedLabel, handler);
        trackedLabel = label;
        if (trackedLabel is not null)
        {
            trackedLabel.PropertyChanged += handler;
        }
    }

    internal static void ClearLabeledBy(
        ref Label? trackedLabel,
        EventHandler<BindablePropertyChangedEventArgs> handler)
    {
        if (trackedLabel is null)
        {
            return;
        }

        trackedLabel.PropertyChanged -= handler;
        trackedLabel = null;
    }
}
