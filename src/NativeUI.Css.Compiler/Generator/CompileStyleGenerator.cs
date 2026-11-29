using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace NativeUI.Css.Compiler;

/// <summary>
/// Compiles <c>[CompileStyle]</c> <see langword="static"/> <c>Style</c> factory methods into
/// registered <c>StyleSheet</c> instances and implements their paired <c>Apply&lt;MethodName&gt;(UIElement)</c>
/// partial methods using Roslyn's <see cref="SyntaxFactory"/>.
/// </summary>
[Generator]
public sealed class CompileStyleGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor InvalidSignatureDiagnostic = new(
        "NUICS001",
        "Invalid [CompileStyle] method signature",
        "[CompileStyle] method '{0}' must be static, parameterless, and return NativeUI.Controls.Style",
        "NativeUI.Css.Compiler",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor NonPartialTypeDiagnostic = new(
        "NUICS002",
        "Containing type must be partial",
        "Type '{0}' containing [CompileStyle] method '{1}' must be declared partial",
        "NativeUI.Css.Compiler",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor MissingApplyMethodDiagnostic = new(
        "NUICS003",
        "Missing paired Apply partial method",
        "Type '{0}' must declare 'static partial void Apply{1}(UIElement element)' for [CompileStyle] method '{1}'",
        "NativeUI.Css.Compiler",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor UnsupportedExpressionDiagnostic = new(
        "NUICS004",
        "Unsupported runtime expression in [CompileStyle]",
        "Property '{0}' in [CompileStyle] method '{1}' must use a compile-time constant or known style factory expression",
        "NativeUI.Css.Compiler",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<CompileStyleTarget?> targets = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "NativeUI.Styling.CompileStyleAttribute",
                predicate: static (node, _) => node is MethodDeclarationSyntax,
                transform: static (ctx, _) => ExtractTarget(ctx));

        context.RegisterSourceOutput(targets, static (spc, target) =>
        {
            if (target is null)
            {
                return;
            }

            foreach (Diagnostic diagnostic in target.Diagnostics)
            {
                spc.ReportDiagnostic(diagnostic);
            }

            if (target.HasErrors)
            {
                return;
            }

            CompilationUnitSyntax unit = EmitCompilationUnit(target);
            spc.AddSource(
                $"{target.HintPrefix}.{target.MethodName}.CompileStyle.g.cs",
                unit.NormalizeWhitespace().ToFullString());
        });
    }

    private static CompileStyleTarget? ExtractTarget(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetNode is not MethodDeclarationSyntax methodSyntax ||
            context.TargetSymbol is not IMethodSymbol methodSymbol)
        {
            return null;
        }

        List<Diagnostic> diagnostics = [];
        INamedTypeSymbol? containingType = methodSymbol.ContainingType;
        if (containingType is null)
        {
            return null;
        }

        if (!methodSymbol.IsStatic ||
            methodSymbol.Parameters.Length != 0 ||
            methodSymbol.ReturnType.ToDisplayString() != "NativeUI.Controls.Style")
        {
            diagnostics.Add(Diagnostic.Create(
                InvalidSignatureDiagnostic,
                methodSyntax.Identifier.GetLocation(),
                methodSymbol.Name));
        }

        if (!AreContainingTypesPartial(methodSyntax))
        {
            diagnostics.Add(Diagnostic.Create(
                NonPartialTypeDiagnostic,
                methodSyntax.Identifier.GetLocation(),
                containingType.Name,
                methodSymbol.Name));
        }

        string applyName = $"Apply{methodSymbol.Name}";
        IMethodSymbol? applyMethod = FindApplyPartialMethod(containingType, applyName);
        if (applyMethod is null)
        {
            diagnostics.Add(Diagnostic.Create(
                MissingApplyMethodDiagnostic,
                methodSyntax.Identifier.GetLocation(),
                containingType.Name,
                methodSymbol.Name));
        }

        ObjectCreationExpressionSyntax? creation = FindStyleObjectCreation(methodSyntax);
        List<CompiledAssignment> assignments = [];
        if (creation?.Initializer is InitializerExpressionSyntax initializer)
        {
            foreach (ExpressionSyntax expr in initializer.Expressions)
            {
                if (expr is not AssignmentExpressionSyntax assign ||
                    assign.Left is not IdentifierNameSyntax leftId)
                {
                    continue;
                }

                string propName = leftId.Identifier.ValueText;
                if (!IsSupportedCompileTimeExpression(assign.Right))
                {
                    diagnostics.Add(Diagnostic.Create(
                        UnsupportedExpressionDiagnostic,
                        assign.Right.GetLocation(),
                        propName,
                        methodSymbol.Name));
                    continue;
                }

                assignments.Add(new CompiledAssignment(
                    propName,
                    assign.Right.WithoutTrivia()));
            }
        }

        string typeFullName = containingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string className = $"nui-cs-{ComputeFnv1a32(typeFullName + "." + methodSymbol.Name):x8}";
        string ns = containingType.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : containingType.ContainingNamespace.ToDisplayString();

        string applyAccessibility = applyMethod?.DeclaredAccessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Protected => "protected",
            _ => "private"
        };

        string applyParamName = applyMethod is not null && applyMethod.Parameters.Length == 1
            ? applyMethod.Parameters[0].Name
            : "element";

        string applyParamType = applyMethod is not null && applyMethod.Parameters.Length == 1
            ? applyMethod.Parameters[0].Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            : "UIElement";

        return new CompileStyleTarget(
            ns,
            BuildTypeChain(containingType),
            containingType.Name,
            methodSymbol.Name,
            applyName,
            applyAccessibility,
            applyParamType,
            applyParamName,
            className,
            assignments,
            diagnostics);
    }

    private static bool AreContainingTypesPartial(MethodDeclarationSyntax methodSyntax)
    {
        SyntaxNode? current = methodSyntax.Parent;
        while (current is TypeDeclarationSyntax typeDecl)
        {
            if (!typeDecl.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                return false;
            }

            current = current.Parent;
        }

        return true;
    }

    private static IMethodSymbol? FindApplyPartialMethod(INamedTypeSymbol containingType, string applyName)
    {
        foreach (ISymbol member in containingType.GetMembers(applyName))
        {
            if (member is IMethodSymbol m &&
                m.IsStatic &&
                m.IsPartialDefinition &&
                m.ReturnsVoid &&
                m.Parameters.Length == 1 &&
                (m.Parameters[0].Type.ToDisplayString() is "NativeUI.Core.IUIElement" or "NativeUI.Controls.UIElement" ||
                 m.Parameters[0].Type.AllInterfaces.Any(static i => i.ToDisplayString() == "NativeUI.Core.IUIElement")))
            {
                return m;
            }
        }

        return null;
    }

    private static ObjectCreationExpressionSyntax? FindStyleObjectCreation(MethodDeclarationSyntax methodSyntax)
    {
        if (methodSyntax.ExpressionBody?.Expression is BaseObjectCreationExpressionSyntax arrowCreation)
        {
            return NormalizeCreation(arrowCreation);
        }

        if (methodSyntax.Body is not null)
        {
            foreach (StatementSyntax statement in methodSyntax.Body.Statements)
            {
                if (statement is ReturnStatementSyntax { Expression: BaseObjectCreationExpressionSyntax retCreation })
                {
                    return NormalizeCreation(retCreation);
                }
            }
        }

        return null;
    }

    private static ObjectCreationExpressionSyntax? NormalizeCreation(BaseObjectCreationExpressionSyntax creation)
    {
        return creation switch
        {
            ObjectCreationExpressionSyntax obj => obj,
            ImplicitObjectCreationExpressionSyntax imp => ObjectCreationExpression(IdentifierName("Style"))
                .WithArgumentList(imp.ArgumentList)
                .WithInitializer(imp.Initializer),
            _ => null
        };
    }

    private static bool TryConvertProperty(
        string propName,
        ExpressionSyntax valueExpr,
        SemanticModel semanticModel,
        out string? cssDeclaration)
    {
        cssDeclaration = null;
        if (!IsSupportedCompileTimeExpression(valueExpr))
        {
            return false;
        }

        string? cssProp = propName switch
        {
            "ZIndex" => "z-index",
            "Width" => "width",
            "Height" => "height",
            "MinWidth" => "min-width",
            "MinHeight" => "min-height",
            "MaxWidth" => "max-width",
            "MaxHeight" => "max-height",
            "OverflowX" => "overflow-x",
            "OverflowY" => "overflow-y",
            "Opacity" => "opacity",
            "BackgroundColor" => "background-color",
            "Color" => "color",
            "BorderColor" => "border-color",
            "BorderWidth" => "border-width",
            "BorderRadius" => "border-radius",
            "Padding" => "padding",
            "Margin" => "margin",
            "FontSize" => "font-size",
            "FontWeight" => "font-weight",
            "FontFamily" => "font-family",
            "Cursor" => "cursor",
            "WhiteSpace" => "white-space",
            "Position" => "position",
            "Left" => "left",
            "Top" => "top",
            "Right" => "right",
            "Bottom" => "bottom",
            "Gap" => "gap",
            _ => null
        };

        if (cssProp is null)
        {
            return false;
        }

        string? cssValue = FormatCssValue(propName, valueExpr, semanticModel);
        if (cssValue is null)
        {
            return false;
        }

        cssDeclaration = $"{cssProp}: {cssValue};";
        return true;
    }

    private static bool IsSupportedCompileTimeExpression(ExpressionSyntax expr)
    {
        return expr switch
        {
            LiteralExpressionSyntax => true,
            PrefixUnaryExpressionSyntax u when u.IsKind(SyntaxKind.UnaryMinusExpression) => IsSupportedCompileTimeExpression(u.Operand),
            MemberAccessExpressionSyntax => true,
            IdentifierNameSyntax => true,
            InvocationExpressionSyntax inv => inv.ArgumentList.Arguments.All(a => IsSupportedCompileTimeExpression(a.Expression)),
            BaseObjectCreationExpressionSyntax obj => obj.ArgumentList?.Arguments.All(a => IsSupportedCompileTimeExpression(a.Expression)) ?? true,
            _ => false
        };
    }

    private static string? FormatCssValue(string propName, ExpressionSyntax expr, SemanticModel semanticModel)
    {
        Optional<object?> constVal = semanticModel.GetConstantValue(expr);
        if (constVal.HasValue && constVal.Value is not null)
        {
            if (constVal.Value is int iv)
            {
                return propName is "ZIndex" or "FontWeight"
                    ? iv.ToString(CultureInfo.InvariantCulture)
                    : $"{iv.ToString(CultureInfo.InvariantCulture)}px";
            }

            if (constVal.Value is double dv)
            {
                return propName is "Opacity"
                    ? dv.ToString(CultureInfo.InvariantCulture)
                    : $"{dv.ToString(CultureInfo.InvariantCulture)}px";
            }

            if (constVal.Value is string sv)
            {
                return sv;
            }
        }

        if (expr is MemberAccessExpressionSyntax ma)
        {
            string member = ma.Name.Identifier.ValueText;
            return member switch
            {
                "Auto" => "auto",
                "Hidden" => "hidden",
                "Visible" => "visible",
                "Scroll" => "scroll",
                "NoWrap" => "nowrap",
                "Pre" => "pre",
                "Normal" => "normal",
                "Bold" => "700",
                "SemiBold" => "600",
                "Medium" => "500",
                "Pointer" => "pointer",
                "Relative" => "relative",
                "Absolute" => "absolute",
                "Fixed" => "fixed",
                "None" => "none",
                _ => member.ToLowerInvariant()
            };
        }

        if (expr is InvocationExpressionSyntax inv &&
            inv.Expression is MemberAccessExpressionSyntax invMember)
        {
            string method = invMember.Name.Identifier.ValueText;
            if ((method == "Pixels" || method == "Percent") &&
                inv.ArgumentList.Arguments.Count == 1 &&
                TryGetNumericLiteral(inv.ArgumentList.Arguments[0].Expression, semanticModel, out double num))
            {
                string unit = method == "Percent" ? "%" : "px";
                return $"{num.ToString(CultureInfo.InvariantCulture)}{unit}";
            }
        }

        return null;
    }

    private static bool TryGetNumericLiteral(ExpressionSyntax expr, SemanticModel semanticModel, out double value)
    {
        Optional<object?> c = semanticModel.GetConstantValue(expr);
        if (c.HasValue)
        {
            switch (c.Value)
            {
                case int i: value = i; return true;
                case double d: value = d; return true;
                case float f: value = f; return true;
            }
        }

        value = 0;
        return false;
    }

    private static CompilationUnitSyntax EmitCompilationUnit(CompileStyleTarget target)
    {
        string sheetFieldName = $"_s_{target.MethodName}Sheet";
        string createMethodName = $"Create{target.MethodName}Sheet";
        string registerMethodName = $"Register{target.MethodName}Style";

        FieldDeclarationSyntax sheetField = FieldDeclaration(
            VariableDeclaration(IdentifierName("StyleSheet"))
                .WithVariables(SingletonSeparatedList(
                    VariableDeclarator(Identifier(sheetFieldName))
                        .WithInitializer(EqualsValueClause(InvocationExpression(IdentifierName(createMethodName)))))))
            .AddModifiers(Token(SyntaxKind.PrivateKeyword), Token(SyntaxKind.StaticKeyword), Token(SyntaxKind.ReadOnlyKeyword));

        MethodDeclarationSyntax registerMethod = MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), Identifier(registerMethodName))
            .AddAttributeLists(AttributeList(SingletonSeparatedList(Attribute(IdentifierName("ModuleInitializer")))))
            .AddModifiers(Token(SyntaxKind.InternalKeyword), Token(SyntaxKind.StaticKeyword))
            .WithBody(Block(ExpressionStatement(
                InvocationExpression(MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    IdentifierName("StyleSheetRegistry"),
                    GenericName(Identifier("Register"))
                        .WithTypeArgumentList(TypeArgumentList(SingletonSeparatedList<TypeSyntax>(IdentifierName(target.TypeName))))))
                    .WithArgumentList(ArgumentList(SeparatedList([
                        Argument(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(target.CssClassName))),
                        Argument(IdentifierName(sheetFieldName))
                    ]))))));

        List<ExpressionSyntax> styleInits = new(target.Assignments.Count);
        foreach (CompiledAssignment a in target.Assignments)
        {
            styleInits.Add(AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression,
                IdentifierName(a.PropertyName),
                a.ValueExpression));
        }

        InvocationExpressionSyntax selectorCreate = InvocationExpression(MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            IdentifierName("StyleSelector"),
            IdentifierName("Parse")))
            .WithArgumentList(ArgumentList(SingletonSeparatedList(
                Argument(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal($".{target.CssClassName}"))))));

        ObjectCreationExpressionSyntax styleObj = ObjectCreationExpression(IdentifierName("Style"))
            .WithArgumentList(ArgumentList())
            .WithInitializer(InitializerExpression(SyntaxKind.ObjectInitializerExpression, SeparatedList(styleInits)));

        ObjectCreationExpressionSyntax ruleObj = ObjectCreationExpression(IdentifierName("StyleRule"))
            .WithArgumentList(ArgumentList(SeparatedList([
                Argument(selectorCreate),
                Argument(styleObj)
            ])));

        MethodDeclarationSyntax createMethod = MethodDeclaration(IdentifierName("StyleSheet"), Identifier(createMethodName))
            .AddModifiers(Token(SyntaxKind.PrivateKeyword), Token(SyntaxKind.StaticKeyword))
            .WithBody(Block(
                LocalDeclarationStatement(
                    VariableDeclaration(IdentifierName("StyleSheet"))
                        .WithVariables(SingletonSeparatedList(
                            VariableDeclarator(Identifier("sheet"))
                                .WithInitializer(EqualsValueClause(
                                    ObjectCreationExpression(IdentifierName("StyleSheet")).WithArgumentList(ArgumentList())))))),
                ExpressionStatement(
                    InvocationExpression(MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        MemberAccessExpression(
                            SyntaxKind.SimpleMemberAccessExpression,
                            IdentifierName("sheet"),
                            IdentifierName("Rules")),
                        IdentifierName("Add")))
                        .WithArgumentList(ArgumentList(SingletonSeparatedList(Argument(ruleObj))))),
                ReturnStatement(IdentifierName("sheet"))));

        SyntaxKind accessKind = target.ApplyAccessibility switch
        {
            "public" => SyntaxKind.PublicKeyword,
            "internal" => SyntaxKind.InternalKeyword,
            "protected" => SyntaxKind.ProtectedKeyword,
            _ => SyntaxKind.PrivateKeyword
        };

        MethodDeclarationSyntax applyMethod = MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), Identifier(target.ApplyMethodName))
            .AddModifiers(Token(accessKind), Token(SyntaxKind.StaticKeyword), Token(SyntaxKind.PartialKeyword))
            .WithParameterList(ParameterList(SingletonSeparatedList(
                Parameter(Identifier(target.ApplyParameterName)).WithType(ParseTypeName(target.ApplyParameterType)))))
            .WithBody(Block(ExpressionStatement(
                AssignmentExpression(
                    SyntaxKind.SimpleAssignmentExpression,
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName(target.ApplyParameterName),
                        IdentifierName("Class")),
                    InvocationExpression(MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName("CompiledStyleClass"),
                        IdentifierName("Add")))
                        .WithArgumentList(ArgumentList(SeparatedList([
                            Argument(MemberAccessExpression(
                                SyntaxKind.SimpleMemberAccessExpression,
                                IdentifierName(target.ApplyParameterName),
                                IdentifierName("Class"))),
                            Argument(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(target.CssClassName)))
                        ])))))));

        MemberDeclarationSyntax currentType = BuildNestedTypes(
            target.TypeChain,
            [sheetField, registerMethod, createMethod, applyMethod]);

        CompilationUnitSyntax unit = CompilationUnit()
            .AddUsings(
                UsingDirective(ParseName("System.Runtime.CompilerServices")),
                UsingDirective(ParseName("NativeUI.Controls")),
                UsingDirective(ParseName("NativeUI.Core")),
                UsingDirective(ParseName("NativeUI.Layout")),
                UsingDirective(ParseName("NativeUI.Media")),
                UsingDirective(ParseName("NativeUI.Styling")));

        if (!string.IsNullOrEmpty(target.Namespace))
        {
            unit = unit.AddMembers(FileScopedNamespaceDeclaration(ParseName(target.Namespace)).AddMembers(currentType));
        }
        else
        {
            unit = unit.AddMembers(currentType);
        }

        return unit.WithLeadingTrivia(
            Comment("// <auto-generated />"),
            Trivia(NullableDirectiveTrivia(Token(SyntaxKind.EnableKeyword), true)),
            Trivia(PragmaWarningDirectiveTrivia(
                Token(SyntaxKind.DisableKeyword),
                SeparatedList<ExpressionSyntax>([IdentifierName("CS1591"), IdentifierName("CA2255")]),
                true)));
    }

    private static MemberDeclarationSyntax BuildNestedTypes(
        IReadOnlyList<string> typeChain,
        MemberDeclarationSyntax[] innerMembers)
    {
        MemberDeclarationSyntax current = ClassDeclaration(typeChain[^1])
            .AddModifiers(Token(SyntaxKind.PartialKeyword))
            .AddMembers(innerMembers);

        for (int i = typeChain.Count - 2; i >= 0; i--)
        {
            current = ClassDeclaration(typeChain[i])
                .AddModifiers(Token(SyntaxKind.PartialKeyword))
                .AddMembers(current);
        }

        return current;
    }

    private static IReadOnlyList<string> BuildTypeChain(INamedTypeSymbol type)
    {
        List<string> chain = [];
        INamedTypeSymbol? current = type;
        while (current is not null)
        {
            chain.Add(current.Name);
            current = current.ContainingType;
        }
        chain.Reverse();
        return chain;
    }

    private static uint ComputeFnv1a32(string text)
    {
        uint hash = 2166136261u;
        for (int i = 0; i < text.Length; i++)
        {
            hash ^= text[i];
            hash *= 16777619u;
        }
        return hash;
    }

    private sealed record CompiledAssignment(
        string PropertyName,
        ExpressionSyntax ValueExpression);

    private sealed class CompileStyleTarget(
        string @namespace,
        IReadOnlyList<string> typeChain,
        string typeName,
        string methodName,
        string applyMethodName,
        string applyAccessibility,
        string applyParameterType,
        string applyParameterName,
        string cssClassName,
        List<CompiledAssignment> assignments,
        List<Diagnostic> diagnostics)
    {
        public string Namespace { get; } = @namespace;
        public IReadOnlyList<string> TypeChain { get; } = typeChain;
        public string TypeName { get; } = typeName;
        public string MethodName { get; } = methodName;
        public string ApplyMethodName { get; } = applyMethodName;
        public string ApplyAccessibility { get; } = applyAccessibility;
        public string ApplyParameterType { get; } = applyParameterType;
        public string ApplyParameterName { get; } = applyParameterName;
        public string CssClassName { get; } = cssClassName;
        public List<CompiledAssignment> Assignments { get; } = assignments;
        public List<Diagnostic> Diagnostics { get; } = diagnostics;
        public bool HasErrors => Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error);
        public string HintPrefix => string.Join(".", TypeChain);
    }
}
