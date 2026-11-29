using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

[SupportedOSPlatform("browser")]
internal static class HtmlValidation
{
    internal static bool IsValidationProperty(BindableProperty property)
    {
        return ReferenceEquals(property, Validation.HasErrorProperty) ||
            ReferenceEquals(property, Validation.ErrorsProperty) ||
            ReferenceEquals(property, ValidityState.StateProperty);
    }

    internal static void UpdateValidation(HtmlDomElement target, IFormControl control)
    {
        UIElement source = target.Source;
        target.SetAttribute("aria-invalid", source.States.HasFlag(ElementStates.Invalid) ? "true" : null);
        target.SetAttribute("data-valid", source.States.HasFlag(ElementStates.Valid) ? string.Empty : null);
        target.SetAttribute("data-user-invalid", source.States.HasFlag(ElementStates.UserInvalid) ? string.Empty : null);
        string errors = control.ValidationMessage;
        target.SetAttribute("aria-description", errors.Length == 0 ? null : errors);
    }
}
