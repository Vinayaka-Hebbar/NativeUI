using System.Text;
using NativeUI.Controls;
using NativeUI.Controls.Web.Server;
using NativeUI.Core;
using NativeUI.Graphics;
using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Styling;
using NativeUI.Tests;

return TestRunner.RunSuite("NativeUI.Controls.Web.Server.Tests",
[
    ("Static SSR renders semantic HTML, classes, inline styles, and escapes text", RenderBasicTree),
    ("Static SSR renders CanvasView to inline SVG without WASM or Skia", RenderCanvasToSvg),
    ("Static SSR RenderDocument includes compiled base CSS and title", RenderFullDocument),
    ("Static SSR renders ARIA and state attributes for interactive controls", RenderControlStates),
    ("Static SSR renders document theme and table/tab layout attributes", RenderThemeAndTableRow),
    ("Interactive ServerPresentationSource dispatches routed events, diffs, and validates", ServerSessionEmitsIncrementalMutations),
    ("Server protocol queues unacknowledged batches, handles source theme, and renders session ID", ProtocolQueueThemeAndSessionId)
]);

static void RenderBasicTree()
{
    using View root = new()
    {
        Class = ["card"],
        Style = new Style { Padding = new Thickness(12) }
    };
    root.Children.Add(new Text { Value = "Hello <SSR> & \"World\"" });
    root.Children.Add(new Button { Text = "Save", IsEnabled = false });
    root.Children.Add(new Input { Placeholder = "Email", IsReadOnly = true });
    root.Children.Add(new Text { Value = "Hidden", IsVisible = false });

    string html = HtmlRenderer.Render(root);

    Assert.True(html.Contains("<div class=\"card\"", StringComparison.Ordinal));
    Assert.True(html.Contains("padding:12px;", StringComparison.Ordinal));
    Assert.True(html.Contains("<span>Hello &lt;SSR&gt; &amp; &quot;World&quot;</span>", StringComparison.Ordinal));
    Assert.True(html.Contains("<button disabled type=\"button\">Save</button>", StringComparison.Ordinal));
    Assert.True(html.Contains("<input type=\"text\" placeholder=\"Email\" readonly />", StringComparison.Ordinal));
    Assert.False(html.Contains("Hidden", StringComparison.Ordinal));
    Assert.False(html.Contains("data-node-id", StringComparison.Ordinal));
}

static void RenderCanvasToSvg()
{
    using CanvasView canvas = new()
    {
        Style = new Style { Width = 120, Height = 60 }
    };
    canvas.Draw += (_, args) =>
    {
        args.Context.DrawRectangle(new Rect(10, 10, 40, 20), new Paint(Color.FromRgbBytes(255, 0, 0), 1));
    };

    string html = HtmlRenderer.Render(canvas);

    Assert.True(html.Contains("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"120\" height=\"60\" viewBox=\"0 0 120 60\">", StringComparison.Ordinal));
    Assert.True(html.Contains("<rect x=\"10\" y=\"10\" width=\"40\" height=\"20\" fill=\"#ff0000\" />", StringComparison.Ordinal));
    Assert.True(html.Contains("</svg>", StringComparison.Ordinal));
}

static void RenderFullDocument()
{
    using View root = new();
    root.Children.Add(new Text { Value = "SSR Page" });
    using StringWriter writer = new();

    HtmlRenderer.RenderDocument(root, writer, new HtmlDocumentOptions { Title = "My <Title>" });
    string doc = writer.ToString();

    Assert.True(doc.StartsWith("<!DOCTYPE html><html><head>", StringComparison.Ordinal));
    Assert.True(doc.Contains("<title>My &lt;Title&gt;</title>", StringComparison.Ordinal));
    Assert.True(doc.Contains("<link rel=\"stylesheet\" href=\"/_nativeui/styles.css\" />", StringComparison.Ordinal));
    Assert.True(doc.Contains("<body><native-ui><div><span>SSR Page</span></div></native-ui></body></html>", StringComparison.Ordinal));
    Assert.True(HtmlRenderer.RenderStyleSheet().Length > 0);
}

static void RenderControlStates()
{
    using View root = new();
    root.Children.Add(new CheckBox { IsChecked = true });
    root.Children.Add(new Switch { IsChecked = false });
    root.Children.Add(new ProgressBar { Maximum = 100, Value = 42 });

    string html = HtmlRenderer.Render(root);

    Assert.True(html.Contains("role=\"checkbox\" aria-checked=\"true\" data-checked", StringComparison.Ordinal));
    Assert.True(html.Contains("role=\"switch\" aria-checked=\"false\"", StringComparison.Ordinal));
    Assert.True(html.Contains("role=\"progressbar\" aria-valuemin=\"0\" aria-valuemax=\"100\" aria-valuenow=\"42\"", StringComparison.Ordinal));
}

static void RenderThemeAndTableRow()
{
    using View root = new();
    root.Children.Add(new Grid { Columns = [GridLength.Pixels(100), GridLength.Star(1)] });
    root.Children.Add(new Separator());
    using StringWriter writer = new();

    HtmlRenderer.RenderDocument(root, writer, new HtmlDocumentOptions { Theme = Theme.Dark });
    string doc = writer.ToString();

    Assert.True(doc.Contains("<native-ui data-theme=\"dark\">", StringComparison.Ordinal));
    Assert.True(doc.Contains("display:grid;grid-template-columns:100px 1fr;", StringComparison.Ordinal));
    Assert.True(doc.Contains("role=\"separator\"", StringComparison.Ordinal));
}

static void ServerSessionEmitsIncrementalMutations()
{
    using View root = new();
    Text status = new() { Value = "Idle" };
    Button button = new() { Text = "Run", Class = ["btn"] };
    button.Click += (_, _) => status.Value = "Clicked";
    Input disabledInput = new() { IsEnabled = false, Value = "Locked" };
    Input readOnlyInput = new() { IsReadOnly = true, Value = "Fixed" };
    Input editableInput = new() { Value = "Start" };
    root.Children.Add(status);
    root.Children.Add(button);
    root.Children.Add(disabledInput);
    root.Children.Add(readOnlyInput);
    root.Children.Add(editableInput);

    using ServerPresentationSource source = new(root);
    string initial = Encoding.UTF8.GetString(source.TakePendingBatch().Span);
    Assert.True(initial.Contains("[1,1,\"div\"]", StringComparison.Ordinal));
    Assert.True(initial.Contains("\"Idle\"", StringComparison.Ordinal));

    int buttonId = source.GetNodeId(button);
    source.DispatchClientEvent(Encoding.UTF8.GetBytes($"[2,{buttonId},1,0,0,1,0]"));
    source.DispatchClientEvent(Encoding.UTF8.GetBytes($"[2,{buttonId},2,0,0,0,0]"));

    string incremental = Encoding.UTF8.GetString(source.TakePendingBatch().Span);
    Assert.Equal("Clicked", status.Value);
    Assert.True(incremental.Contains($"[10,{source.GetNodeId(status)},\"Clicked\"]", StringComparison.Ordinal));
    Assert.False(incremental.Contains("\"btn\"", StringComparison.Ordinal));

    source.DispatchClientEvent(Encoding.UTF8.GetBytes($"[4,{source.GetNodeId(disabledInput)},\"Hacked\"]"));
    source.DispatchClientEvent(Encoding.UTF8.GetBytes($"[4,{source.GetNodeId(readOnlyInput)},\"Hacked\"]"));
    Assert.Equal("Locked", disabledInput.Value);
    Assert.Equal("Fixed", readOnlyInput.Value);

    source.DispatchClientEvent(Encoding.UTF8.GetBytes($"[4,{source.GetNodeId(editableInput)},\"Typed\"]"));
    Assert.Equal("Typed", editableInput.Value);
    Assert.True(source.TakePendingBatch().IsEmpty);

    using NativeUI.Controls.Shapes.Path icon = new()
    {
        Data = PathGeometry.Parse("M0 0 L10 10"),
        Stroke = new SolidColorBrush(Color.FromRgbBytes(255, 0, 0))
    };
    using ServerPresentationSource svgSource = new(icon);
    string svgBatch = Encoding.UTF8.GetString(svgSource.TakePendingBatch().Span);
    Assert.True(svgBatch.Contains("[2,", StringComparison.Ordinal));
    Assert.True(svgBatch.Contains("\"path\"", StringComparison.Ordinal));

    using TabControl tabs = new();
    TabItem firstTab = new() { Header = "First", Content = new Text { Value = "One" } };
    TabItem secondTab = new() { Header = "Second", Content = new Text { Value = "Two" } };
    tabs.Items.Add(firstTab);
    tabs.Items.Add(secondTab);
    using ServerPresentationSource tabSource = new(tabs);
    tabSource.TakePendingBatch();
    tabSource.DispatchClientEvent(Encoding.UTF8.GetBytes($"[2,{tabSource.GetNodeId(secondTab)},1,0,0,1,0]"));
    Assert.Equal(1, tabs.SelectedIndex);

    using View resetView = new();
    Text temp = new() { Value = "Temp" };
    resetView.Children.Add(temp);
    using ServerPresentationSource resetSource = new(resetView);
    int tempId = resetSource.GetNodeId(temp);
    resetSource.TakePendingBatch();
    resetView.Children.Clear();
    string resetBatch = Encoding.UTF8.GetString(resetSource.TakePendingBatch().Span);
    Assert.True(resetBatch.Contains($"[5,{tempId}]", StringComparison.Ordinal));
    Assert.Equal(0, resetSource.GetNodeId(temp));
}

static void ProtocolQueueThemeAndSessionId()
{
    RenderBatchQueue queue = new(2);
    (long firstId, byte[] _) = queue.Enqueue([1]);
    (long secondId, byte[] _) = queue.Enqueue([2]);
    Assert.Equal(1L, firstId);
    Assert.Equal(2L, secondId);
    Assert.True(queue.IsFull);

    queue.Acknowledge(1);
    Assert.False(queue.IsFull);
    Assert.Equal(1, queue.Count);
    queue.Acknowledge(2);
    Assert.Equal(0, queue.Count);

    using View themedRoot = new();
    using ServerPresentationSource themedSource = new(themedRoot);
    themedSource.TakePendingBatch();
    themedSource.RequestedTheme = Theme.Dark;
    string themeBatch = Encoding.UTF8.GetString(themedSource.TakePendingBatch().Span);
    Assert.True(themeBatch.Contains("[6,0,\"data-theme\",\"dark\"]", StringComparison.Ordinal));

    long acked = 0;
    themedSource.BatchAcknowledged += id => acked = id;
    themedSource.DispatchClientEvent("[1,42]"u8);
    Assert.Equal(42L, acked);

    using View docRoot = new();
    using StringWriter docWriter = new();
    HtmlRenderer.RenderDocument(docRoot, docWriter, new HtmlDocumentOptions { SessionId = "abc123" });
    Assert.True(docWriter.ToString().Contains("data-session-id=\"abc123\"", StringComparison.Ordinal));
}
