using System.Text;
using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju.Web.TestApp;

/// <summary>
/// A window driven directly by the platform, without the core: it records every event it receives as one line of
/// text (read by the tests through <see cref="TestApi.Events"/>) and draws a fixed scene in device pixels.
/// </summary>
/// <remarks>
/// Keys it handles (returns true for): <c>h</c>, Tab, and the primary modifier with C (writes "fuju-copy" to the
/// clipboard) or V (reads the clipboard). Everything else goes on to the browser.
/// </remarks>
internal sealed class EventWindow(WebPlatform platform) : IWindowEvents
{
    private readonly Scene _scene = new();
    private readonly List<string> _log = [];
    private readonly StringBuilder _line = new();

    public IPlatformWindow? Window { get; private set; }

    public int Frames { get; private set; }

    public int Resizes { get; private set; }

    /// <summary>When set, each frame renders this many extra times (for the allocation check).</summary>
    public bool RecordFrames { get; set; } = true;

    public void Open(bool inactive)
    {
        Window = platform.CreateWindow(new WindowOptions("Fuju test", new Size(400, 300)) { ShowInactive = inactive }, this);
        Window.RequestFrame();
    }

    public string TakeLog()
    {
        string text = string.Join("\n", _log);
        _log.Clear();
        return text;
    }

    public void Log(string line) => _log.Add(line);

    /// <summary>Builds the window's scene: the reference quads, scaled to device pixels.</summary>
    public Scene BuildScene()
    {
        IPlatformWindow window = Window!;
        float s = window.Scale;
        _scene.Clear();
        _scene.Add(new Quad { Bounds = new Rect(20 * s, 20 * s, 160 * s, 100 * s), Background = new Color(0.9f, 0.29f, 0.24f, 1), CornerRadii = new CornerRadii(16 * s, 16 * s, 16 * s, 16 * s) });
        _scene.Add(new Quad { Bounds = new Rect(200 * s, 40 * s, 120 * s, 120 * s), Background = new Color(0.2f, 0.47f, 0.96f, 1), CornerRadii = new CornerRadii(60 * s, 60 * s, 60 * s, 60 * s) });
        _scene.Add(new Quad
        {
            Bounds = new Rect(40 * s, 160 * s, 280 * s, 60 * s),
            Background = new Color(0.18f, 0.8f, 0.44f, 0.5f),
            BorderColor = new Color(0, 0, 0, 1),
            BorderWidths = new Edges(2 * s, 2 * s, 2 * s, 2 * s),
        });
        // A one-device-pixel frame around the content, to check the canvas is sized to whole device pixels.
        PixelSize pixels = window.PixelSize;
        _scene.Add(new Quad { Bounds = new Rect(0, 0, pixels.Width, 1), Background = new Color(1, 0, 1, 1) });
        _scene.Add(new Quad { Bounds = new Rect(0, pixels.Height - 1, pixels.Width, 1), Background = new Color(1, 0, 1, 1) });
        _scene.Add(new Quad { Bounds = new Rect(0, 0, 1, pixels.Height), Background = new Color(1, 0, 1, 1) });
        _scene.Add(new Quad { Bounds = new Rect(pixels.Width - 1, 0, 1, pixels.Height), Background = new Color(1, 0, 1, 1) });
        _scene.Finish();
        return _scene;
    }

    public void OnFrame(TimeSpan timestamp)
    {
        Frames++;
        Window!.Renderer.Render(BuildScene(), new Color(0.12f, 0.125f, 0.16f, 1));
    }

    public void OnResize(Size size, float scale)
    {
        Resizes++;
        IPlatformWindow window = Window!;
        Log("resize " + F(size.Width) + "x" + F(size.Height) + " scale " + F(scale) + " pixels " + window.PixelSize.Width.ToString() + "x" + window.PixelSize.Height.ToString());
        window.RequestFrame();
    }

    public void OnPointer(in PointerEvent e)
    {
        Log("pointer " + Name(e.Kind) + " " + F(e.Position.X) + "," + F(e.Position.Y) + " button " + ((int)e.Button).ToString() +
            " clicks " + e.ClickCount.ToString() + " type " + ((int)e.PointerType).ToString() + " id " + e.PointerId.ToString() +
            " mods " + ((int)e.Modifiers).ToString());
    }

    public void OnCloseRequested() => Log("close-requested");

    public void OnClosed() => Log("closed");

    public bool OnKey(in KeyEvent e)
    {
        Log("key " + (e.Kind == KeyEventKind.Down ? "down" : "up") + " code " + ((int)e.Code).ToString() + " " + e.Code.ToString() +
            " key " + Describe(e.Key) + " mods " + ((int)e.Modifiers).ToString() + (e.IsRepeat ? " repeat" : ""));
        if (e.Kind != KeyEventKind.Down)
            return false;
        KeyModifiers primary = platform.PrimaryModifier;
        bool chord = (e.Modifiers & primary) != 0;
        if (chord && e.Code == KeyCode.KeyC)
        {
            _ = Copy();
            return true;
        }
        if (chord && e.Code == KeyCode.KeyV)
        {
            _ = Paste();
            return true;
        }
        return e.Code == KeyCode.Tab || (e.Key.IsCharacter && e.Key.CodePoint == 'h' && e.Modifiers == KeyModifiers.None);
    }

    private async Task Copy()
    {
        bool ok = await platform.Clipboard!.SetTextAsync("fuju-copy");
        Log("clipboard-write " + (ok ? "ok" : "failed"));
    }

    private async Task Paste()
    {
        string? text = await platform.Clipboard!.GetTextAsync();
        Log("clipboard-read " + (text is null ? "(null)" : "'" + text + "'"));
    }

    public void OnTextInput(ReadOnlySpan<char> text) => Log("text '" + text.ToString() + "'");

    public void OnCompositionStart() => Log("composition-start");

    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength) =>
        Log("composition-update '" + text.ToString() + "' " + selectionStart.ToString() + "+" + selectionLength.ToString());

    public void OnCompositionEnd() => Log("composition-end");

    public void OnScroll(in ScrollEvent e) =>
        Log("scroll " + F(e.Position.X) + "," + F(e.Position.Y) + " delta " + F(e.DeltaX) + "," + F(e.DeltaY) +
            (e.IsPrecise ? " precise" : " notched") + " mods " + ((int)e.Modifiers).ToString());

    public void OnFocusChanged(bool focused) => Log("focus " + (focused ? "in" : "out"));

    public void OnRendererReset() => Log("renderer-reset");

    private static string Describe(Key key) =>
        key.IsCharacter ? "char " + key.CodePoint.ToString() : "named " + key.Named.ToString();

    private static string Name(PointerEventKind kind) => kind switch
    {
        PointerEventKind.Move => "move",
        PointerEventKind.Down => "down",
        PointerEventKind.Up => "up",
        PointerEventKind.Leave => "leave",
        _ => "cancel",
    };

    private static string F(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
