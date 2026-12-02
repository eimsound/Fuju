using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Controls;

/// <summary>Helpers shared by the controls' tests: stepping time, comparing retained frames, finding parts.</summary>
internal static class ControlTestSupport
{
    /// <summary>Delivers frames until the window is idle, through animations longer than <see cref="TestWindow.Settle"/> allows.</summary>
    public static int Finish(Harness ui, int limit = 400) => ui.Window.Settle(limit);

    /// <summary>Delivers up to a number of frames (16 ms each) while the window asks for them.</summary>
    public static int Step(Harness ui, int frames)
    {
        int delivered = 0;
        while (delivered < frames && ui.Window.Frame())
            delivered++;
        return delivered;
    }

    /// <summary>Asks for a frame and delivers it, so that time passes even while nothing animates.</summary>
    public static void Tick(Harness ui, int frames = 1)
    {
        for (int i = 0; i < frames; i++)
        {
            ui.Window.RequestFrame();
            ui.Window.Frame();
        }
    }

    public static void PressKey(Harness ui, NamedKey key, KeyModifiers modifiers = KeyModifiers.None)
    {
        ui.Window.Press(key, modifiers);
        Finish(ui);
    }

    public static void Space(Harness ui)
    {
        ui.Window.Press(Fuju.Key.Space);
        Finish(ui);
    }

    public static void Click(Harness ui, Node node)
    {
        ui.Window.Click(node);
        Finish(ui);
    }

    public static void Hover(Harness ui, Node node)
    {
        Point center = UITest.CenterOf(node);
        ui.Window.Move(center.X, center.Y);
        Finish(ui);
    }

    /// <summary>The first node of a type at or below a node, in tree order.</summary>
    public static T Find<T>(Node root, Func<T, bool>? match = null)
        where T : Node =>
        TryFind(root, match) ?? throw new AssertFailedException("No " + typeof(T).Name + " found.");

    public static T? TryFind<T>(Node root, Func<T, bool>? match = null)
        where T : Node
    {
        if (root is T t && (match is null || match(t)))
            return t;
        foreach (Node child in root.Children)
        {
            if (TryFind(child, match) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>
    /// Asserts that the frame just rendered equals a full repaint at the same timestamp (animations do not move),
    /// which it then renders. Returns the counts of the retained frame.
    /// </summary>
    public static (int Painted, int Replayed) AssertSameAsFullRepaint(Harness ui, string what) =>
        AssertSameAsFullRepaint(ui.Window, ui.Host, what);

    /// <summary>
    /// Asserts that the frame just rendered on <paramref name="window"/> equals a full repaint at the same
    /// timestamp, which it then renders. Returns the counts of the retained frame.
    /// </summary>
    public static (int Painted, int Replayed) AssertSameAsFullRepaint(TestWindow window, WindowHost host, string what)
    {
        PaintContext paint = host.PaintContext!;
        (int, int) counts = (paint.PaintedNodes, paint.ReplayedNodes);
        Snapshot retained = Snapshot.Of(window.TestRenderer.LastScene!);
        host.InvalidatePaint();
        Assert.IsTrue(window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, paint.ReplayedNodes, what + ": the reference frame repaints everything");
        Snapshot.Of(window.TestRenderer.LastScene!).AssertSameAs(retained, what);
        return counts;
    }

    /// <summary>
    /// Delivers frames until the window is idle, comparing every other retained frame (and the last) with a full
    /// repaint. Returns the number of frames delivered, not counting the reference frames.
    /// </summary>
    public static int SettleComparing(Harness ui, string what, int limit = 200)
    {
        int frames = 0;
        while (ui.Window.Frame())
        {
            frames++;
            Assert.IsLessThan(limit, frames, what + ": the window kept requesting frames");
            if (frames % 2 == 1 || !ui.Window.FramePending)
                AssertSameAsFullRepaint(ui, what + ", frame " + frames);
        }

        return frames;
    }

    /// <summary>Everything a renderer reads from a scene, copied.</summary>
    internal sealed class Snapshot(Quad[] quads, MonoSprite[] sprites, ShadowPrimitive[] shadows, LayerComposite[] composites, ClipRect[] clips, Batch[] batches, LayerInfo[] layers, string paths)
    {
        public static Snapshot Of(Scene scene) =>
            new(scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.Shadows.ToArray(), scene.LayerComposites.ToArray(),
                scene.Clips.ToArray(), scene.Batches.ToArray(), scene.Layers.ToArray(), ScenePaths.Describe(scene));

        public void AssertSameAs(Snapshot other, string what)
        {
            CollectionAssert.AreEqual(other.Quads, quads, what + ": quads");
            CollectionAssert.AreEqual(other.Sprites, sprites, what + ": sprites");
            Assert.AreEqual(other.Paths, paths, what + ": paths");
            CollectionAssert.AreEqual(other.Shadows, shadows, what + ": shadows");
            CollectionAssert.AreEqual(other.Composites, composites, what + ": composites");
            CollectionAssert.AreEqual(other.Clips, clips, what + ": clips");
            CollectionAssert.AreEqual(other.Batches, batches, what + ": batches");
            CollectionAssert.AreEqual(other.Layers, layers, what + ": layers");
        }

        private Quad[] Quads => quads;

        private MonoSprite[] Sprites => sprites;

        private string Paths => paths;

        private ShadowPrimitive[] Shadows => shadows;

        private LayerComposite[] Composites => composites;

        private ClipRect[] Clips => clips;

        private Batch[] Batches => batches;

        private LayerInfo[] Layers => layers;
    }

    /// <summary>The fill of a node drawn with its background inside or under its border: the largest quad within it.</summary>
    public static Quad FillOf(Harness ui, Node node)
    {
        Point o = Styling.StyleTestSupport.Origin(node);
        float s = ui.Host.Scale;
        var bounds = new Rect(MathF.Floor((o.X * s) + 0.5f), MathF.Floor((o.Y * s) + 0.5f), MathF.Floor(((o.X + node.Size.Width) * s) + 0.5f) - MathF.Floor((o.X * s) + 0.5f), MathF.Floor(((o.Y + node.Size.Height) * s) + 0.5f) - MathF.Floor((o.Y * s) + 0.5f));
        Quad best = default;
        float area = -1;
        foreach (Quad quad in ui.Scene.Quads)
        {
            Rect b = quad.Bounds;
            if (b.X >= bounds.X && b.Y >= bounds.Y && b.Right <= bounds.Right && b.Bottom <= bounds.Bottom && quad.Background.A > 0 && b.Width * b.Height > area)
            {
                best = quad;
                area = b.Width * b.Height;
            }
        }

        return area >= 0 ? best : throw new AssertFailedException("No fill drawn in the node.");
    }

    /// <summary>Allocated bytes on this thread while an action runs, after it has run often enough to warm every call site.</summary>
    public static long Allocations(Action action, int warmups = 3)
    {
        for (int i = 0; i < warmups; i++)
            action();
        long before = GC.GetAllocatedBytesForCurrentThread();
        action();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
