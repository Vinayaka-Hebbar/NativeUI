using BenchmarkDotNet.Attributes;
using NativeUI.Controls;
using NativeUI.Core;
using NativeUI.Styling;

namespace NativeUI.Benchmarks;

/// <summary>
/// Isolated managed-only benchmarks for <see cref="BindableObject"/> property access,
/// change notifications, <see cref="StyleClass"/> conversion, and <see cref="UIElement.InvalidateStyle"/>.
/// </summary>
[MemoryDiagnoser]
public class BindableObjectBenchmarks
{
    private Text _plainText = null!;
    private Text _styledText = null!;
    private Style _standaloneStyle = null!;
    private TestBindable _notifyTarget = null!;
    private StyleClass _prebuiltClass = null!;
    private string _idA = null!;
    private string _idB = null!;
    private int _toggle;

    [GlobalSetup]
    public void Setup()
    {
        _idA = "node-a";
        _idB = "node-b";
        _prebuiltClass = "item";

        _plainText = new Text { Value = "Initial", Id = _idA };
        _styledText = new Text
        {
            Value = "Initial",
            Id = _idA,
            Class = _prebuiltClass,
            Style = new Style { Opacity = 1.0 }
        };

        _standaloneStyle = new Style { Opacity = 1.0 };

        _notifyTarget = new TestBindable();
        _notifyTarget.SetValue(TestBindable.LabelProperty, _idA);
        _notifyTarget.PropertyChanged += static (_, _) => { };
    }

    [Benchmark]
    public string GetValue_StoredReferenceType()
    {
        return _plainText.GetValue(Text.ValueProperty);
    }

    [Benchmark]
    public string? GetValue_DefaultFallback()
    {
        return _plainText.GetValue(Text.AriaLabelProperty);
    }

    [Benchmark]
    public double? GetValue_StoredValueType()
    {
        return _standaloneStyle.GetValue(Style.OpacityProperty);
    }

    [Benchmark]
    public bool SetValue_Changed_ReferenceType_NoListeners()
    {
        _toggle++;
        string next = (_toggle & 1) == 0 ? _idA : _idB;
        return _plainText.SetValue(UIElement.IdProperty, next);
    }

    [Benchmark]
    public bool SetValue_Unchanged_ReferenceType()
    {
        return _plainText.SetValue(UIElement.IdProperty, _idA);
    }

    [Benchmark]
    public bool SetValue_Changed_NullableDouble_NoListeners()
    {
        _toggle++;
        double next = (_toggle & 1) == 0 ? 0.8 : 0.9;
        return _standaloneStyle.SetValue(Style.OpacityProperty, next);
    }

    [Benchmark]
    public bool SetValue_Unchanged_NullableDouble()
    {
        return _standaloneStyle.SetValue(Style.OpacityProperty, 1.0);
    }

    [Benchmark]
    public bool SetValue_Changed_WithPropertyChangedSubscriber()
    {
        _toggle++;
        string next = (_toggle & 1) == 0 ? _idA : _idB;
        return _notifyTarget.SetValue(TestBindable.LabelProperty, next);
    }

    [Benchmark]
    public StyleClass StyleClass_ImplicitStringConversion()
    {
        return "item";
    }

    [Benchmark]
    public void UIElement_InvalidateStyle_NoInlineStyle()
    {
        _plainText.InvalidateStyle();
    }

    [Benchmark]
    public void UIElement_InvalidateStyle_WithInlineStyle()
    {
        _styledText.InvalidateStyle();
    }

    [Benchmark]
    public Text Control_CreateText_WithPrebuiltClass()
    {
        return new Text { Value = "Initial", Id = _idA, Class = _prebuiltClass };
    }

    [Benchmark]
    public Text Control_CreateText_WithStringClass()
    {
        return new Text { Value = "Initial", Id = _idA, Class = "item" };
    }

    private sealed class TestBindable : BindableObject
    {
        public static readonly BindableProperty<string> LabelProperty =
            BindableProperty.Create<TestBindable, string>(nameof(Label), defaultValue: string.Empty);

        public string Label
        {
            get => GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }
    }
}
