using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace NativeUI.Xaml.Compiler;

/// <summary>
/// Generates zero-reflection <c>IHydratable</c> implementations for XAML views with
/// <c>x:Class</c> and <c>x:DataType</c>.
/// </summary>
[Generator]
public sealed class HydrationGenerator : IIncrementalGenerator
{
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<ImmutableArray<AdditionalText>> xamlFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .Collect();

        var combined = xamlFiles.Combine(context.CompilationProvider);

        context.RegisterSourceOutput(combined, static (spc, data) =>
        {
            Compilation compilation = data.Right;
            if (compilation.GetTypeByMetadataName("NativeUI.Core.IHydratable") is null)
            {
                return;
            }

            foreach (AdditionalText file in data.Left)
            {
                string? text = file.GetText()?.ToString();
                if (string.IsNullOrWhiteSpace(text))
                {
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
                string? xClass = root?.Attribute(XamlNs + "Class")?.Value;
                string? xDataType = root?.Attribute(XamlNs + "DataType")?.Value;
                if (root is null || string.IsNullOrWhiteSpace(xClass) || string.IsNullOrWhiteSpace(xDataType))
                {
                    continue;
                }

                INamedTypeSymbol? classSymbol = compilation.GetTypeByMetadataName(xClass!);
                INamedTypeSymbol? dataTypeSymbol = compilation.GetTypeByMetadataName(xDataType!);
                if (classSymbol is null || dataTypeSymbol is null)
                {
                    continue;
                }

                string code = EmitHydrationPartial(xClass!, dataTypeSymbol, root);
                spc.AddSource(xClass!.Replace('.', '_') + ".Hydration.g.cs", code);
            }
        });
    }

    private static string EmitHydrationPartial(string fullClassName, INamedTypeSymbol dataType, XElement root)
    {
        int lastDot = fullClassName.LastIndexOf('.');
        string ns = lastDot > 0 ? fullClassName.Substring(0, lastDot) : "NativeUI.Views";
        string className = lastDot > 0 ? fullClassName.Substring(lastDot + 1) : fullClassName;

        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Globalization",
            "System.Text.Json",
            "NativeUI.Core"
        };

        string? dataNs = dataType.ContainingNamespace?.ToDisplayString();
        if (!string.IsNullOrEmpty(dataNs))
        {
            usings.Add(dataNs!);
        }

        List<StatementSyntax> body =
        [
            IfStatement(
                PrefixUnaryExpression(
                    SyntaxKind.LogicalNotExpression,
                    ParenthesizedExpression(IsPatternExpression(
                        IdentifierName("DataContext"),
                        DeclarationPattern(IdentifierName(dataType.Name), SingleVariableDesignation(Identifier("vm")))))),
                Block(ReturnStatement()))
        ];

        HashSet<string> rootProps = CollectRootBindingProperties(root);
        List<StatementSyntax> jsonStatements = [];
        List<StatementSyntax> routeStatements = [];

        foreach (string propName in rootProps)
        {
            IPropertySymbol? prop = FindWritableProperty(dataType, propName);
            if (prop is null)
            {
                continue;
            }

            if (TryBuildJsonAssignment(IdentifierName("state"), IdentifierName("vm"), prop, usings, out StatementSyntax? jsonStmt))
            {
                jsonStatements.Add(jsonStmt!);
            }

            if (TryBuildRouteAssignment(IdentifierName("vm"), prop, out StatementSyntax? routeStmt))
            {
                routeStatements.Add(routeStmt!);
            }
        }

        if (jsonStatements.Count > 0)
        {
            body.Add(IfStatement(
                BinaryExpression(
                    SyntaxKind.EqualsExpression,
                    MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("state"), IdentifierName("ValueKind")),
                    MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("JsonValueKind"), IdentifierName("Object"))),
                Block(jsonStatements)));
        }

        if (routeStatements.Count > 0)
        {
            body.Add(IfStatement(
                IsPatternExpression(IdentifierName("routeValues"), UnaryPattern(ConstantPattern(LiteralExpression(SyntaxKind.NullLiteralExpression)))),
                Block(routeStatements)));
        }

        MethodDeclarationSyntax method = MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), Identifier("ApplyHydrationState"))
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword)))
            .WithParameterList(ParameterList(SeparatedList([
                Parameter(Identifier("state")).WithType(IdentifierName("JsonElement")),
                Parameter(Identifier("routeValues")).WithType(NullableType(ParseTypeName("IReadOnlyDictionary<string, string>")))
            ])))
            .WithBody(Block(body));

        ClassDeclarationSyntax classDecl = ClassDeclaration(className)
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.PartialKeyword)))
            .WithBaseList(BaseList(SingletonSeparatedList<BaseTypeSyntax>(SimpleBaseType(IdentifierName("IHydratable")))))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(method));

        FileScopedNamespaceDeclarationSyntax nsDecl = FileScopedNamespaceDeclaration(ParseName(ns))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(classDecl));

        SyntaxTriviaList trivia = TriviaList(
            Comment("// <auto-generated />"),
            Trivia(NullableDirectiveTrivia(Token(SyntaxKind.EnableKeyword), true)),
            Trivia(PragmaWarningDirectiveTrivia(
                Token(SyntaxKind.DisableKeyword),
                SeparatedList<ExpressionSyntax>([IdentifierName("CS1591")]),
                true)));

        CompilationUnitSyntax unit = CompilationUnit()
            .WithUsings(List(usings
                .Where(u => !string.Equals(u, ns, StringComparison.Ordinal))
                .OrderBy(static u => u, StringComparer.Ordinal)
                .Select(static u => UsingDirective(ParseName(u)))))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(nsDecl))
            .WithLeadingTrivia(trivia);

        return unit.NormalizeWhitespace().ToFullString();
    }

    private static bool TryBuildJsonAssignment(
        ExpressionSyntax jsonObj,
        ExpressionSyntax targetExpr,
        IPropertySymbol prop,
        HashSet<string> usings,
        out StatementSyntax? statement)
    {
        statement = null;
        string elVar = "el_" + prop.Name;
        ITypeSymbol propType = UnwrapNullable(prop.Type);

        if (propType.SpecialType == SpecialType.System_String)
        {
            statement = WrapTryGetProperty(jsonObj, prop.Name, elVar,
                IfStatement(
                    BinaryExpression(
                        SyntaxKind.EqualsExpression,
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(elVar), IdentifierName("ValueKind")),
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("JsonValueKind"), IdentifierName("String"))),
                    Block(AssignProperty(targetExpr, prop.Name,
                        BinaryExpression(
                            SyntaxKind.CoalesceExpression,
                            InvocationExpression(MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(elVar), IdentifierName("GetString"))),
                            MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, PredefinedType(Token(SyntaxKind.StringKeyword)), IdentifierName("Empty")))))));
            return true;
        }

        if (propType.SpecialType == SpecialType.System_Boolean)
        {
            statement = WrapTryGetProperty(jsonObj, prop.Name, elVar,
                IfStatement(
                    BinaryExpression(
                        SyntaxKind.LogicalOrExpression,
                        BinaryExpression(
                            SyntaxKind.EqualsExpression,
                            MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(elVar), IdentifierName("ValueKind")),
                            MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("JsonValueKind"), IdentifierName("True"))),
                        BinaryExpression(
                            SyntaxKind.EqualsExpression,
                            MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(elVar), IdentifierName("ValueKind")),
                            MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("JsonValueKind"), IdentifierName("False")))),
                    Block(AssignProperty(targetExpr, prop.Name,
                        InvocationExpression(MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(elVar), IdentifierName("GetBoolean")))))));
            return true;
        }

        string? tryMethod = propType.SpecialType switch
        {
            SpecialType.System_Int32 => "TryGetInt32",
            SpecialType.System_Int64 => "TryGetInt64",
            SpecialType.System_Double => "TryGetDouble",
            SpecialType.System_Single => "TryGetSingle",
            SpecialType.System_Decimal => "TryGetDecimal",
            _ => null
        };

        if (tryMethod is not null)
        {
            string valVar = "val_" + prop.Name;
            statement = WrapTryGetProperty(jsonObj, prop.Name, elVar,
                IfStatement(
                    InvocationExpression(
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(elVar), IdentifierName(tryMethod)),
                        ArgumentList(SingletonSeparatedList(Argument(
                            DeclarationExpression(ParseTypeName(propType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)),
                                SingleVariableDesignation(Identifier(valVar))))
                                .WithRefOrOutKeyword(Token(SyntaxKind.OutKeyword))))),
                    Block(AssignProperty(targetExpr, prop.Name, IdentifierName(valVar)))));
            return true;
        }

        if (propType is INamedTypeSymbol named &&
            named.IsGenericType &&
            named.TypeArguments.Length == 1 &&
            named.TypeArguments[0] is INamedTypeSymbol itemType &&
            itemType.TypeKind == TypeKind.Class &&
            itemType.Constructors.Any(static c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public))
        {
            string? itemNs = itemType.ContainingNamespace?.ToDisplayString();
            if (!string.IsNullOrEmpty(itemNs))
            {
                usings.Add(itemNs!);
            }

            string itemVar = "item_" + prop.Name;
            string itemElVar = "itemEl_" + prop.Name;
            string listVar = "list_" + prop.Name;

            List<StatementSyntax> loopBody =
            [
                IfStatement(
                    BinaryExpression(
                        SyntaxKind.NotEqualsExpression,
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(itemElVar), IdentifierName("ValueKind")),
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("JsonValueKind"), IdentifierName("Object"))),
                    Block(ContinueStatement())),
                LocalDeclarationStatement(VariableDeclaration(IdentifierName(itemType.Name))
                    .WithVariables(SingletonSeparatedList(VariableDeclarator(Identifier(itemVar))
                        .WithInitializer(EqualsValueClause(ImplicitObjectCreationExpression())))))
            ];

            foreach (IPropertySymbol itemProp in GetWritableProperties(itemType))
            {
                if (TryBuildJsonAssignment(IdentifierName(itemElVar), IdentifierName(itemVar), itemProp, usings, out StatementSyntax? itemPropStmt))
                {
                    loopBody.Add(itemPropStmt!);
                }
            }

            loopBody.Add(ExpressionStatement(InvocationExpression(
                MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(listVar), IdentifierName("Add")),
                ArgumentList(SingletonSeparatedList(Argument(IdentifierName(itemVar)))))));

            BlockSyntax arrayBlock = Block(
                LocalDeclarationStatement(VariableDeclaration(ParseTypeName($"List<{itemType.Name}>"))
                    .WithVariables(SingletonSeparatedList(VariableDeclarator(Identifier(listVar))
                        .WithInitializer(EqualsValueClause(CollectionExpression()))))),
                ForEachStatement(
                    IdentifierName("JsonElement"),
                    Identifier(itemElVar),
                    InvocationExpression(MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(elVar), IdentifierName("EnumerateArray"))),
                    Block(loopBody)),
                AssignProperty(targetExpr, prop.Name, IdentifierName(listVar)));

            statement = WrapTryGetProperty(jsonObj, prop.Name, elVar,
                IfStatement(
                    BinaryExpression(
                        SyntaxKind.EqualsExpression,
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName(elVar), IdentifierName("ValueKind")),
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("JsonValueKind"), IdentifierName("Array"))),
                    arrayBlock));
            return true;
        }

        return false;
    }

    private static bool TryBuildRouteAssignment(ExpressionSyntax targetExpr, IPropertySymbol prop, out StatementSyntax? statement)
    {
        statement = null;
        ITypeSymbol propType = UnwrapNullable(prop.Type);
        if (propType.SpecialType != SpecialType.System_String)
        {
            return false;
        }

        string routeVar = "route_" + prop.Name;
        statement = IfStatement(
            InvocationExpression(
                MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("routeValues"), IdentifierName("TryGetValue")),
                ArgumentList(SeparatedList([
                    Argument(StringLiteral(prop.Name)),
                    Argument(DeclarationExpression(
                            NullableType(PredefinedType(Token(SyntaxKind.StringKeyword))),
                            SingleVariableDesignation(Identifier(routeVar))))
                        .WithRefOrOutKeyword(Token(SyntaxKind.OutKeyword))
                ]))),
            Block(AssignProperty(targetExpr, prop.Name, IdentifierName(routeVar))));
        return true;
    }

    private static StatementSyntax WrapTryGetProperty(ExpressionSyntax jsonObj, string propName, string elVar, StatementSyntax inner)
    {
        return IfStatement(
            InvocationExpression(
                MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, jsonObj, IdentifierName("TryGetProperty")),
                ArgumentList(SeparatedList([
                    Argument(StringLiteral(propName)),
                    Argument(DeclarationExpression(
                            IdentifierName("JsonElement"),
                            SingleVariableDesignation(Identifier(elVar))))
                        .WithRefOrOutKeyword(Token(SyntaxKind.OutKeyword))
                ]))),
            Block(inner));
    }

    private static StatementSyntax AssignProperty(ExpressionSyntax targetExpr, string propName, ExpressionSyntax valueExpr)
    {
        return ExpressionStatement(AssignmentExpression(
            SyntaxKind.SimpleAssignmentExpression,
            MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, targetExpr, IdentifierName(propName)),
            valueExpr));
    }

    private static HashSet<string> CollectRootBindingProperties(XElement root)
    {
        HashSet<string> props = new(StringComparer.Ordinal);
        foreach (XElement el in root.DescendantsAndSelf())
        {
            foreach (XAttribute attr in el.Attributes())
            {
                string val = attr.Value.Trim();
                if (!val.StartsWith("{Binding", StringComparison.Ordinal) || !val.EndsWith("}", StringComparison.Ordinal))
                {
                    continue;
                }

                string inner = val.Substring(8, val.Length - 9).Trim();
                int comma = inner.IndexOf(',');
                string first = (comma >= 0 ? inner.Substring(0, comma) : inner).Trim();
                if (first.StartsWith("Path=", StringComparison.Ordinal))
                {
                    first = first.Substring(5).Trim();
                }

                if (first.Length == 0 || first.Contains('='))
                {
                    continue;
                }

                int dot = first.IndexOf('.');
                string rootProp = dot > 0 ? first.Substring(0, dot) : first;
                props.Add(rootProp);
            }
        }

        return props;
    }

    private static IPropertySymbol? FindWritableProperty(INamedTypeSymbol type, string name)
    {
        for (INamedTypeSymbol? cur = type; cur is not null; cur = cur.BaseType)
        {
            IPropertySymbol? prop = cur.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
            if (prop is not null && prop.SetMethod is not null && prop.SetMethod.DeclaredAccessibility == Accessibility.Public)
            {
                return prop;
            }
        }

        return null;
    }

    private static IEnumerable<IPropertySymbol> GetWritableProperties(INamedTypeSymbol type)
    {
        return type.GetMembers()
            .OfType<IPropertySymbol>()
            .Where(static p => p.SetMethod is not null && p.SetMethod.DeclaredAccessibility == Accessibility.Public);
    }

    private static ITypeSymbol UnwrapNullable(ITypeSymbol type)
    {
        type = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        if (type is INamedTypeSymbol nullable && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return nullable.TypeArguments[0].WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        }

        return type;
    }

    private static LiteralExpressionSyntax StringLiteral(string value)
    {
        return LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(value));
    }
}
