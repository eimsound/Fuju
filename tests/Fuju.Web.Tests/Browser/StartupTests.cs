using System.Globalization;
using System.Text.Json;
using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

/// <summary>
/// Start-up of the test application (a window and a renderer, no text): milliseconds from navigation to the first
/// frame, over cold loads from the local server (no caching), with the stages the page marks. The medians go to the
/// test output; the test fails only beyond a generous bound, as a regression guard. Chrome only: headless Zen
/// delays the first animation frame by about a second per load and is no measure of start-up.
/// </summary>
[TestClass]
public sealed class StartupTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    public async Task TheFirstFrameArrivesQuickly(string browser, string backend)
    {
        const int Loads = 7;
        string[] stages = ["dotnet.js", "runtime-ready", "main", "platform-started", "backend", "first-frame"];
        var samples = new Dictionary<string, List<double>>();
        foreach (string stage in stages)
            samples[stage] = [];
        for (int i = 0; i < Loads; i++)
        {
            BrowserSession page = await PlatformTests.Open(browser, "fuju-backend=" + backend);
            await page.WaitAsync("fujuState.marks['first-frame'] > 0", TimeSpan.FromSeconds(30));
            JsonElement marks = await page.EvaluateJsonAsync("fujuState.marks");
            foreach (string stage in stages)
            {
                if (marks.TryGetProperty(stage, out JsonElement value))
                    samples[stage].Add(value.GetDouble());
            }
        }

        string line = browser + "/" + backend + (TestPaths.Aot ? " AOT" : " interpreter") + ", median of " + Loads + " cold loads (ms from navigation):";
        foreach (string stage in stages)
        {
            List<double> list = samples[stage];
            list.Sort();
            if (list.Count > 0)
                line += " " + stage + " " + list[list.Count / 2].ToString("F0", CultureInfo.InvariantCulture);
        }
        TestContext.WriteLine(line);
        Console.WriteLine(line);
        List<double> first = samples["first-frame"];
        Assert.IsTrue(first[first.Count / 2] < 5000, line);
    }
}
