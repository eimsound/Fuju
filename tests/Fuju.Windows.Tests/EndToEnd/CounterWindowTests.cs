using CounterFixture;
using Fuju.Graphics;
using Fuju.Input;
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
    private const int LabelGrey = 0x1A;

    public TestContext TestContext { get; set; } = null!;

    /// <summary>The counter alone, as the sample shows it, in a smaller window.</summary>
    private sealed class SmallCounterApp : App
    {
        protected override Window MainWindow() => Window("Counter", new Size(260, 140), () => new Counter());
    }

    /// <summary>The counter with the things a real application adds around it: a shortcut, a text field, a scroller.</summary>
    private sealed class WorkbenchApp : App
    {
        public Counter? TheCounter;
        public TextField? Field;
        public Scroller? Scroll;

        protected override Window MainWindow() => Window("Counter", new Size(300, 260), () =>
        {
            Counter counter = new();
            TheCounter = counter;
            Field = new TextField();
            Scroll = new Scroller();
            return Column(counter, Field, Scroll)
                .Shortcut(new KeyChord('k', KeyModifiers.Primary), () => counter.Count += 5);
        });
    }

    /// <summary>A node that takes text and shows what it has received, standing in for a text field.</summary>
    internal sealed partial class TextField : Component, ITextInputTarget
    {
        [State] public partial string? Committed { get; set; }

        [State] public partial string? Composition { get; set; }

        public TextInputPurpose Purpose => TextInputPurpose.Text;

        public Rect CaretBounds => new(4, 2, 1, 18);

        public void OnTextInput(ReadOnlySpan<char> text) => Committed = (Committed ?? "") + text.ToString();

        public void OnCompositionStart() => Composition = "";

        public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength) => Composition = text.ToString();

        public void OnCompositionEnd() => Composition = null;

        protected override Node Build() =>
            Stack(Text(() => (Committed ?? "") + (Composition ?? "")).FontSize(16))
                .Width(200).Height(26).Padding(4).Border(1, Color.Hex(0x808080));
    }

    /// <summary>A box that scrolls its offset with the wheel, standing in for a scroll view.</summary>
    internal sealed partial class Scroller : Component
    {
        [State] public partial float Offset { get; set; }

        protected override Node Build() =>
            Stack(Text(() => "Offset " + ((int)MathF.Round(Offset)).ToString(System.Globalization.CultureInfo.InvariantCulture)))
                .Width(200).Height(40).Background(Color.Hex(0xEEF2FF))
                .OnScroll(e =>
                {
                    Offset += e.DeltaY;
                    e.Handled = true;
                });
    }

    /// <summary>Runs an application with steps at the given times, then a close request; returns its exit code.</summary>
    private static int Run(App app, WindowsPlatform platform, params (int Milliseconds, Action<Win32Window, WindowHost> Step)[] steps)
    {
        int exit = -1;
        List<Timer> timers = [];
        int last = 0;
        foreach ((int milliseconds, Action<Win32Window, WindowHost> step) in steps)
        {
            last = Math.Max(last, milliseconds);
            timers.Add(Loop.After(platform, milliseconds, () =>
            {
                Win32Window window = platform.Windows[0];
                step(window, (WindowHost)window.Events);
            }));
        }

        // What the close button does; the core closes the window and, it being the last, the loop ends.
        timers.Add(Loop.After(platform, last + 200, () =>
        {
            if (platform.Windows.Count > 0)
                SendMessageW(platform.Windows[0].NativeWindow, WM_SYSCOMMAND, SC_CLOSE, 0);
        }));
        bool timedOut = false;
        using (new Timer(_ => platform.Post(() =>
        {
            timedOut = true;
            platform.Quit();
        }), null, Loop.WatchdogMilliseconds, Timeout.Infinite))
        {
            exit = App.Run(app, platform);
        }
        foreach (Timer timer in timers)
            timer.Dispose();
        Assert.IsFalse(timedOut, "the application did not finish before the watchdog fired");
        return exit;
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

    private static void Key(Win32Window window, int virtualKey, int scanCode, bool extended = false)
    {
        PostMessageW(window.NativeWindow, WM_KEYDOWN, virtualKey, KeyLParam(scanCode, extended));
        PostMessageW(window.NativeWindow, WM_KEYUP, virtualKey, KeyLParam(scanCode, extended, up: true));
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

    /// <summary>The outer band of the Fluent focus visual (<c>FocusStrokeColorOuter</c>) over the window.</summary>
    private static Func<Rgba, bool> IsFocusRing(WindowHost host)
    {
        Rgba window = Rgba.Of(host.Theme.Get(Fuju.Fluent.FluentColors.SolidBackgroundFillColorBase));
        Rgba outer = Over(host.Theme.Get(Fuju.Fluent.FluentColors.FocusStrokeColorOuter), window);
        return p => p.MaxDifference(outer) <= 2;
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
            exit = Run(new SmallCounterApp(), platform,
                (300, (window, host) =>
                {
                    scale = window.Scale;
                    counter = (Counter)host.Root!;
                    Node column = counter.Children[0];
                    TextNode label = (TextNode)column.Children[0];
                    labelAtOpen = label.Content;
                    Image image = Capture(window);
                    labelPixelsAtOpen = Fingerprint(image, label, scale);
                    inkAtOpen = Count(image, label, scale, IsInk);
                    Click(window, Center(column.Children[1].Children[1]));
                }),
                (600, (window, host) =>
                {
                    Node column = counter!.Children[0];
                    TextNode label = (TextNode)column.Children[0];
                    labelAfterClick = label.Content;
                    Image image = Capture(window);
                    labelPixelsAfterClick = Fingerprint(image, label, scale);
                    Node plus = column.Children[1].Children[1];
                    (int left, int top, _, int bottom) = Device(plus, scale);
                    plusInterior = image[left + (int)(4 * scale), (top + bottom) / 2];
                    Rgba windowColor = Rgba.Of(host.Theme.Get(Fuju.Fluent.FluentColors.SolidBackgroundFillColorBase));
                    restingFill = Over(host.Theme.Get(Fuju.Fluent.FluentColors.ControlFillColorDefault), windowColor);
                    hoverFill = Over(host.Theme.Get(Fuju.Fluent.FluentColors.ControlFillColorSecondary), windowColor);
                    plentyBeforeTen = column.Children[2].Children.Length;
                    for (int i = 0; i < 9; i++)
                        Click(window, Center(plus));
                }),
                (1100, (window, host) =>
                {
                    Node column = counter!.Children[0];
                    labelAfterTen = ((TextNode)column.Children[0]).Content;
                    Node show = column.Children[2];
                    if (show.Children.Length > 0)
                        orangeAfterTen = Count(Capture(window), show.Children[0], scale, IsOrange);
                }));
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

    [TestMethod]
    public void HoverFadesInAndTheFocusVisualAppearsOnARealWindow()
    {
        // The pointer is delivered to the core directly, so that the real cursor (elsewhere) does not end the hover with a
        // WM_MOUSELEAVE; what is checked is that a real window gets the frames the transition asks for.
        InteractiveSession.Require();
        Rgba atRest = default, hovered = default, expectedRest = default, expectedHover = default;
        int ringPixels = -1, framesDuringFade = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Node? plus = null;
            int framesAtHover = 0;
            Run(new SmallCounterApp(), platform,
                (300, (window, host) =>
                {
                    plus = ((Counter)host.Root!).Children[0].Children[1].Children[1];
                    Rgba windowColor = Rgba.Of(host.Theme.Get(Fuju.Fluent.FluentColors.SolidBackgroundFillColorBase));
                    expectedRest = Over(host.Theme.Get(Fuju.Fluent.FluentColors.ControlFillColorDefault), windowColor);
                    expectedHover = Over(host.Theme.Get(Fuju.Fluent.FluentColors.ControlFillColorSecondary), windowColor);
                    (int left, int top, _, int bottom) = Device(plus, window.Scale);
                    atRest = Capture(window)[left + (int)(4 * window.Scale), (top + bottom) / 2];
                    framesAtHover = ((D3D11Renderer)window.Renderer).FramesPresented;
                    host.OnPointer(new PointerEvent(PointerEventKind.Move, Center(plus), PointerButton.None));
                }),
                (600, (window, host) =>
                {
                    (int left, int top, _, int bottom) = Device(plus!, window.Scale);
                    hovered = Capture(window)[left + (int)(4 * window.Scale), (top + bottom) / 2];
                    framesDuringFade = ((D3D11Renderer)window.Renderer).FramesPresented - framesAtHover;
                    host.OnPointer(new PointerEvent(PointerEventKind.Leave, default, PointerButton.None));
                    SendMessageW(window.NativeWindow, WM_SETFOCUS, 0, 0);
                    Key(window, User32.VK_TAB, 0x0F);
                    Key(window, User32.VK_TAB, 0x0F);
                }),
                (900, (window, host) =>
                {
                    ringPixels = Count(Capture(window), plus!, window.Scale, IsFocusRing(host), margin: (int)MathF.Ceiling(4 * window.Scale));
                }));
        });

        Assert.IsTrue(atRest.MaxDifference(expectedRest) <= 1, "at rest: " + atRest + ", ControlFillColorDefault " + expectedRest);
        Assert.IsTrue(hovered.MaxDifference(expectedHover) <= 1, "hovered: " + hovered + ", ControlFillColorSecondary " + expectedHover);
        Assert.IsTrue(framesDuringFade >= 3, "the fade was drawn over several frames (" + framesDuringFade + ")");
        Assert.IsTrue(ringPixels > 4, "the focus visual (" + ringPixels + " pixels)");
    }

    [TestMethod]
    public void TheKeyboardTraversesActivatesAndTriggersShortcuts()
    {
        InteractiveSession.Require();
        WorkbenchApp app = new();
        Node? afterTab = null, afterSecondTab = null, afterShiftTab = null, focusedAtEnd = null;
        int countAfterEnter = -1, countAfterSpace = -1, countAfterShortcut = -1, countAfterUnfocusedShortcut = -1;
        int ringPixels = 0;
        Node? minus = null, plus = null;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Run(app, platform,
                (300, (window, host) =>
                {
                    Node row = app.TheCounter!.Children[0].Children[1];
                    minus = row.Children[0];
                    plus = row.Children[1];
                    SendMessageW(window.NativeWindow, WM_SETFOCUS, 0, 0); // As if the user had activated the window.
                    Key(window, User32.VK_TAB, 0x0F);
                }),
                (400, (window, host) =>
                {
                    afterTab = host.FocusedNode;
                    Key(window, User32.VK_TAB, 0x0F);
                }),
                (500, (window, host) =>
                {
                    afterSecondTab = host.FocusedNode;
                    SetKeys([User32.VK_SHIFT, User32.VK_LSHIFT]);
                    Key(window, User32.VK_TAB, 0x0F);
                }),
                (600, (window, host) =>
                {
                    SetKeys([]);
                    afterShiftTab = host.FocusedNode;
                    Key(window, User32.VK_TAB, 0x0F); // Back to "+".
                    Key(window, User32.VK_RETURN, 0x1C);
                }),
                (800, (window, host) =>
                {
                    countAfterEnter = app.TheCounter!.Count;
                    ringPixels = Count(Capture(window), plus!, window.Scale, IsFocusRing(host), margin: (int)MathF.Ceiling(4 * window.Scale));
                    Key(window, User32.VK_SPACE, 0x39);
                }),
                (900, (window, host) =>
                {
                    countAfterSpace = app.TheCounter!.Count;
                    SetKeys([User32.VK_CONTROL, User32.VK_LCONTROL]);
                    Key(window, 'K', 0x25);
                }),
                (1000, (window, host) =>
                {
                    countAfterShortcut = app.TheCounter!.Count;
                    SendMessageW(window.NativeWindow, WM_KILLFOCUS, 0, 0);
                    Key(window, 'K', 0x25); // Shortcuts are inactive while the window lacks focus.
                }),
                (1100, (window, host) =>
                {
                    SetKeys([]);
                    countAfterUnfocusedShortcut = app.TheCounter!.Count;
                    focusedAtEnd = host.FocusedNode;
                }));
        });

        Assert.AreSame(minus, afterTab, "Tab focuses the first button");
        Assert.AreSame(plus, afterSecondTab, "then the second");
        Assert.AreSame(minus, afterShiftTab, "Shift+Tab goes back");
        Assert.AreEqual(1, countAfterEnter, "Enter clicks the focused button");
        Assert.IsTrue(ringPixels > 4, "the focused button shows its focus ring (" + ringPixels + " pixels)");
        Assert.AreEqual(2, countAfterSpace, "Space clicks it on release");
        Assert.AreEqual(7, countAfterShortcut, "Control+K runs the shortcut");
        Assert.AreEqual(7, countAfterUnfocusedShortcut);
        Assert.AreSame(plus, focusedAtEnd, "the node keeps focus while the window is away");
    }

    [TestMethod]
    public void TheWheelScrollsAndTextAndCompositionsReachTheFocusedField()
    {
        InteractiveSession.Require();
        WorkbenchApp app = new();
        ScriptedInputMethod ime = new();
        float offset = 0, expectedOffset = 0;
        string? committedAfterTyping = null, compositionWhileComposing = null, committedAtEnd = null, compositionAtEnd = "unset";
        long fieldBefore = 0, fieldAfterTyping = 0, scrollerBefore = 0, scrollerAfter = 0;
        bool inputMethodEnabled = false;
        RECT placement = default;
        Point caret = default;
        float scale = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true, InputMethod = ime };
            Run(app, platform,
                (300, (window, host) =>
                {
                    scale = window.Scale;
                    unsafe
                    {
                        uint lines = 3;
                        User32.SystemParametersInfoW(User32.SPI_GETWHEELSCROLLLINES, 0, &lines, 0);
                        expectedOffset = lines == User32.WHEEL_PAGESCROLL ? window.Size.Height : lines * Win32Window.PixelsPerLine;
                    }
                    Image image = Capture(window);
                    fieldBefore = Fingerprint(image, app.Field!, scale);
                    scrollerBefore = Fingerprint(image, app.Scroll!, scale);

                    // One notch towards the user over the scroller: wheel messages carry screen coordinates.
                    Point center = Center(app.Scroll!);
                    POINT screen = ToScreen(window.NativeWindow, (int)MathF.Round(center.X * scale), (int)MathF.Round(center.Y * scale));
                    PostMessageW(window.NativeWindow, WM_MOUSEWHEEL, -120 << 16, Position(screen.X, screen.Y));

                    SendMessageW(window.NativeWindow, WM_SETFOCUS, 0, 0);
                    Click(window, Center(app.Field!)); // Focuses the field: text input becomes active.
                }),
                (500, (window, host) =>
                {
                    offset = app.Scroll!.Offset;
                    inputMethodEnabled = window.InputMethodEnabled;
                    PostMessageW(window.NativeWindow, WM_CHAR, 'h', 0);
                    PostMessageW(window.NativeWindow, WM_CHAR, 'i', 0);
                }),
                (700, (window, host) =>
                {
                    committedAfterTyping = app.Field!.Committed;
                    Image image = Capture(window);
                    fieldAfterTyping = Fingerprint(image, app.Field!, scale);
                    scrollerAfter = Fingerprint(image, app.Scroll!, scale);

                    SendMessageW(window.NativeWindow, Imm32.WM_IME_STARTCOMPOSITION, 0, 0);
                    ime.Composition = "ni";
                    ime.CursorPosition = 2;
                    SendMessageW(window.NativeWindow, Imm32.WM_IME_COMPOSITION, 'i', (nint)(Imm32.GCS_COMPSTR | Imm32.GCS_CURSORPOS));
                    compositionWhileComposing = app.Field!.Composition;
                    placement = ime.Placements[^1];
                    Point origin = Origin(app.Field!);
                    caret = new Point(origin.X + 4, origin.Y + 2);
                    ime.Composition = "";
                    ime.Result = "你好";
                    SendMessageW(window.NativeWindow, Imm32.WM_IME_COMPOSITION, 0, (nint)Imm32.GCS_RESULTSTR);
                    SendMessageW(window.NativeWindow, Imm32.WM_IME_ENDCOMPOSITION, 0, 0);
                }),
                (900, (window, host) =>
                {
                    committedAtEnd = app.Field!.Committed;
                    compositionAtEnd = app.Field!.Composition;
                }));
        });

        Assert.AreEqual(expectedOffset, offset, 0.01, "one notch scrolled the scroller by the system's lines");
        Assert.AreNotEqual(scrollerBefore, scrollerAfter, "the presented offset changed");
        Assert.IsTrue(inputMethodEnabled, "focusing the field turned the input method on");
        Assert.AreEqual("hi", committedAfterTyping);
        Assert.AreNotEqual(fieldBefore, fieldAfterTyping, "the typed text was drawn");
        Assert.AreEqual("ni", compositionWhileComposing);
        Assert.AreEqual((int)MathF.Floor(caret.X * scale), placement.Left, "the candidate window goes to the field's caret");
        Assert.AreEqual((int)MathF.Floor(caret.Y * scale), placement.Top);
        Assert.AreEqual("hi你好", committedAtEnd);
        Assert.IsNull(compositionAtEnd, "the composition ended");
    }
}
