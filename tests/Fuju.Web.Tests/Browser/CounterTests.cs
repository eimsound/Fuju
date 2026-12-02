using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

/// <summary>
/// The shared test counter published for the browser (tests/Fuju.Web.Counter) with Fuju.Web's own host page and loader:
/// the generated entry point starts the platform and the application, which runs until it first needs text. Served on
/// the loopback address and, over plain HTTP, on the LAN address, where the loader's crypto.subtle shim is needed.
/// </summary>
[TestClass]
public sealed class CounterTests
{
    private static StaticServer? s_server;
    private static StaticServer? s_lanServer;

    [ClassCleanup]
    public static void StopServer()
    {
        s_server?.Dispose();
        s_lanServer?.Dispose();
    }

    [TestMethod]
    [DataRow("chrome", false)]
    [DataRow("chrome", true)]
    [DataRow("zen", false)]
    [DataRow("zen", true)]
    public async Task TheCounterStartsAndStopsWhereTextIsNeeded(string browser, bool lan)
    {
        StaticServer server;
        if (lan)
        {
            string address = StaticServer.LanAddress() ?? throw new AssertInconclusiveException("This computer has no LAN address.");
            server = s_lanServer ??= new StaticServer(TestPaths.Counter, address);
        }
        else
        {
            server = s_server ??= new StaticServer(TestPaths.Counter, "127.0.0.1");
        }
        OffscreenRenderer.Forget(browser);
        BrowserSession page = await WebTests.Browser(browser);
        await page.NavigateAsync(server.Url("index.html"));
        await page.WaitAsync("document.getElementById('fuju').hasAttribute('data-fuju-failed')", TimeSpan.FromSeconds(60));
        Assert.AreEqual(lan ? "false" : "true", await page.EvaluateAsync("isSecureContext"));
        if (lan)
            Assert.AreEqual("true", await page.EvaluateAsync("crypto.subtle === undefined"), "the loader's shim is gone once dotnet.js has been evaluated");

        Assert.AreNotEqual("null", await page.EvaluateAsync("document.getElementById('fuju').dataset.fujuActiveBackend ?? null"), "the backend was chosen");
        Assert.AreEqual("\"Counter\"", await page.EvaluateAsync("document.title"), "the main window's title is the document's");
        Assert.AreEqual("0", await page.EvaluateAsync("document.querySelectorAll('#fuju canvas').length"), "the failed application's window is closed");
        string failure = await page.EvaluateAsync("document.querySelector('#fuju .fuju-failed').textContent");
        StringAssert.Contains(failure, "NotSupportedException");
        StringAssert.Contains(failure, "Fuju.Web has no text system of its own yet");
        Assert.AreEqual("false", await page.EvaluateAsync("document.getElementById('fuju').hasAttribute('data-fuju-loading')"));
    }
}
