using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// A text field on the real view: AppKit system key bindings, unhandled command routing, and marked-text clauses and
/// the input method's view of the text scripted through <c>NSTextInputClient</c>.
/// </summary>
[TestClass]
public sealed unsafe class TextFieldInputTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    public TestContext TestContext { get; set; } = null!;

    private static void WithField(Action<MacWindow, TextEditorNode, WindowHost> body)
    {
        ApplePlatform platform = new();
        bool timedOut = false;
        MainThread.Invoke(() =>
        {
            IDisposable? watchdog = null;
            try
            {
                platform.Run(() =>
                {
                    watchdog = RunLoopTimer.After(10, () =>
                    {
                        timedOut = true;
                        platform.Quit();
                    });
                    TextEditorNode field = null!;
                    WindowHost host = WindowHost.Open(platform, new Window("Fuju text field test", new Size(240, 80),
                        () => Column(field = TextField(""), Button("Other", () => { }))));
                    try
                    {
                        Assert.IsTrue(field.Focus());
                        body((MacWindow)host.Window, field, host);
                    }
                    finally
                    {
                        host.Close();
                        platform.Quit();
                    }
                });
            }
            finally
            {
                watchdog?.Dispose();
            }
        }, TestTimeout);
        platform.Dispose();
        Assert.IsFalse(timedOut, "the event loop did not finish before the watchdog fired");
    }

    private static void Press(nint view, ushort keyCode, string characters, string ignoring, nuint flags = 0)
    {
        nint ev = NativeEvents.Key(NativeEvents.KeyDownType, keyCode, characters, ignoring, flags);
        Msg.Void(view, ObjC.Sel("keyDown:"u8), ev);
    }

    [TestMethod]
    public void TheSystemsKeyBindingsDecideWhatAKeyDoes()
    {
        // Control+T is transpose: and Control+K, Control+Y kill and yank in AppKit's StandardKeyBinding.dict; the core's own
        // macOS table has neither transpose nor yank, so these show that the system's bindings decide.
        string transposed = "", killed = "", yanked = "";
        WithField((window, field, _) =>
        {
            nint view = window.NativeView;
            InsertText(view, "abcd");
            field.Select(2, 2);
            Press(view, 0x11, "\u0014", "t", MacKeys.FlagControl);
            transposed = field.Text;
            field.Select(1, 1);
            Press(view, 0x28, "\u000B", "k", MacKeys.FlagControl);
            killed = field.Text;
            field.Select(0, 0);
            Press(view, 0x10, "\u0019", "y", MacKeys.FlagControl);
            yanked = field.Text;
        });
        Assert.AreEqual("acbd", transposed);
        Assert.AreEqual("a", killed);
        Assert.AreEqual("cbda", yanked);
    }

    [TestMethod]
    public void CommandsTheFieldDoesNotPerformGoOnUpTheTree()
    {
        // Escape (cancelOperation:), Return in a single-line field (insertNewline:) and Tab (insertTab:) are interpreted by
        // the system but not performed by the field: the press goes on to the ancestors, and Tab moves focus.
        var reached = new List<NamedKey>();
        bool buttonFocused = false;
        ApplePlatform platform = new();
        MainThread.Invoke(() =>
        {
            platform.Run(() =>
            {
                TextEditorNode field = null!;
                Node button = null!;
                WindowHost host = WindowHost.Open(platform, new Window("Fuju text field test", new Size(240, 80),
                    () => Column(field = TextField("text"), button = Button("Other", () => { }))
                        .OnKeyDown(e => reached.Add(e.Key.Named))));
                try
                {
                    Assert.IsTrue(field.Focus());
                    nint view = ((MacWindow)host.Window).NativeView;
                    Press(view, 0x35, "\u001B", "\u001B");
                    Press(view, 0x24, "\r", "\r");
                    Press(view, 0x30, "\t", "\t");
                    buttonFocused = button.IsFocused;
                }
                finally
                {
                    host.Close();
                    platform.Quit();
                }
            });
        }, TestTimeout);
        platform.Dispose();
        CollectionAssert.AreEqual(new[] { NamedKey.Escape, NamedKey.Enter, NamedKey.Tab }, reached);
        Assert.IsTrue(buttonFocused, "Tab moved focus on");
    }

    [TestMethod]
    public void EnterSendsAndShiftEnterInsertsALineOnTheRealView()
    {
        var sent = new List<string>();
        string text = "", afterComposition = "";
        bool marked = false;
        ApplePlatform platform = new();
        MainThread.Invoke(() =>
        {
            platform.Run(() =>
            {
                TextEditorNode area = null!;
                WindowHost host = WindowHost.Open(platform, new Window("Fuju text area test", new Size(240, 120),
                    () => Column(area = TextArea("").Height(80).OnKeyDown(e =>
                    {
                        if (e.Key == Key.Enter && (e.Modifiers & KeyModifiers.Shift) == 0)
                        {
                            sent.Add(e.Window.FocusedNode is TextEditorNode n ? n.Text : "");
                            e.Handled = true;
                        }
                    }))));
                try
                {
                    Assert.IsTrue(area.Focus());
                    nint view = ((MacWindow)host.Window).NativeView;
                    InsertText(view, "hi");
                    Press(view, 0x24, "\r", "\r", MacKeys.FlagShift); // Shift+Return: insertNewline: from the system.
                    InsertText(view, "there");
                    Press(view, 0x24, "\r", "\r");                    // Return: the application's.
                    text = area.Text;

                    // While an input method composes, Return goes to it (to commit), not to the application.
                    SetMarkedText(view, "か", new NSRange(1, 0));
                    Press(view, 0x24, "\r", "\r");
                    marked = ((MacWindow)host.Window).HasMarkedText;
                    afterComposition = area.Text;
                }
                finally
                {
                    host.Close();
                    platform.Quit();
                }
            });
        }, TestTimeout);
        platform.Dispose();
        Assert.AreEqual("hi\nthere", text);
        CollectionAssert.AreEqual(new[] { "hi\nthere" }, sent, "Return sent once, and not while composing");
        Assert.IsTrue(afterComposition.StartsWith("hi\nthere", StringComparison.Ordinal));
        Assert.IsFalse(afterComposition.EndsWith('\n'), $"no line break typed while composing ({afterComposition}, marked {marked})");
    }

    [TestMethod]
    public void TheClausesComeFromTheMarkedTextsAttributes()
    {
        string clauses = "";
        nuint accepted = 0;
        WithField((window, field, _) =>
        {
            nint view = window.NativeView;
            Press(view, 0x00, "a", "a"); // A key the field has the system interpret, as before any input method's text.
            accepted = Msg.UInt(Msg.Id(view, ObjC.Sel("validAttributesForMarkedText"u8)), ObjC.Sel("count"u8));

            // As Kotoeri sends a converted phrase: two clauses, the first being converted (thick), the second single.
            nint text = Foundation.NewString("漢字変換");
            nint marked = Msg.Id(Msg.Id(ObjC.Class("NSMutableAttributedString"u8), ObjC.Sel("alloc"u8)), ObjC.Sel("initWithString:"u8), text);
            AddAttribute(marked, "NSMarkedClauseSegment", 0, new NSRange(0, 2));
            AddAttribute(marked, "NSUnderline", 2, new NSRange(0, 2));
            AddAttribute(marked, "NSMarkedClauseSegment", 1, new NSRange(2, 2));
            AddAttribute(marked, "NSUnderline", 1, new NSRange(2, 2));
            var send = (delegate* unmanaged<nint, nint, nint, NSRange, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
            send(view, ObjC.Sel("setMarkedText:selectedRange:replacementRange:"u8), marked, new NSRange(0, 2), new NSRange(NSRange.NotFound, 0));
            ObjC.Release(marked);
            ObjC.Release(text);
            clauses = string.Join(" ", field.Editor.CompositionClauses.ToArray().Select(c => $"{c.Start}+{c.Length}{(c.IsTarget ? "!" : "")}"));
        });
        Assert.AreEqual(2u, accepted, "the view asks for clause segments and underlines");
        Assert.AreEqual("0+2! 2+2", clauses);
    }

    [TestMethod]
    public void TheInputMethodsDocumentIsTheFieldsTextAndItsRangesReplaceText()
    {
        string read = "", accented = "", reconverting = "", cancelled = "", reconverted = "", undone = "", secret = "";
        NSRange readRange = default, selected = default, marked = default;
        nuint under = 0;
        double secondLeft = 0, firstLeft = 0;
        ApplePlatform platform = new();
        MainThread.Invoke(() =>
        {
            platform.Run(() =>
            {
                TextEditorNode field = null!, password = null!;
                WindowHost host = WindowHost.Open(platform, new Window("Fuju text field test", new Size(240, 80),
                    () => Column(field = TextField(""), password = PasswordBox(""))));
                try
                {
                    Assert.IsTrue(field.Focus());
                    nint view = ((MacWindow)host.Window).NativeView;
                    InsertText(view, "cafe");
                    read = Substring(view, new NSRange(1, 10), out readRange);
                    selected = Range(view, "selectedRange"u8);

                    // The accent menu: the letter before the caret is replaced by the one chosen.
                    InsertText(view, "é", new NSRange(3, 1));
                    accented = field.Text;

                    // Where the characters are shown, and which is under a point (in a box laid out by a frame).
                    host.OnFrame(TimeSpan.Zero);
                    CGRect first = FirstRect(view, new NSRange(0, 1)), second = FirstRect(view, new NSRange(1, 1));
                    (firstLeft, secondLeft) = (first.Origin.X, second.Origin.X);
                    var index = (delegate* unmanaged<nint, nint, CGPoint, nuint>)LibSystem.Symbol("objc_msgSend"u8);
                    under = index(view, ObjC.Sel("characterIndexForPoint:"u8),
                        new CGPoint(second.Origin.X + (second.Size.Width / 2), second.Origin.Y + (second.Size.Height / 2)));

                    // Reconversion: committed text becomes marked text in its place; cancelled, it is back as it was.
                    SetMarkedText(view, "カフェ", new NSRange(3, 0), new NSRange(0, 4));
                    reconverting = field.Text;
                    marked = Range(view, "markedRange"u8);
                    SetMarkedText(view, "", new NSRange(0, 0));
                    cancelled = field.Text;
                    SetMarkedText(view, "カフェ", new NSRange(3, 0), new NSRange(0, 4));
                    InsertText(view, "カフェ");
                    reconverted = field.Text;
                    Msg.Void(view, ObjC.Sel("undo:"u8), 0); // As the Edit menu sends it.
                    undone = field.Text;

                    Assert.IsTrue(password.Focus());
                    InsertText(view, "pw");
                    secret = Substring(view, new NSRange(0, 2), out _);
                }
                finally
                {
                    host.Close();
                    platform.Quit();
                }
            });
        }, TestTimeout);
        platform.Dispose();
        Assert.AreEqual(("afe", 1u, 3u), (read, readRange.Location, readRange.Length), "a range past the end is cut to it");
        Assert.AreEqual((4u, 0u), (selected.Location, selected.Length));
        Assert.AreEqual("café", accented);
        Assert.IsGreaterThan(firstLeft, secondLeft, "each range has its own place");
        Assert.AreEqual(1u, under);
        Assert.AreEqual(("カフェ", 0u, 3u), (reconverting, marked.Location, marked.Length));
        Assert.AreEqual("café", cancelled);
        Assert.AreEqual("カフェ", reconverted);
        Assert.AreEqual("café", undone, "the reconversion is one undo step");
        Assert.AreEqual("", secret, "a password's text is not given");
    }

    private static string Substring(nint view, NSRange range, out NSRange actual)
    {
        NSRange result = default;
        var send = (delegate* unmanaged<nint, nint, NSRange, NSRange*, nint>)LibSystem.Symbol("objc_msgSend"u8);
        nint attributed = send(view, ObjC.Sel("attributedSubstringForProposedRange:actualRange:"u8), range, &result);
        actual = result;
        return attributed == 0 ? "" : Foundation.ToManaged(Msg.Id(attributed, ObjC.Sel("string"u8))) ?? "";
    }

    private static NSRange Range(nint view, ReadOnlySpan<byte> selector)
    {
        var send = (delegate* unmanaged<nint, nint, NSRange>)LibSystem.Symbol("objc_msgSend"u8);
        return send(view, ObjC.Sel(selector));
    }

    private static CGRect FirstRect(nint view, NSRange range)
    {
        var send = (delegate* unmanaged<nint, nint, NSRange, NSRange*, CGRect>)LibSystem.Symbol("objc_msgSend"u8);
        return send(view, ObjC.Sel("firstRectForCharacterRange:actualRange:"u8), range, null);
    }

    private static void AddAttribute(nint attributed, string name, nint value, NSRange range)
    {
        nint key = Foundation.NewString(name);
        nint number = Msg.Id(ObjC.Class("NSNumber"u8), ObjC.Sel("numberWithInteger:"u8), value);
        var send = (delegate* unmanaged<nint, nint, nint, nint, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
        send(attributed, ObjC.Sel("addAttribute:value:range:"u8), key, number, range);
        ObjC.Release(key);
    }

    private static void SetMarkedText(nint view, string text, NSRange selection, NSRange? replacement = null)
    {
        nint value = Foundation.NewString(text);
        var send = (delegate* unmanaged<nint, nint, nint, NSRange, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
        send(view, ObjC.Sel("setMarkedText:selectedRange:replacementRange:"u8), value, selection, replacement ?? new NSRange(NSRange.NotFound, 0));
        ObjC.Release(value);
    }

    private static void InsertText(nint view, string text, NSRange? replacement = null)
    {
        nint value = Foundation.NewString(text);
        var send = (delegate* unmanaged<nint, nint, nint, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
        send(view, ObjC.Sel("insertText:replacementRange:"u8), value, replacement ?? new NSRange(NSRange.NotFound, 0));
        ObjC.Release(value);
    }
}
