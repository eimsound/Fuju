using CounterFixture;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;
using static Fuju.Windows.Tests.Support.NativeWindows;

namespace Fuju.Windows.Tests.EndToEnd;

/// <summary>
/// The shared test counter's component through the whole Windows stack: <see cref="App.Run"/> on
/// <see cref="WindowsPlatform"/>, a real window with its Direct3D 11 swap chain, DirectWrite, and window messages
/// posted to that window, checked through the component's state and the pixels of the frames it presented.
/// </summary>
/// <remarks>
/// <para>
/// Nothing reaches the user's session: input is posted to the test's own window as the system would post it
/// (never <c>SendInput</c>), the window opens without activation (<see cref="WindowsPlatform.OpensWindowsInactive"/>,
/// since the core does not pass <see cref="WindowOptions.ShowInactive"/> on), keyboard focus is simulated with
/// <c>WM_SETFOCUS</c>, modifier keys are set in the UI thread's own key state, and an input method composition
/// is scripted (<see cref="ScriptedInputMethod"/>). Each test opens one small window for about a second.
/// </para>
/// <para>
/// Pixels are those of the last frame the window presented: its renderer draws that frame's scene again into an
/// offscreen target of the window's size, with the same pipelines and the same glyph atlas.
/// </para>
/// </remarks>
[TestClass]
public sealed partial class CounterWindowTests
{
    /// <summary>The counter alone, as the sample shows it, in a smaller window.</summary>
    private sealed class SmallCounterApp(Action onStarted) : App
    {
        protected override Window MainWindow() => Window("Counter", new Size(260, 140), () => new Counter());

        protected override void OnStarted() => onStarted();
    }

    private static Point Origin(Node node)
    {
        float x = 0, y = 0;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    private static Point Center(Node node)
    {
        Point origin = Origin(node);
        return new Point(origin.X + node.Size.Width / 2, origin.Y + node.Size.Height / 2);
    }

    /// <summary>Posts a move, a press and a release at a logical point, as the mouse would.</summary>
    private static void Click(Win32Window window, Point point)
    {
        nint at = Position((int)MathF.Round(point.X * window.Scale), (int)MathF.Round(point.Y * window.Scale));
        PostMessageW(window.NativeWindow, WM_MOUSEMOVE, 0, at);
        PostMessageW(window.NativeWindow, WM_LBUTTONDOWN, MK_LBUTTON, at);
        PostMessageW(window.NativeWindow, WM_LBUTTONUP, 0, at);
    }

    /// <summary>The pixels of the last frame the window presented.</summary>
    private static Image Capture(Win32Window window)
    {
        D3D11Renderer renderer = (D3D11Renderer)window.Renderer;
        Scene scene = renderer.LastScene ?? throw new AssertFailedException("The window has not presented a frame.");
        PixelSize size = window.PixelSize;
        byte[] pixels = new byte[size.Width * size.Height * 4];
        renderer.RenderToPixels(scene, size, renderer.LastClear, pixels);
        return new Image(size.Width, size.Height, pixels);
    }

    /// <summary>A node's bounds in device pixels.</summary>
    private static (int Left, int Top, int Right, int Bottom) Device(Node node, float scale)
    {
        Point origin = Origin(node);
        return ((int)MathF.Floor(origin.X * scale), (int)MathF.Floor(origin.Y * scale),
            (int)MathF.Ceiling((origin.X + node.Size.Width) * scale), (int)MathF.Ceiling((origin.Y + node.Size.Height) * scale));
    }

    /// <summary>How many pixels of a node's bounds, grown by <paramref name="margin"/> device pixels, match a predicate.</summary>
    private static int Count(Image image, Node node, float scale, Func<Rgba, bool> predicate, int margin = 0)
    {
        (int left, int top, int right, int bottom) = Device(node, scale);
        left -= margin;
        top -= margin;
        right += margin;
        bottom += margin;
        int count = 0;
        for (int y = Math.Max(0, top); y < Math.Min(image.Height, bottom); y++)
        {
            for (int x = Math.Max(0, left); x < Math.Min(image.Width, right); x++)
            {
                if (predicate(image[x, y]))
                    count++;
            }
        }

        return count;
    }

    /// <summary>A hash of a node's pixels, to tell whether what it shows changed.</summary>
    private static long Fingerprint(Image image, Node node, float scale)
    {
        (int left, int top, int right, int bottom) = Device(node, scale);
        long hash = 17;
        for (int y = Math.Max(0, top); y < Math.Min(image.Height, bottom); y++)
        {
            for (int x = Math.Max(0, left); x < Math.Min(image.Width, right); x++)
            {
                Rgba p = image[x, y];
                hash = hash * 31 + (p.R << 16 | p.G << 8 | p.B);
            }
        }

        return hash;
    }

    private static bool IsInk(Rgba p) => p.R < 0x80 && p.G < 0x80 && p.B < 0x80;

    private static bool IsOrange(Rgba p) => p.R > 0xA0 && p.R - p.B > 0x50 && p.G > p.B;

    /// <summary>A straight-alpha colour over an opaque one, as the renderer blends.</summary>
    private static Rgba Over(Color top, Rgba bottom)
    {
        static byte Channel(float c, float a, byte under) => (byte)Math.Clamp((int)MathF.Floor((c * a + under / 255f * (1 - a)) * 255 + 0.5f), 0, 255);
        return new Rgba(Channel(top.R, top.A, bottom.R), Channel(top.G, top.A, bottom.G), Channel(top.B, top.A, bottom.B), 255);
    }

    [TestMethod]
    public void ClicksIncrementTheCounterAndTheConditionalTextAppears()
    {
        InteractiveSession.Require();
        int exit = -1;
        string? labelAtOpen = null, labelAfterClick = null, labelAfterTen = null;
        long labelPixelsAtOpen = 0, labelPixelsAfterClick = 0;
        int inkAtOpen = 0, plentyBeforeTen = -1, orangeAfterTen = 0;
        Rgba plusInterior = default, restingFill = default, hoverFill = default;
        float scale = 0;
        Counter? counter = null;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            IDisposable? step1 = null, step2 = null, step3 = null;
            bool timedOut = false;
            try
            {
                var app = new SmallCounterApp(() =>
                {
                    Win32Window window = platform.Windows[0];
                    var host = (WindowHost)window.Events;
                    var renderer = (D3D11Renderer)window.Renderer;
                    step1 = Loop.When(platform, () => renderer.FramesPresented >= 1, () =>
                    {
                        scale = window.Scale;
                        counter = (Counter)host.Root!;
                        Node column = counter.Children[0];
                        TextNode label = (TextNode)column.Children[0];
                        labelAtOpen = label.Content;
                        Image image = Capture(window);
                        labelPixelsAtOpen = Fingerprint(image, label, scale);
                        inkAtOpen = Count(image, label, scale, IsInk);
                        Node plus = column.Children[1].Children[1];
                        Click(window, Center(plus));
                        step2 = Loop.When(platform,
                            () => counter.Count == 1 && Fingerprint(Capture(window), label, scale) != labelPixelsAtOpen,
                            () =>
                            {
                                labelAfterClick = label.Content;
                                Image clicked = Capture(window);
                                labelPixelsAfterClick = Fingerprint(clicked, label, scale);
                                (int left, int top, _, int bottom) = Device(plus, scale);
                                plusInterior = clicked[left + (int)(4 * scale), (top + bottom) / 2];
                                Rgba windowColor = Rgba.Of(host.Theme.Get(Fuju.Fluent.FluentColors.SolidBackgroundFillColorBase));
                                restingFill = Over(host.Theme.Get(Fuju.Fluent.FluentColors.ControlFillColorDefault), windowColor);
                                hoverFill = Over(host.Theme.Get(Fuju.Fluent.FluentColors.ControlFillColorSecondary), windowColor);
                                plentyBeforeTen = column.Children[2].Children.Length;
                                for (int i = 0; i < 9; i++)
                                    Click(window, Center(plus));
                                step3 = Loop.When(platform,
                                    () => counter.Count == 10
                                        && column.Children[2].Children.Length > 0
                                        && (orangeAfterTen = Count(Capture(window), column.Children[2].Children[0], scale, IsOrange)) > 10,
                                    () =>
                                    {
                                        labelAfterTen = ((TextNode)column.Children[0]).Content;
                                        SendMessageW(window.NativeWindow, WM_SYSCOMMAND, SC_CLOSE, 0);
                                    });
                            });
                    });
                });
                using (new Timer(_ => platform.Post(() =>
                {
                    timedOut = true;
                    platform.Quit();
                }), null, Loop.WatchdogMilliseconds, Timeout.Infinite))
                {
                    exit = App.Run(app, platform);
                }
            }
            finally
            {
                step3?.Dispose();
                step2?.Dispose();
                step1?.Dispose();
            }
            Assert.IsFalse(timedOut, "the application did not finish before the watchdog fired");
        });

        Assert.AreEqual(0, exit);
        Assert.AreEqual("Clicked 0 times", labelAtOpen);
        Assert.IsTrue(inkAtOpen > 20, "the label was drawn with DirectWrite glyphs (" + inkAtOpen + " dark pixels)");
        Assert.AreEqual("Clicked 1 times", labelAfterClick);
        Assert.AreNotEqual(labelPixelsAtOpen, labelPixelsAfterClick, "the presented label changed");
        // The button's own background, or its hover background while the pointer counts as over it (the real cursor
        // is elsewhere, so Windows reports the pointer leaving soon after the posted move).
        Assert.IsTrue(plusInterior.MaxDifference(restingFill) <= 1 || plusInterior.MaxDifference(hoverFill) <= 1,
            "the button's background " + plusInterior + ", not " + restingFill + " (ControlFillColorDefault) or " + hoverFill + " (ControlFillColorSecondary)");
        Assert.AreEqual(0, plentyBeforeTen);
        Assert.AreEqual("Clicked 10 times", labelAfterTen);
        Assert.IsTrue(orangeAfterTen > 10, "\"That is plenty\" appeared in orange (" + orangeAfterTen + " pixels)");
        Assert.IsTrue(counter!.IsMounted == false, "the tree was torn down");
    }
}
