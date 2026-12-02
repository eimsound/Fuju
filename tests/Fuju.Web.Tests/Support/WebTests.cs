using System.Text.Json;

namespace Fuju.Web.Tests.Support;

/// <summary>
/// What the browser tests share: the static servers for the published test application (one on the loopback
/// address, a secure context; one on the machine's LAN address over plain HTTP, which is not) and one browser
/// session per kind, started on first use and closed when the run ends.
/// </summary>
internal static class WebTests
{
    private static readonly Dictionary<string, BrowserSession> s_sessions = [];
    private static readonly SemaphoreSlim s_gate = new(1, 1);
    private static StaticServer? s_local;
    private static StaticServer? s_lan;
    private static bool s_lanTried;

    /// <summary>The browsers this run uses: FUJU_WEB_BROWSERS, default "chrome,zen".</summary>
    public static IReadOnlySet<string> Enabled { get; } = new HashSet<string>(
        (Environment.GetEnvironmentVariable("FUJU_WEB_BROWSERS") ?? "chrome,zen").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The server on 127.0.0.1: a secure context.</summary>
    public static StaticServer Local => s_local ??= new StaticServer(TestPaths.TestApp, "127.0.0.1");

    /// <summary>The server on the LAN address over plain HTTP, or null when the machine has none.</summary>
    public static StaticServer? Lan
    {
        get
        {
            if (!s_lanTried)
            {
                s_lanTried = true;
                string? address = StaticServer.LanAddress();
                if (address is not null)
                    s_lan = new StaticServer(TestPaths.TestApp, address);
            }
            return s_lan;
        }
    }

    public static async Task CloseAll()
    {
        foreach (BrowserSession session in s_sessions.Values)
            await session.DisposeAsync().ConfigureAwait(false);
        s_sessions.Clear();
        s_local?.Dispose();
        s_lan?.Dispose();
    }

    /// <summary>The session of a browser, or an inconclusive result when it is not part of this run.</summary>
    public static async Task<BrowserSession> Browser(string name)
    {
        if (name == "safari")
            Assert.Inconclusive("Safari needs 'Allow remote automation' (Safari Settings, Developer); tests do not switch it on in the user's Safari.");
        if (!Enabled.Contains(name))
            Assert.Inconclusive(name + " is not in FUJU_WEB_BROWSERS.");
        if (!Directory.Exists(TestPaths.TestApp))
            Assert.Fail("The test application is not published at " + TestPaths.TestApp + ".");
        await s_gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!s_sessions.TryGetValue(name, out BrowserSession? session))
            {
                session = await BrowserSession.StartAsync(name).ConfigureAwait(false);
                Console.WriteLine("[fuju-web-tests] started " + name + ": " + session.ExecutablePath +
                    (session.Version.Length > 0 ? " (" + session.Version + ")" : ""));
                s_sessions.Add(name, session);
            }
            return session;
        }
        finally
        {
            s_gate.Release();
        }
    }

    /// <summary>Opens the test page in a browser and waits until the application is ready (or failed).</summary>
    public static async Task<BrowserSession> Open(string browser, string query = "", StaticServer? server = null)
    {
        BrowserSession session = await Browser(browser).ConfigureAwait(false);
        string url = (server ?? Local).Url("index.html" + (query.Length > 0 ? "?" + query : ""));
        await session.NavigateAsync(url).ConfigureAwait(false);
        await session.WaitAsync("globalThis.fujuState && (fujuState.ready || fujuState.failed)", TimeSpan.FromSeconds(60)).ConfigureAwait(false);
        string failed = await session.EvaluateAsync("fujuState.failed").ConfigureAwait(false);
        if (failed != "null")
            Assert.Fail(browser + ": the test application failed to start: " + failed);
        return session;
    }

    /// <summary>The page's <c>fujuTest.info()</c>.</summary>
    public static Task<JsonElement> Info(BrowserSession session) => session.EvaluateJsonAsync("fujuTest.info()");

    /// <summary>The events recorded since the last call.</summary>
    public static async Task<string[]> Events(BrowserSession session)
    {
        string json = await session.EvaluateAsync("fujuTest.events()").ConfigureAwait(false);
        string text = JsonSerializerString(json);
        return text.Length == 0 ? [] : text.Split('\n');
    }

    /// <summary>Waits until the event log contains a line starting with <paramref name="prefix"/>; returns all lines read.</summary>
    public static async Task<List<string>> WaitForEvent(BrowserSession session, string prefix, TimeSpan? timeout = null)
    {
        var lines = new List<string>();
        DateTime end = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (true)
        {
            lines.AddRange(await Events(session).ConfigureAwait(false));
            if (lines.Exists(l => l.StartsWith(prefix, StringComparison.Ordinal)))
                return lines;
            if (DateTime.UtcNow > end)
            {
                string failed = "";
                try
                {
                    failed = await session.EvaluateAsync("fujuState.failed").ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Best-effort diagnostics only.
                }
                Assert.Fail(session.Name + ": no event starting with '" + prefix + "'. Events: " + string.Join(" | ", lines) +
                    (failed.Length > 0 && failed != "null" ? ". Failed: " + failed : "") +
                    (session.Console.IsEmpty ? "" : ". Console: " + string.Join(" | ", session.Console)));
            }
            await Task.Delay(50).ConfigureAwait(false);
        }
    }

    private static string JsonSerializerString(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.GetString() ?? "";
    }
}

/// <summary>Closes the browsers and servers when the run ends.</summary>
[TestClass]
public sealed class WebTestHooks
{
    [AssemblyCleanup]
    public static Task CloseBrowsers() => WebTests.CloseAll();
}
