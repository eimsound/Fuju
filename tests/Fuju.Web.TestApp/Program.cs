using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Fuju.Platform;

[assembly: SupportedOSPlatform("browser")]

namespace Fuju.Web.TestApp;

/// <summary>
/// Starts the platform and opens one window: a raw window whose events are recorded (<c>?app=events</c>, the
/// default) or the shared test counter's component on the core with a box-drawing text system (<c>?app=counter</c>).
/// </summary>
internal static partial class Program
{
    internal static WebPlatform Platform { get; private set; } = null!;

    internal static EventWindow? Events { get; private set; }

    internal static WindowHost? Host { get; private set; }

    internal static double StartedAt { get; private set; }

    private static async Task<int> Main()
    {
        StartedAt = Now();
        Page.Mark("main");
        Platform = new WebPlatform(new BoxTextSystem());
        await Platform.StartAsync();
        Page.Mark("platform-started");

        string app = Page.Query("app");
        await Platform.RunAsync(() =>
        {
            if (app == "counter")
            {
                Host = WindowHost.Open(Platform, new Window("Counter", () => new Counter()) { Background = Color.White });
            }
            else
            {
                Events = new EventWindow(Platform);
                Events.Open(Page.Query("inactive") == "1");
            }
            Page.Ready();
        });
        Page.Mark("ended");
        return 0;
    }

    [JSImport("globalThis.performance.now")]
    internal static partial double Now();
}

/// <summary>The test page's own functions (wwwroot/test.js), registered as the module "test-page".</summary>
internal static partial class Page
{
    [JSImport("query", "test-page")]
    internal static partial string Query(string name);

    [JSImport("mark", "test-page")]
    internal static partial void Mark(string name);

    [JSImport("ready", "test-page")]
    internal static partial void Ready();

    [JSImport("glCanvas", "test-page")]
    internal static partial string GlCanvas();
}
