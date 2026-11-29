using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NativeUI.Controls;
using NativeUI.Css;
using NativeUI.Media;
using System.Reflection;
using NativeUI.Css.Compiler;
using NativeUI.Tests;

int exitCode = TestRunner.RunSuite("NativeUI.Css.Compiler.Tests",
[
    ("CssTokenizer and CssParser build structured AST with comment trivia and @media rules", TestCssTokenizerAndParserAst),
    ("CssValidator visitor validates rules and reports diagnostics on invalid properties/values", TestCssValidatorVisitorDiagnostics),
    ("CssEmitter uses Roslyn SyntaxFactory to emit clean C# without global:: clutter", TestCssEmitterCleanSyntaxFactoryOutput),
    ("CssParser compiles hover, descendant, universal, and ::selection selectors", TestStateAndDescendantSelectors),
    ("CssValidator diagnoses unsupported pseudo-selectors, combinators, and ::selection properties", TestUnsupportedSelectorDiagnostics),
    ("CssEmitter translates only type selectors for browser CSS and emits selector metadata", TestBrowserCssAndSelectorEmission),
    ("CssEmitter compiles cursor property and active/disabled pseudo-classes", TestButtonAndCursorCssEmission),
    ("Browser CSS gates color-scheme rules on the root's theme instead of the OS preference", TestBrowserCssThemeRules),
    ("Browser CSS with a view scope matches only that view, except :root and @keyframes rules", TestBrowserCssViewScope),
    ("CssEmitter compiles width: fit-content and rejects it on other properties", TestFitContentWidthEmission),
    ("CssEmitter compiles position relative, absolute, fixed, and offset lengths", TestPositionAndOffsetsCssEmission),
    ("CssCompiler compiles platform-specific styling rules", TestPlatformSpecificStyling),
    ("Anchor declarations compile against framework types and apply to styles", TestAnchorCompilation),
    ("Invalid anchor syntax reports NCSS003", TestInvalidAnchors),
    ("CompileStyleGenerator emits StyleSheetRegistry registration and Apply partial method", TestCompileStyleGenerator)
]);

return exitCode;

static void TestCssTokenizerAndParserAst()
{
    string css = TestRunner.ReadFixture("SampleTheme.css");
    CssStylesheetNode ast = CssParser.Parse("SampleTheme.css", css);

    Assert.Equal(4, ast.Statements.Count);
    Assert.True(ast.Statements[0] is CssStyleRuleNode);
    Assert.True(ast.Statements[1] is CssMediaRuleNode);
    Assert.True(ast.Statements[2] is CssStyleRuleNode);
    Assert.True(ast.Statements[3] is CssStyleRuleNode);
}

static void TestCssValidatorVisitorDiagnostics()
{
    string invalidCss = TestRunner.ReadFixture("InvalidTheme.css");
    CssStylesheetNode ast = CssParser.Parse("InvalidTheme.css", invalidCss);
    ValidatedCssStylesheet validated = CssValidator.Validate(ast);

    Assert.True(validated.Diagnostics.Any(static d => d.Id == "NCSS002"), "Expected unsupported CSS property error NCSS002.");
    Assert.True(validated.Diagnostics.Any(static d => d.Id == "NCSS003"), "Expected invalid CSS value error NCSS003.");
}

static void TestCssEmitterCleanSyntaxFactoryOutput()
{
    string css = TestRunner.ReadFixture("SampleTheme.css");
    CssStylesheetNode ast = CssParser.Parse("SampleTheme.css", css);
    ValidatedCssStylesheet validated = CssValidator.Validate(ast);

    Assert.Equal(0, validated.Diagnostics.Count);

    string emittedCSharp = CssEmitter.Emit(validated, string.Empty, "NativeUI.Sample.Shared", Accessibility.Public);

    Assert.Contains("using NativeUI.Css;", emittedCSharp);
    Assert.Contains("using NativeUI.Media;", emittedCSharp);
    Assert.Contains("namespace NativeUI.Sample.Shared;", emittedCSharp);
    Assert.Contains("public partial class SampleThemeStyleSheet", emittedCSharp);
    Assert.Contains("public partial class SampleTheme", emittedCSharp);
    Assert.Contains("partial void AttachStyles()", emittedCSharp);
    Assert.Contains("StyleSheet = SampleThemeStyleSheet.Instance;", emittedCSharp);
    Assert.Contains("Color.FromOklch(", emittedCSharp);
    Assert.Contains("Color.FromHsl(", emittedCSharp);
    Assert.False(emittedCSharp.Contains("global::", StringComparison.Ordinal), "Generated C# must not contain global:: clutter.");

    string internalCSharp = CssEmitter.Emit(validated, string.Empty, "NativeUI.Sample.Shared", Accessibility.Internal);
    Assert.Contains("internal partial class SampleThemeStyleSheet", internalCSharp);
}

static void TestStateAndDescendantSelectors()
{
    ValidatedCssStylesheet validated = CssValidator.Validate(
        CssParser.Parse("HoverSelectors.css", TestRunner.ReadFixture("HoverSelectors.css")));

    Assert.Equal(0, validated.Diagnostics.Count);
    Assert.Equal(5, validated.Rules.Count);

    ValidatedCssRule hover = validated.Rules[0];
    Assert.Equal("text", hover.ElementType);
    Assert.Equal("Hover", hover.RequiredStates![0]);

    ValidatedCssRule descendant = validated.Rules[1];
    Assert.Equal(0, descendant.RequiredStates!.Count);
    Assert.Equal("card", descendant.Ancestors![0].Classes[0]);
    Assert.Equal("Hover", descendant.Ancestors[0].RequiredStates[0]);

    ValidatedCssRule selection = validated.Rules[2];
    Assert.Equal(CssParsedPseudoElement.Selection, selection.PseudoElement);
    Assert.Equal("view", selection.Ancestors![0].ElementType);
    Assert.Equal("card", selection.Ancestors[1].Classes[0]);

    ValidatedCssRule universal = validated.Rules[3];
    Assert.Null(universal.ElementType);
    Assert.Equal(0, universal.Classes.Count);
}

static void TestUnsupportedSelectorDiagnostics()
{
    Assert.True(HasDiagnostic(".a:visited { color: #ffffff; }", "NCSS004"), "Expected unsupported pseudo-class error.");
    Assert.True(HasDiagnostic(".a::before { color: #ffffff; }", "NCSS004"), "Expected unsupported pseudo-element error.");
    Assert.True(HasDiagnostic(".a > .b { color: #ffffff; }", "NCSS004"), "Expected unsupported child combinator error.");
    Assert.True(HasDiagnostic(".a + .b { color: #ffffff; }", "NCSS004"), "Expected unsupported next-sibling combinator error.");
    Assert.True(HasDiagnostic(".a ~ .b { color: #ffffff; }", "NCSS004"), "Expected unsupported subsequent-sibling combinator error.");
    Assert.True(HasDiagnostic(".a:has(.b) { color: #ffffff; }", "NCSS004"), "Expected unsupported :has() error.");
    Assert.True(HasDiagnostic(".a::selection .b { color: #ffffff; }", "NCSS004"), "Expected non-terminal ::selection error.");
    Assert.True(HasDiagnostic(".a::selection { font-size: 12px; }", "NCSS005"), "Expected unsupported ::selection property error.");
    Assert.True(HasDiagnostic(".a::selection { opacity: 0.5; }", "NCSS005"), "Expected unsupported ::selection property error.");
    Assert.False(HasDiagnostic(".a::selection { color: #ffffff; background-color: #000000; }", "NCSS005"));

    static bool HasDiagnostic(string css, string id)
    {
        ValidatedCssStylesheet validated = CssValidator.Validate(CssParser.Parse("Inline.css", css));
        return validated.Diagnostics.Any(d => d.Id == id);
    }
}

static void TestBrowserCssAndSelectorEmission()
{
    CssStylesheetNode ast = CssParser.Parse("HoverSelectors.css", TestRunner.ReadFixture("HoverSelectors.css"));
    ValidatedCssStylesheet validated = CssValidator.Validate(ast);
    string browserCss = BrowserCssEmitter.Emit(ast, viewScope: null);

    Assert.Contains("span.title:hover", browserCss);
    Assert.Contains("div .card:hover span.title::selection", browserCss);
    Assert.Contains(".text {", browserCss);
    Assert.Contains("text.title:hover", validated.RawCss);

    string emitted = CssEmitter.Emit(validated, browserCss, "NativeUI.Sample.Shared", Accessibility.Public);
    Assert.Contains("using NativeUI.Core;", emitted);
    Assert.Contains("State(ElementStates.Hover)", emitted);
    Assert.Contains("using System.Collections.Immutable;", emitted);
    Assert.Contains("CssSelector.Descendant(", emitted);
    Assert.Contains(".PseudoElement(\"selection\")", emitted);
    Assert.Contains("span.title:hover", emitted);
    Assert.False(emitted.Contains("text.title:hover {", StringComparison.Ordinal), "Stylesheet text must use browser type names.");
}

static void TestFitContentWidthEmission()
{
    ValidatedCssStylesheet valid = CssValidator.Validate(CssParser.Parse("Fit.css", ".fit { width: fit-content; }"));
    Assert.Equal(0, valid.Diagnostics.Count);
    Assert.Contains("[\"width\"] = new CssFitContentValue()", CssEmitter.Emit(valid, string.Empty, "TestApp", Accessibility.Public));

    ValidatedCssStylesheet invalid = CssValidator.Validate(CssParser.Parse("Fit.css", ".fit { height: fit-content; }"));
    Assert.True(invalid.Diagnostics.Count > 0, "fit-content is supported only on width.");
}

static void TestBrowserCssThemeRules()
{
    const string Css = """
        :root { --surface: #fff; }
        @media (prefers-color-scheme: dark) {
            :root { --surface: #000; }
            text.title, .card:hover { color: #fff; }
        }
        @media (prefers-color-scheme: light) {
            .card { color: #000; }
        }
        """;

    CssStylesheetNode ast = CssParser.Parse("Themed.css", Css);
    ValidatedCssStylesheet validated = CssValidator.Validate(ast);
    string browserCss = BrowserCssEmitter.Emit(ast, viewScope: null);

    Assert.Equal(0, validated.Diagnostics.Count);
    Assert.False(browserCss.Contains("@media", StringComparison.Ordinal), "Theme rules must not follow the OS preference.");
    Assert.Contains(":root { --surface: #fff; }", browserCss);
    Assert.Contains("native-ui[data-theme=\"dark\"] { --surface: #000; }", browserCss);
    Assert.Contains(":where(native-ui[data-theme=\"dark\"]) span.title, :where(native-ui[data-theme=\"dark\"]) .card:hover { color: #fff; }", browserCss);
    Assert.Contains(":where(native-ui[data-theme=\"light\"]) .card { color: #000; }", browserCss);
    Assert.Contains("@media (prefers-color-scheme: dark)", validated.RawCss);
}

static void TestBrowserCssViewScope()
{
    const string Css = """
        :root { --surface: #fff; }
        @media (prefers-color-scheme: dark) {
            :root { --surface: #000; }
            .page { color: #fff; }
        }
        @keyframes fade { from { opacity: 0; } to { opacity: 1; } }
        .page { color: #000; }
        Popover::part(content) { padding: 16px; }
        Popover[data-starting-style]::part(content) { opacity: 0; }
        .page text.title:hover { color: #111; }
        """;
    const string Scope = ":where([data-nui-view-scope=\"v0a1b2c3d\"], [data-nui-view-scope=\"v0a1b2c3d\"] *)";

    CssStylesheetNode view = CssParser.Parse("PopupSampleView.xaml.css", Css);
    string browserCss = BrowserCssEmitter.Emit(view, "v0a1b2c3d");

    Assert.Contains(":root { --surface: #fff; }", browserCss);
    Assert.Contains("native-ui[data-theme=\"dark\"] { --surface: #000; }", browserCss);
    Assert.Contains("@keyframes fade { from { opacity: 0; } to { opacity: 1; } }", browserCss);
    Assert.Contains($":where(native-ui[data-theme=\"dark\"]) .page{Scope} {{ color: #fff; }}", browserCss);
    Assert.Contains($".page{Scope} {{ color: #000; }}", browserCss);
    Assert.Contains($"nui-popover{Scope} :is(*, div):where([data-nui-part=\"content\"]) {{ padding: 16px; }}", browserCss);
    Assert.Contains($"nui-popover[data-starting-style]{Scope} :is(*, div):where([data-nui-part=\"content\"])", browserCss);
    Assert.Contains($".page{Scope} span.title:hover", browserCss);

    Assert.False(BrowserCssEmitter.Emit(view, viewScope: null).Contains("data-nui-view-scope", StringComparison.Ordinal), "A stylesheet without a view scope is not scoped.");
}

static void TestButtonAndCursorCssEmission()
{
    ValidatedCssStylesheet validated = CssValidator.Validate(
        CssParser.Parse("ButtonTheme.css", TestRunner.ReadFixture("ButtonTheme.css")));

    Assert.Equal(0, validated.Diagnostics.Count);
    string emitted = CssEmitter.Emit(validated, string.Empty, "NativeUI.Sample.Shared", Accessibility.Public);

    Assert.Contains("new CssCursorValue(Cursor.Pointer)", emitted);
    Assert.Contains("new CssCursorValue(Cursor.NotAllowed)", emitted);
    Assert.Contains(".State(ElementStates.Pressed)", emitted);
    Assert.Contains(".State(ElementStates.Disabled)", emitted);
}

static void TestPositionAndOffsetsCssEmission()
{
    const string css = """
        .badge {
            position: absolute;
            top: 10px;
            right: 15px;
        }
        .overlay {
            position: fixed;
            bottom: 0px;
            left: 20px;
        }
        """;

    ValidatedCssStylesheet validated = CssValidator.Validate(
        CssParser.Parse("PositionTheme.css", css));

    Assert.Equal(0, validated.Diagnostics.Count);
    string emitted = CssEmitter.Emit(validated, string.Empty, "NativeUI.Sample.Shared", Accessibility.Public);

    Assert.Contains("new CssPositionValue(Position.Absolute)", emitted);
    Assert.Contains("new CssPositionValue(Position.Fixed)", emitted);
    Assert.Contains("new CssLengthValue(10, CssLengthUnit.Px)", emitted);
    Assert.Contains("new CssLengthValue(15, CssLengthUnit.Px)", emitted);
    Assert.Contains("new CssLengthValue(0, CssLengthUnit.Px)", emitted);
    Assert.Contains("new CssLengthValue(20, CssLengthUnit.Px)", emitted);
}

static void TestPlatformSpecificStyling()
{
    const string css = """
        [data-platform="android"] .toolbar {
            height: 56px;
        }

        [data-platform="macos"] .toolbar {
            height: 56px;
        }

        [data-platform="web"] .toolbar {
            height: 44px;
        }
        """;

    ValidatedCssStylesheet validated = CssValidator.Validate(
        CssParser.Parse("PlatformTheme.css", css));

    Assert.Equal(0, validated.Diagnostics.Count);
    Assert.Equal(3, validated.Rules.Count);

    Assert.NotNull(validated.Rules[0].Ancestors);
    Assert.Equal("data-platform", validated.Rules[0].Ancestors![0].Attributes![0].Name);
    Assert.Equal("android", validated.Rules[0].Ancestors![0].Attributes![0].Value);

    Assert.NotNull(validated.Rules[1].Ancestors);
    Assert.Equal("data-platform", validated.Rules[1].Ancestors![0].Attributes![0].Name);
    Assert.Equal("macos", validated.Rules[1].Ancestors![0].Attributes![0].Value);

    Assert.NotNull(validated.Rules[2].Ancestors);
    Assert.Equal("data-platform", validated.Rules[2].Ancestors![0].Attributes![0].Name);
    Assert.Equal("web", validated.Rules[2].Ancestors![0].Attributes![0].Value);

    string emitted = CssEmitter.Emit(validated, string.Empty, "NativeUI.Sample.Shared", Accessibility.Public);
    Assert.Contains("CssSelector.Attribute(\"data-platform\", \"android\")", emitted);
    Assert.Contains("CssSelector.Attribute(\"data-platform\", \"macos\")", emitted);
    Assert.Contains("CssSelector.Attribute(\"data-platform\", \"web\")", emitted);
}


static void TestAnchorCompilation()
{
    ValidatedCssStylesheet validated = CssValidator.Validate(CssParser.Parse("AnchorTheme.css", TestRunner.ReadFixture("AnchorTheme.css")));
    Assert.Equal(0, validated.Diagnostics.Count);
    string generated = CssEmitter.Emit(validated, string.Empty, "AnchorTests");
    string[] platformAssemblies = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty).Split(Path.PathSeparator);
    IEnumerable<string> assemblies = platformAssemblies.Concat(new[]
    {
        typeof(View).Assembly.Location,
        typeof(CssStyleSheet).Assembly.Location,
        typeof(InsetValue).Assembly.Location
    }).Distinct(StringComparer.Ordinal);
    CSharpCompilation compilation = CSharpCompilation.Create("AnchorCompilation",
        new[]
        {
            CSharpSyntaxTree.ParseText(generated),
            CSharpSyntaxTree.ParseText("namespace AnchorTests; public partial class AnchorTheme : NativeUI.Controls.View { partial void AttachStyles(); }")
        },
        assemblies.Select(static path => MetadataReference.CreateFromFile(path)),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using MemoryStream output = new();
    Microsoft.CodeAnalysis.Emit.EmitResult result = compilation.Emit(output);
    Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
    Assembly assembly = Assembly.Load(output.ToArray());
    Type sheetType = assembly.GetType("AnchorTests.AnchorThemeStyleSheet", throwOnError: true) ?? throw new InvalidOperationException();
    CssStyleSheet sheet = (CssStyleSheet)(sheetType.GetProperty("Instance")?.GetValue(null) ?? throw new InvalidOperationException());
    View popup = new() { Class = "popup", StyleResolver = sheet };
    Assert.Equal("--trigger", popup.ComputedStyle.PositionAnchor);
    Assert.Equal(new PositionArea(PositionAreaTrack.End, PositionAreaTrack.SpanEnd), popup.ComputedStyle.PositionArea);
    Assert.Equal(InsetValue.Anchor(AnchorSide.Bottom, "--trigger"), popup.ComputedStyle.Top);
    Assert.Equal(2, popup.ComputedStyle.PositionTryFallbacks?.Length ?? 0);
    Assert.Equal(PositionTryTactic.FlipBlock | PositionTryTactic.FlipInline, popup.ComputedStyle.PositionTryFallbacks.GetValueOrDefault()[1]);
}

static void TestInvalidAnchors()
{
    ValidatedCssStylesheet validated = CssValidator.Validate(CssParser.Parse("InvalidAnchors.css", TestRunner.ReadFixture("InvalidAnchors.css")));
    Assert.Equal(9, validated.Diagnostics.Count(static diagnostic => diagnostic.Id == "NCSS003"));
}

static void TestCompileStyleGenerator()
{
    string source = """
        using NativeUI.Controls;
        using NativeUI.Core;
        using NativeUI.Layout;
        using NativeUI.Media;
        using NativeUI.Styling;

        namespace CompileStyleTests;

        public partial class SampleControl : NativeUI.Controls.View
        {
            [CompileStyle]
            private static Style ContentStyle() => new()
            {
                ZIndex = 2,
                Height = HeightValue.Percent(100),
                MinHeight = HeightValue.Pixels(0),
                OverflowX = Overflow.Hidden,
                OverflowY = Overflow.Hidden
            };

            public static partial void ApplyContentStyle(UIElement element);
        }
        """;

    string[] platformAssemblies = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
    IEnumerable<string> assemblies = platformAssemblies.Concat(new[]
    {
        typeof(View).Assembly.Location,
        typeof(CssStyleSheet).Assembly.Location,
        typeof(InsetValue).Assembly.Location
    }).Distinct(StringComparer.OrdinalIgnoreCase);

    CSharpCompilation compilation = CSharpCompilation.Create(
        "CompileStyleTestAsm",
        [CSharpSyntaxTree.ParseText(source)],
        assemblies.Select(static path => MetadataReference.CreateFromFile(path)),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    CompileStyleGenerator generator = new();
    GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation outputCompilation, out System.Collections.Immutable.ImmutableArray<Diagnostic> diagnostics);
    Assert.True(diagnostics.IsEmpty, string.Join(Environment.NewLine, diagnostics));

    using MemoryStream ms = new();
    Microsoft.CodeAnalysis.Emit.EmitResult emit = outputCompilation.Emit(ms);
    Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics));

    Assembly loaded = Assembly.Load(ms.ToArray());
    Type controlType = loaded.GetType("CompileStyleTests.SampleControl", throwOnError: true) ?? throw new InvalidOperationException();
    MethodInfo applyMethod = controlType.GetMethod("ApplyContentStyle", BindingFlags.Public | BindingFlags.Static) ?? throw new InvalidOperationException();

    NativeUI.Controls.View view = new() { Class = "existing" };
    applyMethod.Invoke(null, [view]);

    Assert.True(view.Classes.Contains("existing"), "Existing class should be preserved.");
    Assert.True(view.Classes.Any(static c => c.StartsWith("nui-cs-", StringComparison.Ordinal)), "Generated nui-cs-* class should be attached.");

    ComputedStyle resolved = CssStyleResolver.Instance.ResolveStyle(view);
    Assert.Equal(2, resolved.ZIndex);
    Assert.Equal(HeightValue.Percent(100), resolved.Height);
    Assert.Equal(HeightValue.Pixels(0), resolved.MinHeight);
    Assert.Equal(Overflow.Hidden, resolved.OverflowX);
    Assert.Equal(Overflow.Hidden, resolved.OverflowY);
}

[Fact]
public void CompileStyle_SupportsJustifyContentValues()
{
    const string source = """
        using NativeUI.Controls;
        using NativeUI.Css;

        namespace CompileStyleTests;

        public static partial class JustifyStyleHost
        {
            [CompileStyle(typeof(View))]
            private static partial void ApplyStart(View target, string css = "justify-content: flex-start;");

            [CompileStyle(typeof(View))]
            private static partial void ApplyCenter(View target, string css = "justify-content: center;");

            [CompileStyle(typeof(View))]
            private static partial void ApplyEnd(View target, string css = "justify-content: flex-end;");

            [CompileStyle(typeof(View))]
            private static partial void ApplyBetween(View target, string css = "justify-content: space-between;");

            [CompileStyle(typeof(View))]
            private static partial void ApplyAround(View target, string css = "justify-content: space-around;");

            [CompileStyle(typeof(View))]
            private static partial void ApplyEvenly(View target, string css = "justify-content: space-evenly;");
        }
        """;

    IReadOnlyList<string> platformAssemblies = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty)
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
    IEnumerable<string> assemblies = platformAssemblies.Concat(new[]
    {
        typeof(View).Assembly.Location,
        typeof(CssStyleSheet).Assembly.Location,
        typeof(JustifyContent).Assembly.Location
    }).Distinct(StringComparer.OrdinalIgnoreCase);

    CSharpCompilation compilation = CSharpCompilation.Create(
        "JustifyStyleTestAsm",
        [CSharpSyntaxTree.ParseText(source)],
        assemblies.Select(static path => MetadataReference.CreateFromFile(path)),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    CompileStyleGenerator generator = new();
    GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation outputCompilation, out System.Collections.Immutable.ImmutableArray<Diagnostic> diagnostics);
    Assert.True(diagnostics.IsEmpty, string.Join(Environment.NewLine, diagnostics));

    using MemoryStream ms = new();
    Microsoft.CodeAnalysis.Emit.EmitResult emit = outputCompilation.Emit(ms);
    Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics));

    Assembly loaded = Assembly.Load(ms.ToArray());
    Type hostType = loaded.GetType("CompileStyleTests.JustifyStyleHost", throwOnError: true) ?? throw new InvalidOperationException();

    (string Method, JustifyContent Expected)[] cases =
    [
        ("ApplyStart", JustifyContent.Start),
        ("ApplyCenter", JustifyContent.Center),
        ("ApplyEnd", JustifyContent.End),
        ("ApplyBetween", JustifyContent.SpaceBetween),
        ("ApplyAround", JustifyContent.SpaceAround),
        ("ApplyEvenly", JustifyContent.SpaceEvenly)
    ];

    foreach ((string methodName, JustifyContent expected) in cases)
    {
        View view = new();
        MethodInfo method = hostType.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static) ?? throw new InvalidOperationException();
        method.Invoke(null, [view]);
        Assert.Equal(expected, CssStyleResolver.Instance.ResolveStyle(view).JustifyContent);
    }
}
