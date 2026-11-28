using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace NativeUI.Web.Compiler;

internal sealed class ViewBuildContext
{
    public required SourceProductionContext Context { get; init; }
    public required Compilation Compilation { get; init; }
    public required string ViewClassName { get; init; }
    public required bool IsRouted { get; init; }
    public required MarkupCatalog Markup { get; init; }
    public required Dictionary<string, ModelSpec> Models { get; init; }
    public required Dictionary<string, EnumSpec> Enums { get; init; }
    public required Dictionary<string, string> GeneratedCssClasses { get; init; }
    public required IReadOnlyDictionary<string, string> SvgResources { get; init; }
    public string? ProjectDir { get; init; }
    public string? ViewScope { get; init; }
}

internal sealed class MarkupCatalog(
    Dictionary<string, ControlMarkupSpec> controlsByName,
    Dictionary<string, HtmlAttributeSpec> baseAttributes,
    Dictionary<string, CssPropertySpec> baseCssProperties)
{
    public Dictionary<string, ControlMarkupSpec> ControlsByName { get; } = controlsByName;
    public Dictionary<string, HtmlAttributeSpec> BaseAttributes { get; } = baseAttributes;
    public Dictionary<string, CssPropertySpec> BaseCssProperties { get; } = baseCssProperties;
}

internal sealed class ControlMarkupSpec(string tagName, string? role, bool isVoid)
{
    public string TagName { get; set; } = tagName;
    public string? Role { get; set; } = role;
    public bool IsVoid { get; set; } = isVoid;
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

internal sealed record HtmlAttributeSpec(
    string AttributeName,
    object? When,
    string? FixedValue,
    string? FormatterName);

internal sealed record CssPropertySpec(
    string CssName,
    int Unit,
    bool IsCustomProperty,
    string? FormatterName);

internal sealed record TypeSpec(string ShortName, string? Namespace, TypeSpec? Inner)
{
    public void CollectNamespaces(HashSet<string> target)
    {
        if (!string.IsNullOrEmpty(Namespace))
        {
            target.Add(Namespace!);
        }

        Inner?.CollectNamespaces(target);
    }
}

internal sealed class ModelSpec(string fullName)
{
    public string FullName { get; } = fullName;
    public Dictionary<string, TypeSpec> Properties { get; } = new(StringComparer.Ordinal);
}

internal sealed record EnumSpec(string FullName, List<string> Members);
