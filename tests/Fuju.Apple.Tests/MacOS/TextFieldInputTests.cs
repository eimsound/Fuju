using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// A text field on the real view: AppKit system key bindings, unhandled command routing, and marked-text clauses
/// scripted through <c>NSTextInputClient</c>.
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

    private static void AddAttribute(nint attributed, string name, nint value, NSRange range)
    {
        nint key = Foundation.NewString(name);
        nint number = Msg.Id(ObjC.Class("NSNumber"u8), ObjC.Sel("numberWithInteger:"u8), value);
        var send = (delegate* unmanaged<nint, nint, nint, nint, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
        send(attributed, ObjC.Sel("addAttribute:value:range:"u8), key, number, range);
        ObjC.Release(key);
    }

    private static void SetMarkedText(nint view, string text, NSRange selection)
    {
        nint value = Foundation.NewString(text);
        var send = (delegate* unmanaged<nint, nint, nint, NSRange, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
        send(view, ObjC.Sel("setMarkedText:selectedRange:replacementRange:"u8), value, selection, new NSRange(NSRange.NotFound, 0));
        ObjC.Release(value);
    }

    private static void InsertText(nint view, string text)
    {
        nint value = Foundation.NewString(text);
        var send = (delegate* unmanaged<nint, nint, nint, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
        send(view, ObjC.Sel("insertText:replacementRange:"u8), value, new NSRange(NSRange.NotFound, 0));
        ObjC.Release(value);
    }
}
