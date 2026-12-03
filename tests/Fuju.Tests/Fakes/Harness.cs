using Fuju.Graphics;

namespace Fuju.Tests.Fakes;

/// <summary>
/// One window on Fuju.Testing's platform, opened on some content, with helpers for driving it frame by frame. The
/// framework's tests drive single frames and posted work by hand (where UITest runs until idle), and assert on
/// internals; the platform, window, renderer, text system and clock are Fuju.Testing's.
/// </summary>
internal sealed class Harness : IDisposable
{
    private Harness(TestPlatform platform, WindowHost host)
    {
        Platform = platform;
        Host = host;
        Window = platform.Windows[^1];
    }

    public TestPlatform Platform { get; }

    public WindowHost Host { get; }

    public TestWindow Window { get; }

    public TestRenderer Renderer => Window.TestRenderer;

    public TestTextSystem Text => (TestTextSystem)Platform.TextSystem;

    public Scene Scene => Renderer.LastScene ?? throw new InvalidOperationException("Nothing has been rendered.");

    public Node Root => Host.Root!;

    /// <summary>Opens a window on content and delivers frames until it is idle.</summary>
    public static Harness Open(Func<Node> content, float width = 400, float height = 300, float scale = 1, int maxTextureSize = 8192,
        Action<TestPlatform>? configure = null) =>
        Open(content, width, height, scale, maxTextureSize, settle: true, configure);

    /// <summary>Opens a window on content; without <paramref name="settle"/> only the first frame is delivered, for content that animates forever.</summary>
    public static Harness Open(Func<Node> content, float width, float height, float scale, int maxTextureSize, bool settle,
        Action<TestPlatform>? configure = null)
    {
        var platform = new TestPlatform(new TestOptions { Scale = scale, MaxTextureSize = maxTextureSize, ImageDecoder = new FakeImageDecoder() });
        configure?.Invoke(platform);
        WindowHost host = WindowHost.Open(platform, new Window("Test", new Size(width, height), content));
        var harness = new Harness(platform, host);
        if (settle)
            harness.Settle();
        else
            harness.Window.Frame();
        return harness;
    }

    /// <summary>Opens a window on content on a platform set up with <paramref name="options"/>, and delivers frames until it is idle.</summary>
    public static Harness Open(TestOptions options, Func<Node> content)
    {
        var platform = new TestPlatform(options);
        var harness = new Harness(platform, WindowHost.Open(platform, new Window("Test", new Size(400, 300), content)));
        harness.Settle();
        return harness;
    }

    /// <summary>Opens a window from a description and delivers frames until it is idle.</summary>
    public static Harness Open(Window window, Action<TestPlatform>? configure = null)
    {
        var platform = new TestPlatform(new TestOptions { ImageDecoder = new FakeImageDecoder() });
        configure?.Invoke(platform);
        var harness = new Harness(platform, WindowHost.Open(platform, window));
        harness.Settle();
        return harness;
    }

    /// <summary>Delivers frames to every window (popups too) until none asks for one; returns how many.</summary>
    public int Settle()
    {
        int frames = 0;
        for (int round = 0; round < 20; round++)
        {
            int delivered = 0;
            for (int i = 0; i < Platform.Windows.Count; i++)
                delivered += Platform.Windows[i].Settle(60);
            if (delivered == 0)
                return frames;
            frames += delivered;
        }

        throw new InvalidOperationException("The windows kept requesting frames.");
    }

    /// <summary>Runs posted work and frames, as the event loop would, until neither is left.</summary>
    public void Pump()
    {
        for (int i = 0; i < 100; i++)
        {
            int posted = Platform.DrainPosted();
            int frames = Settle();
            if (posted == 0 && frames == 0)
                return;
        }

        throw new InvalidOperationException("The event loop never became idle.");
    }

    /// <summary>
    /// Pumps until a condition holds, waiting for work that other threads post in between. Fails after
    /// a generous timeout, which only a broken test reaches.
    /// </summary>
    public void PumpUntil(Func<bool> condition, int timeoutSeconds = 10)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (true)
        {
            Pump();
            if (condition())
                return;
            TimeSpan left = deadline - DateTime.UtcNow;
            if (left <= TimeSpan.Zero)
                throw new TimeoutException("The condition did not become true.");
            Platform.WaitForPost(TimeSpan.FromMilliseconds(Math.Min(left.TotalMilliseconds, 5)));
        }
    }

    /// <summary>All nodes of a type, in tree order.</summary>
    public List<T> All<T>()
        where T : Node
    {
        var result = new List<T>();
        if (Host.Root is { } root)
            Collect(root, result);
        return result;
    }

    public T One<T>()
        where T : Node
    {
        List<T> all = All<T>();
        Assert.HasCount(1, all);
        return all[0];
    }

    public void Dispose()
    {
        if (!Host.IsClosed)
            Window.Close();
        Reactive.Flush();
    }

    private static void Collect<T>(Node node, List<T> result)
        where T : Node
    {
        if (node is T match)
            result.Add(match);
        foreach (Node child in node.Children)
            Collect(child, result);
    }
}

/// <summary>Snapshots of the core's work counters, for asserting how much a change did.</summary>
internal readonly struct Work
{
    private readonly long _runs;
    private readonly long _nodes;
    private readonly long _tree;

    private Work(long runs, long nodes, long tree)
    {
        _runs = runs;
        _nodes = nodes;
        _tree = tree;
    }

    public static Work Start() => new(Counters.ComputationRuns, Counters.NodesCreated, Counters.TreeMutations);

    public long Runs => Counters.ComputationRuns - _runs;

    public long NodesCreated => Counters.NodesCreated - _nodes;

    public long TreeMutations => Counters.TreeMutations - _tree;

    public override string ToString() => $"runs={Runs} nodes={NodesCreated} tree={TreeMutations}";
}
