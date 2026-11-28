using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace NativeUI.Web.Compiler;

internal static class ServerViewEmitter
{
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";

    public static string EmitViewClass(
        string fullClassName,
        string? routeTemplate,
        bool implementsIRoutedPage,
        XElement root,
        INamedTypeSymbol? dataTypeSymbol,
        ViewBuildContext ctx)
    {
        (string ns, string className) = ServerViewMetadata.SplitFullName(fullClassName);

        Dictionary<string, TypeSpec> viewProperties = new(StringComparer.Ordinal);
        List<StatementSyntax> renderStatements = [];
        EmitElement(root, dataTypeSymbol, "this", isRoot: true, viewProperties, renderStatements, ctx);

        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System.IO",
            "System.Text.Json",
            "NativeUI.Controls"
        };

        if (routeTemplate is not null && implementsIRoutedPage)
        {
            usings.Add("NativeUI.Controls.Web.Server");
        }

        foreach (TypeSpec propType in viewProperties.Values)
        {
            propType.CollectNamespaces(usings);
        }

        List<MemberDeclarationSyntax> members = [];

        if (routeTemplate is not null)
        {
            members.Add(
                PropertyDeclaration(PredefinedType(Token(SyntaxKind.StringKeyword)), Identifier("RouteTemplate"))
                    .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword)))
                    .WithExpressionBody(ArrowExpressionClause(StringLiteral(routeTemplate)))
                    .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)));
        }

        foreach (KeyValuePair<string, TypeSpec> prop in viewProperties)
        {
            members.Add(BuildAutoProperty(prop.Key, prop.Value.ShortName));
        }

        members.Add(
            MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), Identifier("Render"))
                .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.OverrideKeyword)))
                .WithParameterList(ParameterList(SingletonSeparatedList(
                    Parameter(Identifier("writer")).WithType(IdentifierName("TextWriter")))))
                .WithBody(Block(renderStatements)));

        members.Add(BuildWriteStateMethod(viewProperties));

        List<BaseTypeSyntax> baseTypes = [SimpleBaseType(IdentifierName("View"))];
        if (routeTemplate is not null && implementsIRoutedPage)
        {
            baseTypes.Add(SimpleBaseType(IdentifierName("IRoutedPage")));
        }

        ClassDeclarationSyntax classDecl = ClassDeclaration(className)
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.SealedKeyword)))
            .WithBaseList(BaseList(SeparatedList(baseTypes)))
            .WithMembers(List(members));

        FileScopedNamespaceDeclarationSyntax nsDecl = FileScopedNamespaceDeclaration(ParseName(ns))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(classDecl));

        CompilationUnitSyntax unit = CompilationUnit()
            .WithUsings(List(BuildUsingDirectives(usings, ns)))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(nsDecl))
            .WithLeadingTrivia(GeneratedHeaderTrivia());

        return unit.NormalizeWhitespace().ToFullString();
    }

    public static void EmitModelsAndEnums(string outputDir, IEnumerable<ModelSpec> models, IEnumerable<EnumSpec> enums)
    {
        Dictionary<string, List<MemberDeclarationSyntax>> membersByNs = new(StringComparer.Ordinal);
        Dictionary<string, HashSet<string>> usingsByNs = new(StringComparer.Ordinal);

        foreach (EnumSpec e in enums)
        {
            (string ns, string name) = ServerViewMetadata.SplitFullName(e.FullName);
            GetOrCreateNamespaceBucket(membersByNs, usingsByNs, ns, out List<MemberDeclarationSyntax> list, out _);

            EnumDeclarationSyntax enumDecl = EnumDeclaration(name)
                .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword)))
                .WithMembers(SeparatedList(e.Members.Select(static m => EnumMemberDeclaration(m))));
            list.Add(enumDecl);
        }

        foreach (ModelSpec m in models)
        {
            (string ns, string name) = ServerViewMetadata.SplitFullName(m.FullName);
            GetOrCreateNamespaceBucket(membersByNs, usingsByNs, ns, out List<MemberDeclarationSyntax> list, out HashSet<string> usings);

            List<MemberDeclarationSyntax> props = [];
            foreach (KeyValuePair<string, TypeSpec> prop in m.Properties)
            {
                prop.Value.CollectNamespaces(usings);
                props.Add(BuildAutoProperty(prop.Key, prop.Value.ShortName));
            }

            list.Add(ClassDeclaration(name)
                .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.SealedKeyword)))
                .WithMembers(List(props)));
        }

        foreach (KeyValuePair<string, List<MemberDeclarationSyntax>> entry in membersByNs)
        {
            string ns = entry.Key;
            FileScopedNamespaceDeclarationSyntax nsDecl = FileScopedNamespaceDeclaration(ParseName(ns))
                .WithMembers(List(entry.Value));

            CompilationUnitSyntax unit = CompilationUnit()
                .WithUsings(List(BuildUsingDirectives(usingsByNs[ns], ns)))
                .WithMembers(SingletonList<MemberDeclarationSyntax>(nsDecl))
                .WithLeadingTrivia(GeneratedHeaderTrivia());

            string fileName = membersByNs.Count == 1 ? "Models.g.cs" : $"Models.{ns.Replace('.', '_')}.g.cs";
            File.WriteAllText(Path.Combine(outputDir, fileName), unit.NormalizeWhitespace().ToFullString(), Encoding.UTF8);
        }
    }

    public static void WriteBaseViewAndWriter(string outputDir, bool implementsIPage)
    {
        string serverUsing = implementsIPage ? "\nusing NativeUI.Controls.Web.Server;" : string.Empty;
        string baseType = implementsIPage ? " : IPage" : string.Empty;
        string code = $$"""
// <auto-generated />
#nullable enable

using System.Globalization;
using System.IO;
using System.Net;
using System.Text.Json;{{serverUsing}}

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

    private static void EmitElement(
        XElement element,
        INamedTypeSymbol? dataContextType,
        string scopeVar,
        bool isRoot,
        Dictionary<string, TypeSpec> viewProperties,
        List<StatementSyntax> statements,
        ViewBuildContext ctx)
    {
        string localName = element.Name.LocalName;
        if (localName.Contains('.'))
        {
            return;
        }

        ControlMarkupSpec markup = ServerViewMetadata.ResolveControlMarkup(localName, element, ctx);

        string tagName = markup.TagName;
        bool isVoid = markup.IsVoid;
        string? svgViewBox = null;
        string? svgInner = null;
        string? imgSrc = null;

        if (string.Equals(tagName, "img", StringComparison.Ordinal))
        {
            string? source = element.Attribute("Source")?.Value;
            if (TryLoadResourceSvg(source, ctx.SvgResources, ctx.ProjectDir, out svgViewBox, out svgInner))
            {
                tagName = "svg";
                isVoid = false;
            }
            else
            {
                imgSrc = ResolveImageSource(source, ctx.ProjectDir);
            }
        }

        statements.Add(WriterWriteStatement($"<{tagName}"));
        if (isRoot)
        {
            statements.Add(ExpressionStatement(InvocationExpression(
                IdentifierName("WriteRootAttributes"),
                ArgumentList(SingletonSeparatedList(Argument(IdentifierName("writer")))))));
            if (ctx.ViewScope is string viewScope)
            {
                statements.Add(WriteLiteralAttributeStatement("data-nui-view-scope", viewScope));
            }
        }

        if (svgInner is not null)
        {
            statements.Add(WriteLiteralAttributeStatement("role", "img"));
            if (svgViewBox is not null)
            {
                statements.Add(WriteLiteralAttributeStatement("viewBox", svgViewBox));
            }
        }
        else if (markup.Role is not null)
        {
            statements.Add(WriteLiteralAttributeStatement("role", markup.Role));
        }

        if (imgSrc is not null)
        {
            statements.Add(WriteLiteralAttributeStatement("src", imgSrc));
        }

        string? boundTextExpr = null;
        string? literalText = null;
        string? itemsSourcePath = null;
        string? staticClass = null;
        List<(string Name, string Value)> staticStyles = [];

        foreach (XAttribute attr in element.Attributes())
        {
            if (attr.IsNamespaceDeclaration || attr.Name.Namespace == XamlNs)
            {
                continue;
            }

            string attrName = attr.Name.LocalName;
            string rawVal = attr.Value;
            if (rawVal.Contains("Converter=", StringComparison.Ordinal))
            {
                ctx.Context.ReportDiagnostic(Diagnostic.Create(WebDiagnostics.NonPrerenderedContentRule, Location.None, localName));
                continue;
            }

            if (ServerViewMetadata.TryParseBinding(rawVal, out string? bindingPath))
            {
                string propExpr = ServerViewMetadata.ResolveBindingExpression(bindingPath!, dataContextType, scopeVar, viewProperties, ctx);
                if (string.Equals(attrName, markup.ItemsSourceProperty, StringComparison.Ordinal))
                {
                    itemsSourcePath = bindingPath;
                }
                else if (string.Equals(attrName, markup.ContentProperty, StringComparison.Ordinal))
                {
                    boundTextExpr = propExpr;
                }
                else if (markup.Attributes.TryGetValue(attrName, out HtmlAttributeSpec? htmlAttr) && htmlAttr.When is null)
                {
                    statements.Add(WriteBoundAttributeStatement(htmlAttr.AttributeName, propExpr));
                }

                continue;
            }

            if (string.Equals(attrName, markup.ContentProperty, StringComparison.Ordinal))
            {
                literalText = rawVal;
            }

            if (markup.Attributes.TryGetValue(attrName, out HtmlAttributeSpec? attrSpec) && attrSpec.When is null)
            {
                string? formatted = ServerViewMetadata.ApplyFormatter(attrSpec.FormatterName, rawVal, 0);
                if (formatted is not null)
                {
                    if (string.Equals(attrSpec.AttributeName, "class", StringComparison.Ordinal))
                    {
                        staticClass = staticClass is null ? formatted : $"{staticClass} {formatted}";
                    }
                    else if (svgInner is not null && string.Equals(attrSpec.AttributeName, "alt", StringComparison.Ordinal))
                    {
                        statements.Add(WriteLiteralAttributeStatement("aria-label", formatted));
                    }
                    else
                    {
                        statements.Add(WriteLiteralAttributeStatement(attrSpec.AttributeName, formatted));
                    }
                }
            }

            if (attrName is "Width" or "Height")
            {
                string? formatted = ServerViewMetadata.ApplyFormatter(null, rawVal, 1);
                if (formatted is not null)
                {
                    staticStyles.Add((attrName.ToLowerInvariant(), formatted));
                }
            }

            if (markup.CssProperties.TryGetValue(attrName, out CssPropertySpec? cssSpec))
            {
                string? formatted = ServerViewMetadata.ApplyFormatter(cssSpec.FormatterName, rawVal, cssSpec.Unit);
                if (formatted is not null)
                {
                    staticStyles.Add((cssSpec.CssName, formatted));
                }
            }
        }

        if (staticStyles.Count > 0)
        {
            string declarations = string.Join(
                "; ",
                staticStyles
                    .OrderBy(static s => s.Name, StringComparer.Ordinal)
                    .Select(static s => $"{s.Name}: {s.Value}")) + ";";
            string hashedClass = ComputeCssClassHash(declarations);
            ctx.GeneratedCssClasses[hashedClass] = declarations;
            staticClass = staticClass is null ? hashedClass : $"{staticClass} {hashedClass}";
        }

        if (staticClass is not null)
        {
            statements.Add(WriteLiteralAttributeStatement("class", staticClass));
        }

        if (isVoid)
        {
            statements.Add(WriterWriteStatement(" />"));
            return;
        }

        statements.Add(WriterWriteStatement(">"));
        if (svgInner is not null)
        {
            statements.Add(WriterWriteStatement(svgInner));
        }
        else
        {
            EmitElementContent(element, localName, markup, dataContextType, scopeVar, boundTextExpr, literalText, itemsSourcePath, viewProperties, statements, ctx);
        }

        statements.Add(WriterWriteStatement($"</{tagName}>"));
    }

    private static bool TryLoadResourceSvg(
        string? source,
        IReadOnlyDictionary<string, string> svgResources,
        string? projectDir,
        out string? viewBox,
        out string? innerSvg)
    {
        viewBox = null;
        innerSvg = null;
        if (string.IsNullOrWhiteSpace(source))
        {
            return false;
        }

        string? svgText = null;
        if (!svgResources.TryGetValue(source!, out svgText))
        {
            string? filePath = ResolveResourceFilePath(source, projectDir);
            if (filePath is null || !filePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            svgText = File.ReadAllText(filePath);
        }

        try
        {
            XDocument doc = XDocument.Parse(svgText);
            XElement? root = doc.Root;
            if (root is null || !string.Equals(root.Name.LocalName, "svg", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            viewBox = root.Attribute("viewBox")?.Value;
            innerSvg = string.Concat(root.Nodes().Select(static node => node.ToString(SaveOptions.DisableFormatting)));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? ResolveImageSource(string? source, string? projectDir)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return null;
        }

        if (!source.StartsWith("resource://", StringComparison.OrdinalIgnoreCase))
        {
            return source;
        }

        string? filePath = ResolveResourceFilePath(source, projectDir);
        if (filePath is null)
        {
            return null;
        }

        string? mime = Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => null
        };
        if (mime is null)
        {
            return null;
        }

        byte[] bytes = File.ReadAllBytes(filePath);
        return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
    }

    private static string? ResolveResourceFilePath(string? source, string? projectDir)
    {
        if (string.IsNullOrWhiteSpace(source) ||
            string.IsNullOrWhiteSpace(projectDir) ||
            !source.StartsWith("resource://", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string rest = source.Substring("resource://".Length);
        int slash = rest.IndexOf('/');
        if (slash < 0 || slash + 1 >= rest.Length)
        {
            return null;
        }

        string relPath = rest.Substring(slash + 1).Replace('/', Path.DirectorySeparatorChar);
        string fullPath = Path.GetFullPath(Path.Combine(projectDir, relPath));
        return File.Exists(fullPath) ? fullPath : null;
    }

    private static void EmitElementContent(
        XElement element,
        string localName,
        ControlMarkupSpec markup,
        INamedTypeSymbol? dataContextType,
        string scopeVar,
        string? boundTextExpr,
        string? literalText,
        string? itemsSourcePath,
        Dictionary<string, TypeSpec> viewProperties,
        List<StatementSyntax> statements,
        ViewBuildContext ctx)
    {
        if (boundTextExpr is not null)
        {
            ExpressionSyntax exprSyntax = ParseExpression(boundTextExpr);
            statements.Add(
                IfStatement(
                    IsPatternExpression(exprSyntax, UnaryPattern(ConstantPattern(LiteralExpression(SyntaxKind.NullLiteralExpression)))),
                    Block(ExpressionStatement(InvocationExpression(
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("ViewWriter"), IdentifierName("EncodeText")),
                        ArgumentList(SeparatedList([
                            Argument(IdentifierName("writer")),
                            Argument(InvocationExpression(
                                MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, exprSyntax, IdentifierName("ToString"))))
                        ])))))));
        }
        else if (literalText is not null)
        {
            statements.Add(WriterWriteStatement(WebUtility.HtmlEncode(literalText)));
        }

        StatementSyntax? itemsBlock = null;
        if (itemsSourcePath is not null && markup.ItemTemplateProperty is not null)
        {
            XElement? templateRoot = ServerViewMetadata.FindItemTemplateRoot(element, localName, markup.ItemTemplateProperty);
            if (templateRoot is not null)
            {
                string itemsExpr = ServerViewMetadata.ResolveBindingExpression(itemsSourcePath, dataContextType, scopeVar, viewProperties, ctx);
                ITypeSymbol? itemType = ServerViewMetadata.ResolveCollectionElementType(itemsSourcePath, dataContextType);
                INamedTypeSymbol? itemNamedType = itemType as INamedTypeSymbol;
                TypeSpec itemTypeSpec = ServerViewMetadata.MapOrRegisterType(itemType, ctx);
                string itemVar = "item_" + Math.Abs(itemsSourcePath.GetHashCode());

                List<StatementSyntax> loopStatements = [];
                if (markup.ItemContainerTag is not null)
                {
                    loopStatements.Add(WriterWriteStatement($"<{markup.ItemContainerTag}"));
                    if (markup.ItemContainerPart is not null)
                    {
                        loopStatements.Add(WriteLiteralAttributeStatement("data-nui-part", markup.ItemContainerPart));
                    }

                    if (markup.ItemContainerRole is not null)
                    {
                        loopStatements.Add(WriteLiteralAttributeStatement("role", markup.ItemContainerRole));
                    }

                    loopStatements.Add(WriterWriteStatement(">"));
                }

                EmitElement(templateRoot, itemNamedType, itemVar, isRoot: false, viewProperties, loopStatements, ctx);

                if (markup.ItemContainerTag is not null)
                {
                    loopStatements.Add(WriterWriteStatement($"</{markup.ItemContainerTag}>"));
                }

                List<StatementSyntax> loadingStatements = [];
                if (markup.LoadingTemplateProperty is not null)
                {
                    XElement? loadingRoot = ServerViewMetadata.FindItemTemplateRoot(element, localName, markup.LoadingTemplateProperty);
                    if (loadingRoot is not null)
                    {
                        EmitElement(loadingRoot, dataContextType, scopeVar, isRoot: false, viewProperties, loadingStatements, ctx);
                    }
                }

                ExpressionSyntax itemsExprSyntax = ParseExpression(itemsExpr);
                StatementSyntax forEach = ForEachStatement(
                    ParseTypeName(itemTypeSpec.ShortName),
                    Identifier(itemVar),
                    itemsExprSyntax,
                    Block(loopStatements));
                itemsBlock = loadingStatements.Count > 0
                    ? IfStatement(
                        IsPatternExpression(itemsExprSyntax, UnaryPattern(ConstantPattern(LiteralExpression(SyntaxKind.NullLiteralExpression)))),
                        Block(forEach),
                        ElseClause(Block(loadingStatements)))
                    : IfStatement(
                        IsPatternExpression(itemsExprSyntax, UnaryPattern(ConstantPattern(LiteralExpression(SyntaxKind.NullLiteralExpression)))),
                        Block(forEach));
            }
        }

        foreach (XNode node in element.Nodes())
        {
            if (node is XText xText && !string.IsNullOrWhiteSpace(xText.Value))
            {
                statements.Add(WriterWriteStatement(WebUtility.HtmlEncode(xText.Value)));
            }
            else if (node is XElement child)
            {
                string childName = child.Name.LocalName;
                if (childName.StartsWith($"{localName}.", StringComparison.Ordinal))
                {
                    string propName = childName.Substring(localName.Length + 1);
                    if (string.Equals(propName, markup.ItemTemplateProperty, StringComparison.Ordinal))
                    {
                        if (itemsBlock is not null)
                        {
                            statements.Add(itemsBlock);
                            itemsBlock = null;
                        }

                        continue;
                    }

                    if (string.Equals(propName, markup.LoadingTemplateProperty ?? "LoadingTemplate", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (XElement propChild in child.Elements())
                    {
                        EmitElement(propChild, dataContextType, scopeVar, isRoot: false, viewProperties, statements, ctx);
                    }

                    continue;
                }

                EmitElement(child, dataContextType, scopeVar, isRoot: false, viewProperties, statements, ctx);
            }
        }

        if (itemsBlock is not null)
        {
            statements.Add(itemsBlock);
        }
        else
        {
            string loadingPropName = markup.LoadingTemplateProperty ?? "LoadingTemplate";
            XElement? loadingRoot = ServerViewMetadata.FindItemTemplateRoot(element, localName, loadingPropName);
            if (loadingRoot is not null)
            {
                List<StatementSyntax> loadingStatements = [];
                EmitElement(loadingRoot, dataContextType, scopeVar, isRoot: false, viewProperties, loadingStatements, ctx);
                string? contentBinding = element.Attribute("Content")?.Value;
                if (contentBinding is not null && ServerViewMetadata.TryParseBinding(contentBinding, out string? contentPath))
                {
                    string contentExpr = ServerViewMetadata.ResolveBindingExpression(contentPath!, dataContextType, scopeVar, viewProperties, ctx);
                    statements.Add(IfStatement(
                        IsPatternExpression(ParseExpression(contentExpr), ConstantPattern(LiteralExpression(SyntaxKind.NullLiteralExpression))),
                        Block(loadingStatements)));
                }
                else
                {
                    statements.AddRange(loadingStatements);
                }
            }
        }
    }

    private static MethodDeclarationSyntax BuildWriteStateMethod(Dictionary<string, TypeSpec> viewProperties)
    {
        List<StatementSyntax> statements =
        [
            ExpressionStatement(InvocationExpression(
                MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("writer"), IdentifierName("WriteStartObject"))))
        ];

        foreach (KeyValuePair<string, TypeSpec> prop in viewProperties)
        {
            statements.Add(
                IfStatement(
                    IsPatternExpression(IdentifierName(prop.Key), UnaryPattern(ConstantPattern(LiteralExpression(SyntaxKind.NullLiteralExpression)))),
                    Block(ExpressionStatement(InvocationExpression(
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("ViewWriter"), IdentifierName("WriteJsonProperty")),
                        ArgumentList(SeparatedList([
                            Argument(IdentifierName("writer")),
                            Argument(StringLiteral(prop.Key)),
                            Argument(IdentifierName(prop.Key))
                        ])))))));
        }

        statements.Add(
            ExpressionStatement(InvocationExpression(
                MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("writer"), IdentifierName("WriteEndObject")))));

        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), Identifier("WriteState"))
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.OverrideKeyword)))
            .WithParameterList(ParameterList(SingletonSeparatedList(
                Parameter(Identifier("writer")).WithType(IdentifierName("Utf8JsonWriter")))))
            .WithBody(Block(statements));
    }

    private static PropertyDeclarationSyntax BuildAutoProperty(string name, string shortTypeName)
    {
        return PropertyDeclaration(NullableType(ParseTypeName(shortTypeName)), Identifier(name))
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword)))
            .WithAccessorList(AccessorList(List([
                AccessorDeclaration(SyntaxKind.GetAccessorDeclaration).WithSemicolonToken(Token(SyntaxKind.SemicolonToken)),
                AccessorDeclaration(SyntaxKind.SetAccessorDeclaration).WithSemicolonToken(Token(SyntaxKind.SemicolonToken))
            ])));
    }

    private static StatementSyntax WriterWriteStatement(string text)
    {
        return ExpressionStatement(InvocationExpression(
            MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("writer"), IdentifierName("Write")),
            ArgumentList(SingletonSeparatedList(Argument(StringLiteral(text))))));
    }

    private static StatementSyntax WriteLiteralAttributeStatement(string name, string value)
    {
        return WriterWriteStatement($" {name}=\"{WebUtility.HtmlEncode(value)}\"");
    }

    private static StatementSyntax WriteBoundAttributeStatement(string attributeName, string expr)
    {
        ExpressionSyntax exprSyntax = ParseExpression(expr);
        return IfStatement(
            IsPatternExpression(exprSyntax, UnaryPattern(ConstantPattern(LiteralExpression(SyntaxKind.NullLiteralExpression)))),
            Block(ExpressionStatement(InvocationExpression(
                MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("ViewWriter"), IdentifierName("WriteAttribute")),
                ArgumentList(SeparatedList([
                    Argument(IdentifierName("writer")),
                    Argument(StringLiteral(attributeName)),
                    Argument(InvocationExpression(
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, exprSyntax, IdentifierName("ToString"))))
                ]))))));
    }

    private static string ComputeCssClassHash(string declarations)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(declarations));
        return $"nui-{hash[0]:x2}{hash[1]:x2}{hash[2]:x2}";
    }

    private static LiteralExpressionSyntax StringLiteral(string value)
    {
        return LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(value));
    }

    private static SyntaxTriviaList GeneratedHeaderTrivia()
    {
        return TriviaList(
            Comment("// <auto-generated />"),
            Trivia(NullableDirectiveTrivia(Token(SyntaxKind.EnableKeyword), true)));
    }

    private static IEnumerable<UsingDirectiveSyntax> BuildUsingDirectives(IEnumerable<string> namespaces, string currentNamespace)
    {
        return namespaces
            .Where(ns => !string.IsNullOrEmpty(ns) && !string.Equals(ns, currentNamespace, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static ns => ns, StringComparer.Ordinal)
            .Select(static ns => UsingDirective(ParseName(ns)));
    }

    private static void GetOrCreateNamespaceBucket(
        Dictionary<string, List<MemberDeclarationSyntax>> membersByNs,
        Dictionary<string, HashSet<string>> usingsByNs,
        string ns,
        out List<MemberDeclarationSyntax> list,
        out HashSet<string> usings)
    {
        if (!membersByNs.TryGetValue(ns, out list!))
        {
            list = [];
            membersByNs[ns] = list;
            usingsByNs[ns] = new HashSet<string>(StringComparer.Ordinal);
        }

        usings = usingsByNs[ns];
    }
}
