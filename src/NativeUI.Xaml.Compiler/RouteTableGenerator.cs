using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace NativeUI.Xaml.Compiler;

/// <summary>
/// Generates a compile-time route table for views decorated with <c>NativeUI.Controls.RouteAttribute</c>.
/// </summary>
[Generator]
public sealed class RouteTableGenerator : IIncrementalGenerator
{
    private const string RouteAttributeName = "NativeUI.Controls.RouteAttribute";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<RouteEntry?> entries = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => node is ClassDeclarationSyntax c && c.AttributeLists.Count > 0,
                transform: static (ctx, _) => ExtractRoute(ctx))
            .Where(static entry => entry is not null);

        IncrementalValueProvider<ImmutableArray<RouteEntry?>> collected = entries.Collect();

        context.RegisterSourceOutput(collected, static (spc, routes) =>
        {
            List<RouteEntry> list = routes.Where(static r => r is not null).Select(static r => r!).ToList();
            if (list.Count == 0)
            {
                return;
            }

            spc.AddSource("NativeUIRoutes.g.cs", GenerateRouteTable(list));
        });
    }

    private static RouteEntry? ExtractRoute(GeneratorSyntaxContext context)
    {
        if (context.SemanticModel.GetDeclaredSymbol(context.Node) is not INamedTypeSymbol typeSymbol ||
            typeSymbol.IsAbstract)
        {
            return null;
        }

        foreach (AttributeData attr in typeSymbol.GetAttributes())
        {
            if (attr.AttributeClass?.ToDisplayString() == RouteAttributeName &&
                attr.ConstructorArguments.Length >= 1 &&
                attr.ConstructorArguments[0].Value is string template &&
                !string.IsNullOrWhiteSpace(template))
            {
                string fullName = typeSymbol.ToDisplayString();
                int lastDot = fullName.LastIndexOf('.');
                string ns = lastDot > 0 ? fullName.Substring(0, lastDot) : string.Empty;
                string shortName = lastDot > 0 ? fullName.Substring(lastDot + 1) : fullName;
                return new RouteEntry(template, ns, shortName, ParseTemplateSegments(template));
            }
        }

        return null;
    }

    private static List<RouteSegment> ParseTemplateSegments(string template)
    {
        string[] raw = template.Split('/', StringSplitOptions.RemoveEmptyEntries);
        List<RouteSegment> segments = new(raw.Length);
        foreach (string part in raw)
        {
            if (part.StartsWith("{", StringComparison.Ordinal) && part.EndsWith("}", StringComparison.Ordinal) && part.Length > 2)
            {
                string name = part.Substring(1, part.Length - 2);
                int colon = name.IndexOf(':');
                if (colon >= 0)
                {
                    name = name.Substring(0, colon);
                }

                segments.Add(new RouteSegment(name, IsParameter: true));
            }
            else
            {
                segments.Add(new RouteSegment(part, IsParameter: false));
            }
        }

        return segments;
    }

    private static string GenerateRouteTable(List<RouteEntry> routes)
    {
        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic"
        };

        foreach (RouteEntry entry in routes)
        {
            if (!string.IsNullOrEmpty(entry.Namespace))
            {
                usings.Add(entry.Namespace);
            }
        }

        List<CollectionElementSyntax> elements = routes.Select(static entry =>
            (CollectionElementSyntax)ExpressionElement(TupleExpression(SeparatedList([
                Argument(StringLiteral(entry.Template)),
                Argument(ParenthesizedLambdaExpression()
                    .WithModifiers(TokenList(Token(SyntaxKind.StaticKeyword)))
                    .WithExpressionBody(ObjectCreationExpression(IdentifierName(entry.ShortName))
                        .WithArgumentList(ArgumentList())))
            ])))).ToList();

        PropertyDeclarationSyntax entriesProp = PropertyDeclaration(
                ParseTypeName("IReadOnlyList<(string Template, Func<UIElement> Factory)>"),
                Identifier("Entries"))
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword)))
            .WithAccessorList(AccessorList(SingletonList(
                AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                    .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)))))
            .WithInitializer(EqualsValueClause(CollectionExpression(SeparatedList(elements))))
            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken));

        List<StatementSyntax> createViewBody =
        [
            LocalDeclarationStatement(VariableDeclaration(ParseTypeName("string[]"))
                .WithVariables(SingletonSeparatedList(VariableDeclarator(Identifier("segments"))
                    .WithInitializer(EqualsValueClause(InvocationExpression(
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("RouteMatcher"), IdentifierName("SplitPath")),
                        ArgumentList(SingletonSeparatedList(Argument(IdentifierName("path"))))))))))
        ];

        foreach (RouteEntry entry in routes)
        {
            createViewBody.Add(BuildRouteBranch(entry));
        }

        createViewBody.Add(ExpressionStatement(AssignmentExpression(
            SyntaxKind.SimpleAssignmentExpression,
            IdentifierName("routeValues"),
            LiteralExpression(SyntaxKind.NullLiteralExpression))));
        createViewBody.Add(ReturnStatement(LiteralExpression(SyntaxKind.NullLiteralExpression)));

        MethodDeclarationSyntax createViewMethod = MethodDeclaration(
                NullableType(IdentifierName("UIElement")),
                Identifier("CreateView"))
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword)))
            .WithParameterList(ParameterList(SeparatedList([
                Parameter(Identifier("path")).WithType(PredefinedType(Token(SyntaxKind.StringKeyword))),
                Parameter(Identifier("routeValues"))
                    .WithModifiers(TokenList(Token(SyntaxKind.OutKeyword)))
                    .WithType(NullableType(ParseTypeName("IReadOnlyDictionary<string, string>")))
            ])))
            .WithBody(Block(createViewBody));

        ClassDeclarationSyntax classDecl = ClassDeclaration("NativeUIRoutes")
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword)))
            .WithMembers(List<MemberDeclarationSyntax>([entriesProp, createViewMethod]));

        FileScopedNamespaceDeclarationSyntax nsDecl = FileScopedNamespaceDeclaration(ParseName("NativeUI.Controls"))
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
                .Where(static u => !string.Equals(u, "NativeUI.Controls", StringComparison.Ordinal))
                .OrderBy(static u => u, StringComparer.Ordinal)
                .Select(static u => UsingDirective(ParseName(u)))))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(nsDecl))
            .WithLeadingTrivia(trivia);

        return unit.NormalizeWhitespace().ToFullString();
    }

    private static IfStatementSyntax BuildRouteBranch(RouteEntry entry)
    {
        ExpressionSyntax condition = BinaryExpression(
            SyntaxKind.EqualsExpression,
            MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("segments"), IdentifierName("Length")),
            LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(entry.Segments.Count)));

        List<(int Index, string Name)> parameters = [];
        for (int i = 0; i < entry.Segments.Count; i++)
        {
            RouteSegment seg = entry.Segments[i];
            if (seg.IsParameter)
            {
                parameters.Add((i, seg.Value));
                continue;
            }

            ExpressionSyntax segCheck = InvocationExpression(
                MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, PredefinedType(Token(SyntaxKind.StringKeyword)), IdentifierName("Equals")),
                ArgumentList(SeparatedList([
                    Argument(ElementAccessExpression(IdentifierName("segments"))
                        .WithArgumentList(BracketedArgumentList(SingletonSeparatedList(
                            Argument(LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(i))))))),
                    Argument(StringLiteral(seg.Value)),
                    Argument(MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName("StringComparison"),
                        IdentifierName("OrdinalIgnoreCase")))
                ])));

            condition = BinaryExpression(SyntaxKind.LogicalAndExpression, condition, segCheck);
        }

        ExpressionSyntax routeValuesValue = parameters.Count == 0
            ? LiteralExpression(SyntaxKind.NullLiteralExpression)
            : BuildRouteDictionaryExpression(parameters);

        List<StatementSyntax> body =
        [
            ExpressionStatement(AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression,
                IdentifierName("routeValues"),
                routeValuesValue)),
            ReturnStatement(ObjectCreationExpression(IdentifierName(entry.ShortName))
                .WithArgumentList(ArgumentList()))
        ];

        return IfStatement(condition, Block(body));
    }

    private static ExpressionSyntax BuildRouteDictionaryExpression(List<(int Index, string Name)> parameters)
    {
        List<ExpressionSyntax> assignments = parameters.Select(static p =>
            (ExpressionSyntax)AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression,
                ImplicitElementAccess()
                    .WithArgumentList(BracketedArgumentList(SingletonSeparatedList(Argument(StringLiteral(p.Name))))),
                InvocationExpression(
                    MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("Uri"), IdentifierName("UnescapeDataString")),
                    ArgumentList(SingletonSeparatedList(Argument(
                        ElementAccessExpression(IdentifierName("segments"))
                            .WithArgumentList(BracketedArgumentList(SingletonSeparatedList(
                                Argument(LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(p.Index)))))))))))).ToList();

        return ObjectCreationExpression(ParseTypeName("Dictionary<string, string>"))
            .WithArgumentList(ArgumentList(SeparatedList([
                Argument(LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(parameters.Count))),
                Argument(MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    IdentifierName("StringComparer"),
                    IdentifierName("OrdinalIgnoreCase")))
            ])))
            .WithInitializer(InitializerExpression(SyntaxKind.ObjectInitializerExpression, SeparatedList(assignments)));
    }

    private static LiteralExpressionSyntax StringLiteral(string value)
    {
        return LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(value));
    }

    private sealed record RouteSegment(string Value, bool IsParameter);

    private sealed record RouteEntry(string Template, string Namespace, string ShortName, List<RouteSegment> Segments);
}
