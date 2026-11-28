using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace NativeUI.Css.Compiler;

/// <summary>
/// Generates clean, human-readable C# source code from a <see cref="ValidatedCssStylesheet"/>
/// using Roslyn's <see cref="SyntaxFactory"/>.
/// </summary>
public static class CssEmitter
{
    /// <summary>
    /// Builds a Roslyn <see cref="CompilationUnitSyntax"/> for the given <paramref name="stylesheet"/>
    /// in <paramref name="targetNamespace"/> and formats it as C# source text. <paramref name="browserCss"/> is the
    /// stylesheet text installed on Web, and <paramref name="viewScope"/> is the scope of the view it belongs to, or null.
    /// </summary>
    public static string Emit(
        ValidatedCssStylesheet stylesheet,
        string browserCss,
        string targetNamespace,
        Accessibility accessibility = Accessibility.Public,
        string? generatedCssPath = null,
        string? viewScope = null)
    {
        ArgumentNullException.ThrowIfNull(stylesheet);
        ArgumentNullException.ThrowIfNull(browserCss);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetNamespace);

        CompilationUnitSyntax unit = BuildCompilationUnit(stylesheet, browserCss, targetNamespace, accessibility, generatedCssPath, viewScope);
        return unit.NormalizeWhitespace().ToFullString();
    }

    /// <summary>
    /// Builds the Roslyn <see cref="CompilationUnitSyntax"/> representing the compiled CSS stylesheet class.
    /// </summary>
    public static CompilationUnitSyntax BuildCompilationUnit(
        ValidatedCssStylesheet stylesheet,
        string browserCss,
        string targetNamespace,
        Accessibility accessibility = Accessibility.Public,
        string? generatedCssPath = null,
        string? viewScope = null)
    {
        ArgumentNullException.ThrowIfNull(stylesheet);
        ArgumentNullException.ThrowIfNull(browserCss);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetNamespace);

        string safeClassName = SanitizeIdentifier(stylesheet.Id) + "StyleSheet";
        List<MemberDeclarationSyntax> members = [];

        // Emit static readonly ThemeValue<Color> fields for :root color custom properties.
        HashSet<string> emittedTokens = new(StringComparer.Ordinal);
        foreach (ValidatedCssRule rule in stylesheet.Rules)
        {
            if (!rule.IsRoot)
            {
                continue;
            }

            foreach (ValidatedCssDeclaration decl in rule.Declarations)
            {
                if (decl.PropertyName.StartsWith("--", StringComparison.Ordinal) &&
                    decl.ColorLiteral is ParsedCssColor color &&
                    emittedTokens.Add(decl.PropertyName))
                {
                    string tokenFieldName = ToPascalIdentifier(decl.PropertyName[2..]);
                    members.Add(BuildThemeColorField(tokenFieldName, decl.PropertyName, color));
                }
            }
        }

        members.Add(BuildInstanceProperty());
        members.Add(BuildRegisterMethod());
        members.Add(BuildCreateMethod(stylesheet, browserCss, viewScope));

        SyntaxKind accessKeyword = accessibility == Accessibility.Internal
            ? SyntaxKind.InternalKeyword
            : SyntaxKind.PublicKeyword;

        ClassDeclarationSyntax classDecl = ClassDeclaration(safeClassName)
            .WithModifiers(TokenList(Token(accessKeyword), Token(SyntaxKind.PartialKeyword)))
            .WithMembers(List(members));

        string viewClassName = SanitizeIdentifier(stylesheet.Id);
        MethodDeclarationSyntax attachStylesMethod = MethodDeclaration(
            PredefinedType(Token(SyntaxKind.VoidKeyword)),
            Identifier("AttachStyles"))
            .WithModifiers(TokenList(Token(SyntaxKind.PartialKeyword)))
            .WithBody(Block(
                SingletonList<StatementSyntax>(
                    ExpressionStatement(
                        AssignmentExpression(
                            SyntaxKind.SimpleAssignmentExpression,
                            IdentifierName("StyleSheet"),
                            MemberAccessExpression(
                                SyntaxKind.SimpleMemberAccessExpression,
                                IdentifierName(safeClassName),
                                IdentifierName("Instance")))))));

        ClassDeclarationSyntax viewClassDecl = ClassDeclaration(viewClassName)
            .WithModifiers(TokenList(Token(accessKeyword), Token(SyntaxKind.PartialKeyword)))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(attachStylesMethod));

        FileScopedNamespaceDeclarationSyntax namespaceDecl =
            FileScopedNamespaceDeclaration(ParseName(targetNamespace))
                .WithMembers(List<MemberDeclarationSyntax>([classDecl, viewClassDecl]));

        SyntaxTriviaList leadingTrivia = TriviaList(
            Comment("// <auto-generated />"),
            Trivia(NullableDirectiveTrivia(Token(SyntaxKind.EnableKeyword), true)),
            Trivia(PragmaWarningDirectiveTrivia(
                Token(SyntaxKind.DisableKeyword),
                SeparatedList<ExpressionSyntax>([IdentifierName("CS1591"), IdentifierName("CA2255")]),
                true)));

        AttributeListSyntax assemblyCssAttr = AttributeList(SingletonSeparatedList(
            Attribute(IdentifierName("CssStyleSheet"))
                .WithArgumentList(AttributeArgumentList(SeparatedList([
                    AttributeArgument(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(stylesheet.Id))),
                    AttributeArgument(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(generatedCssPath ?? stylesheet.FilePath)))
                ])))))
            .WithTarget(AttributeTargetSpecifier(Token(SyntaxKind.AssemblyKeyword)));

        return CompilationUnit()
            .WithUsings(List(
            [
                UsingDirective(ParseName("System")),
                UsingDirective(ParseName("System.Collections.Generic")),
                UsingDirective(ParseName("System.Collections.Immutable")),
                UsingDirective(ParseName("System.Runtime.CompilerServices")),
                UsingDirective(ParseName("NativeUI.Core")),
                UsingDirective(ParseName("NativeUI.Css")),
                UsingDirective(ParseName("NativeUI.Layout")),
                UsingDirective(ParseName("NativeUI.Media")),
                UsingDirective(ParseName("NativeUI.Media.Animation")),
                UsingDirective(ParseName("NativeUI.Styling"))
            ]))
            .WithAttributeLists(SingletonList(assemblyCssAttr))
            .WithMembers(SingletonList<MemberDeclarationSyntax>(namespaceDecl))
            .WithLeadingTrivia(leadingTrivia);
    }

    private static FieldDeclarationSyntax BuildThemeColorField(
        string fieldName,
        string variableName,
        ParsedCssColor color)
    {
        TypeSyntax fieldType = ParseTypeName("ThemeValue<Color>");
        ImplicitObjectCreationExpressionSyntax initializer = ImplicitObjectCreationExpression()
            .WithArgumentList(ArgumentList(SeparatedList<ArgumentSyntax>(
            [
                Argument(CssValueSyntaxBuilder.StringLiteral(variableName)),
                Argument(CssValueSyntaxBuilder.BuildColorFactoryInvocation(color))
            ])));

        VariableDeclarationSyntax variable = VariableDeclaration(fieldType)
            .WithVariables(SingletonSeparatedList(
                VariableDeclarator(Identifier(fieldName))
                    .WithInitializer(EqualsValueClause(initializer))));

        return FieldDeclaration(variable)
            .WithModifiers(TokenList(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.StaticKeyword),
                Token(SyntaxKind.ReadOnlyKeyword)));
    }

    private static PropertyDeclarationSyntax BuildInstanceProperty()
    {
        TypeSyntax sheetType = IdentifierName("CssStyleSheet");
        return PropertyDeclaration(sheetType, Identifier("Instance"))
            .WithModifiers(TokenList(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword)))
            .WithAccessorList(AccessorList(SingletonList(
                AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                    .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)))))
            .WithInitializer(EqualsValueClause(InvocationExpression(IdentifierName("Create"))))
            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken));
    }

    private static MethodDeclarationSyntax BuildRegisterMethod()
    {
        AttributeListSyntax moduleInitAttr = AttributeList(SingletonSeparatedList(
            Attribute(IdentifierName("ModuleInitializer"))));

        ExpressionStatementSyntax registerCall = ExpressionStatement(
            InvocationExpression(
                MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    IdentifierName("CssStyleRegistry"),
                    IdentifierName("Register")))
            .WithArgumentList(ArgumentList(SingletonSeparatedList(
                Argument(IdentifierName("Instance"))))));

        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), Identifier("Register"))
            .WithAttributeLists(SingletonList(moduleInitAttr))
            .WithModifiers(TokenList(Token(SyntaxKind.InternalKeyword), Token(SyntaxKind.StaticKeyword)))
            .WithBody(Block(SingletonList<StatementSyntax>(registerCall)));
    }

    private static MethodDeclarationSyntax BuildCreateMethod(ValidatedCssStylesheet stylesheet, string browserCss, string? viewScope)
    {
        TypeSyntax ruleType = IdentifierName("CssRule");
        TypeSyntax listType = ParseTypeName("List<CssRule>");

        List<ExpressionSyntax> ruleCreations = [];
        foreach (ValidatedCssRule rule in stylesheet.Rules)
        {
            ruleCreations.Add(BuildRuleCreation(rule, ruleType));
        }

        ObjectCreationExpressionSyntax rulesListCreation = ObjectCreationExpression(listType)
            .WithInitializer(InitializerExpression(
                SyntaxKind.CollectionInitializerExpression,
                SeparatedList(ruleCreations)));

        LocalDeclarationStatementSyntax rulesLocal = LocalDeclarationStatement(
            VariableDeclaration(listType)
                .WithVariables(SingletonSeparatedList(
                    VariableDeclarator(Identifier("rules"))
                        .WithInitializer(EqualsValueClause(rulesListCreation)))));

        List<ArgumentSyntax> sheetArguments =
        [
            Argument(CssValueSyntaxBuilder.StringLiteral(stylesheet.Id)),
            Argument(CssValueSyntaxBuilder.StringLiteral(browserCss)),
            Argument(IdentifierName("rules"))
        ];

        if (stylesheet.Keyframes is { Count: > 0 } keyframes)
        {
            sheetArguments.Add(Argument(BuildImmutableArrayCreation(keyframes.Select(BuildKeyframesCreation))));
        }

        if (viewScope is not null)
        {
            sheetArguments.Add(Argument(CssValueSyntaxBuilder.StringLiteral(viewScope))
                .WithNameColon(NameColon(IdentifierName("scope"))));
        }

        ObjectCreationExpressionSyntax sheetCreation = ObjectCreationExpression(IdentifierName("CssStyleSheet"))
            .WithArgumentList(ArgumentList(SeparatedList(sheetArguments)));

        ReturnStatementSyntax returnStmt = ReturnStatement(sheetCreation);

        return MethodDeclaration(IdentifierName("CssStyleSheet"), Identifier("Create"))
            .WithModifiers(TokenList(Token(SyntaxKind.PrivateKeyword), Token(SyntaxKind.StaticKeyword)))
            .WithBody(Block(rulesLocal, returnStmt));
    }

    private static ExpressionSyntax BuildKeyframesCreation(ValidatedCssKeyframes keyframes)
    {
        IEnumerable<ExpressionSyntax> frames = keyframes.Frames.Select(static frame =>
            (ExpressionSyntax)ObjectCreationExpression(IdentifierName("CssKeyframe"))
                .WithArgumentList(ArgumentList(SeparatedList<ArgumentSyntax>(
                [
                    Argument(CssValueSyntaxBuilder.DoubleLiteral(frame.Offset)),
                    Argument(BuildDeclarationsDictionary(frame.Declarations))
                ]))));

        ExpressionSyntax frameArray = keyframes.Frames.Count == 0
            ? MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                ParseTypeName("ImmutableArray<CssKeyframe>"),
                IdentifierName("Empty"))
            : BuildImmutableArrayCreation(frames);

        return ObjectCreationExpression(IdentifierName("CssKeyframes"))
            .WithArgumentList(ArgumentList(SeparatedList<ArgumentSyntax>(
            [
                Argument(CssValueSyntaxBuilder.StringLiteral(keyframes.Name)),
                Argument(frameArray)
            ])));
    }

    private static ObjectCreationExpressionSyntax BuildDeclarationsDictionary(IReadOnlyList<ValidatedCssDeclaration> declarations)
    {
        List<ExpressionSyntax> dictAssigns = [];
        foreach (ValidatedCssDeclaration decl in declarations)
        {
            AssignmentExpressionSyntax indexerAssign = AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression,
                ImplicitElementAccess()
                    .WithArgumentList(BracketedArgumentList(SingletonSeparatedList(
                        Argument(CssValueSyntaxBuilder.StringLiteral(decl.PropertyName))))),
                decl.ValueExpression);
            dictAssigns.Add(indexerAssign);
        }

        return ObjectCreationExpression(ParseTypeName("Dictionary<string, CssValue>"))
            .WithInitializer(InitializerExpression(
                SyntaxKind.ObjectInitializerExpression,
                SeparatedList(dictAssigns)));
    }

    private static ObjectCreationExpressionSyntax BuildRuleCreation(ValidatedCssRule rule, TypeSyntax ruleType)
    {
        ExpressionSyntax selectorExpr = BuildSelectorExpression(rule);
        ObjectCreationExpressionSyntax declarationsDict = BuildDeclarationsDictionary(rule.Declarations);

        List<ArgumentSyntax> arguments =
        [
            Argument(selectorExpr),
            Argument(declarationsDict)
        ];

        if (rule.ColorScheme != CssParsedColorScheme.Any)
        {
            MemberAccessExpressionSyntax mediaExpr = MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                IdentifierName("CssMedia"),
                IdentifierName(rule.ColorScheme.ToString()));
            arguments.Add(Argument(mediaExpr)
                .WithNameColon(NameColon("media")));
        }

        return ObjectCreationExpression(ruleType)
            .WithArgumentList(ArgumentList(SeparatedList(arguments)));
    }

    private static ExpressionSyntax BuildSelectorExpression(ValidatedCssRule rule)
    {
        ExpressionSyntax subjectExpr = BuildCompoundSelectorExpression(
            rule.ElementType,
            rule.Classes,
            rule.RequiredStates,
            rule.Attributes,
            rule.IsRoot);

        ExpressionSyntax selectorExpr = subjectExpr;

        if (rule.Ancestors is { Count: > 0 } ancestors)
        {
            if (ancestors.Count == 1)
            {
                ExpressionSyntax ancestorExpr = BuildCompoundSelectorExpression(
                    ancestors[0].ElementType,
                    ancestors[0].Classes,
                    ancestors[0].RequiredStates,
                    ancestors[0].Attributes,
                    isRoot: false);

                selectorExpr = InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName("CssSelector"),
                        IdentifierName("Descendant")))
                    .WithArgumentList(ArgumentList(SeparatedList<ArgumentSyntax>(
                    [
                        Argument(ancestorExpr),
                        Argument(subjectExpr)
                    ])));
            }
            else
            {
                IEnumerable<ExpressionSyntax> ancestorExpressions = ancestors.Select(a =>
                    BuildCompoundSelectorExpression(a.ElementType, a.Classes, a.RequiredStates, a.Attributes, isRoot: false));

                ExpressionSyntax ancestorArray = BuildImmutableArrayCreation(ancestorExpressions);

                selectorExpr = InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName("CssSelector"),
                        IdentifierName("Descendant")))
                    .WithArgumentList(ArgumentList(SeparatedList<ArgumentSyntax>(
                    [
                        Argument(ancestorArray),
                        Argument(subjectExpr)
                    ])));
            }
        }

        if (rule.PartName is not null)
        {
            List<ArgumentSyntax> partArguments = [Argument(CssValueSyntaxBuilder.StringLiteral(rule.PartName))];
            if (rule.PartStates is { Count: > 0 } partStates)
            {
                partArguments.Add(Argument(BuildStatesExpression(partStates)));
            }

            selectorExpr = InvocationExpression(
                MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    selectorExpr,
                    IdentifierName("Part")))
                .WithArgumentList(ArgumentList(SeparatedList(partArguments)));
        }

        if (rule.PseudoElement != CssParsedPseudoElement.None)
        {
            string pseudoName = rule.PseudoElement.ToString().ToLowerInvariant();
            selectorExpr = InvocationExpression(
                MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    selectorExpr,
                    IdentifierName("PseudoElement")))
                .WithArgumentList(ArgumentList(SingletonSeparatedList(
                    Argument(CssValueSyntaxBuilder.StringLiteral(pseudoName)))));
        }

        return selectorExpr;
    }

    private static ExpressionSyntax BuildCompoundSelectorExpression(
        string? elementType,
        IReadOnlyList<string> classes,
        IReadOnlyList<string>? states,
        IReadOnlyList<CssAttributeSelectorNode>? attributes,
        bool isRoot)
    {
        if (isRoot)
        {
            return InvocationExpression(
                MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    IdentifierName("CssSelector"),
                    IdentifierName("Root")));
        }

        ExpressionSyntax? expr = null;

        if (elementType is not null)
        {
            expr = InvocationExpression(
                MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    IdentifierName("CssSelector"),
                    IdentifierName("Type")))
                .WithArgumentList(ArgumentList(SingletonSeparatedList(
                    Argument(CssValueSyntaxBuilder.StringLiteral(elementType)))));
        }

        if (attributes is { Count: > 0 })
        {
            foreach (CssAttributeSelectorNode attribute in attributes)
            {
                ArgumentListSyntax attributeArguments = attribute.Value is string value
                    ? ArgumentList(SeparatedList<ArgumentSyntax>(
                    [
                        Argument(CssValueSyntaxBuilder.StringLiteral(attribute.Name)),
                        Argument(CssValueSyntaxBuilder.StringLiteral(value))
                    ]))
                    : ArgumentList(SingletonSeparatedList(Argument(CssValueSyntaxBuilder.StringLiteral(attribute.Name))));

                expr = expr is null
                    ? InvocationExpression(
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, IdentifierName("CssSelector"), IdentifierName("Attribute")))
                        .WithArgumentList(attributeArguments)
                    : InvocationExpression(
                        MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, expr, IdentifierName("Attribute")))
                        .WithArgumentList(attributeArguments);
            }
        }

        if (classes.Count > 0)
        {
            int startIndex = 0;
            if (expr is null)
            {
                expr = InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName("CssSelector"),
                        IdentifierName("Class")))
                    .WithArgumentList(ArgumentList(SingletonSeparatedList(
                        Argument(CssValueSyntaxBuilder.StringLiteral(classes[0])))));
                startIndex = 1;
            }

            for (int i = startIndex; i < classes.Count; i++)
            {
                expr = InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        expr,
                        IdentifierName("Class")))
                    .WithArgumentList(ArgumentList(SingletonSeparatedList(
                        Argument(CssValueSyntaxBuilder.StringLiteral(classes[i])))));
            }
        }

        if (states is { Count: > 0 })
        {
            ExpressionSyntax statesExpr = BuildStatesExpression(states);
            if (expr is null)
            {
                expr = InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName("CssSelector"),
                        IdentifierName("State")))
                    .WithArgumentList(ArgumentList(SingletonSeparatedList(Argument(statesExpr))));
            }
            else
            {
                expr = InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        expr,
                        IdentifierName("State")))
                    .WithArgumentList(ArgumentList(SingletonSeparatedList(Argument(statesExpr))));
            }
        }

        return expr ?? InvocationExpression(
            MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                IdentifierName("CssSelector"),
                IdentifierName("Root")));
    }

    private static InvocationExpressionSyntax BuildImmutableArrayCreation(IEnumerable<ExpressionSyntax> items)
    {
        return InvocationExpression(
            MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                IdentifierName("ImmutableArray"),
                IdentifierName("Create")))
            .WithArgumentList(ArgumentList(SeparatedList(items.Select(Argument))));
    }

    private static ExpressionSyntax BuildStatesExpression(IReadOnlyList<string> states)
    {
        IEnumerable<ExpressionSyntax> members = (states.Count == 0 ? ["None"] : states).Distinct().Select(static state =>
            (ExpressionSyntax)MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                IdentifierName("ElementStates"),
                IdentifierName(state)));

        return members.Aggregate(static (left, right) =>
            BinaryExpression(SyntaxKind.BitwiseOrExpression, left, right));
    }

    private static string SanitizeIdentifier(string raw)
    {
        StringBuilder sb = new();
        foreach (char c in raw)
        {
            if (char.IsLetterOrDigit(c) || c == '_')
            {
                sb.Append(c);
            }
        }

        return sb.Length > 0 ? sb.ToString() : "Generated";
    }

    private static string ToPascalIdentifier(string kebab)
    {
        StringBuilder sb = new();
        bool capitalizeNext = true;
        foreach (char c in kebab)
        {
            if (c == '-' || c == '_')
            {
                capitalizeNext = true;
            }
            else if (char.IsLetterOrDigit(c))
            {
                sb.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
                capitalizeNext = false;
            }
        }

        return sb.Length > 0 ? sb.ToString() : "CustomToken";
    }
}
