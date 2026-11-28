using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace NativeUI.Web.Compiler;

/// <summary>
/// Generates server-only view classes, minimal bound models, enums, and <c>ViewWriter</c> into
/// <c>NativeUIViewsDirectory</c> when <c>CompileViews</c> runs.
/// </summary>
[Generator]
public sealed class ServerViewsGenerator : IIncrementalGenerator
{
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<string?> viewsDir = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) =>
                provider.GlobalOptions.TryGetValue("build_property.NativeUIViewsDirectory", out string? dir) &&
                !string.IsNullOrWhiteSpace(dir)
                    ? dir
                    : null);

        IncrementalValueProvider<ImmutableArray<AdditionalText>> xamlFiles = context.AdditionalTextsProvider
            .Where(static file =>
                file.Path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ||
                file.Path.EndsWith(".xaml.css", StringComparison.OrdinalIgnoreCase))
            .Collect();

        var combined = viewsDir.Combine(xamlFiles).Combine(context.CompilationProvider);

        context.RegisterSourceOutput(combined, static (spc, data) =>
        {
            string? outputDir = data.Left.Left;
            if (string.IsNullOrWhiteSpace(outputDir))
            {
                return;
            }

            ImmutableArray<AdditionalText> files = data.Left.Right;
            Compilation compilation = data.Right;
            GenerateViews(outputDir!, files, compilation);
        });
    }

    private static void GenerateViews(string outputDir, ImmutableArray<AdditionalText> files, Compilation compilation)
    {
        Directory.CreateDirectory(outputDir);
        foreach (string existing in Directory.GetFiles(outputDir, "*.g.cs"))
        {
            File.Delete(existing);
        }

        Dictionary<string, string> tagMap = BuildTagMap(compilation);
        Dictionary<string, ModelSpec> models = new(StringComparer.Ordinal);
        Dictionary<string, EnumSpec> enums = new(StringComparer.Ordinal);

        WriteBaseViewAndWriter(outputDir, compilation.GetTypeByMetadataName("NativeUI.Controls.Web.Server.IPage") is not null);
        StringBuilder cssBuilder = new();
        cssBuilder.AppendLine("html, body { margin: 0; padding: 0; width: 100%; height: 100%; font-family: system-ui, -apple-system, sans-serif; }");
        cssBuilder.AppendLine("native-ui { display: flex; flex-direction: column; width: 100%; height: 100%; line-height: 1.25; }");
        cssBuilder.AppendLine("native-ui, native-ui * { box-sizing: border-box; border: 0 solid; }");
        cssBuilder.AppendLine(":where(native-ui nui-view, native-ui nui-stackpanel, native-ui nui-grid, native-ui nui-text, native-ui nui-separator) { display: block; }");
        cssBuilder.AppendLine(":where(native-ui nui-stackpanel) { display: flex; }");
        cssBuilder.AppendLine(":where(native-ui nui-grid) { display: grid; }");
        cssBuilder.AppendLine(":where(native-ui nui-scrollview) { display: block; overflow: auto; }");

        foreach (AdditionalText file in files)
        {
            string? text = file.GetText()?.ToString();
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (file.Path.EndsWith(".xaml.css", StringComparison.OrdinalIgnoreCase))
            {
                cssBuilder.AppendLine(text);
                continue;
            }

            XDocument doc;
            try
            {
                doc = XDocument.Parse(text, LoadOptions.None);
            }
            catch
            {
                continue;
            }

            XElement? root = doc.Root;
            if (root is null)
            {
                continue;
            }

            string? xClass = root.Attribute(XamlNs + "Class")?.Value;
            if (string.IsNullOrWhiteSpace(xClass))
            {
                continue;
            }

            string? xDataType = root.Attribute(XamlNs + "DataType")?.Value;
            INamedTypeSymbol? dataTypeSymbol = !string.IsNullOrWhiteSpace(xDataType)
                ? compilation.GetTypeByMetadataName(xDataType!)
                : null;
            INamedTypeSymbol? classSymbol = compilation.GetTypeByMetadataName(xClass!);
            string? routeTemplate = ExtractRouteTemplate(classSymbol);

            ViewBuildContext buildContext = new(compilation, tagMap, models, enums);
            string code = EmitViewClass(xClass!, routeTemplate, root, dataTypeSymbol, buildContext);
            string fileName = xClass!.Replace('.', '_') + ".View.g.cs";
            File.WriteAllText(Path.Combine(outputDir, fileName), code, Encoding.UTF8);
        }

        if (models.Count > 0 || enums.Count > 0)
        {
            string modelsCode = EmitModelsAndEnums(models.Values, enums.Values);
            File.WriteAllText(Path.Combine(outputDir, "Models.g.cs"), modelsCode, Encoding.UTF8);
        }

        File.WriteAllText(Path.Combine(outputDir, "nativeui.css"), cssBuilder.ToString(), Encoding.UTF8);
    }

    private static Dictionary<string, string> BuildTagMap(Compilation compilation)
    {
        Dictionary<string, string> map = new(StringComparer.Ordinal)
        {
            ["View"] = "nui-view",
            ["Text"] = "nui-text",
            ["Button"] = "button",
            ["Input"] = "input",
            ["StackPanel"] = "nui-stackpanel",
            ["Grid"] = "nui-grid",
            ["ScrollView"] = "nui-scrollview",
            ["Separator"] = "nui-separator",
            ["ItemsControl"] = "nui-itemscontrol",
            ["List"] = "nui-list",
            ["ContentControl"] = "nui-contentcontrol",
            ["CheckBox"] = "nui-checkbox",
            ["RadioButton"] = "nui-radiobutton",
            ["Switch"] = "nui-switch",
            ["Toggle"] = "nui-toggle",
            ["ProgressBar"] = "nui-progressbar",
            ["Image"] = "img",
            ["Viewport3D"] = "canvas",
            ["CanvasView"] = "canvas",
            ["Span"] = "span",
            ["Run"] = "span",
            ["LineBreak"] = "br",
            ["Hyperlink"] = "a"
        };

        foreach (IAssemblySymbol asm in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if (asm.Name != "NativeUI.Controls.Web")
            {
                continue;
            }

            CollectHtmlElements(asm.GlobalNamespace, map);
        }

        return map;
    }

    private static void CollectHtmlElements(INamespaceSymbol ns, Dictionary<string, string> map)
    {
        foreach (INamedTypeSymbol type in ns.GetTypeMembers())
        {
            foreach (AttributeData attr in type.GetAttributes())
            {
                if (attr.AttributeClass?.Name == "HtmlElementAttribute" &&
                    attr.ConstructorArguments.Length >= 2 &&
                    attr.ConstructorArguments[0].Value is INamedTypeSymbol elementType &&
                    attr.ConstructorArguments[1].Value is string tagName)
                {
                    map[elementType.Name] = tagName;
                }
            }
        }

        foreach (INamespaceSymbol child in ns.GetNamespaceMembers())
        {
            CollectHtmlElements(child, map);
        }
    }

    private static string? ExtractRouteTemplate(INamedTypeSymbol? classSymbol)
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

    private static string EmitViewClass(
        string fullClassName,
        string? routeTemplate,
        XElement root,
        INamedTypeSymbol? dataTypeSymbol,
        ViewBuildContext ctx)
    {
        int lastDot = fullClassName.LastIndexOf('.');
        string ns = lastDot > 0 ? fullClassName.Substring(0, lastDot) : "NativeUI.Views";
        string className = lastDot > 0 ? fullClassName.Substring(lastDot + 1) : fullClassName;

        Dictionary<string, string> viewProperties = new(StringComparer.Ordinal);
        StringBuilder renderBody = new();
        EmitElement(root, dataTypeSymbol, "this", isRoot: true, viewProperties, renderBody, ctx);

        StringBuilder sb = new();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.Append("namespace ").Append(ns).AppendLine(";");
        sb.AppendLine();
        sb.Append("public sealed class ").Append(className).AppendLine(" : global::NativeUI.Controls.View");
        sb.AppendLine("{");

        if (routeTemplate is not null)
        {
            sb.Append("    public const string RouteTemplate = ")
                .Append(SymbolDisplayFormatLiteral(routeTemplate))
                .AppendLine(";");
            sb.AppendLine();
        }

        foreach (KeyValuePair<string, string> prop in viewProperties)
        {
            sb.Append("    public ").Append(prop.Value).Append("? ").Append(prop.Key).AppendLine(" { get; set; }");
        }

        if (viewProperties.Count > 0)
        {
            sb.AppendLine();
        }

        sb.AppendLine("    public override void Render(global::System.IO.TextWriter writer)");
        sb.AppendLine("    {");
        sb.Append(renderBody);
        sb.AppendLine("    }");
        sb.AppendLine();

        sb.AppendLine("    public override void WriteState(global::System.Text.Json.Utf8JsonWriter writer)");
        sb.AppendLine("    {");
        sb.AppendLine("        writer.WriteStartObject();");
        foreach (KeyValuePair<string, string> prop in viewProperties)
        {
            sb.Append("        if (").Append(prop.Key).AppendLine(" is not null)");
            sb.AppendLine("        {");
            sb.Append("            global::NativeUI.Controls.ViewWriter.WriteJsonProperty(writer, ")
                .Append(SymbolDisplayFormatLiteral(prop.Key))
                .Append(", ")
                .Append(prop.Key)
                .AppendLine(");");
            sb.AppendLine("        }");
        }

        sb.AppendLine("        writer.WriteEndObject();");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void EmitElement(
        XElement element,
        INamedTypeSymbol? dataContextType,
        string scopeVar,
        bool isRoot,
        Dictionary<string, string> viewProperties,
        StringBuilder sb,
        ViewBuildContext ctx)
    {
        string localName = element.Name.LocalName;
        if (localName.Contains('.'))
        {
            return;
        }

        string tag = ResolveTag(localName, ctx);
        bool isVoid = tag is "input" or "img" or "br";

        sb.Append("        writer.Write(\"<").Append(tag).Append("\");").AppendLine();
        if (isRoot)
        {
            sb.AppendLine("        WriteRootAttributes(writer);");
        }

        string? boundTextExpr = null;
        string? literalText = null;
        string? itemsSourcePath = null;
        List<(string Name, string Value)> staticStyles = [];

        foreach (XAttribute attr in element.Attributes())
        {
            if (attr.IsNamespaceDeclaration || attr.Name.Namespace == XamlNs)
            {
                continue;
            }

            string attrName = attr.Name.LocalName;
            string rawVal = attr.Value;
            if (TryParseBinding(rawVal, out string? bindingPath))
            {
                string propExpr = ResolveBindingExpression(bindingPath!, dataContextType, scopeVar, viewProperties, ctx);
                if (attrName == "ItemsSource")
                {
                    itemsSourcePath = bindingPath;
                }
                else if (attrName is "Value" or "Text" && localName is "Text" or "Run" or "Button")
                {
                    boundTextExpr = propExpr;
                }
                else if (attrName == "Value" && localName == "Input")
                {
                    sb.Append("        if (").Append(propExpr).AppendLine(" is not null)");
                    sb.AppendLine("        {");
                    sb.Append("            global::NativeUI.Controls.ViewWriter.WriteAttribute(writer, \"value\", ")
                        .Append(propExpr)
                        .AppendLine(".ToString());");
                    sb.AppendLine("        }");
                }
                else if (attrName == "Class")
                {
                    sb.Append("        if (").Append(propExpr).AppendLine(" is not null)");
                    sb.AppendLine("        {");
                    sb.Append("            global::NativeUI.Controls.ViewWriter.WriteAttribute(writer, \"class\", ")
                        .Append(propExpr)
                        .AppendLine(".ToString());");
                    sb.AppendLine("        }");
                }

                continue;
            }

            switch (attrName)
            {
                case "Class":
                    WriteLiteralAttribute(sb, "class", rawVal);
                    break;
                case "Id":
                    WriteLiteralAttribute(sb, "id", rawVal);
                    break;
                case "Type" when localName == "Button":
                    WriteLiteralAttribute(sb, "type", rawVal.ToLowerInvariant());
                    break;
                case "Orientation" when localName is "StackPanel" or "Separator":
                    string orient = string.Equals(rawVal, "Horizontal", StringComparison.OrdinalIgnoreCase)
                        ? "horizontal"
                        : "vertical";
                    WriteLiteralAttribute(sb, "data-orientation", orient);
                    if (localName == "StackPanel")
                    {
                        staticStyles.Add(("flex-direction", orient == "horizontal" ? "row" : "column"));
                    }

                    break;
                case "Spacing" when localName == "StackPanel":
                    if (double.TryParse(rawVal, NumberStyles.Float, CultureInfo.InvariantCulture, out double spacing) && spacing > 0)
                    {
                        staticStyles.Add(("gap", spacing.ToString("R", CultureInfo.InvariantCulture) + "px"));
                    }

                    break;
                case "Width":
                    staticStyles.Add(("width", FormatDimension(rawVal)));
                    break;
                case "Height":
                    staticStyles.Add(("height", FormatDimension(rawVal)));
                    break;
                case "Padding":
                    staticStyles.Add(("padding", FormatThickness(rawVal)));
                    break;
                case "Margin":
                    staticStyles.Add(("margin", FormatThickness(rawVal)));
                    break;
                case "Placeholder" when localName == "Input":
                    WriteLiteralAttribute(sb, "placeholder", rawVal);
                    break;
                case "NavigateUri" when localName == "Hyperlink":
                    WriteLiteralAttribute(sb, "href", rawVal);
                    break;
                case "Value" when localName is "Text" or "Run":
                    literalText = rawVal;
                    break;
                case "Text" when localName == "Button":
                    literalText = rawVal;
                    break;
            }
        }

        if (localName == "Separator")
        {
            WriteLiteralAttribute(sb, "role", "separator");
        }
        else if (localName == "Button")
        {
            WriteLiteralAttribute(sb, "type", "button");
        }

        if (staticStyles.Count > 0)
        {
            StringBuilder styleBuf = new();
            foreach ((string k, string v) in staticStyles)
            {
                styleBuf.Append(k).Append(':').Append(v).Append(';');
            }

            WriteLiteralAttribute(sb, "style", styleBuf.ToString());
        }

        if (isVoid)
        {
            sb.AppendLine("        writer.Write(\" />\");");
            return;
        }

        sb.AppendLine("        writer.Write(\">\");");

        if (boundTextExpr is not null)
        {
            sb.Append("        if (").Append(boundTextExpr).AppendLine(" is not null)");
            sb.AppendLine("        {");
            sb.Append("            global::NativeUI.Controls.ViewWriter.EncodeText(writer, ").Append(boundTextExpr).AppendLine(".ToString());");
            sb.AppendLine("        }");
        }
        else if (literalText is not null)
        {
            string encoded = WebUtility.HtmlEncode(literalText);
            sb.Append("        writer.Write(").Append(SymbolDisplayFormatLiteral(encoded)).AppendLine(");");
        }

        if (itemsSourcePath is not null)
        {
            XElement? templateRoot = FindItemTemplateRoot(element);
            if (templateRoot is not null)
            {
                string itemsExpr = ResolveBindingExpression(itemsSourcePath, dataContextType, scopeVar, viewProperties, ctx);
                ITypeSymbol? itemType = ResolveCollectionElementType(itemsSourcePath, dataContextType, ctx);
                INamedTypeSymbol? itemNamedType = itemType as INamedTypeSymbol;
                string itemVar = "item_" + Math.Abs(itemsSourcePath.GetHashCode());
                sb.Append("        if (").Append(itemsExpr).AppendLine(" is not null)");
                sb.AppendLine("        {");
                sb.Append("            foreach (var ").Append(itemVar).Append(" in ").Append(itemsExpr).AppendLine(")");
                sb.AppendLine("            {");
                EmitElement(templateRoot, itemNamedType, itemVar, isRoot: false, viewProperties, sb, ctx);
                sb.AppendLine("            }");
                sb.AppendLine("        }");
            }
        }
        else
        {
            foreach (XNode node in element.Nodes())
            {
                if (node is XText xText && !string.IsNullOrWhiteSpace(xText.Value))
                {
                    string encoded = WebUtility.HtmlEncode(xText.Value);
                    sb.Append("        writer.Write(").Append(SymbolDisplayFormatLiteral(encoded)).AppendLine(");");
                }
                else if (node is XElement child)
                {
                    EmitElement(child, dataContextType, scopeVar, isRoot: false, viewProperties, sb, ctx);
                }
            }
        }

        sb.Append("        writer.Write(\"</").Append(tag).AppendLine(">\");");
    }

    private static string ResolveTag(string localName, ViewBuildContext ctx)
    {
        if (ctx.TagMap.TryGetValue(localName, out string? tag))
        {
            return tag;
        }

        return "nui-" + localName.ToLowerInvariant();
    }

    private static XElement? FindItemTemplateRoot(XElement itemsControl)
    {
        foreach (XElement child in itemsControl.Elements())
        {
            if (child.Name.LocalName.EndsWith(".ItemTemplate", StringComparison.Ordinal))
            {
                XElement? dataTemplate = child.Elements().FirstOrDefault(e => e.Name.LocalName == "DataTemplate");
                return dataTemplate?.Elements().FirstOrDefault();
            }
        }

        return null;
    }

    private static bool TryParseBinding(string value, out string? path)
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

    private static string ResolveBindingExpression(
        string path,
        INamedTypeSymbol? dataContextType,
        string scopeVar,
        Dictionary<string, string> viewProperties,
        ViewBuildContext ctx)
    {
        string[] segments = path.Split('.');
        ITypeSymbol? currentType = dataContextType;

        if (scopeVar == "this")
        {
            string rootProp = segments[0];
            ITypeSymbol? rootPropType = FindMemberType(currentType, rootProp);
            string mappedRootType = MapOrRegisterType(rootPropType, ctx);
            viewProperties[rootProp] = mappedRootType;

            if (segments.Length == 1)
            {
                return rootProp;
            }

            currentType = rootPropType;
            StringBuilder expr = new(rootProp);
            for (int i = 1; i < segments.Length; i++)
            {
                string seg = segments[i];
                ITypeSymbol? segType = FindMemberType(currentType, seg);
                RegisterModelProperty(currentType as INamedTypeSymbol, seg, segType, ctx);
                expr.Append("?.").Append(seg);
                currentType = segType;
            }

            return expr.ToString();
        }

        StringBuilder scopedExpr = new(scopeVar);
        for (int i = 0; i < segments.Length; i++)
        {
            string seg = segments[i];
            ITypeSymbol? segType = FindMemberType(currentType, seg);
            RegisterModelProperty(currentType as INamedTypeSymbol, seg, segType, ctx);
            scopedExpr.Append(i == 0 ? "." : "?.").Append(seg);
            currentType = segType;
        }

        return scopedExpr.ToString();
    }

    private static ITypeSymbol? ResolveCollectionElementType(string path, INamedTypeSymbol? dataContextType, ViewBuildContext ctx)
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

        if (current is IArrayTypeSymbol arr)
        {
            return arr.ElementType;
        }

        return null;
    }

    private static ITypeSymbol? FindMemberType(ITypeSymbol? type, string name)
    {
        if (type is null)
        {
            return null;
        }

        for (ITypeSymbol? cur = type; cur is not null; cur = cur.BaseType)
        {
            IPropertySymbol? prop = cur.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
            if (prop is not null)
            {
                return prop.Type;
            }
        }

        return null;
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

    private static string MapOrRegisterType(ITypeSymbol? type, ViewBuildContext ctx)
    {
        if (type is null)
        {
            return "string";
        }

        type = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        if (type is INamedTypeSymbol nullable && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            type = nullable.TypeArguments[0].WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_String: return "string";
            case SpecialType.System_Boolean: return "bool";
            case SpecialType.System_Int32: return "int";
            case SpecialType.System_Int64: return "long";
            case SpecialType.System_Double: return "double";
            case SpecialType.System_Single: return "float";
            case SpecialType.System_Decimal: return "decimal";
        }

        if (type.TypeKind == TypeKind.Enum && type is INamedTypeSymbol enumType)
        {
            string enumName = enumType.ToDisplayString();
            if (!ctx.Enums.ContainsKey(enumName))
            {
                List<string> members = enumType.GetMembers().OfType<IFieldSymbol>()
                    .Where(f => f.HasConstantValue)
                    .Select(f => f.Name)
                    .ToList();
                ctx.Enums[enumName] = new EnumSpec(enumName, members);
            }

            return "global::" + enumName;
        }

        if (type is INamedTypeSymbol named && named.IsGenericType && named.TypeArguments.Length == 1)
        {
            string itemType = MapOrRegisterType(named.TypeArguments[0], ctx);
            return $"global::System.Collections.Generic.List<{itemType}>";
        }

        if (type is INamedTypeSymbol modelType && !IsFrameworkOrCollectionType(modelType))
        {
            string fullName = modelType.ToDisplayString();
            if (!ctx.Models.ContainsKey(fullName))
            {
                ctx.Models[fullName] = new ModelSpec(fullName);
            }

            return "global::" + fullName;
        }

        return "string";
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

    private static void WriteLiteralAttribute(StringBuilder sb, string name, string value)
    {
        string encoded = WebUtility.HtmlEncode(value);
        string text = $" {name}=\\\"{encoded}\\\"";
        sb.Append("        writer.Write(\"").Append(text).AppendLine("\");");
    }

    private static string FormatDimension(string raw)
    {
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? v.ToString("R", CultureInfo.InvariantCulture) + "px"
            : raw;
    }

    private static string FormatThickness(string raw)
    {
        string[] parts = raw.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts.Select(FormatDimension));
    }

    private static string SymbolDisplayFormatLiteral(string value)
    {
        return "\"" + value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n") + "\"";
    }

    private static void WriteBaseViewAndWriter(string outputDir, bool implementsIPage)
    {
        string baseType = implementsIPage ? " : global::NativeUI.Controls.Web.Server.IPage" : string.Empty;
        string code = $$"""
// <auto-generated />
#nullable enable

using System.Globalization;
using System.IO;
using System.Net;
using System.Text.Json;

namespace NativeUI.Controls;

public abstract class View{{baseType}}
{
    public virtual string? Title { get; set; }
    public string? Class { get; set; }
    public double? Width { get; set; }
    public double? Height { get; set; }
    public string? Margin { get; set; }
    public bool? IsEnabled { get; set; }
    public bool? IsVisible { get; set; }

    public abstract void Render(TextWriter writer);

    public abstract void WriteState(Utf8JsonWriter writer);

    protected void WriteRootAttributes(TextWriter writer)
    {
        if (Class is not null)
        {
            ViewWriter.WriteAttribute(writer, "class", Class);
        }

        if (IsEnabled == false)
        {
            ViewWriter.WriteAttribute(writer, "aria-disabled", "true");
        }

        if (IsVisible == false)
        {
            ViewWriter.WriteAttribute(writer, "hidden", string.Empty);
        }

        if (Width is not null || Height is not null || Margin is not null)
        {
            writer.Write(" style=\"");
            if (Width is double w)
            {
                writer.Write("width:");
                writer.Write(w.ToString("R", CultureInfo.InvariantCulture));
                writer.Write("px;");
            }

            if (Height is double h)
            {
                writer.Write("height:");
                writer.Write(h.ToString("R", CultureInfo.InvariantCulture));
                writer.Write("px;");
            }

            if (Margin is not null)
            {
                writer.Write("margin:");
                writer.Write(WebUtility.HtmlEncode(Margin));
                writer.Write(';');
            }

            writer.Write('"');
        }
    }
}

internal static class ViewWriter
{
    public static void WriteAttribute(TextWriter writer, string name, string? value)
    {
        if (value is null)
        {
            return;
        }

        writer.Write(' ');
        writer.Write(name);
        writer.Write("=\"");
        writer.Write(WebUtility.HtmlEncode(value));
        writer.Write('"');
    }

    public static void EncodeText(TextWriter writer, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            writer.Write(WebUtility.HtmlEncode(value));
        }
    }

    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, object value)
    {
        string json = JsonSerializer.Serialize(value);
        writer.WritePropertyName(name);
        using JsonDocument doc = JsonDocument.Parse(json);
        doc.RootElement.WriteTo(writer);
    }
}
""";
        File.WriteAllText(Path.Combine(outputDir, "View.Base.g.cs"), code, Encoding.UTF8);
    }

    private static string EmitModelsAndEnums(IEnumerable<ModelSpec> models, IEnumerable<EnumSpec> enums)
    {
        StringBuilder sb = new();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();

        foreach (EnumSpec e in enums)
        {
            int dot = e.FullName.LastIndexOf('.');
            string ns = dot > 0 ? e.FullName.Substring(0, dot) : "NativeUI.Views";
            string name = dot > 0 ? e.FullName.Substring(dot + 1) : e.FullName;
            sb.Append("namespace ").Append(ns).AppendLine(";");
            sb.Append("public enum ").AppendLine(name);
            sb.AppendLine("{");
            foreach (string member in e.Members)
            {
                sb.Append("    ").Append(member).AppendLine(",");
            }

            sb.AppendLine("}");
            sb.AppendLine();
        }

        foreach (ModelSpec m in models)
        {
            int dot = m.FullName.LastIndexOf('.');
            string ns = dot > 0 ? m.FullName.Substring(0, dot) : "NativeUI.Views";
            string name = dot > 0 ? m.FullName.Substring(dot + 1) : m.FullName;
            sb.Append("namespace ").Append(ns).AppendLine(";");
            sb.Append("public sealed class ").AppendLine(name);
            sb.AppendLine("{");
            foreach (KeyValuePair<string, string> prop in m.Properties)
            {
                sb.Append("    public ").Append(prop.Value).Append("? ").Append(prop.Key).AppendLine(" { get; set; }");
            }

            sb.AppendLine("}");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private sealed class ViewBuildContext(
        Compilation compilation,
        Dictionary<string, string> tagMap,
        Dictionary<string, ModelSpec> models,
        Dictionary<string, EnumSpec> enums)
    {
        public Compilation Compilation { get; } = compilation;
        public Dictionary<string, string> TagMap { get; } = tagMap;
        public Dictionary<string, ModelSpec> Models { get; } = models;
        public Dictionary<string, EnumSpec> Enums { get; } = enums;
    }

    private sealed class ModelSpec(string fullName)
    {
        public string FullName { get; } = fullName;
        public Dictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);
    }

    private sealed record EnumSpec(string FullName, List<string> Members);
}
