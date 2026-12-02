using System.Text.Json;
using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

/// <summary>
/// The platform in a page: backend selection and its report, the plain-HTTP LAN case, frame pacing, sizing at
/// device-pixel ratios, posted actions, the exception boundary, windows, quitting, and context and device loss.
/// Each test opens the event window (tests/Fuju.Web.TestApp, <c>app=events</c>) in a fresh page.
/// </summary>
[TestClass]
public sealed class PlatformTests
{
    [TestMethod]
    [DataRow("chrome", "", "webgpu")]
    [DataRow("chrome", "webgl", "webgl")]
    [DataRow("zen", "", "webgl")]
    [DataRow("zen-window", "", "webgpu")]
    [DataRow("safari", "", "webgpu")]
    public async Task TheActiveBackendIsChosenAndReported(string browser, string requested, string expected)
    {
        BrowserSession page = await Open(browser, requested.Length > 0 ? "fuju-backend=" + requested : "");
        JsonElement info = await WebTests.Info(page);
        Assert.AreEqual(expected, info.GetProperty("backend").GetString(), "reason: " + info.GetProperty("reason").GetString());
        Assert.AreEqual(expected, info.GetProperty("windowBackend").GetString());
        Assert.AreEqual("\"" + expected + "\"", await page.EvaluateAsync("document.getElementById('fuju').dataset.fujuActiveBackend"));
        Assert.AreEqual("\"" + expected + "\"", await page.EvaluateAsync("fujuState.backend.backend"));
        if (expected == "webgl")
            Assert.AreNotEqual("", info.GetProperty("reason").GetString(), "a fallback says why");
        else
            Assert.AreEqual("", info.GetProperty("reason").GetString());
        Assert.IsTrue(info.GetProperty("secure").GetBoolean(), "127.0.0.1 is a secure context");
        await page.WaitAsync("fujuState.firstFrame !== null", TimeSpan.FromSeconds(10));
        Assert.AreEqual("false", await page.EvaluateAsync("document.getElementById('fuju').hasAttribute('data-fuju-loading')"), "the loading state ends with the first frame");
        await AssertNoPageErrors(page);
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task PlainHttpOnTheLanStartsWithWebGl(string browser)
    {
        StaticServer lan = WebTests.Lan ?? throw new AssertInconclusiveException("This computer has no LAN address.");
        BrowserSession page = await Open(browser, "", lan);
        JsonElement info = await WebTests.Info(page);
        Assert.IsFalse(info.GetProperty("secure").GetBoolean(), lan.Url("") + " is not a secure context");
        Assert.AreEqual("webgl", info.GetProperty("backend").GetString());
        StringAssert.Contains(info.GetProperty("reason").GetString(), "not a secure context");
        Assert.AreEqual("true", await page.EvaluateAsync("fujuState.cryptoShim === true"), "the runtime needed the crypto.subtle shim");
        await page.WaitAsync("fujuTest.info().frames > 0", TimeSpan.FromSeconds(10));
        Assert.AreEqual("true", await page.EvaluateAsync("crypto.subtle === undefined"), "the shim is gone once dotnet.js has been evaluated");

        // The window draws: the canvas shows the event window's scene.
        Image canvas = await ReadCanvas(page, renderNow: true);
        AssertEventScene(canvas, 1);
        await AssertNoPageErrors(page);
    }

    [TestMethod]
    [DataRow("chrome", "")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "")]
    [DataRow("zen-window", "")]
    public async Task FramesRunOnlyWhenRequested(string browser, string backend)
    {
        BrowserSession page = await Open(browser, backend.Length > 0 ? "fuju-backend=" + backend : "");
        await page.WaitAsync("fujuTest.info().frames > 0", TimeSpan.FromSeconds(10));
        int before = (await WebTests.Info(page)).GetProperty("frames").GetInt32();
        await Task.Delay(300);
        Assert.AreEqual(before, (await WebTests.Info(page)).GetProperty("frames").GetInt32(), "no frame without a request");

        // Several requests before the next animation frame are one frame.
        await page.EvaluateAsync("(fujuTest.requestFrame(), fujuTest.requestFrame(), fujuTest.requestFrame(), 0)");
        await page.WaitAsync("fujuTest.info().frames > " + before, TimeSpan.FromSeconds(5));
        await Task.Delay(300);
        Assert.AreEqual(before + 1, (await WebTests.Info(page)).GetProperty("frames").GetInt32());
    }

    [TestMethod]
    [DataRow("chrome", "", 1.0)]
    [DataRow("chrome", "", 2.0)]
    [DataRow("chrome", "", 1.5)]
    [DataRow("chrome", "webgl", 2.0)]
    [DataRow("chrome", "webgl", 1.25)]
    [DataRow("zen", "", 2.0)]
    [DataRow("zen", "", 1.5)]
    public async Task TheCanvasHasTheDevicePixelsOfItsBox(string browser, string backend, double ratio)
    {
        string query = backend.Length > 0 ? "fuju-backend=" + backend : "";
        BrowserSession page = await Open(browser, query);
        await page.SetViewportAsync(1000, 800, ratio);
        try
        {
            // Chrome applies an emulated ratio without telling the page (no resize observation, no media query
            // change, and its resize event comes before the change): there the page starts at the ratio instead.
            // Zen reports the change, so there it is a live change.
            if (browser == "chrome")
                page = await Open(browser, query);
            await page.WaitAsync("fujuTest.info().scale === " + ratio.ToString(System.Globalization.CultureInfo.InvariantCulture), TimeSpan.FromSeconds(10));
            JsonElement info = await WebTests.Info(page);
            Assert.AreEqual(400, info.GetProperty("width").GetDouble());
            Assert.AreEqual(300, info.GetProperty("height").GetDouble());
            Assert.AreEqual((int)Math.Round(400 * ratio), info.GetProperty("pixelWidth").GetInt32());
            Assert.AreEqual((int)Math.Round(300 * ratio), info.GetProperty("pixelHeight").GetInt32());
            string[] events = await WebTests.Events(page);
            if (ratio != 1 && browser != "chrome")
                Assert.IsTrue(Array.Exists(events, e => e.StartsWith("resize 400x300 scale ", StringComparison.Ordinal)), "the window was told: " + string.Join(" | ", events));

            // The canvas's backing store is exactly that size and shows the scene at that scale: the one-pixel
            // frame lies on its outermost device pixels.
            Image canvas = await ReadCanvas(page, renderNow: true);
            Assert.AreEqual(info.GetProperty("pixelWidth").GetInt32(), canvas.Width);
            Assert.AreEqual(info.GetProperty("pixelHeight").GetInt32(), canvas.Height);
            AssertEventScene(canvas, ratio);
        }
        finally
        {
            await page.SetViewportAsync(1000, 800, 1);
        }
    }

    [TestMethod]
    [DataRow("chrome", "", 1.0)]
    [DataRow("chrome", "", 2.0)]
    [DataRow("chrome", "webgl", 1.0)]
    [DataRow("chrome", "webgl", 2.0)]
    [DataRow("zen-window", "", 1.0)]
    [DataRow("zen-window", "", 2.0)]
    public async Task TheScreenShowsTheWindowAtItsPlace(string browser, string backend, double ratio)
    {
        // What the browser composites, not what the canvas holds: a screenshot of the viewport, in device pixels,
        // with the window's content box at (10, 10) CSS pixels. Headless Zen's screenshots leave WebGL canvases
        // out (white), so Zen runs this in a window.
        string query = backend.Length > 0 ? "fuju-backend=" + backend : "";
        BrowserSession page = await Open(browser, query);
        await page.SetViewportAsync(1000, 800, ratio);
        try
        {
            if (browser == "chrome")
                page = await Open(browser, query);
            await page.WaitAsync("fujuTest.info().pixelWidth === " + (int)Math.Round(400 * ratio), TimeSpan.FromSeconds(10));
            await page.EvaluateAsync("(fujuTest.requestFrame(), new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r))))");
            Image screen = Png.Decode(await page.ScreenshotAsync());
            int origin = (int)Math.Round(10 * ratio);
            int width = (int)Math.Round(400 * ratio), height = (int)Math.Round(300 * ratio);
            Assert.IsTrue(screen.Width >= origin + width && screen.Height >= origin + height, "screenshot " + screen.Width + "x" + screen.Height);
            var magenta = new Rgba(255, 0, 255, 255);
            var page_ = new Rgba(255, 255, 255, 255);
            screen.AssertPixel(origin - 1, origin + height / 2, page_, 2, "the page left of the window");
            screen.AssertPixel(origin, origin + height / 2, magenta, 2, "the window's left device-pixel column");
            screen.AssertPixel(origin + width - 1, origin + height / 2, magenta, 2, "the window's right device-pixel column");
            screen.AssertPixel(origin + width, origin + height / 2, page_, 2, "the page right of the window");
            screen.AssertPixel(origin + width / 2, origin, magenta, 2, "the window's top row");
            screen.AssertPixel(origin + width / 2, origin + height - 1, magenta, 2, "the window's bottom row");
            screen.AssertPixel(origin + (int)(100 * ratio), origin + (int)(70 * ratio), new Rgba(230, 74, 61, 255), 3, "red rounded rectangle");
            screen.AssertPixel(origin + (int)(260 * ratio), origin + (int)(100 * ratio), new Rgba(51, 120, 245, 255), 3, "blue circle");
        }
        finally
        {
            await page.SetViewportAsync(1000, 800, 1);
        }
    }

    [TestMethod]
    [DataRow("chrome", "")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "")]
    public async Task TheHostElementResizesTheWindow(string browser, string backend)
    {
        BrowserSession page = await Open(browser, backend.Length > 0 ? "fuju-backend=" + backend : "");
        await WebTests.Events(page);
        await page.EvaluateAsync("(document.getElementById('fuju').style.width = '321px', 0)");
        List<string> events = await WebTests.WaitForEvent(page, "resize 321x300");
        JsonElement info = await WebTests.Info(page);
        Assert.AreEqual(321, info.GetProperty("pixelWidth").GetInt32(), string.Join(" | ", events));
        await page.WaitAsync("fujuTest.info().frames > 1", TimeSpan.FromSeconds(5));
        Image canvas = await ReadCanvas(page, renderNow: true);
        Assert.AreEqual(321, canvas.Width);
        AssertEventScene(canvas, 1);
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task PostedActionsRunLaterAndInOrder(string browser)
    {
        BrowserSession page = await Open(browser, "");
        await WebTests.Events(page);
        await page.EvaluateAsync("(fujuTest.postOrder(), 0)");
        List<string> events = await WebTests.WaitForEvent(page, "post 3");
        CollectionAssert.AreEqual(new[] { "post-begin", "post-end", "post 1", "post 2", "post 3" }, events.FindAll(e => e.StartsWith("post", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task AnExceptionInACallbackStopsTheApplicationAndIsReported(string browser)
    {
        BrowserSession page = await Open(browser, "");
        await page.EvaluateAsync("(fujuTest.throwFromCallback(), 0)");
        await page.WaitAsync("fujuState.failed !== null", TimeSpan.FromSeconds(5));
        StringAssert.Contains(await page.EvaluateAsync("fujuState.failed"), "Thrown on purpose by the test.");
        Assert.AreEqual("true", await page.EvaluateAsync("document.getElementById('fuju').hasAttribute('data-fuju-failed')"));
        // The platform stopped: frames are no longer delivered.
        int frames = (await WebTests.Info(page)).GetProperty("frames").GetInt32();
        await page.EvaluateAsync("(fujuTest.requestFrame(), 0)");
        await Task.Delay(300);
        Assert.AreEqual(frames, (await WebTests.Info(page)).GetProperty("frames").GetInt32());
    }

    [TestMethod]
    [DataRow("chrome", "")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "")]
    public async Task ASecondWindowIsAnElementOverThePageAndClosesAlone(string browser, string backend)
    {
        BrowserSession page = await Open(browser, backend.Length > 0 ? "fuju-backend=" + backend : "");
        string canvasId = (await page.EvaluateJsonAsync("fujuTest.openSecondWindow()")).GetString()!;
        JsonElement box = await page.EvaluateJsonAsync(
            "(() => { const c = document.getElementById('" + canvasId + "'); const r = c.getBoundingClientRect(); " +
            "return { w: r.width, h: r.height, x: r.left + r.width / 2, y: r.top + r.height / 2, pw: c.width, " +
            "label: c.closest('.fuju-window').getAttribute('aria-label'), windows: document.querySelectorAll('.fuju-window').length }; })()");
        Assert.AreEqual(400, box.GetProperty("w").GetDouble());
        Assert.AreEqual(300, box.GetProperty("h").GetDouble());
        Assert.AreEqual(500, box.GetProperty("x").GetDouble(), 0.5, "centred in the 1000-pixel viewport");
        Assert.AreEqual(400, box.GetProperty("y").GetDouble(), 0.5, "centred in the 800-pixel viewport");
        Assert.AreEqual("Fuju test", box.GetProperty("label").GetString());
        Assert.AreEqual(2, box.GetProperty("windows").GetInt32());

        await WebTests.Events(page);
        await page.EvaluateAsync("(fujuTest.closeWindow(), 0)");
        List<string> events = await WebTests.WaitForEvent(page, "closed");
        Assert.AreEqual("1", await page.EvaluateAsync("document.querySelectorAll('.fuju-window').length"), string.Join(" | ", events));
        Assert.AreEqual("true", await page.EvaluateAsync("document.getElementById('" + canvasId + "') !== null"), "the second window stays");
        Assert.AreEqual("false", await page.EvaluateAsync("fujuState.exited"), "closing a window does not end the application");
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task QuitClosesTheWindowsAndEndsMain(string browser)
    {
        BrowserSession page = await Open(browser, "");
        await page.EvaluateAsync("(fujuTest.quit(), 0)");
        await page.WaitAsync("fujuState.exited && fujuState.exitCode === 0", TimeSpan.FromSeconds(5));
        Assert.AreEqual("0", await page.EvaluateAsync("document.querySelectorAll('.fuju-window').length"));
        Assert.AreEqual("true", await page.EvaluateAsync("document.getElementById('fuju').hasAttribute('data-fuju-exited')"));
        Assert.AreEqual("true", await page.EvaluateAsync("fujuState.marks.ended > 0"), "RunAsync completed and Main returned");
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task WebGlContextLossIsSurvived(string browser)
    {
        BrowserSession page = await Open(browser, "fuju-backend=webgl");
        await page.WaitAsync("fujuTest.info().frames > 0", TimeSpan.FromSeconds(10));
        Assert.AreEqual("true", await page.EvaluateAsync("fujuTest.loseContext()"), "WEBGL_lose_context is available");
        await page.WaitAsync("fujuTest.info().contextLost === true", TimeSpan.FromSeconds(5));
        // Rendering while the context is lost does nothing and throws nothing.
        await page.EvaluateAsync("(fujuTest.requestFrame(), 0)");
        await Task.Delay(100);
        await WebTests.Events(page);
        await page.EvaluateAsync("(fujuTest.restoreContext(), 0)");
        await page.WaitAsync("fujuTest.info().contextLost === false", TimeSpan.FromSeconds(5));
        await WebTests.WaitForEvent(page, "renderer-reset");
        int frames = (await WebTests.Info(page)).GetProperty("frames").GetInt32();
        await page.EvaluateAsync("(fujuTest.requestFrame(), 0)");
        await page.WaitAsync("fujuTest.info().frames > " + frames, TimeSpan.FromSeconds(5));
        AssertEventScene(await ReadCanvas(page, renderNow: true), 1);
        Assert.AreEqual("null", await page.EvaluateAsync("fujuState.failed"));
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen-window")]
    public async Task WebGpuDeviceLossIsSurvived(string browser)
    {
        BrowserSession page = await Open(browser, "fuju-backend=webgpu");
        await page.WaitAsync("fujuTest.info().frames > 0", TimeSpan.FromSeconds(10));
        await WebTests.Events(page);
        int frames = (await WebTests.Info(page)).GetProperty("frames").GetInt32();
        await page.EvaluateAsync("(fujuTest.simulateGpuLoss(), 0)");
        await WebTests.WaitForEvent(page, "renderer-reset");
        await page.WaitAsync("fujuTest.info().frames > " + frames, TimeSpan.FromSeconds(10));
        AssertEventScene(await ReadCanvas(page, renderNow: true), 1);
        Assert.AreEqual("null", await page.EvaluateAsync("fujuState.failed"));
    }

    [TestMethod]
    [DataRow("chrome", "")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "")]
    [DataRow("zen-window", "")]
    public async Task InPageChecksPass(string browser, string backend)
    {
        BrowserSession page = await Open(browser, backend.Length > 0 ? "fuju-backend=" + backend : "");
        JsonElement checks = await page.EvaluateJsonAsync("fujuTest.checks()");
        Assert.AreEqual("", checks.GetProperty("abiFailures").GetString());
        Assert.IsTrue(checks.GetProperty("abiCount").GetInt32() > 50, "the ABI checks ran");
        Assert.AreEqual(0, checks.GetProperty("frameAllocationBytes").GetInt64(), "managed bytes allocated by 100 frames");
        Assert.AreEqual(0, checks.GetProperty("renderAllocationBytes").GetInt64(), "managed bytes allocated by 100 renders");
        Assert.AreEqual(4, checks.GetProperty("pointerSize").GetInt32());
    }

    // ---- Shared ----

    internal static async Task<BrowserSession> Open(string browser, string query, StaticServer? server = null)
    {
        OffscreenRenderer.Forget(browser);
        BrowserSession page = await WebTests.Open(browser, "app=events" + (query.Length > 0 ? "&" + query : ""), server);
        return page;
    }

    /// <summary>The window's canvas as the page shows it; <paramref name="renderNow"/> draws it in the same task first.</summary>
    internal static async Task<Image> ReadCanvas(BrowserSession page, bool renderNow)
    {
        JsonElement result = await page.EvaluateJsonAsync(renderNow ? "fujuTest.renderAndRead()" : "fujuTest.readCanvas()");
        return new Image(result.GetProperty("width").GetInt32(), result.GetProperty("height").GetInt32(), Convert.FromBase64String(result.GetProperty("rgba").GetString()!));
    }

    /// <summary>Checks the event window's scene (EventWindow.BuildScene) at a scale.</summary>
    internal static void AssertEventScene(Image canvas, double scale)
    {
        int W(double logical) => (int)Math.Floor(logical * scale);
        var magenta = new Rgba(255, 0, 255, 255);
        var background = new Rgba(31, 32, 41, 255);
        canvas.AssertPixel(0, canvas.Height / 2, magenta, 2, "left frame");
        canvas.AssertPixel(canvas.Width - 1, canvas.Height / 2, magenta, 2, "right frame");
        canvas.AssertPixel(canvas.Width / 2, 0, magenta, 2, "top frame");
        canvas.AssertPixel(canvas.Width / 2, canvas.Height - 1, magenta, 2, "bottom frame");
        canvas.AssertPixel(1, canvas.Height / 2, background, 2, "inside the left frame");
        canvas.AssertPixel(canvas.Width - 2, canvas.Height / 2, background, 2, "inside the right frame");
        canvas.AssertPixel(W(100), W(70), new Rgba(230, 74, 61, 255), 2, "red rounded rectangle");
        canvas.AssertPixel(W(260), W(100), new Rgba(51, 120, 245, 255), 2, "blue circle");
        canvas.AssertPixel(W(203), W(43), background, 2, "outside the circle's corner");
    }

    internal static async Task AssertNoPageErrors(BrowserSession page)
    {
        string errors = await page.EvaluateAsync("fujuState.errors.join('\\n')");
        Assert.AreEqual("\"\"", errors, "the page reported errors");
    }
}
