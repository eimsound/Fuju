using System.Text.Json;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Typography;
using Fuju.Web;

namespace Fuju.Web.Tests.Accessibility;

[TestClass]
public sealed class WebAccessibilityTests
{
    [TestMethod]
    public void MapsSemanticRolesToAriaRolesAndHtmlTags()
    {
        Assert.AreEqual(("button", "button", null), WebAccessibility.MapRole(SemanticRole.Button));
        Assert.AreEqual(("input", "checkbox", "checkbox"), WebAccessibility.MapRole(SemanticRole.CheckBox));
        Assert.AreEqual(("input", "textbox", "text"), WebAccessibility.MapRole(SemanticRole.TextInput));
        Assert.AreEqual(("textarea", "textbox", null), WebAccessibility.MapRole(SemanticRole.MultilineTextInput));
        Assert.AreEqual(("input", "textbox", "password"), WebAccessibility.MapRole(SemanticRole.PasswordInput));
        Assert.AreEqual(("input", "slider", "range"), WebAccessibility.MapRole(SemanticRole.Slider));
        Assert.AreEqual(("h2", "heading", null), WebAccessibility.MapRole(SemanticRole.Heading, level: 2));
        Assert.AreEqual(("button", "combobox", null), WebAccessibility.MapRole(SemanticRole.ComboBox));
        Assert.AreEqual(("div", "dialog", null), WebAccessibility.MapRole(SemanticRole.Dialog));
        Assert.AreEqual(("button", "menuitem", null), WebAccessibility.MapRole(SemanticRole.MenuItem));
    }

    [TestMethod]
    public void SerializesWindowAccessibilitySnapshotToJsonWithFocusAndStates()
    {
        var platform = new StubPlatform();
        var app = new TestApp(() => UI.Column(
            UI.Text("Title Header").Heading(1),
            UI.Text("Submit").Clickable(() => { }).Role(SemanticRole.Button),
            UI.Text("Agree").Checkable(() => true, _ => { }).Role(SemanticRole.CheckBox)
        ));

        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();
        platform.Window!.Accessibility?.Tree.RequestActivation();
        platform.Window!.Events.OnFrame(TimeSpan.Zero);

        AccessibilityTree tree = platform.Window!.Accessibility?.Tree
            ?? throw new AssertFailedException("Expected window to connect accessibility.");
        AccessibleElement? root = tree.ReadRoot();
        Assert.IsNotNull(root);

        ulong buttonId = root!.DescendantsAndSelf().First(e => e.Role == SemanticRole.Button).Id;
        string json = WebAccessibility.SerializeTree(root, buttonId);

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement rootEl = doc.RootElement;
        Assert.AreEqual("region", rootEl.GetProperty("role").GetString());
        Assert.AreEqual("Accessible Demo", rootEl.GetProperty("name").GetString());

        List<JsonElement> all = Collect(rootEl).ToList();
        Assert.IsTrue(all.Any(e => e.TryGetProperty("tag", out var t) && t.GetString() == "h1" && e.GetProperty("role").GetString() == "heading"));
        Assert.IsTrue(all.Any(e =>
            e.TryGetProperty("role", out var r) && r.GetString() == "button" &&
            e.TryGetProperty("focused", out var f) && f.GetBoolean() &&
            e.TryGetProperty("clickable", out var c) && c.GetBoolean()));
        Assert.IsTrue(all.Any(e =>
            e.TryGetProperty("role", out var r) && r.GetString() == "checkbox" &&
            e.TryGetProperty("checked", out var c) && c.GetString() == "true"));
    }

    [TestMethod]
    public void SerializesBoundsRelativeToTheParentElement()
    {
        // The mirror nests each element in its parent's, positioned absolutely: a child at the window's (40, 30) inside a
        // group at (24, 20) is written at (16, 10), or a screen reader would see it at (64, 50).
        var platform = new StubPlatform();
        var app = new TestApp(() => UI.Column(
                UI.Column(UI.Text("Inner").Clickable(() => { }).Role(SemanticRole.Button))
                    .Padding(start: 16, top: 10)
                    .Role(SemanticRole.Group)
                    .AccessibleName("Group"))
            .Padding(start: 24, top: 20));

        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();
        platform.Window!.Accessibility?.Tree.RequestActivation();
        platform.Window!.Events.OnFrame(TimeSpan.Zero);

        AccessibleElement root = platform.Window!.Accessibility!.Tree.ReadRoot()!;
        AccessibleElement group = root.DescendantsAndSelf().First(e => e.Role == SemanticRole.Group);
        AccessibleElement button = root.DescendantsAndSelf().First(e => e.Role == SemanticRole.Button);
        Assert.AreEqual(40f, button.Bounds.X);
        Assert.AreEqual(30f, button.Bounds.Y);

        using JsonDocument doc = JsonDocument.Parse(WebAccessibility.SerializeTree(root, 0));
        JsonElement groupEl = Collect(doc.RootElement).First(e => e.TryGetProperty("role", out var r) && r.GetString() == "group");
        JsonElement buttonEl = Collect(groupEl).First(e => e.TryGetProperty("role", out var r) && r.GetString() == "button");
        Assert.AreEqual(group.Bounds.X, groupEl.GetProperty("bounds")[0].GetDouble(), 0.05);
        Assert.AreEqual(group.Bounds.Y, groupEl.GetProperty("bounds")[1].GetDouble(), 0.05);
        Assert.AreEqual(16, buttonEl.GetProperty("bounds")[0].GetDouble(), 0.05);
        Assert.AreEqual(10, buttonEl.GetProperty("bounds")[1].GetDouble(), 0.05);
    }

    private sealed class TestApp(Func<Node> content) : App
    {
        protected override Window MainWindow() => Window("Accessible Demo", content);
    }

    private static IEnumerable<JsonElement> Collect(JsonElement node)
    {
        yield return node;
        if (node.TryGetProperty("children", out JsonElement children))
        {
            foreach (JsonElement child in children.EnumerateArray())
            {
                foreach (JsonElement nested in Collect(child))
                    yield return nested;
            }
        }
    }

    private sealed class StubPlatform : IPlatform
    {
        public StubWindow? Window { get; private set; }
        public ITextSystem TextSystem { get; } = new StubTextSystem();

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) =>
            Window = new StubWindow(options.Size, events);

        public void Run(Action onReady) => onReady();
        public void Quit() { }
        public void Post(Action action) => action();
    }

    private sealed class StubWindow(Size size, IWindowEvents events) : IPlatformWindow
    {
        public StubAccessibility? Accessibility { get; private set; }
        public IWindowEvents Events => events;
        public Size Size => size;
        public float Scale => 1f;
        public PixelSize PixelSize => new((int)size.Width, (int)size.Height);
        public IRenderer Renderer { get; } = new StubRenderer();
        public void RequestFrame() { }
        public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree) => Accessibility = new StubAccessibility(tree);
        public void Close() => events.OnClosed();
        public void Dispose() { }
    }

    private sealed class StubAccessibility(AccessibilityTree tree) : IPlatformAccessibility
    {
        public AccessibilityTree Tree => tree;
        public void TreeChanged() { }
        public void Dispose() { }
    }

    private sealed class StubRenderer : IRenderer
    {
        private uint _nextId = 1;
        public int MaxTextureSize => 4096;
        public void Resize(PixelSize size) { }
        public void Render(Scene scene, Color clear) { }
        public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba) { }
        public TextureId CreateTexture(PixelSize size, TextureFormat format) => new(_nextId++);
        public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels) { }
        public void DestroyTexture(TextureId texture) { }
        public void Dispose() { }
    }

    private sealed class StubTextSystem : ITextSystem
    {
        public FontId ResolveFont(in FontDescriptor descriptor) => new(1);

        public FontMetrics GetFontMetrics(FontId font, float size) =>
            new(size * 0.8f, size * 0.2f, 0, size * 0.1f, 1f, size * 0.3f, 1f);

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
        {
            float advance = run.Size * 0.5f;
            float total = 0f;
            int end = run.Start + run.Length;
            for (int i = run.Start; i < end; i++)
            {
                output.Add(new ShapedGlyph { Font = run.Font, Glyph = (ushort)(i + 1), X = total, Y = 0, Cluster = i });
                total += advance;
            }
            output.EndRun(total);
        }

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX) =>
            default;
    }
}
