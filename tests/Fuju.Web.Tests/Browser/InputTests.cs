using System.Text.Json;
using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

using InputModifiers = Fuju.Web.Tests.Support.InputModifiers;

/// <summary>
/// Input through each browser's automation protocol (trusted events, as a user's): pointer, touch, wheel, keys,
/// text input and input-method composition, focus, cursors and the clipboard, read back as the event window's log
/// lines (tests/Fuju.Web.TestApp/EventWindow.cs). The host element is at (10, 10) in the page, so a point of the
/// page is 10 pixels right and down of the same point of the window.
/// </summary>
[TestClass]
public sealed class InputTests
{
    private const int Left = 10;
    private const int Top = 10;

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    [DataRow("zen-window")]
    public async Task MousePressesArriveWithPositionButtonAndClickCount(string browser)
    {
        BrowserSession page = await Open(browser);
        await page.ClickAsync(Left + 100, Top + 50);
        List<string> events = await WebTests.WaitForEvent(page, "pointer up");
        Assert.IsTrue(events.Contains("pointer move 100,50 button 0 clicks 0 type 0 id 0 mods 0"), Join(events));
        Assert.IsTrue(events.Contains("pointer down 100,50 button 1 clicks 1 type 0 id 0 mods 0"), Join(events));
        Assert.IsTrue(events.Contains("pointer up 100,50 button 1 clicks 1 type 0 id 0 mods 0"), Join(events));

        // Two presses at once are a double click; the browser counts (UIEvent.detail).
        await Task.Delay(600);
        await page.DoubleClickAsync(Left + 100, Top + 50);
        events = await WebTests.WaitForEvent(page, "pointer up 100,50 button 1 clicks 2");
        Assert.IsTrue(events.Contains("pointer down 100,50 button 1 clicks 2 type 0 id 0 mods 0"), Join(events));

        // The secondary button, with Shift held.
        await page.MouseAsync("move", Left + 30, Top + 40, 0, 0, InputModifiers.Shift);
        await page.MouseAsync("down", Left + 30, Top + 40, 2, 1, InputModifiers.Shift);
        await page.MouseAsync("up", Left + 30, Top + 40, 2, 1, InputModifiers.Shift);
        events = await WebTests.WaitForEvent(page, "pointer up");
        Assert.IsTrue(events.Exists(e => e.StartsWith("pointer down 30,40 button 2 clicks 1 type 0 id 0 mods 1", StringComparison.Ordinal)), Join(events));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task TouchesArriveAsTouchPointersAndAreCounted(string browser)
    {
        BrowserSession page = await Open(browser);
        await page.TapAsync(Left + 60, Top + 70);
        List<string> events = await WebTests.WaitForEvent(page, "pointer up");
        string down = events.Find(e => e.StartsWith("pointer down", StringComparison.Ordinal)) ?? "";
        StringAssert.StartsWith(down, "pointer down 60,70 button 1 clicks 1 type 1 id ", Join(events));
        Assert.AreNotEqual(" id 0 ", down[down.IndexOf(" id ", StringComparison.Ordinal)..][..6], "a touch has a pointer id");

        // A second tap at once continues the series (counted by the platform: pointer events have no count).
        await page.TapAsync(Left + 62, Top + 71);
        events = await WebTests.WaitForEvent(page, "pointer up");
        Assert.IsTrue(events.Exists(e => e.StartsWith("pointer down 62,71 button 1 clicks 2 type 1", StringComparison.Ordinal)), Join(events));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task WheelDeltasArriveInLogicalPixels(string browser)
    {
        BrowserSession page = await Open(browser);
        await page.MouseAsync("move", Left + 200, Top + 150);
        await page.EvaluateAsync("(addEventListener('wheel', (e) => { fujuState.wheel = { mode: e.deltaMode, legacy: e.wheelDeltaY }; }, true), 0)");
        await page.WheelAsync(Left + 200, Top + 150, 0, 57);
        List<string> events = await WebTests.WaitForEvent(page, "scroll");
        string scroll = events.Find(e => e.StartsWith("scroll", StringComparison.Ordinal))!;
        StringAssert.StartsWith(scroll, "scroll 200,150 delta 0,57 ", Join(events));

        // Pixel deltas are precise unless the browser says the wheel moved in notches: a legacy wheelDelta in
        // multiples of 120 (Chrome's synthesised wheel is a mouse wheel; Firefox's has no legacy delta).
        JsonElement wheel = await page.EvaluateJsonAsync("fujuState.wheel");
        Assert.AreEqual(0, wheel.GetProperty("mode").GetInt32(), "pixel mode");
        int legacy = wheel.TryGetProperty("legacy", out JsonElement l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : 0;
        bool notched = legacy != 0 && legacy % 120 == 0;
        StringAssert.Contains(scroll, notched ? " notched" : " precise", "legacy wheelDelta " + legacy);

        await page.WheelAsync(Left + 200, Top + 150, -33, 0);
        events = await WebTests.WaitForEvent(page, "scroll");
        StringAssert.StartsWith(events.Find(e => e.StartsWith("scroll", StringComparison.Ordinal))!, "scroll 200,150 delta -33,0", Join(events));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    [DataRow("zen-window")]
    public async Task KeysArriveWithPhysicalAndLogicalKeys(string browser)
    {
        BrowserSession page = await Open(browser);
        await page.PressAsync("a", "KeyA");
        List<string> events = await WebTests.WaitForEvent(page, "key up");
        Assert.IsTrue(events.Exists(e => e.StartsWith("key down code ", StringComparison.Ordinal) && e.Contains(" KeyA key char 97 mods 0", StringComparison.Ordinal)), Join(events));

        await page.PressAsync("A", "KeyA", InputModifiers.Shift);
        events = await WebTests.WaitForEvent(page, "key up code");
        Assert.IsTrue(events.Exists(e => e.Contains(" KeyA key char 65 mods 1", StringComparison.Ordinal)), Join(events));

        await page.PressAsync("Enter", "Enter");
        events = await WebTests.WaitForEvent(page, "key up");
        Assert.IsTrue(events.Exists(e => e.StartsWith("key down", StringComparison.Ordinal) && e.Contains(" Enter key named Enter mods 0", StringComparison.Ordinal)), Join(events));

        await page.PressAsync("ArrowLeft", "ArrowLeft");
        events = await WebTests.WaitForEvent(page, "key up");
        Assert.IsTrue(events.Exists(e => e.StartsWith("key down", StringComparison.Ordinal) && e.Contains(" ArrowLeft key named ArrowLeft", StringComparison.Ordinal)), Join(events));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task RepeatsAndOtherLayoutsAreMapped(string browser)
    {
        // Events no automation protocol synthesises (auto-repeat, a Cyrillic layout), dispatched to the focused
        // text element as the browser would.
        BrowserSession page = await Open(browser);
        await page.EvaluateAsync(
            "(() => { const t = document.activeElement; const k = (o) => t.dispatchEvent(new KeyboardEvent('keydown', Object.assign({ bubbles: true, cancelable: true }, o))); " +
            "k({ key: 'x', code: 'KeyX', repeat: true }); k({ key: 'с', code: 'KeyC', metaKey: true }); k({ key: 'ф', code: 'KeyA' }); return 0; })()");
        List<string> events = await WebTests.WaitForEvent(page, "key down");
        await Task.Delay(100);
        events.AddRange(await WebTests.Events(page));
        Assert.IsTrue(events.Exists(e => e.Contains(" KeyX key char 120 mods 0 repeat", StringComparison.Ordinal)), Join(events));
        Assert.IsTrue(events.Exists(e => e.Contains(" KeyC key char 99 mods 8", StringComparison.Ordinal)), "a shortcut on a Cyrillic layout reports the Latin letter: " + Join(events));
        Assert.IsTrue(events.Exists(e => e.Contains(" KeyA key char 1092 mods 0", StringComparison.Ordinal)), Join(events));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    [DataRow("zen-window")]
    public async Task TextArrivesOnlyWhileTextInputIsActive(string browser)
    {
        BrowserSession page = await Open(browser);
        await page.InsertTextAsync("q");
        await Task.Delay(200);
        string[] before = await WebTests.Events(page);
        Assert.IsFalse(Array.Exists(before, e => e.StartsWith("text", StringComparison.Ordinal)), "no text without text input: " + string.Join(" | ", before));

        await page.EvaluateAsync("(fujuTest.setTextInput(true, 0, 50, 60, 2, 18), 0)");
        JsonElement element = await page.EvaluateJsonAsync(
            "(() => { const t = document.activeElement; return { tag: t.tagName, left: t.style.left, top: t.style.top, height: t.style.height, readOnly: t.readOnly, mode: t.getAttribute('inputmode') }; })()");
        Assert.AreEqual("TEXTAREA", element.GetProperty("tag").GetString());
        Assert.AreEqual("50px", element.GetProperty("left").GetString(), "the element is at the caret");
        Assert.AreEqual("60px", element.GetProperty("top").GetString());
        Assert.AreEqual("18px", element.GetProperty("height").GetString());
        Assert.IsFalse(element.GetProperty("readOnly").GetBoolean());
        Assert.AreEqual("text", element.GetProperty("mode").GetString());

        await page.InsertTextAsync("wö");
        List<string> events = await WebTests.WaitForEvent(page, "text");
        await Task.Delay(200);
        events.AddRange(await WebTests.Events(page));
        string text = string.Concat(events.FindAll(e => e.StartsWith("text '", StringComparison.Ordinal)).ConvertAll(e => e[6..^1]));
        Assert.AreEqual("wö", text, Join(events));

        // A password field is a separate element (input methods off); a number field asks for a numeric keyboard.
        await page.EvaluateAsync("(fujuTest.setTextInput(true, 2, 50, 60, 2, 18), 0)");
        Assert.AreEqual("\"password\"", await page.EvaluateAsync("document.activeElement.type"));
        await page.EvaluateAsync("(fujuTest.setTextInput(true, 3, 50, 60, 2, 18), 0)");
        Assert.AreEqual("\"decimal\"", await page.EvaluateAsync("document.activeElement.getAttribute('inputmode')"));
        await page.EvaluateAsync("(fujuTest.setTextInput(false, 0, 0, 0, 0, 0), 0)");
        Assert.AreEqual("true", await page.EvaluateAsync("document.activeElement.readOnly"));
    }

    [TestMethod]
    [DataRow("chrome")]
    public async Task CompositionsFollowTheContractsProtocol(string browser)
    {
        BrowserSession page = await Open(browser);
        if (!page.CanCompose)
            Assert.Inconclusive(browser + " cannot synthesise compositions.");
        await page.EvaluateAsync("(fujuTest.setTextInput(true, 0, 50, 60, 2, 18), 0)");
        await page.ComposeAsync("に", 1, 1);
        await page.ComposeAsync("にほ", 2, 2);
        await page.ComposeAsync("日本", 0, 2);
        List<string> events = await WebTests.WaitForEvent(page, "composition-update '日本'");
        await page.InsertTextAsync("日本");
        events.AddRange(await WebTests.WaitForEvent(page, "composition-end"));

        // Start, the updates in order (the browser may add one as it commits, with the caret at the end), the
        // committed text, end.
        List<string> protocol = events.FindAll(e => e.StartsWith("composition", StringComparison.Ordinal) || e.StartsWith("text", StringComparison.Ordinal));
        Assert.AreEqual("composition-start", protocol[0], Join(events));
        CollectionAssert.AreEqual(new[] { "text '日本'", "composition-end" }, protocol[^2..], Join(events));
        List<string> updates = protocol[1..^2];
        CollectionAssert.AreEqual(
            new[] { "composition-update 'に' 1+0", "composition-update 'にほ' 2+0", "composition-update '日本' 0+2" },
            updates.Take(3).ToArray(), Join(events));
        Assert.IsTrue(updates.Skip(3).All(u => u.StartsWith("composition-update '日本' ", StringComparison.Ordinal)), Join(events));
        Assert.IsFalse(events.Exists(e => e.StartsWith("key down", StringComparison.Ordinal) && e.Contains("Process", StringComparison.Ordinal)), "keys the input method owns are not reported");
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen-window")]
    public async Task FocusFollowsTheTextElement(string browser)
    {
        BrowserSession page = await Open(browser);
        if (await page.EvaluateAsync("document.hasFocus()") != "true")
            Assert.Inconclusive(browser + "'s window is not the active one (tests do not take the focus from the user's applications).");
        await page.WaitAsync("fujuTest.info().focused === true", TimeSpan.FromSeconds(5));
        await WebTests.Events(page);
        await page.EvaluateAsync("(document.activeElement.blur(), 0)");
        List<string> events = await WebTests.WaitForEvent(page, "focus out");
        Assert.AreEqual("false", await page.EvaluateAsync("fujuTest.info().focused"));

        await page.ClickAsync(Left + 100, Top + 100);
        events = await WebTests.WaitForEvent(page, "focus in");
        Assert.AreEqual("true", await page.EvaluateAsync("fujuTest.info().focused"), Join(events));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task TheInactiveOptionLeavesTheFocusAlone(string browser)
    {
        OffscreenRenderer.Forget(browser);
        BrowserSession page = await WebTests.Open(browser, "app=events&inactive=1");
        Assert.AreEqual("false", await page.EvaluateAsync("fujuTest.info().focused"));
        Assert.AreEqual("\"BODY\"", await page.EvaluateAsync("document.activeElement.tagName"));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task CursorShapesAreCssCursors(string browser)
    {
        BrowserSession page = await Open(browser);
        string[] expected = ["default", "pointer", "text", "vertical-text", "crosshair", "grab", "grabbing", "not-allowed", "copy",
            "alias", "context-menu", "help", "wait", "progress", "move", "ew-resize", "ns-resize", "nwse-resize", "nesw-resize",
            "col-resize", "row-resize", "zoom-in", "zoom-out", "none"];
        for (int shape = 0; shape < expected.Length; shape++)
        {
            await page.EvaluateAsync("(fujuTest.setCursor(" + shape + "), 0)");
            Assert.AreEqual("\"" + expected[shape] + "\"", await page.EvaluateAsync("getComputedStyle(document.querySelector('#fuju canvas')).cursor"), "shape " + shape);
        }
    }

    [TestMethod]
    [DataRow("chrome", false)]
    [DataRow("chrome", true)]
    [DataRow("zen", false)]
    public async Task TheClipboardCarriesText(string browser, bool lan)
    {
        // The browsers run headless, whose clipboards are their own: the system pasteboard is checked untouched on macOS.
        long? pasteboard = PasteboardChangeCount();
        StaticServer? server = null;
        if (lan)
            server = WebTests.Lan ?? throw new AssertInconclusiveException("This computer has no LAN address.");
        BrowserSession page = await Open(browser, server);
        JsonElement info = await WebTests.Info(page);
        Assert.AreEqual(!lan, info.GetProperty("secure").GetBoolean());
        if (!lan)
            await page.GrantClipboardAsync((server ?? WebTests.Local).Url("").TrimEnd('/'));
        InputModifiers primary = info.GetProperty("primary").GetString() == "meta" ? InputModifiers.Meta : InputModifiers.Control;

        await page.PressAsync("c", "KeyC", primary);
        List<string> events = await WebTests.WaitForEvent(page, "clipboard-write");
        Assert.IsTrue(events.Contains("clipboard-write ok"), Join(events));
        if (lan)
            Assert.AreEqual("\"undefined\"", await page.EvaluateAsync("typeof navigator.clipboard"), "plain HTTP has no asynchronous clipboard: the copy event carried it");

        await page.PressAsync("v", "KeyV", primary);
        events = await WebTests.WaitForEvent(page, "clipboard-read");
        Assert.IsTrue(events.Contains("clipboard-read 'fuju-copy'"), Join(events));
        if (pasteboard.HasValue)
            Assert.AreEqual(pasteboard.Value, PasteboardChangeCount(), "the system pasteboard was not written");
    }

    private static async Task<BrowserSession> Open(string browser, StaticServer? server = null)
    {
        BrowserSession page = await PlatformTests.Open(browser, "", server);
        await page.MouseAsync("move", 500, 700); // off the window, so that the first move into it is a move
        await Task.Delay(50);
        await WebTests.Events(page);
        return page;
    }

    private static string Join(List<string> events) => string.Join(" | ", events);

    private static long? PasteboardChangeCount()
    {
        if (!OperatingSystem.IsMacOS())
            return null;
        var info = new System.Diagnostics.ProcessStartInfo("/usr/bin/osascript") { RedirectStandardOutput = true, UseShellExecute = false };
        foreach (string argument in new[] { "-l", "JavaScript", "-e", "ObjC.import('AppKit'); $.NSPasteboard.generalPasteboard.changeCount" })
            info.ArgumentList.Add(argument);
        using var process = System.Diagnostics.Process.Start(info)!;
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return long.Parse(output.Trim(), System.Globalization.CultureInfo.InvariantCulture);
    }
}
