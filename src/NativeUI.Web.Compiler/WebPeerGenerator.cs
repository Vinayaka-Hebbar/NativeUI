using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NativeUI.Web.Compiler;

/// <summary>
/// Generates DOM attribute and CSS property synchronization methods for Web DOM peers from markup attributes.
/// </summary>
[Generator]
public sealed class WebPeerGenerator : IIncrementalGenerator
{
    private const string HtmlElementAttr = "NativeUI.Controls.Web.HtmlElementAttribute";
    private const string HtmlAttributeAttr = "NativeUI.Controls.Web.HtmlAttributeAttribute";
    private const string CssPropertyAttr = "NativeUI.Controls.Web.CssPropertyAttribute";
    private const string CssCustomPropertyAttr = "NativeUI.Controls.Web.CssCustomPropertyAttribute";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<PeerSpec?> peers = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => node is ClassDeclarationSyntax c && c.AttributeLists.Count > 0 && c.Modifiers.Any(SyntaxKind.PartialKeyword),
                transform: static (ctx, _) => ExtractPeer(ctx))
            .Where(static spec => spec is not null);

        context.RegisterSourceOutput(peers, static (spc, spec) =>
        {
            if (spec is not null)
            {
                spc.AddSource($"{spec.ClassName}.Markup.g.cs", GenerateSource(spec));
            }
        });
    }

    private static PeerSpec? ExtractPeer(GeneratorSyntaxContext context)
    {
        if (context.SemanticModel.GetDeclaredSymbol(context.Node) is not INamedTypeSymbol peerType)
        {
            return null;
        }

        INamedTypeSymbol? elementType = null;
        string? defaultRole = null;
        List<MappingSpec> mappings = [];

        foreach (AttributeData attr in peerType.GetAttributes())
        {
            string? attrName = attr.AttributeClass?.ToDisplayString();
            if (attrName == HtmlElementAttr && attr.ConstructorArguments.Length >= 2)
            {
                elementType = attr.ConstructorArguments[0].Value as INamedTypeSymbol;
                defaultRole = GetNamedString(attr, "Role");
            }
            else if (attrName == HtmlAttributeAttr && attr.ConstructorArguments.Length >= 2)
            {
                string? prop = attr.ConstructorArguments[0].Value as string;
                string? htmlAttr = attr.ConstructorArguments[1].Value as string;
                if (prop is not null && htmlAttr is not null)
                {
                    mappings.Add(new MappingSpec(
                        MappingKind.Attribute,
                        prop,
                        htmlAttr,
                        Unit: 0,
                        HasWhen: TryGetNamedArg(attr, "When", out TypedConstant whenVal),
                        WhenValue: whenVal.Value,
                        ValueOverride: GetNamedString(attr, "Value"),
                        FormatterType: GetNamedType(attr, "Formatter")));
                }
            }
            else if ((attrName == CssPropertyAttr || attrName == CssCustomPropertyAttr) && attr.ConstructorArguments.Length >= 2)
            {
                string? prop = attr.ConstructorArguments[0].Value as string;
                string? cssName = attr.ConstructorArguments[1].Value as string;
                int unit = attr.ConstructorArguments.Length >= 3 && attr.ConstructorArguments[2].Value is int u ? u : 0;
                if (prop is not null && cssName is not null)
                {
                    mappings.Add(new MappingSpec(
                        MappingKind.Style,
                        prop,
                        cssName,
                        unit,
                        HasWhen: false,
                        WhenValue: null,
                        ValueOverride: null,
                        FormatterType: GetNamedType(attr, "Formatter")));
                }
            }
        }

        if (defaultRole is null && mappings.Count == 0)
        {
            return null;
        }

        if (elementType is null)
        {
            IMethodSymbol? ctor = peerType.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length > 0);
            elementType = ctor?.Parameters[0].Type as INamedTypeSymbol;
        }

        if (elementType is null)
        {
            return null;
        }

        bool isBaseElement = peerType.Name == "HtmlDomElement";
        List<ResolvedMapping> resolved = [];
        foreach (MappingSpec mapping in mappings)
        {
            IPropertySymbol? propSymbol = FindProperty(elementType, mapping.PropertyName);
            if (propSymbol is null)
            {
                continue;
            }

            IFieldSymbol? bindableField = FindBindablePropertyField(elementType, mapping.PropertyName + "Property");
            resolved.Add(new ResolvedMapping(
                mapping,
                propSymbol.Type,
                bindableField?.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
        }

        return new PeerSpec(
            peerType.ContainingNamespace.ToDisplayString(),
            peerType.Name,
            elementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            isBaseElement,
            defaultRole,
            resolved);
    }

    private static string GenerateSource(PeerSpec spec)
    {
        StringBuilder sb = new();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.Append("namespace ").Append(spec.Namespace).AppendLine(";");
        sb.AppendLine();
        sb.Append("partial class ").AppendLine(spec.ClassName);
        sb.AppendLine("{");

        string modifier = spec.IsBaseElement ? "protected virtual" : "protected override";
        sb.AppendLine("    /// <summary>Applies declared HTML attributes and CSS properties to the DOM element.</summary>");
        sb.Append("    ").Append(modifier).AppendLine(" void ApplyDeclaredMarkup()");
        sb.AppendLine("    {");
        if (!spec.IsBaseElement)
        {
            sb.AppendLine("        base.ApplyDeclaredMarkup();");
        }

        if (spec.DefaultRole is not null)
        {
            sb.Append("        SetAttribute(\"role\", ").Append(SymbolDisplay.FormatLiteral(spec.DefaultRole, true)).AppendLine(");");
        }

        if (spec.Mappings.Count > 0)
        {
            if (spec.IsBaseElement)
            {
                sb.AppendLine("        global::NativeUI.Controls.UIElement typedSource = Source;");
            }
            else
            {
                sb.Append("        ").Append(spec.ElementType).Append(" typedSource = (").Append(spec.ElementType).AppendLine(")Source;");
            }

            foreach (ResolvedMapping mapping in spec.Mappings)
            {
                sb.Append("        ").AppendLine(EmitSetter(mapping));
            }
        }

        sb.AppendLine("    }");
        sb.AppendLine();

        sb.AppendLine("    /// <summary>Applies a declared property change if handled by markup attributes.</summary>");
        sb.Append("    ").Append(modifier).AppendLine(" bool TryApplyDeclaredProperty(global::NativeUI.Core.BindablePropertyChangedEventArgs args)");
        sb.AppendLine("    {");
        if (!spec.IsBaseElement)
        {
            sb.AppendLine("        if (base.TryApplyDeclaredProperty(args))");
            sb.AppendLine("        {");
            sb.AppendLine("            return true;");
            sb.AppendLine("        }");
            sb.AppendLine();
        }

        List<ResolvedMapping> bindableMappings = spec.Mappings.Where(m => m.BindableOwnerType is not null).ToList();
        if (bindableMappings.Count > 0)
        {
            if (spec.IsBaseElement)
            {
                sb.AppendLine("        global::NativeUI.Controls.UIElement typedSource = Source;");
            }
            else
            {
                sb.Append("        ").Append(spec.ElementType).Append(" typedSource = (").Append(spec.ElementType).AppendLine(")Source;");
            }

            foreach (ResolvedMapping mapping in bindableMappings)
            {
                sb.Append("        if (ReferenceEquals(args.Property, ")
                    .Append(mapping.BindableOwnerType)
                    .Append('.')
                    .Append(mapping.Spec.PropertyName)
                    .AppendLine("Property))");
                sb.AppendLine("        {");
                sb.Append("            ").AppendLine(EmitSetter(mapping));
                sb.AppendLine("            return true;");
                sb.AppendLine("        }");
                sb.AppendLine();
            }
        }

        sb.AppendLine("        return false;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string EmitSetter(ResolvedMapping resolved)
    {
        MappingSpec m = resolved.Spec;
        string propAccess = $"typedSource.{m.PropertyName}";
        string valueExpr;

        if (m.FormatterType is not null)
        {
            string formatter = m.FormatterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            valueExpr = $"{formatter}.Format({propAccess})";
        }
        else if (m.HasWhen && m.WhenValue is bool whenBool)
        {
            string literal = SymbolDisplay.FormatLiteral(m.ValueOverride ?? string.Empty, true);
            valueExpr = whenBool
                ? $"({propAccess} ? {literal} : null)"
                : $"(!{propAccess} ? {literal} : null)";
        }
        else if (m.Unit == 1)
        {
            valueExpr = $"{propAccess}.ToString(\"R\", global::System.Globalization.CultureInfo.InvariantCulture) + \"px\"";
        }
        else if (m.Unit == 2)
        {
            valueExpr = $"{propAccess}.ToString(\"R\", global::System.Globalization.CultureInfo.InvariantCulture) + \"%\"";
        }
        else if (resolved.PropertyType.SpecialType == SpecialType.System_String)
        {
            valueExpr = propAccess;
        }
        else
        {
            valueExpr = $"{propAccess}?.ToString()";
        }

        string targetName = SymbolDisplay.FormatLiteral(m.TargetName, true);
        return m.Kind == MappingKind.Attribute
            ? $"SetAttribute({targetName}, {valueExpr});"
            : $"SetStyleProperty({targetName}, {valueExpr});";
    }

    private static IPropertySymbol? FindProperty(INamedTypeSymbol type, string name)
    {
        for (INamedTypeSymbol? cur = type; cur is not null; cur = cur.BaseType)
        {
            IPropertySymbol? prop = cur.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
            if (prop is not null)
            {
                return prop;
            }
        }

        return null;
    }

    private static IFieldSymbol? FindBindablePropertyField(INamedTypeSymbol type, string name)
    {
        for (INamedTypeSymbol? cur = type; cur is not null; cur = cur.BaseType)
        {
            IFieldSymbol? field = cur.GetMembers(name).OfType<IFieldSymbol>().FirstOrDefault();
            if (field is not null)
            {
                return field;
            }
        }

        return null;
    }

    private static bool TryGetNamedArg(AttributeData attr, string name, out TypedConstant value)
    {
        foreach (KeyValuePair<string, TypedConstant> arg in attr.NamedArguments)
        {
            if (arg.Key == name)
            {
                value = arg.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? GetNamedString(AttributeData attr, string name)
    {
        return TryGetNamedArg(attr, name, out TypedConstant val) ? val.Value as string : null;
    }

    private static INamedTypeSymbol? GetNamedType(AttributeData attr, string name)
    {
        return TryGetNamedArg(attr, name, out TypedConstant val) ? val.Value as INamedTypeSymbol : null;
    }

    private enum MappingKind
    {
        Attribute,
        Style
    }

    private sealed record MappingSpec(
        MappingKind Kind,
        string PropertyName,
        string TargetName,
        int Unit,
        bool HasWhen,
        object? WhenValue,
        string? ValueOverride,
        INamedTypeSymbol? FormatterType);

    private sealed record ResolvedMapping(
        MappingSpec Spec,
        ITypeSymbol PropertyType,
        string? BindableOwnerType);

    private sealed record PeerSpec(
        string Namespace,
        string ClassName,
        string ElementType,
        bool IsBaseElement,
        string? DefaultRole,
        List<ResolvedMapping> Mappings);
}
