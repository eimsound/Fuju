using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

[TestClass]
public sealed class WindowHostTests
{
    [TestMethod]
    public void AnIdleWindowRequestsNoFrames()
    {
        using var ui = Harness.Open(() => new Counter());
        int requests = ui.Window.FrameRequests;
        int renders = ui.Renderer.RenderCount;

        // Pointer moves over parts of the tree without hover styles, and over nothing in particular.
        ui.Window.Move(390, 290);
        ui.Window.Move(395, 295);
        ui.Window.Leave();
        Reactive.Flush();

        Assert.IsFalse(ui.Window.FramePending);
        Assert.AreEqual(requests, ui.Window.FrameRequests);

        // A frame the platform delivers anyway does no work.
        ui.Window.Events.OnFrame(TimeSpan.FromSeconds(1));
        Assert.AreEqual(renders, ui.Renderer.RenderCount);
        Assert.IsFalse(ui.Window.FramePending);
    }

    [TestMethod]
    public void OpeningAWindowRendersOneFrame()
    {
        var platform = new TestPlatform();
        WindowHost host = WindowHost.Open(platform, new Window("Hello", new Size(320, 200), () => Text("hi")));
        TestWindow window = platform.Windows[0];
        Assert.AreEqual("Hello", window.Options.Title);
        Assert.AreEqual(new Size(320, 200), window.Options.Size);
        Assert.IsTrue(window.FramePending);
        Assert.AreEqual(1, window.Settle());
        Assert.AreEqual(1, window.TestRenderer.RenderCount);
        Assert.AreEqual(2, window.TestRenderer.LastScene!.MonoSprites.Length);
        host.Close();
    }

    [TestMethod]
    public void ACloseRequestClosesTheWindowAndTearsTheTreeDown()
    {
        NamedCounter counter = null!;
        var ui = Harness.Open(() => counter = new NamedCounter("A"));
        WindowHost? closed = null;
        ui.Host.Closed += h => closed = h;

        ui.Window.Events.OnCloseRequested();
        Assert.IsTrue(ui.Window.IsClosed);
        Assert.AreSame(ui.Host, closed);
        Assert.IsTrue(ui.Host.IsClosed);
        Assert.IsNull(ui.Host.Root);
        Assert.IsFalse(counter.IsMounted);
        Assert.AreEqual(0, counter.SubscriptionCount);

        counter.Count = 1;
        Assert.IsFalse(ui.Window.FramePending, "A closed window requests nothing.");
        Reactive.Flush();
    }

    [TestMethod]
    public void TheCounterAppRunsEndToEnd()
    {
        var platform = new TestPlatform();
        Counter? counter = null;
        int exit = -1;
        platform.Script = p =>
        {
            TestWindow window = p.Windows[0];
            window.Settle();
            var host = (WindowHost)window.Events;
            counter = (Counter)host.Root!;
            Scene scene = window.TestRenderer.LastScene!;

            // "Clicked 0 times" has 13 inked glyphs; the buttons add one each.
            Assert.AreEqual(13 + 2, scene.MonoSprites.Length);
            // Each Fluent button: its fill inside the border, the border, and the border's darker bottom edge.
            Assert.AreEqual(2 * 3, scene.Quads.Length);

            List<StackLayout> buttons = Find<StackLayout>(host.Root!);
            window.Click(buttons[1]);
            Assert.IsTrue(window.FramePending);
            Assert.IsGreaterThanOrEqualTo(1, window.Settle(), "The background fades back over 83 ms.");
            Assert.AreEqual(1, counter.Count);
            Assert.AreEqual("Clicked 1 times", Find<TextNode>(host.Root!)[0].Content);
            Assert.AreEqual(13 + 2, window.TestRenderer.LastScene!.MonoSprites.Length);

            for (int i = 0; i < 9; i++)
                window.Click(buttons[1]);
            window.Settle();
            Assert.AreEqual(10, counter.Count);
            List<TextNode> texts = Find<TextNode>(host.Root!);
            Assert.AreEqual("That is plenty", texts[^1].Content);
            Assert.AreEqual(Counter.PlentyColor, texts[^1].TextColor);
            int plentyGlyphs = "Thatisplenty".Length;
            Assert.AreEqual(14 + 2 + plentyGlyphs, window.TestRenderer.LastScene!.MonoSprites.Length);
            int orange = 0;
            foreach (MonoSprite sprite in window.TestRenderer.LastScene!.MonoSprites)
                orange += sprite.Color == Counter.PlentyColor ? 1 : 0;
            Assert.AreEqual(plentyGlyphs, orange);

            window.Click(buttons[0]);
            window.Settle();
            Assert.AreEqual(9, counter.Count);
            Assert.AreEqual(13 + 2, window.TestRenderer.LastScene!.MonoSprites.Length, "Below ten the note is gone.");

            window.Events.OnCloseRequested();
        };

        exit = App.Run(new CounterApp(), platform);
        Assert.AreEqual(0, exit);
        Assert.IsTrue(platform.QuitRequested, "Closing the last window ends the event loop.");
        Assert.IsNotNull(counter);
        Assert.IsFalse(counter.IsMounted);
        Assert.IsTrue(platform.Windows[0].IsDisposed, "The core disposes the window once it has closed.");
    }

    [TestMethod]
    public void WindowsStillOpenWhenTheLoopEndsAreClosedBeforeRunReturns()
    {
        var platform = new TestPlatform();
        Counter? counter = null;
        platform.Script = p =>
        {
            p.Windows[0].Settle();
            counter = (Counter)((WindowHost)p.Windows[0].Events).Root!;
            p.Quit(); // As Cmd+Q does: the loop ends with the window open.
        };

        Assert.AreEqual(0, App.Run(new CounterApp(), platform));
        Assert.IsTrue(platform.Windows[0].IsClosed);
        Assert.IsTrue(platform.Windows[0].IsDisposed);
        Assert.IsFalse(counter!.IsMounted);
    }

    [TestMethod]
    public void TheCounterIsLaidOutAsDescribed()
    {
        using var ui = Harness.Open(() => new Counter());
        List<TextNode> texts = ui.All<TextNode>();
        List<StackLayout> buttons = ui.All<StackLayout>();

        // Padding 16; "Clicked 0 times" at 24 px is 15 glyphs of 12 by 24.
        Assert.AreEqual(new Rect(16, 16, 180, 24), Absolute(texts[0]));

        // Buttons: Fluent's 12, 6, 12, 7 padding around 7 by 14 glyphs; the row sits a gap of 12 below the text.
        Assert.AreEqual(new Rect(16, 52, 31, 27), Absolute(buttons[0]));
        Assert.AreEqual(new Rect(55, 52, 31, 27), Absolute(buttons[1]));
    }

    [TestMethod]
    public void UnownedComputationsWakeTheApplication()
    {
        var platform = new TestPlatform();
        var value = new Signal<int>(0);
        Effect? effect = null;
        int seen = -1;
        platform.Script = p =>
        {
            TestWindow window = p.Windows[0];
            window.Settle();

            // An effect started outside any window: it still gets a frame to flush in.
            effect = Effect.Start(() => seen = value.Value);
            value.Value = 5;
            Assert.IsTrue(window.FramePending);
            window.Settle();
            Assert.AreEqual(5, seen);
            effect.Dispose();
            window.Events.OnCloseRequested();
        };

        App.Run(new CounterApp(), platform);
        Assert.AreEqual(5, seen);
        Assert.IsNull(Reactive.WakeRequested, "The hook is removed when the application ends.");
    }

    private static Rect Absolute(Node node)
    {
        float x = 0, y = 0;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Rect(x, y, node.Size.Width, node.Size.Height);
    }

    private static List<T> Find<T>(Node root)
        where T : Node
    {
        var result = new List<T>();
        Visit(root);
        return result;

        void Visit(Node node)
        {
            if (node is T match)
                result.Add(match);
            foreach (Node child in node.Children)
                Visit(child);
        }
    }
}
