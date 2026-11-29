using BenchmarkDotNet.Attributes;
using NativeUI.Controls;
using NativeUI.Controls.Web;
using NativeUI.Styling;

namespace NativeUI.Benchmarks;

/// <summary>
/// Managed-only (.NET host, headless <see cref="HtmlDomElement"/> without browser DOM interop) benchmarks.
/// </summary>
[MemoryDiagnoser]
public class DomBenchmarks
{
    private const int ElementCount = 10_000;

    private StackPanel _mountedPanel = null!;
    private Text[] _items = null!;
    private Style[] _styles = null!;
    private string[] _ids = null!;
    private string[] _idsAlt = null!;
    private HtmlDomRoot _domRoot = null!;
    private HtmlDomElement[] _peers = null!;
    private CachedPeerState[] _cachedStates = null!;
    private int _toggle;

    [GlobalSetup]
    public void Setup()
    {
        _mountedPanel = new StackPanel();
        _items = new Text[ElementCount];
        _styles = new Style[ElementCount];
        _ids = new string[ElementCount];
        _idsAlt = new string[ElementCount];
        _peers = new HtmlDomElement[ElementCount];
        _cachedStates = new CachedPeerState[ElementCount];

        for (int i = 0; i < ElementCount; i++)
        {
            _ids[i] = $"n{i}";
            _idsAlt[i] = $"u{i}";
            Style style = new() { Opacity = 1.0 };
            Text text = new() { Value = "Initial", Id = _ids[i], Class = "item", Style = style };
            _items[i] = text;
            _styles[i] = style;
            _mountedPanel.Children.Add(text);
        }

        _domRoot = new HtmlDomRoot();
        _domRoot.MountHeadless(_mountedPanel);
        for (int i = 0; i < ElementCount; i++)
        {
            _peers[i] = (HtmlDomElement)_items[i].Handler!;
            _cachedStates[i] = new CachedPeerState();
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _domRoot.Dispose();
    }

    [Benchmark]
    public StackPanel CreateControls10k()
    {
        StackPanel panel = new();
        for (int i = 0; i < ElementCount; i++)
        {
            panel.Children.Add(new Text { Value = "Initial", Id = _ids[i], Class = "item" });
        }

        return panel;
    }

    [Benchmark]
    public void CreateAndMountHeadless10k()
    {
        StackPanel panel = new();
        for (int i = 0; i < ElementCount; i++)
        {
            panel.Children.Add(new Text { Value = "Initial", Id = _ids[i], Class = "item" });
        }

        using HtmlDomRoot domRoot = new();
        domRoot.MountHeadless(panel);
        domRoot.Unmount();
    }

    [Benchmark]
    public void DirectChangedUpdates10k()
    {
        _toggle++;
        string suffix = (_toggle & 1) == 0 ? "a" : "b";
        string opacity = (_toggle & 1) == 0 ? "0.8" : "0.9";
        for (int i = 0; i < ElementCount; i++)
        {
            HtmlDomElement peer = _peers[i];
            peer.SetAttribute("data-state", suffix);
            peer.SetStyleProperty("opacity", opacity);
            peer.SetClassName(suffix);
            peer.SetTextContent(suffix);
        }
    }

    [Benchmark]
    public void DirectRedundantUpdates10k()
    {
        for (int i = 0; i < ElementCount; i++)
        {
            HtmlDomElement peer = _peers[i];
            peer.SetAttribute("data-state", "same");
            peer.SetStyleProperty("opacity", "0.8");
            peer.SetClassName("item");
            peer.SetTextContent("Initial");
        }
    }

    [Benchmark]
    public void CachedChangedUpdates10k()
    {
        _toggle++;
        string suffix = (_toggle & 1) == 0 ? "a" : "b";
        string opacity = (_toggle & 1) == 0 ? "0.8" : "0.9";
        for (int i = 0; i < ElementCount; i++)
        {
            CachedPeerState cache = _cachedStates[i];
            HtmlDomElement peer = _peers[i];
            cache.SetAttribute(peer, "data-state", suffix);
            cache.SetStyleProperty(peer, "opacity", opacity);
            cache.SetClassName(peer, suffix);
            cache.SetTextContent(peer, suffix);
        }
    }

    [Benchmark]
    public void CachedRedundantUpdates10k()
    {
        for (int i = 0; i < ElementCount; i++)
        {
            CachedPeerState cache = _cachedStates[i];
            HtmlDomElement peer = _peers[i];
            cache.SetAttribute(peer, "data-state", "same");
            cache.SetStyleProperty(peer, "opacity", "0.8");
            cache.SetClassName(peer, "item");
            cache.SetTextContent(peer, "Initial");
        }
    }

    [Benchmark]
    public void UpstreamChangedUpdates10k()
    {
        _toggle++;
        bool even = (_toggle & 1) == 0;
        string[] ids = even ? _ids : _idsAlt;
        double opacity = even ? 0.8 : 0.9;
        string className = even ? "item a" : "item b";
        string value = even ? "UpdatedA" : "UpdatedB";
        for (int i = 0; i < ElementCount; i++)
        {
            Text item = _items[i];
            item.Id = ids[i];
            _styles[i].Opacity = opacity;
            item.Class = className;
            item.Value = value;
        }
    }

    [Benchmark]
    public void UpstreamRedundantUpdates10k()
    {
        for (int i = 0; i < ElementCount; i++)
        {
            Text item = _items[i];
            item.Id = _ids[i];
            _styles[i].Opacity = 1.0;
            item.Class = "item";
            item.Value = "Initial";
        }
    }

    private sealed class CachedPeerState
    {
        private readonly Dictionary<string, string?> _attrs = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string?> _styles = new(StringComparer.Ordinal);
        private string? _className;
        private string? _text;

        internal void SetAttribute(HtmlDomElement peer, string name, string? value)
        {
            if (_attrs.TryGetValue(name, out string? prev) && string.Equals(prev, value, StringComparison.Ordinal))
            {
                return;
            }

            _attrs[name] = value;
            peer.SetAttribute(name, value);
        }

        internal void SetStyleProperty(HtmlDomElement peer, string name, string? value)
        {
            if (_styles.TryGetValue(name, out string? prev) && string.Equals(prev, value, StringComparison.Ordinal))
            {
                return;
            }

            _styles[name] = value;
            peer.SetStyleProperty(name, value);
        }

        internal void SetClassName(HtmlDomElement peer, string className)
        {
            if (string.Equals(_className, className, StringComparison.Ordinal))
            {
                return;
            }

            _className = className;
            peer.SetClassName(className);
        }

        internal void SetTextContent(HtmlDomElement peer, string text)
        {
            if (string.Equals(_text, text, StringComparison.Ordinal))
            {
                return;
            }

            _text = text;
            peer.SetTextContent(text);
        }
    }
}
