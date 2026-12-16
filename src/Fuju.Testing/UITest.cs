using System.Runtime.CompilerServices;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju.Testing;

/// <summary>
/// One window of a Fuju application under test, on a <see cref="TestPlatform"/>: no operating system window opens.
/// Mount a component (<see cref="Mount(Func{Node}, TestOptions?)"/>), a window description
/// (<see cref="Mount(Window, TestOptions?)"/>) or run a whole application (<see cref="Run"/>); then act as a user
/// would (<see cref="Click(string)"/>, <see cref="Type(string)"/>, <see cref="Press"/>), say what the window should then
/// show (<see cref="Expect(string)"/>), control
/// time and asynchronous work, change the environment, and capture what is drawn.
/// </summary>
/// <example>
/// <code>
/// using var ui = UITest.Mount(() =&gt; new Counter());
/// ui.Click("increment");
/// ui.Expect("count").HasText("Clicked 1 times");
/// ui.AssertMatchesReference("counter-after-one-click");
/// </code>
/// </example>
/// <remarks>
/// <para>
/// <b>Threads.</b> The thread that mounts is the UI thread until the test is disposed: every member must be called
/// on it, and the work the application posts (continuations after <c>await</c>, <see cref="Background"/> results,
/// <see cref="Inbox{T}"/> deliveries) runs on it, but only when the test runs it: in <see cref="RunUntilIdle"/>,
/// which every action calls when it has delivered its events. Nothing runs behind the test's back, so a test
/// sees the same order on every run.
/// </para>
/// <para>
/// <b>Time.</b> Frames carry a timestamp that moves only in <see cref="AdvanceTime"/> (and <see cref="RunAnimations"/>),
/// so animations and transitions stand still until the test moves time; <see cref="Time"/> is a clock for code that
/// takes a <see cref="TimeProvider"/>, moved by the same calls.
/// </para>
/// <para>
/// <b>One at a time.</b> The core has one UI thread per process and global state (the reactive scheduler,
/// <see cref="AppTheme"/>), so tests that use this class run one after another even when the test framework runs
/// tests in parallel: mounting waits until the previous test has been disposed. <see cref="AppTheme"/>'s settings
/// are restored when a test is disposed.
/// </para>
/// <para>
/// <b>Test projects</b> import <c>Fuju.Testing.props</c> (the package does it), which turns on the counting of pending
/// background work that <see cref="RunUntilIdle"/> waits for.
/// </para>
/// </remarks>
public sealed partial class UITest : IDisposable
{
    private static readonly SemaphoreSlim s_gate = new(1, 1);

    private readonly TestOptions _options;
    private readonly bool _ownsWindow;
    private readonly ThemeState _theme;
    private bool _disposed;

    private UITest(TestPlatform platform, WindowHost host, TestOptions options, bool ownsWindow, ThemeState theme)
    {
        Platform = platform;
        Host = host;
        _options = options;
        _ownsWindow = ownsWindow;
        _theme = theme;
        Window = platform.Windows[^1];
        Time = options.Time ?? new ManualTimeProvider();
    }

    /// <summary>The test platform the window runs on: its windows, posted work, clipboard and screens.</summary>
    public TestPlatform Platform { get; }

    /// <summary>The core's window: its tree, theme, focus, direction.</summary>
    public WindowHost Host { get; }

    /// <summary>The platform window, for raw events.</summary>
    public TestWindow Window { get; }

    /// <summary>The window's renderer: the last scene, counts, texture contents.</summary>
    public TestRenderer Renderer => Window.TestRenderer;

    /// <summary>The window's recording paint sink, when <see cref="TestOptions.PaintsIntoSink"/> is <see langword="true"/>.</summary>
    /// <exception cref="InvalidOperationException">The window paints scenes into a renderer rather than a sink.</exception>
    public RecordingPaintSink Sink => Window.RecordingSink ?? throw new InvalidOperationException("This window does not paint into a sink.");

    /// <summary>The root of the tree.</summary>
    /// <exception cref="InvalidOperationException">The window has closed.</exception>
    public Node Root => Host.Root ?? throw new InvalidOperationException("The window has closed.");

    /// <summary>The scene of the last frame.</summary>
    /// <exception cref="InvalidOperationException">Nothing has been rendered.</exception>
    public Scene Scene => Renderer.LastScene ?? throw new InvalidOperationException("Nothing has been rendered.");

    /// <summary>
    /// A clock for code under test that takes a <see cref="TimeProvider"/>; moved together with the frames' time. It is
    /// <see cref="TestOptions.Time"/> when the test gave one, so that code made before the test exists (a component that
    /// takes its clock in its constructor) can be given the same clock; see <see cref="Mount(Func{ManualTimeProvider, Node}, TestOptions?)"/>.
    /// </summary>
    public ManualTimeProvider Time { get; }

    /// <summary>The time of the frames, from zero at mount.</summary>
    public TimeSpan Now => Window.Now;

    // ---- Mounting ----

    /// <summary>Opens a window of the default size (<see cref="Fuju.Window.DefaultSize"/>) on content and runs it until idle.</summary>
    /// <param name="content">Creates the root node, typically a component: <c>() =&gt; new Counter()</c>.</param>
    /// <param name="options">The platform's settings; defaults if <see langword="null"/>.</param>
    public static UITest Mount(Func<Node> content, TestOptions? options = null) =>
        Mount(new Window("Test", Fuju.Window.DefaultSize, content), options);

    /// <summary>
    /// Opens a window of the default size on content that takes the test's clock, and runs it until idle: for a component
    /// that takes a <see cref="TimeProvider"/> in its constructor, <c>UITest.Mount(time =&gt; new Stopwatch(time))</c>. The
    /// clock is <see cref="Time"/>, which <see cref="AdvanceTime"/> moves with the frames.
    /// </summary>
    /// <param name="content">Creates the root node from the test's clock.</param>
    /// <param name="options">The platform's settings; defaults if <see langword="null"/>. Its <see cref="TestOptions.Time"/>, if set, is the clock passed.</param>
    public static UITest Mount(Func<ManualTimeProvider, Node> content, TestOptions? options = null) =>
        Mount(content, Fuju.Window.DefaultSize, options);

    /// <summary>Opens a window of a size on content that takes the test's clock, and runs it until idle.</summary>
    /// <param name="content">Creates the root node from the test's clock.</param>
    /// <param name="size">The window's content size, in logical pixels.</param>
    /// <param name="options">The platform's settings; defaults if <see langword="null"/>. Its <see cref="TestOptions.Time"/>, if set, is the clock passed.</param>
    public static UITest Mount(Func<ManualTimeProvider, Node> content, Size size, TestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ManualTimeProvider time = options?.Time ?? new ManualTimeProvider();
        return Mount(new Window("Test", size, () => content(time)), options?.Time == time ? options : WithTime(options, time));
    }

    private static TestOptions WithTime(TestOptions? options, ManualTimeProvider time) => options is null
        ? new TestOptions { Time = time }
        : new TestOptions
        {
            Scale = options.Scale,
            TextSystem = options.TextSystem,
            CreateRenderer = options.CreateRenderer,
            MaxTextureSize = options.MaxTextureSize,
            PaintsIntoSink = options.PaintsIntoSink,
            NativeTextFields = options.NativeTextFields,
            Appearance = options.Appearance,
            ImageDecoder = options.ImageDecoder,
            MaterialSupport = options.MaterialSupport,
            PrimaryModifier = options.PrimaryModifier,
            FrameInterval = options.FrameInterval,
            Timeout = options.Timeout,
            Time = time,
        };

    /// <summary>Opens a window of a size on content and runs it until idle.</summary>
    /// <param name="content">Creates the root node.</param>
    /// <param name="size">The window's content size, in logical pixels.</param>
    /// <param name="options">The platform's settings; defaults if <see langword="null"/>.</param>
    public static UITest Mount(Func<Node> content, Size size, TestOptions? options = null) =>
        Mount(new Window("Test", size, content), options);

    /// <summary>Opens a window from its description (as an application's <c>MainWindow</c> returns it) and runs it until idle.</summary>
    /// <param name="window">The window description.</param>
    /// <param name="options">The platform's settings; defaults if <see langword="null"/>.</param>
    public static UITest Mount(Window window, TestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        options ??= new TestOptions();
        Enter(options);
        ThemeState theme = ThemeState.Save();
        TestPlatform? platform = null;
        try
        {
            platform = new TestPlatform(options);
            WindowHost host = WindowHost.Open(platform, window);
            var test = new UITest(platform, host, options, ownsWindow: true, theme);
            test.RunUntilIdle();
            return test;
        }
        catch
        {
            platform?.Dispose();
            theme.Restore();
            s_gate.Release();
            throw;
        }
    }

    /// <summary>
    /// Runs an application with <see cref="App.Run"/> on a test platform: its main window opens, the script drives
    /// it, and when the script returns the event loop ends and the application closes its windows, as when a user
    /// quits. Unhandled errors of asynchronous work reach the application's <c>OnUnhandledException</c>, as they would
    /// in production; by default that rethrows them, which fails the test.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <param name="script">The test, run on the UI thread inside the event loop.</param>
    /// <param name="options">The platform's settings; defaults if <see langword="null"/>.</param>
    public static void Run(App app, Action<UITest> script, TestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(script);
        options ??= new TestOptions();
        Enter(options);
        ThemeState theme = ThemeState.Save();
        var platform = new TestPlatform(options);
        try
        {
            platform.Script = p =>
            {
                if (p.Windows.Count == 0 || p.Windows[0].Events is not WindowHost host)
                    throw new UITestException("The application opened no window.");
                using var test = new UITest(p, host, options, ownsWindow: false, theme);
                test.RunUntilIdle();
                script(test);
                test.RunUntilIdle();
            };
            App.Run(app, platform);
        }
        finally
        {
            platform.Dispose();
            theme.Restore();
            s_gate.Release();
        }
    }

    private static void Enter(TestOptions options)
    {
        if (!s_gate.Wait(TimeSpan.FromSeconds(Math.Max(30, options.Timeout.TotalSeconds * 3))))
            throw new UITestException("Another UITest is still open. Dispose each test (using var ui = UITest.Mount(...)) before the next starts.");
    }

    // ---- Running ----

    /// <summary>
    /// Runs posted work and delivers frames until there is neither. Waits for work started with
    /// <c>Background.Run</c> on this UI thread, including work finishing after unmount
    /// (<see cref="Background.PendingCount"/>). Frames are delivered at <see cref="Now"/> without
    /// advancing time. A running animation does not keep this going.
    /// </summary>
    /// <exception cref="UITestException">Background work did not finish within <see cref="TestOptions.Timeout"/>, or the window kept asking for frames.</exception>
    public void RunUntilIdle() => Pump(null, null);

    /// <summary>Runs as <see cref="RunUntilIdle"/> does until a condition holds, waiting for work other threads post.</summary>
    /// <exception cref="UITestException">The condition did not become true within the timeout.</exception>
    public void RunUntil(Func<bool> condition, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        Pump(condition, timeout);
    }

    /// <summary>Runs the window until a task has completed, then returns its result (or throws its exception).</summary>
    public T Await<T>(Task<T> task, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        RunUntil(() => task.IsCompleted, timeout);
        return task.GetAwaiter().GetResult();
    }

    /// <summary>Runs the window until a task has completed, then rethrows its exception, if any.</summary>
    public void Await(Task task, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        RunUntil(() => task.IsCompleted, timeout);
        task.GetAwaiter().GetResult();
    }

    private void Pump(Func<bool>? condition, TimeSpan? timeout)
    {
        ThrowIfDisposed();
        TimeSpan limit = timeout ?? _options.Timeout;
        long deadline = Environment.TickCount64 + (long)limit.TotalMilliseconds;
        bool framedAtNow = false;
        List<TestWindow>? popupsFramed = null;
        int frames = 0;
        while (true)
        {
            int posted = Platform.DrainPosted();
            if (Reactive.HasPendingWork && !Window.FramePending)
                Reactive.Flush();

            bool framed = false;
            if (Window.FramePending && !Window.IsClosed)
            {
                // A frame at an unchanged time that only an animation asks for would repeat forever: animations wait
                // for AdvanceTime.
                bool onlyAnimating = framedAtNow && posted == 0 && !Reactive.HasPendingWork && Host.Clock.IsRunning;
                if (!onlyAnimating)
                {
                    if (++frames > 1000)
                        throw new UITestException("The window kept asking for frames without anything changing.");
                    Window.FrameAtSameTime();
                    framed = framedAtNow = true;
                }
            }

            // The window's popups draw too, as on a real platform, so that what they paint and ask for can be checked.
            if (FramePopups(ref popupsFramed, posted == 0 && !Reactive.HasPendingWork, ref frames))
                framed = true;

            if (posted > 0 || framed)
                continue;
            if (condition is not null ? condition() : Background.PendingCount == 0)
                return;

            long left = deadline - Environment.TickCount64;
            if (left <= 0)
            {
                throw new UITestException(condition is not null
                    ? "The condition did not become true within " + limit.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + " s."
                    : Background.PendingCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + " background operations did not finish within "
                        + limit.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + " s.");
            }

            Platform.WaitForPost(TimeSpan.FromMilliseconds(Math.Min(left, 50)));
        }
    }

    /// <summary>
    /// Moves time forward: delivers a frame every <see cref="TestOptions.FrameInterval"/> while the window asks for
    /// frames, advancing animations, and moves <see cref="Time"/> along, firing its timers; then runs until idle.
    /// </summary>
    public void AdvanceTime(TimeSpan by)
    {
        if (by.Ticks < 0) throw new ArgumentOutOfRangeException(nameof(by), "Must not be negative."); // Not ThrowIfLessThan: FUJU0206.
        ThrowIfDisposed();
        RunUntilIdle();
        TimeSpan interval = _options.FrameInterval;
        while (by > TimeSpan.Zero)
        {
            TimeSpan step = by < interval ? by : interval;
            by -= step;
            Window.AdvanceNow(step);
            Time.Advance(step);
            Window.PromoteDueFrame();
            AdvancePopups(step);
            RunUntilIdle();
        }
    }

    /// <summary>Moves time forward until no animation or transition runs.</summary>
    /// <param name="limit">The most time to move; 60 seconds by default.</param>
    /// <returns>How much time passed.</returns>
    /// <exception cref="UITestException">Animations still run after <paramref name="limit"/> (an endless animation, say).</exception>
    public TimeSpan RunAnimations(TimeSpan? limit = null)
    {
        TimeSpan max = limit ?? TimeSpan.FromSeconds(60); // Ours: a test's patience, not a design value.
        TimeSpan start = Now;
        RunUntilIdle();
        while (HasRunningAnimations())
        {
            if (Now - start >= max)
                throw new UITestException("Animations were still running after " + max.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + " s.");
            AdvanceTime(_options.FrameInterval);
        }

        return Now - start;
    }

    private bool HasRunningAnimations()
    {
        if (Host.Clock.IsRunning)
            return true;
        List<TestWindow> windows = Platform.Windows;
        for (int i = 0; i < windows.Count; i++)
        {
            if (windows[i] is TestPopup { IsClosed: false, Events: WindowHost { Clock.IsRunning: true } })
                return true;
        }

        return false;
    }

    // ---- Finding nodes ----

    private NodeQuery? _query;

    /// <summary>The query over the whole window, which the finding members below go through.</summary>
    private NodeQuery Query => _query ??= new NodeQuery(this);

    /// <summary>Every node that satisfies a predicate, in tree order (depth first, parents before children).</summary>
    public List<Node> FindAll(Func<Node, bool> predicate) => Query.FindAll(predicate);

    /// <summary>Every node of a type, in tree order.</summary>
    public List<T> FindAll<T>()
        where T : Node => Query.FindAll<T>();

    /// <summary>The one node that satisfies a predicate.</summary>
    /// <exception cref="UITestException">No node, or more than one, satisfies it; the message names each match.</exception>
    public Node Find(Func<Node, bool> predicate, string? description = null) => Query.Find(predicate, description);

    /// <summary>The one node of a type.</summary>
    /// <exception cref="UITestException">There is no such node, or more than one.</exception>
    public T Find<T>()
        where T : Node => Query.Find<T>();

    /// <summary>The one node of a type that satisfies a predicate.</summary>
    /// <exception cref="UITestException">There is no such node, or more than one.</exception>
    public T Find<T>(Func<T, bool> predicate)
        where T : Node => Query.Find(predicate);

    /// <summary>The node that satisfies a predicate, or <see langword="null"/>.</summary>
    /// <exception cref="UITestException">More than one node satisfies it.</exception>
    public Node? TryFind(Func<Node, bool> predicate) => Query.TryFind(predicate);

    /// <summary>The one text node whose content is exactly <paramref name="text"/>.</summary>
    /// <exception cref="UITestException">There is no such node, or more than one.</exception>
    public TextNode FindByText(string text) => Query.FindByText(text);

    /// <summary>Every text node whose content contains <paramref name="text"/>, in tree order.</summary>
    public List<TextNode> FindAllContainingText(string text) => Query.FindAllContainingText(text);

    /// <summary>The one node with a test identifier (the <c>TestId</c> modifier).</summary>
    /// <exception cref="UITestException">There is no such node, or more than one: the message names each, with the
    /// identified containers around it, so that a clash (a card's identifier given again inside it) shows where it is.</exception>
    public Node FindByTestId(string id) => Query.FindByTestId(id);

    /// <summary>
    /// The one node of a type with a test identifier. It fails when the identifier is on more than one node, whatever their
    /// types: picking the one of the right type would hide the clash.
    /// </summary>
    /// <exception cref="UITestException">There is no such node, it is of another type, or more than one node has the identifier.</exception>
    public T FindByTestId<T>(string id)
        where T : Node => Query.FindByTestId<T>(id);

    /// <summary>
    /// Finds inside one container only: <c>ui.Within(card).FindByText("Delete")</c> finds the "Delete" of that card when
    /// other parts of the window have one too.
    /// </summary>
    /// <param name="container">The node whose subtree is searched.</param>
    public NodeQuery Within(Node container)
    {
        ArgumentNullException.ThrowIfNull(container);
        return new NodeQuery(this, container);
    }

    /// <summary>
    /// Finds inside the one node with a test identifier: <c>ui.Within("message:25").FindByRole(SemanticRole.Button, "Delete")</c>
    /// finds the delete button of that message, by role, label or text, as each message has one. Queries nest
    /// (<c>ui.Within("page").Within("card")</c>).
    /// </summary>
    /// <exception cref="UITestException">No node has the identifier, or more than one.</exception>
    public NodeQuery Within(string testId) => Query.Within(testId);

    /// <summary>A window's tree, then its overlays (a dialog, toasts), then its open popups (menus, drop-downs, tooltips) with theirs.</summary>
    internal void CollectWindow(Func<Node, bool> predicate, List<Node> result) => CollectHost(Host, predicate, result);

    private static void CollectHost(WindowHost host, Func<Node, bool> predicate, List<Node> result)
    {
        if (host.Root is { } root)
            NodeQuery.Collect(root, predicate, result);
        foreach (Node overlay in host.OverlayRoots)
            NodeQuery.Collect(overlay, predicate, result);
        foreach (WindowHost popup in host.OpenPopupHosts)
            CollectHost(popup, predicate, result);
    }

    // ---- Geometry ----

    /// <summary>A node's rectangle in logical window coordinates, as of the last layout.</summary>
    public static Rect BoundsOf(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.BoundsInWindow;
    }

    /// <summary>The centre of a node in logical window coordinates, as of the last layout.</summary>
    public static Point CenterOf(Node node)
    {
        Rect bounds = BoundsOf(node);
        return new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    }

    // ---- Input by intent ----

    /// <summary>
    /// Clicks a node as a user would: scrolls it into view if it is out of view inside a scrolling container, moves the
    /// pointer to its centre, presses and releases the primary button, then runs until idle. Fails if the node is not
    /// where a user could click it even then (hidden, outside the window, or covered by another node there). Hovering,
    /// the other clicks, dragging from a node, scrolling over one and typing into one reach their node the same way.
    /// </summary>
    public void Click(Node node) => ClickAt(node, PointerButton.Primary, 1);

    /// <summary>Clicks a node twice in quick succession (click counts 1 and 2).</summary>
    public void DoubleClick(Node node)
    {
        Point point = ReachableCenter(node);
        PointerWindow.Move(point);
        PointerWindow.Down(point, PointerButton.Primary, 1);
        PointerWindow.Up(point, PointerButton.Primary, 1);
        PointerWindow.Down(point, PointerButton.Primary, 2);
        PointerWindow.Up(point, PointerButton.Primary, 2);
        RunUntilIdle();
    }

    /// <summary>Clicks a node with the secondary button.</summary>
    public void RightClick(Node node) => ClickAt(node, PointerButton.Secondary, 1);

    /// <summary>Moves the pointer over a node's centre and runs until idle.</summary>
    public void Hover(Node node)
    {
        PointerWindow.Move(ReachableCenter(node));
        RunUntilIdle();
    }

    /// <summary>Moves the pointer out of the window and runs until idle.</summary>
    public void Unhover()
    {
        ThrowIfDisposed();
        PointerWindow.Leave();
        RunUntilIdle();
    }

    /// <summary>
    /// Drags from a node's centre to a point in window coordinates: press there, move in <paramref name="steps"/>
    /// equal steps, release at the end; then runs until idle.
    /// </summary>
    public void Drag(Node from, Point to, int steps = 8)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(steps);
        Point start = ReachableCenter(from);
        PointerWindow.Move(start);
        PointerWindow.Down(start);
        RunUntilIdle();
        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            PointerWindow.Move(new Point(start.X + (to.X - start.X) * t, start.Y + (to.Y - start.Y) * t));
            RunUntilIdle();
        }

        PointerWindow.Up(to);
        RunUntilIdle();
    }

    /// <summary>Drags from one node's centre to another's.</summary>
    public void Drag(Node from, Node to, int steps = 8)
    {
        RunUntilIdle();
        Drag(from, CenterOf(to), steps);
    }

    /// <summary>Scrolls over a node's centre by a delta in logical pixels (positive y moves content up, as a wheel turned towards the user does), then runs until idle.</summary>
    public void Scroll(Node node, float deltaX, float deltaY)
    {
        Point point = ReachableCenter(node);
        PointerWindow.Move(point);
        PointerWindow.Scroll(point, deltaX, deltaY);
        RunUntilIdle();
    }

    /// <summary>Presses and releases a key with modifiers, then runs until idle. Returns whether the press was handled.</summary>
    public bool Press(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        ThrowIfDisposed();
        bool handled = Window.Press(key, modifiers);
        RunUntilIdle();
        return handled;
    }

    /// <summary>Presses the platform's standard shortcut for a key: <c>Ctrl</c> or <c>Cmd</c> (<see cref="TestOptions.PrimaryModifier"/>) with it.</summary>
    public bool PressShortcut(Key key, KeyModifiers extra = KeyModifiers.None) => Press(key, Platform.PrimaryModifier | extra);

    /// <summary>Presses <c>Tab</c> (or <c>Shift+Tab</c>) to move focus, then runs until idle.</summary>
    public bool Tab(bool backward = false) => Press(Fuju.Key.Tab, backward ? KeyModifiers.Shift : KeyModifiers.None);

    /// <summary>
    /// Types text as a keyboard does, then runs until idle: for each character a key press goes to the focused node
    /// (with <c>Shift</c> for a capital letter), and if nothing handled the press the character arrives as text input, as
    /// the system's text handling delivers it. A text field gets the text; a list, tree, menu or combo box that searches
    /// by typed characters (type-ahead) gets the presses. Line breaks and other control characters arrive as text only.
    /// Typing a whole string at once, as an input method commits it, is <see cref="Commit"/>.
    /// </summary>
    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ThrowIfDisposed();
        int start = 0;
        for (int i = 0; i < text.Length;)
        {
            int length = char.IsSurrogatePair(text, i) ? 2 : 1;
            int codePoint = char.ConvertToUtf32(text, i);
            if (codePoint >= ' ' && codePoint != 0x7F)
            {
                // Control characters before this one go as text, then the character as a key press.
                if (i > start)
                    Window.Type(text.Substring(start, i - start));
                Key key = Key.FromCodePoint(codePoint);
                KeyModifiers modifiers = codePoint is >= 'A' and <= 'Z' ? KeyModifiers.Shift : KeyModifiers.None;
                if (!Window.KeyDown(key, modifiers))
                    Window.Type(text.Substring(i, length));
                Window.KeyUp(key, modifiers);
                RunUntilIdle();
                start = i + length;
            }

            i += length;
        }

        if (start < text.Length)
            Window.Type(text[start..]);
        RunUntilIdle();
    }

    /// <summary>
    /// Delivers a whole string as committed text, as an input method commits a composition or a paste of typed text
    /// would: no key presses, so nothing that listens to keys (type-ahead, shortcuts) sees it. Then runs until idle.
    /// </summary>
    public void Commit(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ThrowIfDisposed();
        Window.Type(text);
        RunUntilIdle();
    }

    /// <summary>Clicks a node to focus it, then types text into it.</summary>
    public void Type(Node node, string text)
    {
        Click(node);
        Type(text);
    }

    /// <summary>Moves focus to a node directly (as a program does with <see cref="Node.Focus()"/>), then runs until idle.</summary>
    /// <returns>Whether the node took focus.</returns>
    public bool Focus(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        bool focused = node.Focus();
        RunUntilIdle();
        return focused;
    }

    /// <summary>The node that has focus, or <see langword="null"/>.</summary>
    public Node? FocusedNode => Host.FocusedNode;

    private void ClickAt(Node node, PointerButton button, int clickCount)
    {
        Point point = ReachableCenter(node);
        PointerWindow.Move(point);
        PointerWindow.Down(point, button, clickCount);
        PointerWindow.Up(point, button, clickCount);
        RunUntilIdle();
    }

    /// <summary>The window the last node reached by the pointer is in: the main window, or one of its popups (a menu, a drop-down).</summary>
    private TestWindow PointerWindow => _pointerWindow ?? Window;

    private TestWindow? _pointerWindow;

    private Point ReachableCenter(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        ThrowIfDisposed();
        RunUntilIdle();
        if (!node.IsMounted)
            throw new UITestException("The node is not in the window's tree.");
        WindowHost host = HostOf(node) ?? throw new UITestException("The node is in none of the window's trees, overlays or popups.");
        var window = (TestWindow)host.Window;
        _pointerWindow = window;
        FinishMoving(node);
        if (TryReach(host, window, node, out Point point, out Node? hit))
            return point;

        // A person scrolls a node into view before pointing at it: every scrolling container around it scrolls, innermost
        // first, as far as it takes (Scroller.BringIntoView, what keyboard focus does), and any glide is run to its end.
        if (HasScrollingAncestor(node))
        {
            Scroller.BringIntoView(node);
            RunUntilIdle();
            FinishScrolling(node);
            if (TryReach(host, window, node, out point, out hit))
                return point;
        }

        if (point.X < 0 || point.Y < 0 || point.X >= window.Size.Width || point.Y >= window.Size.Height)
            throw new UITestException("The node's centre (" + Describe(point) + ") is outside the window" + (HasScrollingAncestor(node) ? ", even scrolled into view." : ", and nothing around it scrolls."));
        throw new UITestException(hit is null
            ? "Nothing is hit at the node's centre (" + Describe(point) + "): the node is hidden, clipped or has no size."
            : "The node's centre (" + Describe(point) + ") is covered by another node (" + NodeQuery.DescribePath(hit) + ").");
    }

    private static bool TryReach(WindowHost host, TestWindow window, Node node, out Point point, out Node? hit)
    {
        point = CenterOf(node);
        hit = null;
        if (point.X < 0 || point.Y < 0 || point.X >= window.Size.Width || point.Y >= window.Size.Height)
            return false;
        hit = host.HitTest(point);
        for (Node? n = hit; n is not null; n = n.Parent)
        {
            if (n == node)
                return true;
        }

        return false;
    }

    private static bool HasScrollingAncestor(Node node)
    {
        for (Node? n = node.Parent; n is not null; n = n.Parent)
        {
            if (n is Scroller)
                return true;
        }

        return false;
    }

    /// <summary>Moves time on while a scrolling container around a node glides, so the node is where the scroll ends.</summary>
    /// <summary>
    /// A person waits for a node moving into place (a popup's entrance, a scale while pressed) to settle before pointing at
    /// it, as it is hit where it is drawn: runs frames until the transforms of the node and its ancestors end their
    /// transitions.
    /// </summary>
    private void FinishMoving(Node node)
    {
        for (int frames = 0; frames < 1000 && node.BoundsInWindow != node.SettledBoundsInWindow; frames++)
            AdvanceTime(_options.FrameInterval);
    }

    private void FinishScrolling(Node node)
    {
        for (int frames = 0; frames < 1000; frames++)
        {
            bool gliding = false;
            for (Node? n = node.Parent; n is not null; n = n.Parent)
            {
                if (n is Scroller { IsScrollAnimating: true })
                    gliding = true;
            }

            if (!gliding)
                return;
            AdvanceTime(_options.FrameInterval);
        }
    }

    /// <summary>The window (or popup) whose tree, or overlay, holds a node.</summary>
    internal WindowHost? HostOf(Node node)
    {
        Node top = node;
        while (top.Parent is { } parent)
            top = parent;
        return Find(Host, top);

        static WindowHost? Find(WindowHost host, Node top)
        {
            if (host.Root == top)
                return host;
            foreach (Node overlay in host.OverlayRoots)
            {
                if (overlay == top)
                    return host;
            }

            foreach (WindowHost popup in host.OpenPopupHosts)
            {
                if (Find(popup, top) is { } found)
                    return found;
            }

            return null;
        }
    }

    private static string Describe(Point point) =>
        point.X.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", " + point.Y.ToString(System.Globalization.CultureInfo.InvariantCulture);

    // ---- Environment ----

    /// <summary>The system appearance the platform reports (dark, high contrast, reduced motion, accent); setting it notifies the window and runs until idle.</summary>
    public SystemAppearance Appearance
    {
        get => Platform.Appearance;
        set
        {
            ThrowIfDisposed();
            Platform.Appearance = value;
            RunUntilIdle();
        }
    }

    /// <summary>The window's theme.</summary>
    public Theme Theme => Host.Theme;

    /// <summary>Chooses light, dark or the system's choice for the application (<see cref="AppTheme.Mode"/>; restored when the test is disposed), then runs until idle.</summary>
    public void SetThemeMode(ThemeMode mode)
    {
        ThrowIfDisposed();
        AppTheme.Mode = mode;
        RunUntilIdle();
    }

    /// <summary>The window's layout direction; setting it lays the window out again and runs until idle.</summary>
    public LayoutDirection Direction
    {
        get => Host.Direction;
        set
        {
            ThrowIfDisposed();
            Host.Direction = value;
            RunUntilIdle();
        }
    }

    /// <summary>The window's content size in logical pixels; setting it resizes the window as a user would, then runs until idle.</summary>
    public Size Size
    {
        get => Window.Size;
        set
        {
            ThrowIfDisposed();
            Window.Resize(value, Window.Scale);
            RunUntilIdle();
        }
    }

    /// <summary>Device pixels per logical pixel; setting it moves the window to a display of that scale, then runs until idle.</summary>
    public float Scale
    {
        get => Window.Scale;
        set
        {
            ThrowIfDisposed();
            Window.Resize(Window.Size, value);
            RunUntilIdle();
        }
    }

    /// <summary>Whether the window has keyboard focus; setting it sends the window to the background or brings it back, then runs until idle.</summary>
    public bool WindowFocused
    {
        get => Window.IsFocused;
        set
        {
            ThrowIfDisposed();
            Window.SetFocused(value);
            RunUntilIdle();
        }
    }

    /// <summary>
    /// Whether the system reports that nothing of the window can be seen; setting it occludes the window or brings it back
    /// (the application to the background on a phone, a tab hidden in a browser), then runs until idle. The window's
    /// <see cref="AppWindow.IsOnScreen"/> and the application's <see cref="AppLifecycle.State"/> follow.
    /// </summary>
    public bool WindowOccluded
    {
        get => Window.IsOccluded;
        set
        {
            ThrowIfDisposed();
            Window.SetOccluded(value);
            RunUntilIdle();
        }
    }

    /// <summary>
    /// Whether the system has suspended the application; setting it suspends or resumes it (the computer going to sleep,
    /// a browser freezing the page), then runs until idle. <see cref="AppLifecycle.State"/> is
    /// <see cref="AppState.Suspended"/> meanwhile.
    /// </summary>
    public bool Suspended
    {
        get => Platform.IsSuspended;
        set
        {
            ThrowIfDisposed();
            Platform.SetSuspended(value);
            RunUntilIdle();
        }
    }

    /// <summary>The system warns that memory is short (<see cref="AppLifecycle.MemoryWarning"/>), then runs until idle.</summary>
    /// <param name="critical">Whether the system is about to end applications to free memory.</param>
    public void WarnMemory(bool critical = false)
    {
        ThrowIfDisposed();
        Platform.WarnMemory(critical);
        RunUntilIdle();
    }

    // ---- Capture ----

    /// <summary>
    /// Runs until idle and draws the window's last frame through the capture renderer (the software renderer unless
    /// <see cref="TestOptions.CreateRenderer"/> gives another): premultiplied RGBA at the window's pixel size.
    /// </summary>
    public Image Capture()
    {
        ThrowIfDisposed();
        RunUntilIdle();
        return Renderer.Capture();
    }

    /// <summary>
    /// Captures the window and fails unless it matches a reference image within a tolerance; see
    /// <see cref="ImageComparison"/> for how missing references and updates are handled.
    /// </summary>
    /// <param name="name">
    /// The reference: a name, stored as <c>References/&lt;name&gt;.png</c> next to the calling source file, or a path
    /// ending in <c>.png</c> (relative paths are relative to that directory).
    /// </param>
    /// <param name="tolerance">The largest difference of a channel that still counts as equal.</param>
    /// <param name="allowedPixels">How many pixels may differ by more than the tolerance.</param>
    /// <param name="callerFile">Filled in by the compiler.</param>
    public void AssertMatchesReference(string name, int tolerance = 1, int allowedPixels = 0, [CallerFilePath] string callerFile = "")
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        string directory = Path.GetDirectoryName(callerFile) ?? Environment.CurrentDirectory;
        string path = name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(directory, name)
            : Path.Combine(directory, "References", name + ".png");
        ImageComparison.AssertMatchesReference(Capture(), path, tolerance, allowedPixels);
    }

    // ---- Disposal ----

    /// <summary>Closes the window (when the test opened it), tears its tree down and lets the next test start.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (!_ownsWindow)
            return;
        try
        {
            if (!Host.IsClosed)
                Window.Close();
            Platform.DrainPosted();
            Reactive.Flush();
        }
        finally
        {
            Platform.Dispose();
            _theme.Restore();
            s_gate.Release();
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    /// <summary>The application-wide theme settings a test may change.</summary>
    private readonly struct ThemeState
    {
        private readonly Design _design;
        private readonly ThemeMode _mode;
        private readonly Theme _light;
        private readonly Theme _dark;
        private readonly Theme _highContrast;
        private readonly Color? _accent;
        private readonly bool? _reducesMotion;
        private readonly bool? _reducesTransparency;
        private readonly ScrollBarMode? _scrollBars;
        private readonly Fuju.Animation.Motion _transition;

        private ThemeState(Design design, ThemeMode mode, Theme light, Theme dark, Theme highContrast, Color? accent, bool? reducesMotion, bool? reducesTransparency, ScrollBarMode? scrollBars, Fuju.Animation.Motion transition)
        {
            _design = design;
            _scrollBars = scrollBars;
            _mode = mode;
            _light = light;
            _dark = dark;
            _highContrast = highContrast;
            _accent = accent;
            _reducesMotion = reducesMotion;
            _reducesTransparency = reducesTransparency;
            _transition = transition;
        }

        public static ThemeState Save() =>
            new(AppTheme.Design, AppTheme.Mode, AppTheme.Light, AppTheme.Dark, AppTheme.HighContrast, AppTheme.Accent, AppTheme.ReducesMotion, AppTheme.ReducesTransparency, AppTheme.ScrollBars, AppTheme.Transition);

        public void Restore()
        {
            AppTheme.Design = _design;
            AppTheme.Mode = _mode;
            AppTheme.Light = _light;
            AppTheme.Dark = _dark;
            AppTheme.HighContrast = _highContrast;
            AppTheme.Accent = _accent;
            AppTheme.ReducesMotion = _reducesMotion;
            AppTheme.ReducesTransparency = _reducesTransparency;
            AppTheme.ScrollBars = _scrollBars;
            AppTheme.Transition = _transition;
        }
    }
}
