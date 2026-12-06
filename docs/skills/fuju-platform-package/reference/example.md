# A sink platform in one file

The smallest platform that runs an application into a paint sink, on Fuju's public API alone: a platform whose host
owns the loop, a window that paints into a sink and hosts the system's text fields, the field, and a sink that keeps
what each node painted. It is compiled and run by a test that builds against the public API only, as a package outside
the repository does; the skill's step 4 shows the test. A real package puts the system behind each of these: the
system's loop behind `Turn`, its elements behind the sink, its text control behind the field, its own text system in
place of `TestTextSystem`.

## Platform and window

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuPlatformPackage/SinkPlatform.cs#platform -->
```csharp
/// <summary>A platform whose host owns the event loop and whose system draws each window from a paint sink.</summary>
public sealed class SinkPlatform(ITextSystem textSystem) : IPlatform
{
    private readonly ConcurrentQueue<Action> _posted = new();
    private readonly TaskCompletionSource<int> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The entry point <c>[Main]</c> generates calls this, through the assembly's <c>PlatformEntry</c>.</summary>
    public static Task<int> RunAsync(App app) => new SinkPlatform(new TestTextSystem()).RunAppAsync(app); // Your system's ITextSystem here.

    /// <summary>Starts the application, opens its main window and completes when it ends.</summary>
    public async Task<int> RunAppAsync(App app)
    {
        using AppSession session = App.Start(app, this);
        session.OpenMainWindow();
        await _ended.Task; // Resumes through Post, on the host's loop.
        return session.ExitCode;
    }

    public List<SinkWindow> Windows { get; } = [];

    public ITextSystem TextSystem => textSystem;

    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        var window = new SinkWindow(options.Size, events);
        Windows.Add(window);
        return window;
    }

    public void Run(Action onReady) => onReady(); // App.Run's path; RunAppAsync starts the session itself.

    public void Quit() => _ended.TrySetResult(0);

    public void Post(Action action) => _posted.Enqueue(action);

    /// <summary>One turn of the host's loop: what was posted, then a frame for each window that asked for one.</summary>
    public void Turn(TimeSpan now)
    {
        while (_posted.TryDequeue(out Action? action))
            action();
        foreach (SinkWindow window in Windows.ToArray())
            window.FrameIfRequested(now);
    }
}

/// <summary>A window drawn by the system from what its sink holds, with the system's own text fields.</summary>
public sealed class SinkWindow(Size size, IWindowEvents events) : IPlatformWindow, IPlatformNativeTextFields
{
    private bool _frameRequested, _closed;

    public TextSink Sink { get; } = new();

    public List<HostTextField> Fields { get; } = [];

    public IWindowEvents Events => events;

    public Size Size => size;

    public float Scale => 1;

    public PixelSize PixelSize => new((int)size.Width, (int)size.Height);

    public IPaintSink PaintSink => Sink;

    public IRenderer Renderer => throw new NotSupportedException("The window paints into its sink.");

    public void RequestFrame() => _frameRequested = true;

    public IPlatformNativeTextField? CreateTextField(INativeTextFieldClient client)
    {
        var field = new HostTextField(client);
        Fields.Add(field);
        return field;
    }

    public void Close()
    {
        if (_closed)
            return; // OnClosed once; nothing after it.
        _closed = true;
        events.OnClosed();
    }

    public void Dispose()
    {
    }

    internal void FrameIfRequested(TimeSpan now)
    {
        if (_closed || !_frameRequested)
            return;
        _frameRequested = false;
        events.OnFrame(now);
    }
}
```
<!-- endsnippet -->

## The system's text field

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuPlatformPackage/SinkPlatform.cs#field -->
```csharp
/// <summary>The system's own text field: it holds the text, edits it, and reports what the user does.</summary>
public sealed class HostTextField(INativeTextFieldClient client) : IPlatformNativeTextField
{
    public string Text { get; private set; } = "";

    public void Update(in NativeTextFieldState state)
    {
        // Font, colours, alignment, read-only, length limit: set them on the system's control.
    }

    public void SetText(ReadOnlySpan<char> text) => Text = text.ToString(); // The application's change: not reported back.

    public void SetSelection(int anchor, int caret)
    {
    }

    public void SetFocused(bool focused)
    {
    }

    public void Dispose()
    {
    }

    /// <summary>What the system's control does when the user types at the end of the text.</summary>
    public void UserTyped(string text)
    {
        int start = Text.Length;
        Text += text;
        client.OnTextReplaced(start, 0, text);
    }
}
```
<!-- endsnippet -->

## The sink

`Write` stands for creating the system's element for a command. A node begun with `contentChanged` false keeps the
elements it has, and only the children that changed inside it are begun again; a full frame starts from nothing; a
child its parent no longer places is gone, with everything inside it.

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuPlatformPackage/SinkPlatform.cs#sink -->
```csharp
/// <summary>
/// Keeps what a window shows as a system keeps its elements: per node, its own commands and its children in paint
/// order. A node the core sends as unchanged keeps what it has; only what is new is written to the system.
/// </summary>
public sealed class TextSink : IPaintSink
{
    private readonly Dictionary<Node, List<object>> _held = []; // Per node: commands (strings) and children (nodes).
    private readonly Stack<(List<object> Items, List<object>? Before, bool Kept)> _open = new();
    private List<object> _roots = [], _frameRoots = [];

    /// <summary>How many commands the last frame wrote to the system: what it cost.</summary>
    public int Written { get; private set; }

    /// <summary>How many nodes the last frame kept as they were, placing only what changed inside them.</summary>
    public int Kept { get; private set; }

    /// <summary>How many nodes the last frame retained without painting them.</summary>
    public int Retained { get; private set; }

    public int MaxImageSize => 4096;

    public void BeginFrame(in PaintFrame frame)
    {
        if (frame.IsFull)
        {
            _held.Clear();
            _roots = [];
        }
        _frameRoots = [];
        Written = Kept = Retained = 0;
    }

    public void EndFrame()
    {
        DropMissing(_roots, _frameRoots);
        _roots = _frameRoots;
    }

    public void BeginNode(Node node, Point origin, Size size, bool contentChanged)
    {
        Place(node);
        _held.TryGetValue(node, out List<object>? before);
        if (!contentChanged && before is not null)
        {
            _open.Push((before, null, true));
            Kept++;
            return;
        }
        _held[node] = [];
        _open.Push((_held[node], before, false));
    }

    public void EndNode()
    {
        (List<object> items, List<object>? before, _) = _open.Pop();
        if (before is not null)
            DropMissing(before, items);
    }

    public bool RetainNode(Node node, Point origin)
    {
        if (!_held.ContainsKey(node))
            return false; // The core paints it afresh.
        Place(node);
        Retained++;
        return true;
    }

    public void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii) => Write("quad");
    public void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow) => Write("shadow");
    public void DrawUnderline(Rect bounds, Color color, bool wavy) => Write("underline");
    public void DrawGlyphs(in PaintGlyphRun run) => Write($"text {run.Text}");
    public void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest) => Write("image");
    public void DrawPath(in PaintPath path, in PaintBrush brush) => Write("path");
    public void PushClip(Rect bounds, CornerRadii cornerRadii) => Write("clip");
    public void PushClip(in PaintPath path) => Write("path clip");
    public void PopClip() => Write("end clip");
    public void PushLayer(in PaintLayer layer) => Write("layer");
    public void PopLayer() => Write("end layer");
    public void PushTransform(in PaintTransform transform) => Write("transform");
    public void PopTransform() => Write("end transform");
    public void PlaceTextField(IPlatformNativeTextField field, Rect bounds) => Write("field");

    /// <summary>Every command the window shows, back to front.</summary>
    public List<string> Shown()
    {
        var shown = new List<string>();
        Collect(_roots, shown);
        return shown;
    }

    private void Collect(List<object> items, List<string> shown)
    {
        foreach (object item in items)
        {
            if (item is Node child)
                Collect(_held[child], shown);
            else
                shown.Add((string)item);
        }
    }

    private void Place(Node node)
    {
        if (_open.Count == 0)
            _frameRoots.Add(node);
        else if (!_open.Peek().Kept)
            _open.Peek().Items.Add(node); // A kept node's children come where they came before.
    }

    private void Write(string command)
    {
        if (_open.Peek().Kept)
            return; // The same commands as last time, which the element already has.
        _open.Peek().Items.Add(command);
        Written++;
    }

    private void DropMissing(List<object> before, List<object> now)
    {
        foreach (object item in before)
        {
            if (item is Node node && !now.Contains(node) && _held.Remove(node, out List<object>? items))
                DropMissing(items, []);
        }
    }
}
```
<!-- endsnippet -->
