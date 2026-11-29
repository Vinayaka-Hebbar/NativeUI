using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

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
        SyntaxTokenList modifiers = TokenList(
            Token(SyntaxKind.ProtectedKeyword),
            Token(spec.IsBaseElement ? SyntaxKind.VirtualKeyword : SyntaxKind.OverrideKeyword));

        MethodDeclarationSyntax applyDeclaredMarkup = MethodDeclaration(
                PredefinedType(Token(SyntaxKind.VoidKeyword)),
                Identifier("ApplyDeclaredMarkup"))
            .WithModifiers(modifiers)
            .WithBody(Block(BuildApplyDeclaredMarkupStatements(spec)))
            .WithLeadingTrivia(Comment("/// <summary>Applies declared HTML attributes and CSS properties to the DOM element.</summary>"));

        MethodDeclarationSyntax tryApplyDeclaredProperty = MethodDeclaration(
                PredefinedType(Token(SyntaxKind.BoolKeyword)),
                Identifier("TryApplyDeclaredProperty"))
            .WithModifiers(modifiers)
            .WithParameterList(ParameterList(SingletonSeparatedList(
                Parameter(Identifier("args"))
                    .WithType(ParseTypeName("global::NativeUI.Core.BindablePropertyChangedEventArgs")))))
            .WithBody(Block(BuildTryApplyDeclaredPropertyStatements(spec)))
            .WithLeadingTrivia(Comment("/// <summary>Applies a declared property change if handled by markup attributes.</summary>"));

        ClassDeclarationSyntax classDecl = ClassDeclaration(spec.ClassName)
            .WithModifiers(TokenList(Token(SyntaxKind.PartialKeyword)))
            .WithMembers(List<MemberDeclarationSyntax>([applyDeclaredMarkup, tryApplyDeclaredProperty]));

        FileScopedNamespaceDeclarationSyntax nsDecl = FileScopedNamespaceDeclaration(ParseName(spec.Namespace))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(classDecl));

        CompilationUnitSyntax unit = CompilationUnit()
            .WithMembers(SingletonList<MemberDeclarationSyntax>(nsDecl))
            .WithLeadingTrivia(
                Comment("// <auto-generated />"),
                Trivia(NullableDirectiveTrivia(Token(SyntaxKind.EnableKeyword), isActive: true)));

        return unit.NormalizeWhitespace().ToFullString();
    }

    private static List<StatementSyntax> BuildApplyDeclaredMarkupStatements(PeerSpec spec)
    {
        List<StatementSyntax> statements = [];
        if (!spec.IsBaseElement)
        {
            statements.Add(ExpressionStatement(
                InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        BaseExpression(),
                        IdentifierName("ApplyDeclaredMarkup")))));
        }

        if (spec.DefaultRole is not null)
        {
            statements.Add(BuildInvocationStatement("SetAttribute", StringLiteral("role"), StringLiteral(spec.DefaultRole)));
        }

        if (spec.Mappings.Count > 0)
        {
            statements.Add(BuildTypedSourceDeclaration(spec));
            foreach (ResolvedMapping mapping in spec.Mappings)
            {
                statements.Add(EmitSetterStatement(mapping));
            }
        }

        return statements;
    }

    private static List<StatementSyntax> BuildTryApplyDeclaredPropertyStatements(PeerSpec spec)
    {
        List<StatementSyntax> statements = [];
        if (!spec.IsBaseElement)
        {
            statements.Add(IfStatement(
                InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        BaseExpression(),
                        IdentifierName("TryApplyDeclaredProperty")),
                    ArgumentList(SingletonSeparatedList(Argument(IdentifierName("args"))))),
                Block(ReturnStatement(LiteralExpression(SyntaxKind.TrueLiteralExpression)))));
        }

        List<ResolvedMapping> bindableMappings = spec.Mappings.Where(m => m.BindableOwnerType is not null).ToList();
        statements.Add(LocalDeclarationStatement(
            VariableDeclaration(PredefinedType(Token(SyntaxKind.BoolKeyword)))
                .WithVariables(SingletonSeparatedList(
                    VariableDeclarator(Identifier("handled"))
                        .WithInitializer(EqualsValueClause(LiteralExpression(SyntaxKind.FalseLiteralExpression)))))));

        if (bindableMappings.Count > 0)
        {
            statements.Add(BuildTypedSourceDeclaration(spec));
            foreach (ResolvedMapping mapping in bindableMappings)
            {
                ExpressionSyntax propertyAccess = MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    ParseTypeName(mapping.BindableOwnerType!),
                    IdentifierName($"{mapping.Spec.PropertyName}Property"));

                ExpressionSyntax condition = InvocationExpression(
                    IdentifierName("ReferenceEquals"),
                    ArgumentList(SeparatedList<ArgumentSyntax>(
                    [
                        Argument(MemberAccessExpression(
                            SyntaxKind.SimpleMemberAccessExpression,
                            IdentifierName("args"),
                            IdentifierName("Property"))),
                        Argument(propertyAccess)
                    ])));

                StatementSyntax assignHandled = ExpressionStatement(
                    AssignmentExpression(
                        SyntaxKind.SimpleAssignmentExpression,
                        IdentifierName("handled"),
                        LiteralExpression(SyntaxKind.TrueLiteralExpression)));

                statements.Add(IfStatement(condition, Block(EmitSetterStatement(mapping), assignHandled)));
            }
        }

        statements.Add(ReturnStatement(IdentifierName("handled")));
        return statements;
    }

    private static LocalDeclarationStatementSyntax BuildTypedSourceDeclaration(PeerSpec spec)
    {
        TypeSyntax sourceType = ParseTypeName(spec.IsBaseElement ? "global::NativeUI.Controls.UIElement" : spec.ElementType);
        ExpressionSyntax initializerExpr = spec.IsBaseElement
            ? IdentifierName("Source")
            : CastExpression(sourceType, IdentifierName("Source"));

        return LocalDeclarationStatement(
            VariableDeclaration(sourceType)
                .WithVariables(SingletonSeparatedList(
                    VariableDeclarator(Identifier("typedSource"))
                        .WithInitializer(EqualsValueClause(initializerExpr)))));
    }

    private static StatementSyntax EmitSetterStatement(ResolvedMapping resolved)
    {
        MappingSpec m = resolved.Spec;
        MemberAccessExpressionSyntax propAccess = MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            IdentifierName("typedSource"),
            IdentifierName(m.PropertyName));

        ExpressionSyntax valueExpr;
        if (m.FormatterType is not null)
        {
            string formatter = m.FormatterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            valueExpr = InvocationExpression(
                MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    ParseTypeName(formatter),
                    IdentifierName("Format")),
                ArgumentList(SingletonSeparatedList(Argument(propAccess))));
        }
        else if (m.HasWhen && m.WhenValue is bool whenBool)
        {
            ExpressionSyntax condition = whenBool
                ? propAccess
                : PrefixUnaryExpression(SyntaxKind.LogicalNotExpression, propAccess);
            valueExpr = ParenthesizedExpression(ConditionalExpression(
                condition,
                StringLiteral(m.ValueOverride ?? string.Empty),
                LiteralExpression(SyntaxKind.NullLiteralExpression)));
        }
        else if (m.Unit is 1 or 2)
        {
            ExpressionSyntax toStringCall = InvocationExpression(
                MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    propAccess,
                    IdentifierName("ToString")),
                ArgumentList(SeparatedList<ArgumentSyntax>(
                [
                    Argument(StringLiteral("R")),
                    Argument(ParseExpression("global::System.Globalization.CultureInfo.InvariantCulture"))
                ])));
            valueExpr = BinaryExpression(
                SyntaxKind.AddExpression,
                toStringCall,
                StringLiteral(m.Unit == 1 ? "px" : "%"));
        }
        else if (resolved.PropertyType.SpecialType == SpecialType.System_String)
        {
            valueExpr = propAccess;
        }
        else
        {
            valueExpr = ConditionalAccessExpression(
                propAccess,
                InvocationExpression(MemberBindingExpression(IdentifierName("ToString"))));
        }

        string methodName = m.Kind == MappingKind.Attribute ? "SetAttribute" : "SetStyleProperty";
        return BuildInvocationStatement(methodName, StringLiteral(m.TargetName), valueExpr);
    }

    private static ExpressionStatementSyntax BuildInvocationStatement(string methodName, ExpressionSyntax arg1, ExpressionSyntax arg2)
    {
        return ExpressionStatement(
            InvocationExpression(
                IdentifierName(methodName),
                ArgumentList(SeparatedList<ArgumentSyntax>([Argument(arg1), Argument(arg2)]))));
    }

    private static LiteralExpressionSyntax StringLiteral(string value)
    {
        return LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(value));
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
