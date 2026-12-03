using System.Text;
using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// An <see cref="IWindowEvents"/> that records what the platform reports and draws a solid colour in every frame.
/// </summary>
internal sealed class RecordingEvents : IWindowEvents
{
    private readonly Scene _scene = new();

    /// <summary>The window, set by the test after creating it; frames draw into its renderer.</summary>
    public IPlatformWindow? Window { get; set; }

    /// <summary>The colour each frame clears to.</summary>
    public Color Clear { get; set; } = new(0.2f, 0.4f, 0.8f, 1);

    /// <summary>Whether each frame requests the next one.</summary>
    public bool Continuous { get; set; }

    /// <summary>Whether a frame presents; when false, frames are delivered but nothing is drawn.</summary>
    public bool Draw { get; set; } = true;

    /// <summary>Whether a close request closes the window.</summary>
    public bool CloseOnRequest { get; set; }

    /// <summary>What <see cref="OnKey"/> returns.</summary>
    public bool HandleKeys { get; set; }

    /// <summary>Decides what <see cref="OnKey"/> returns, instead of <see cref="HandleKeys"/>, when set.</summary>
    public Func<KeyEvent, bool>? KeyHandler { get; set; }

    /// <summary>Keys and text in the order they arrived: "down:&lt;code&gt;", "up:&lt;code&gt;" (the <see cref="KeyCode"/> as a number), then as <see cref="TextLog"/>.</summary>
    public List<string> Sequence { get; } = [];

    /// <summary>Paints each frame's scene (in device pixels, at the given scale) instead of leaving it empty.</summary>
    public Action<Scene, float>? Paint { get; set; }

    /// <summary>Thrown from the next frame, for tests of the exception boundary.</summary>
    public Exception? ThrowInFrame { get; set; }

    public int Frames { get; private set; }

    public List<TimeSpan> FrameTimes { get; } = [];

    public List<(Size Size, float Scale)> Resizes { get; } = [];

    public List<PointerEvent> Pointer { get; } = [];

    public List<ScrollEvent> Scrolls { get; } = [];

    public List<KeyEvent> Keys { get; } = [];

    public StringBuilder Text { get; } = new();

    /// <summary>Everything about text in order: "text:…", "start", "update:…|start|length", "end", "replace:start|length|text".</summary>
    public List<string> TextLog { get; } = [];

    public List<bool> Focus { get; } = [];

    public int CloseRequests { get; private set; }

    public bool Closed { get; private set; }

    public void OnFrame(TimeSpan timestamp)
    {
        Frames++;
        FrameTimes.Add(timestamp);
        if (ThrowInFrame is { } exception)
        {
            ThrowInFrame = null;
            throw exception;
        }
        if (Window is null)
            return;
        if (Draw)
        {
            _scene.Clear();
            Paint?.Invoke(_scene, Window.Scale);
            _scene.Finish();
            Window.Renderer.Render(_scene, Clear);
        }
        if (Continuous)
            Window.RequestFrame();
    }

    public void OnResize(Size size, float scale)
    {
        Resizes.Add((size, scale));
        Window?.RequestFrame();
    }

    /// <summary>Called with every pointer event after it is recorded (a test starts a drag from here, as the core does).</summary>
    public Action<PointerEvent>? PointerHandler { get; set; }

    public void OnPointer(in PointerEvent pointerEvent)
    {
        Pointer.Add(pointerEvent);
        PointerHandler?.Invoke(pointerEvent);
    }

    public void OnCloseRequested()
    {
        CloseRequests++;
        if (CloseOnRequest)
            Window?.Close();
    }

    public void OnClosed() => Closed = true;

    public bool OnKey(in KeyEvent keyEvent)
    {
        Keys.Add(keyEvent);
        Sequence.Add((keyEvent.Kind == KeyEventKind.Down ? "down:" : "up:") + ((int)keyEvent.Code).ToString(System.Globalization.CultureInfo.InvariantCulture));
        return KeyHandler?.Invoke(keyEvent) ?? HandleKeys;
    }

    public void OnTextInput(ReadOnlySpan<char> text)
    {
        Text.Append(text);
        Log("text:" + text.ToString());
    }

    public void OnCompositionStart() => Log("start");

    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength) =>
        Log("update:" + text.ToString() + "|" + selectionStart + "|" + selectionLength);

    /// <summary>The clauses of each update that carried them, as "start+length" with a "*" for the target, space-separated.</summary>
    public List<string> Clauses { get; } = [];

    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)
    {
        StringBuilder entry = new();
        foreach (CompositionClause clause in clauses)
            entry.Append(entry.Length > 0 ? " " : "").Append(clause.Start).Append('+').Append(clause.Length).Append(clause.IsTarget ? "*" : "");
        Clauses.Add(entry.ToString());
        OnCompositionUpdate(text, selectionStart, selectionLength);
    }

    public void OnCompositionEnd() => Log("end");

    /// <summary>The focused element's text, as <see cref="ReadText"/> gives it to the input method.</summary>
    public string Document { get; set; } = "";

    public string ReadText(int start, int length)
    {
        start = Math.Clamp(start, 0, Document.Length);
        return Document.Substring(start, Math.Clamp(length, 0, Document.Length - start));
    }

    /// <summary>Called with each replacement after it is recorded (a test applies it and reports the new state from here, as the core does).</summary>
    public Action<int, int, string>? Replaced { get; set; }

    public void OnTextReplace(int start, int length, ReadOnlySpan<char> text)
    {
        Log("replace:" + start + "|" + length + "|" + text.ToString());
        Replaced?.Invoke(start, length, text.ToString());
    }

    private void Log(string entry)
    {
        TextLog.Add(entry);
        Sequence.Add(entry);
    }

    public void OnScroll(in ScrollEvent scrollEvent) => Scrolls.Add(scrollEvent);

    public void OnFocusChanged(bool focused) => Focus.Add(focused);

    /// <summary>What <see cref="HitTestFrame"/> answers; ordinary content everywhere by default.</summary>
    public Func<Point, FrameHit>? HitTest { get; set; }

    public List<WindowState> States { get; } = [];

    public int Moves { get; private set; }

    public int PlacementChanges { get; private set; }

    public FrameHit HitTestFrame(Point position) => HitTest?.Invoke(position) ?? FrameHit.Client;

    public void OnStateChanged(WindowState state) => States.Add(state);

    public void OnMoved() => Moves++;

    public void OnPlacementChanged() => PlacementChanges++;
}
