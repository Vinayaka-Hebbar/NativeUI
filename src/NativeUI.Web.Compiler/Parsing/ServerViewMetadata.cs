using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace NativeUI.Web.Compiler;

internal static class ServerViewMetadata
{
    public static MarkupCatalog BuildMarkupCatalog(Compilation compilation)
    {
        Dictionary<string, ControlMarkupSpec> controlsByName = new(StringComparer.Ordinal);
        Dictionary<string, HtmlAttributeSpec> baseAttributes = new(StringComparer.Ordinal);
        Dictionary<string, CssPropertySpec> baseCssProperties = new(StringComparer.Ordinal);
        Dictionary<INamedTypeSymbol, PeerMetadata> peers = new(SymbolEqualityComparer.Default);

        foreach (IAssemblySymbol asm in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if (asm.Name != "NativeUI.Controls.Web")
            {
                continue;
            }

            CollectPeers(asm.GlobalNamespace, peers);
        }

        if (peers.Count > 0)
        {
            INamedTypeSymbol? basePeer = peers.Keys.FirstOrDefault(static p => p.Name == "HtmlDomElement");
            if (basePeer is not null && peers.TryGetValue(basePeer, out PeerMetadata? baseMeta))
            {
                foreach (KeyValuePair<string, HtmlAttributeSpec> kv in baseMeta.Attributes)
                {
                    baseAttributes[kv.Key] = kv.Value;
                }

                foreach (KeyValuePair<string, CssPropertySpec> kv in baseMeta.CssProperties)
                {
                    baseCssProperties[kv.Key] = kv.Value;
                }
            }

            foreach (KeyValuePair<INamedTypeSymbol, PeerMetadata> entry in peers)
            {
                if (entry.Value.Elements.Count == 0)
                {
                    continue;
                }

                Stack<INamedTypeSymbol> chain = new();
                for (INamedTypeSymbol? cur = entry.Key; cur is not null; cur = cur.BaseType)
                {
                    if (peers.ContainsKey(cur))
                    {
                        chain.Push(cur);
                    }
                }

                List<PeerMetadata> chainMetas = [];
                while (chain.Count > 0)
                {
                    chainMetas.Add(peers[chain.Pop()]);
                }

                foreach (ElementSpec element in entry.Value.Elements)
                {
                    ControlMarkupSpec spec = new(element.TagName, element.Role, element.IsVoid);
                    foreach (PeerMetadata meta in chainMetas)
                    {
                        if (meta.ContentProperty is not null)
                        {
                            spec.ContentProperty = meta.ContentProperty;
                        }

                        if (meta.ItemsSourceProperty is not null)
                        {
                            spec.ItemsSourceProperty = meta.ItemsSourceProperty;
                            spec.ItemTemplateProperty = meta.ItemTemplateProperty;
                            spec.LoadingTemplateProperty = meta.LoadingTemplateProperty;
                            spec.ItemContainerTag = meta.ItemContainerTag;
                            spec.ItemContainerRole = meta.ItemContainerRole;
                            spec.ItemContainerPart = meta.ItemContainerPart;
                        }

                        foreach (KeyValuePair<string, HtmlAttributeSpec> kv in meta.Attributes)
                        {
                            spec.Attributes[kv.Key] = kv.Value;
                        }

                        foreach (KeyValuePair<string, CssPropertySpec> kv in meta.CssProperties)
                        {
                            spec.CssProperties[kv.Key] = kv.Value;
                        }
                    }

                    controlsByName[element.ElementType.Name] = spec;
                }
            }
        }

        return new MarkupCatalog(controlsByName, baseAttributes, baseCssProperties);
    }

    public static ControlMarkupSpec ResolveControlMarkup(string localName, XElement element, ViewBuildContext ctx)
    {
        if (ctx.Markup.ControlsByName.TryGetValue(localName, out ControlMarkupSpec? spec))
        {
            return spec;
        }

        ControlMarkupSpec fallback = new("nui-" + localName.ToLowerInvariant(), null, false);
        INamedTypeSymbol? symbol = FindControlSymbol(localName, element, ctx.Compilation);
        for (INamedTypeSymbol? cur = symbol?.BaseType; cur is not null; cur = cur.BaseType)
        {
            if (ctx.Markup.ControlsByName.TryGetValue(cur.Name, out ControlMarkupSpec? baseSpec))
            {
                if (fallback.TagName.StartsWith("nui-", StringComparison.Ordinal) &&
                    cur.Name != "View" &&
                    cur.Name != "UIElement")
                {
                    fallback.TagName = baseSpec.TagName;
                    fallback.Role ??= baseSpec.Role;
                    fallback.IsVoid = baseSpec.IsVoid;
                }

                fallback.ContentProperty ??= baseSpec.ContentProperty;
                fallback.ItemsSourceProperty ??= baseSpec.ItemsSourceProperty;
                fallback.ItemTemplateProperty ??= baseSpec.ItemTemplateProperty;
                fallback.ItemContainerTag ??= baseSpec.ItemContainerTag;
                fallback.ItemContainerRole ??= baseSpec.ItemContainerRole;
                fallback.ItemContainerPart ??= baseSpec.ItemContainerPart;
                foreach (KeyValuePair<string, HtmlAttributeSpec> kv in baseSpec.Attributes)
                {
                    fallback.Attributes.TryAdd(kv.Key, kv.Value);
                }

                foreach (KeyValuePair<string, CssPropertySpec> kv in baseSpec.CssProperties)
                {
                    fallback.CssProperties.TryAdd(kv.Key, kv.Value);
                }
            }
        }

        foreach (KeyValuePair<string, HtmlAttributeSpec> kv in ctx.Markup.BaseAttributes)
        {
            fallback.Attributes.TryAdd(kv.Key, kv.Value);
        }

        foreach (KeyValuePair<string, CssPropertySpec> kv in ctx.Markup.BaseCssProperties)
        {
            fallback.CssProperties.TryAdd(kv.Key, kv.Value);
        }

        return fallback;
    }

    public static bool IsUIElement(string localName, XElement element, ViewBuildContext ctx)
    {
        if (ctx.Markup.ControlsByName.ContainsKey(localName))
        {
            return true;
        }

        INamedTypeSymbol? symbol = FindControlSymbol(localName, element, ctx.Compilation);
        if (symbol is null)
        {
            return true;
        }

        INamedTypeSymbol? uiElementInterface = ctx.Compilation.GetTypeByMetadataName("NativeUI.Core.IUIElement");
        if (uiElementInterface is null)
        {
            return true;
        }

        return symbol.AllInterfaces.Any(iface =>
            SymbolEqualityComparer.Default.Equals(iface, uiElementInterface));
    }

    public static string? ApplyFormatter(string? formatterName, string rawValue, int cssUnit)
    {
        return formatterName switch
        {
            "ButtonTypeFormatter" => rawValue.ToLowerInvariant(),
            "OrientationFormatter" => string.Equals(rawValue, "Horizontal", StringComparison.OrdinalIgnoreCase) ? "horizontal" : "vertical",
            "FlexDirectionFormatter" => string.Equals(rawValue, "Horizontal", StringComparison.OrdinalIgnoreCase) ? "row" : "column",
            "PositivePixelFormatter" => double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0
                ? v.ToString("R", CultureInfo.InvariantCulture) + "px"
                : null,
            "ThicknessFormatter" => FormatThickness(rawValue),
            "InvariantDoubleFormatter" => double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                ? d.ToString("R", CultureInfo.InvariantCulture)
                : rawValue,
            "NonEmptyStringFormatter" => string.IsNullOrEmpty(rawValue) ? null : rawValue,
            _ => cssUnit switch
            {
                1 => FormatDimension(rawValue, "px"),
                2 => FormatDimension(rawValue, "%"),
                _ => rawValue
            }
        };
    }

    public static string? ExtractRouteTemplate(INamedTypeSymbol? classSymbol)
    {
        if (classSymbol is null)
        {
            return null;
        }

        foreach (AttributeData attr in classSymbol.GetAttributes())
        {
            if (attr.AttributeClass?.Name == "RouteAttribute" &&
                attr.ConstructorArguments.Length >= 1 &&
                attr.ConstructorArguments[0].Value is string template)
            {
                return template;
            }
        }

        return null;
    }

    public static XElement? FindItemTemplateRoot(XElement itemsControl, string localName, string templatePropertyName)
    {
        string propertyElementName = $"{localName}.{templatePropertyName}";
        foreach (XElement child in itemsControl.Elements())
        {
            if (string.Equals(child.Name.LocalName, propertyElementName, StringComparison.Ordinal))
            {
                XElement? first = child.Elements().FirstOrDefault();
                if (first is null)
                {
                    return null;
                }

                return string.Equals(first.Name.LocalName, "DataTemplate", StringComparison.Ordinal)
                    ? first.Elements().FirstOrDefault()
                    : first;
            }
        }

        return null;
    }

    public static bool TryParseBinding(string value, out string? path)
    {
        path = null;
        string trimmed = value.Trim();
        if (!trimmed.StartsWith("{Binding", StringComparison.Ordinal) || !trimmed.EndsWith("}", StringComparison.Ordinal))
        {
            return false;
        }

        string inner = trimmed.Substring(8, trimmed.Length - 9).Trim();
        if (inner.Length == 0)
        {
            return false;
        }

        int comma = inner.IndexOf(',');
        string first = (comma >= 0 ? inner.Substring(0, comma) : inner).Trim();
        if (first.StartsWith("Path=", StringComparison.Ordinal))
        {
            first = first.Substring(5).Trim();
        }

        if (first.Length == 0 || first.Contains('='))
        {
            return false;
        }

        path = first;
        return true;
    }

    public static string ResolveBindingExpression(
        string path,
        INamedTypeSymbol? dataContextType,
        string scopeVar,
        Dictionary<string, TypeSpec> viewProperties,
        ViewBuildContext ctx)
    {
        bool isNegated = path.StartsWith('!');
        string cleanPath = isNegated ? path.Substring(1).TrimStart() : path;
        string[] segments = cleanPath.Split('.');
        ITypeSymbol? currentType = dataContextType;

        if (scopeVar == "this")
        {
            string rootProp = segments[0];
            ITypeSymbol? rootPropType = FindMemberType(currentType, rootProp, ctx);
            viewProperties[rootProp] = MapOrRegisterType(rootPropType, ctx);

            string expr;
            if (segments.Length == 1)
            {
                expr = rootProp;
            }
            else
            {
                currentType = rootPropType;
                List<string> chain = [rootProp];
                for (int i = 1; i < segments.Length; i++)
                {
                    string seg = segments[i];
                    ITypeSymbol? segType = FindMemberType(currentType, seg, ctx);
                    RegisterModelProperty(currentType as INamedTypeSymbol, seg, segType, ctx);
                    chain.Add(seg);
                    currentType = segType;
                }

                expr = string.Join("?.", chain);
            }

            return isNegated ? $"!({expr})" : expr;
        }

        List<string> scopedChain = [];
        for (int i = 0; i < segments.Length; i++)
        {
            string seg = segments[i];
            ITypeSymbol? segType = FindMemberType(currentType, seg);
            RegisterModelProperty(currentType as INamedTypeSymbol, seg, segType, ctx);
            scopedChain.Add(seg);
            currentType = segType;
        }

        string scopedExpr = scopeVar + "." + string.Join("?.", scopedChain);
        return isNegated ? $"!({scopedExpr})" : scopedExpr;
    }

    public static ITypeSymbol? ResolveCollectionElementType(string path, INamedTypeSymbol? dataContextType)
    {
        string[] segments = path.Split('.');
        ITypeSymbol? current = dataContextType;
        foreach (string seg in segments)
        {
            current = FindMemberType(current, seg);
        }

        if (current is INamedTypeSymbol named && named.IsGenericType && named.TypeArguments.Length == 1)
        {
            return named.TypeArguments[0];
        }

        return current is IArrayTypeSymbol arr ? arr.ElementType : null;
    }

    public static ITypeSymbol? FindMemberType(ITypeSymbol? type, string name, ViewBuildContext? ctx = null)
    {
        if (type is null)
        {
            return null;
        }

        for (ITypeSymbol? cur = type; cur is not null; cur = cur.BaseType)
        {
            IPropertySymbol? prop = cur.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
            if (prop is null)
            {
                continue;
            }

            if (ctx is not null && ctx.IsRouted && prop.SetMethod is null)
            {
                ctx.Context.ReportDiagnostic(Diagnostic.Create(
                    WebDiagnostics.ReadOnlyBoundPropertyRule,
                    Location.None,
                    name,
                    cur.Name,
                    ctx.ViewClassName));
            }

            return prop.Type;
        }

        return null;
    }

    public static TypeSpec MapOrRegisterType(ITypeSymbol? type, ViewBuildContext ctx)
    {
        if (type is null)
        {
            return new TypeSpec("string", null, null);
        }

        type = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        if (type is INamedTypeSymbol nullable && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            type = nullable.TypeArguments[0].WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_String: return new TypeSpec("string", null, null);
            case SpecialType.System_Boolean: return new TypeSpec("bool", null, null);
            case SpecialType.System_Int32: return new TypeSpec("int", null, null);
            case SpecialType.System_Int64: return new TypeSpec("long", null, null);
            case SpecialType.System_Double: return new TypeSpec("double", null, null);
            case SpecialType.System_Single: return new TypeSpec("float", null, null);
            case SpecialType.System_Decimal: return new TypeSpec("decimal", null, null);
        }

        if (type.TypeKind == TypeKind.Enum && type is INamedTypeSymbol enumType)
        {
            string enumName = enumType.ToDisplayString();
            if (!ctx.Enums.ContainsKey(enumName))
            {
                List<string> members = enumType.GetMembers().OfType<IFieldSymbol>()
                    .Where(static f => f.HasConstantValue)
                    .Select(static f => f.Name)
                    .ToList();
                ctx.Enums[enumName] = new EnumSpec(enumName, members);
            }

            (string ns, string shortName) = SplitFullName(enumName);
            return new TypeSpec(shortName, ns, null);
        }

        if (type is INamedTypeSymbol named && named.IsGenericType && named.TypeArguments.Length == 1)
        {
            TypeSpec itemType = MapOrRegisterType(named.TypeArguments[0], ctx);
            return new TypeSpec($"List<{itemType.ShortName}>", "System.Collections.Generic", itemType);
        }

        if (type is INamedTypeSymbol modelType && !IsFrameworkOrCollectionType(modelType))
        {
            string fullName = modelType.ToDisplayString();
            if (!ctx.Models.ContainsKey(fullName))
            {
                ctx.Models[fullName] = new ModelSpec(fullName);
            }

            (string ns, string shortName) = SplitFullName(fullName);
            return new TypeSpec(shortName, ns, null);
        }

        return new TypeSpec("string", null, null);
    }

    public static (string Namespace, string ShortName) SplitFullName(string fullName)
    {
        int dot = fullName.LastIndexOf('.');
        return dot > 0
            ? (fullName.Substring(0, dot), fullName.Substring(dot + 1))
            : ("NativeUI.Views", fullName);
    }

    private static void CollectPeers(INamespaceSymbol ns, Dictionary<INamedTypeSymbol, PeerMetadata> peers)
    {
        foreach (INamedTypeSymbol type in ns.GetTypeMembers())
        {
            PeerMetadata meta = new();
            bool hasMarkup = false;

            foreach (AttributeData attr in type.GetAttributes())
            {
                string? attrName = attr.AttributeClass?.Name;
                switch (attrName)
                {
                    case "HtmlElementAttribute" when attr.ConstructorArguments.Length >= 2:
                        if (attr.ConstructorArguments[0].Value is INamedTypeSymbol elementType &&
                            attr.ConstructorArguments[1].Value is string tagName)
                        {
                            meta.Elements.Add(new ElementSpec(
                                elementType,
                                tagName,
                                GetNamedArg<string>(attr, "Role"),
                                GetNamedArg<bool>(attr, "IsVoid")));
                            hasMarkup = true;
                        }

                        break;
                    case "HtmlContentAttribute" when attr.ConstructorArguments.Length >= 1:
                        meta.ContentProperty = attr.ConstructorArguments[0].Value as string;
                        hasMarkup = true;
                        break;
                    case "HtmlItemsSourceAttribute" when attr.ConstructorArguments.Length >= 2:
                        meta.ItemsSourceProperty = attr.ConstructorArguments[0].Value as string;
                        meta.ItemTemplateProperty = attr.ConstructorArguments[1].Value as string;
                        meta.LoadingTemplateProperty = GetNamedArg<string>(attr, "LoadingTemplatePropertyName");
                        meta.ItemContainerTag = GetNamedArg<string>(attr, "ItemContainerTag");
                        meta.ItemContainerRole = GetNamedArg<string>(attr, "ItemContainerRole");
                        meta.ItemContainerPart = GetNamedArg<string>(attr, "ItemContainerPart");
                        hasMarkup = true;
                        break;
                    case "HtmlAttributeAttribute" when attr.ConstructorArguments.Length >= 2:
                        if (attr.ConstructorArguments[0].Value is string propName &&
                            attr.ConstructorArguments[1].Value is string htmlAttr)
                        {
                            object? when = GetNamedArgObject(attr, "When");
                            string? fixedVal = GetNamedArg<string>(attr, "Value");
                            string? formatter = GetNamedArg<INamedTypeSymbol>(attr, "Formatter")?.Name;
                            meta.Attributes[propName] = new HtmlAttributeSpec(htmlAttr, when, fixedVal, formatter);
                            hasMarkup = true;
                        }

                        break;
                    case "CssPropertyAttribute" or "CssCustomPropertyAttribute" when attr.ConstructorArguments.Length >= 2:
                        if (attr.ConstructorArguments[0].Value is string cssProp &&
                            attr.ConstructorArguments[1].Value is string cssName)
                        {
                            int unit = attr.ConstructorArguments.Length >= 3 && attr.ConstructorArguments[2].Value is int u ? u : 0;
                            string? formatter = GetNamedArg<INamedTypeSymbol>(attr, "Formatter")?.Name;
                            bool isCustom = attrName == "CssCustomPropertyAttribute";
                            meta.CssProperties[cssProp] = new CssPropertySpec(cssName, unit, isCustom, formatter);
                            hasMarkup = true;
                        }

                        break;
                }
            }

            if (hasMarkup)
            {
                peers[type] = meta;
            }
        }

        foreach (INamespaceSymbol child in ns.GetNamespaceMembers())
        {
            CollectPeers(child, peers);
        }
    }

    private static T? GetNamedArg<T>(AttributeData attr, string name)
    {
        foreach (KeyValuePair<string, TypedConstant> kv in attr.NamedArguments)
        {
            if (kv.Key == name && kv.Value.Value is T val)
            {
                return val;
            }
        }

        return default;
    }

    private static object? GetNamedArgObject(AttributeData attr, string name)
    {
        foreach (KeyValuePair<string, TypedConstant> kv in attr.NamedArguments)
        {
            if (kv.Key == name)
            {
                return kv.Value.Value;
            }
        }

        return null;
    }

    private static INamedTypeSymbol? FindControlSymbol(string localName, XElement element, Compilation compilation)
    {
        string xmlNs = element.Name.NamespaceName;
        if (xmlNs.StartsWith("clr-namespace:", StringComparison.Ordinal))
        {
            string clrNs = xmlNs.Substring("clr-namespace:".Length);
            int semi = clrNs.IndexOf(';');
            if (semi >= 0)
            {
                clrNs = clrNs.Substring(0, semi);
            }

            INamedTypeSymbol? resolved = compilation.GetTypeByMetadataName($"{clrNs}.{localName}");
            if (resolved is not null)
            {
                return resolved;
            }
        }

        return compilation.GetTypeByMetadataName("NativeUI.Controls." + localName)
            ?? compilation.GetTypeByMetadataName("NativeUI.Core." + localName)
            ?? compilation.GetTypeByMetadataName("NativeUI.Layout." + localName);
    }

    private static string FormatDimension(string raw, string suffix)
    {
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? v.ToString("R", CultureInfo.InvariantCulture) + suffix
            : raw;
    }

    private static string FormatThickness(string raw)
    {
        string[] parts = raw.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts.Select(static p => FormatDimension(p, "px")));
    }

    private static void RegisterModelProperty(INamedTypeSymbol? ownerType, string propName, ITypeSymbol? propType, ViewBuildContext ctx)
    {
        if (ownerType is null || IsPrimitiveOrString(ownerType) || IsFrameworkOrCollectionType(ownerType))
        {
            return;
        }

        string fullName = ownerType.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString();
        if (!ctx.Models.TryGetValue(fullName, out ModelSpec? spec))
        {
            spec = new ModelSpec(fullName);
            ctx.Models[fullName] = spec;
        }

        spec.Properties[propName] = MapOrRegisterType(propType, ctx);
    }

    private static bool IsFrameworkOrCollectionType(INamedTypeSymbol type)
    {
        if (type.IsGenericType || type.SpecialType != SpecialType.None || type.TypeKind != TypeKind.Class)
        {
            return true;
        }

        string ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return ns.StartsWith("System", StringComparison.Ordinal) ||
               ns.StartsWith("NativeUI.Controls", StringComparison.Ordinal) ||
               ns.StartsWith("NativeUI.Core", StringComparison.Ordinal) ||
               ns.StartsWith("NativeUI.Media", StringComparison.Ordinal);
    }

    private static bool IsPrimitiveOrString(ITypeSymbol type)
    {
        return type.SpecialType != SpecialType.None || type.TypeKind == TypeKind.Enum;
    }

    private sealed record ElementSpec(
        INamedTypeSymbol ElementType,
        string TagName,
        string? Role,
        bool IsVoid);

    private sealed class PeerMetadata
    {
        public List<ElementSpec> Elements { get; } = [];
        public string? ContentProperty { get; set; }
        public string? ItemsSourceProperty { get; set; }
        public string? ItemTemplateProperty { get; set; }
        public string? LoadingTemplateProperty { get; set; }
        public string? ItemContainerTag { get; set; }
        public string? ItemContainerRole { get; set; }
        public string? ItemContainerPart { get; set; }
        public Dictionary<string, HtmlAttributeSpec> Attributes { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, CssPropertySpec> CssProperties { get; } = new(StringComparer.Ordinal);
    }
}
