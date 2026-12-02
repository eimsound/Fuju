using System.Text.Json;
using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

/// <summary>
/// IPlatform.Appearance and ObserveAppearance in a page: the media queries prefers-color-scheme, prefers-contrast,
/// forced-colors and prefers-reduced-motion, emulated through the DevTools Protocol, and the CSS system colours of the
/// forced-colours palette. WebDriver BiDi has no media emulation, so Zen reads only the defaults.
/// </summary>
[TestClass]
public sealed class AppearanceTests
{
    [TestMethod]
    public async Task TheMediaQueriesAreTheAppearanceAndTheirChangesAreObserved()
    {
        BrowserSession page = await PlatformTests.Open("chrome", "");
        try
        {
            JsonElement light = await page.EvaluateJsonAsync("fujuTest.appearance()");
            Assert.IsFalse(light.GetProperty("dark").GetBoolean());
            Assert.IsFalse(light.GetProperty("highContrast").GetBoolean());
            Assert.IsFalse(light.GetProperty("reducesMotion").GetBoolean());
            Assert.AreEqual("", light.GetProperty("window").GetString(), "no palette without forced colours");
            await WebTests.Events(page);

            await page.EmulateMediaAsync(("prefers-color-scheme", "dark"), ("prefers-reduced-motion", "reduce"));
            await WebTests.WaitForEvent(page, "appearance");
            JsonElement dark = await page.EvaluateJsonAsync("fujuTest.appearance()");
            Assert.IsTrue(dark.GetProperty("dark").GetBoolean());
            Assert.IsTrue(dark.GetProperty("reducesMotion").GetBoolean());
            Assert.IsFalse(dark.GetProperty("highContrast").GetBoolean());

            await page.EmulateMediaAsync(("prefers-contrast", "more"));
            await WebTests.WaitForEvent(page, "appearance");
            JsonElement more = await page.EvaluateJsonAsync("fujuTest.appearance()");
            Assert.IsTrue(more.GetProperty("highContrast").GetBoolean());
            Assert.IsFalse(more.GetProperty("dark").GetBoolean(), "each emulation replaces the last");

            await page.EmulateMediaAsync(("forced-colors", "active"), ("prefers-color-scheme", "dark"));
            await WebTests.WaitForEvent(page, "appearance");
            JsonElement forced = await page.EvaluateJsonAsync("fujuTest.appearance()");
            Assert.IsTrue(forced.GetProperty("highContrast").GetBoolean(), "forced colours are high contrast");
            string window = forced.GetProperty("window").GetString()!, text = forced.GetProperty("windowText").GetString()!;
            Assert.AreEqual(6, window.Length, "the palette is reported under forced colours: " + forced);
            Assert.AreNotEqual(window, text, "Canvas and CanvasText differ: " + forced);
            Assert.AreEqual(await page.EvaluateAsync("(() => { const s = document.createElement('span'); s.style.color = 'Canvas'; document.body.appendChild(s); const c = getComputedStyle(s).color; s.remove(); return c; })()"),
                "\"rgb(" + Convert.ToInt32(window[..2], 16) + ", " + Convert.ToInt32(window[2..4], 16) + ", " + Convert.ToInt32(window[4..], 16) + ")\"",
                "Window is the CSS Canvas colour");
        }
        finally
        {
            await page.EmulateMediaAsync();
        }
    }

    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen")]
    public async Task TheAccentColourIsReportedWhereTheBrowserKnowsTheKeyword(string browser)
    {
        BrowserSession page = await PlatformTests.Open(browser, "");
        JsonElement appearance = await page.EvaluateJsonAsync("fujuTest.appearance()");
        bool known = await page.EvaluateAsync("CSS.supports('color', 'AccentColor')") == "true";
        Assert.AreEqual(known, appearance.GetProperty("accent").GetString()!.Length == 6, browser + ": " + appearance);
    }
}
