using Microsoft.CodeAnalysis;

namespace NativeUI.Web.Compiler;

internal static class WebDiagnostics
{
    public static readonly DiagnosticDescriptor NonPrerenderedContentRule = new(
        id: "NUIWEB001",
        title: "Content is not prerendered",
        messageFormat: "Element '{0}' contains content or a binding that cannot be prerendered and will be filled in after hydration",
        category: "NativeUI.Web.Compiler",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ReadOnlyBoundPropertyRule = new(
        id: "NUIWEB002",
        title: "Bound view model property has no setter",
        messageFormat: "Bound property '{0}' on '{1}' has no public setter and cannot be hydrated in routed view '{2}'",
        category: "NativeUI.Web.Compiler",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
