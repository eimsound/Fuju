using System.Runtime.CompilerServices;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// An application on a platform without windows of its own (<see cref="IPlatform.HasWindows"/> is false, a server whose
/// windows are other platforms'), and the application's state outside every window with no window of its own open.
/// </summary>
[TestClass]
public sealed class WindowlessAppTests
{
    private static readonly Setting<string> s_lastStart = AppSettings.String("windowlessLastStart");

    private sealed class ServerApp : App
    {
        public readonly List<string> Calls = [];

        public Func<ServerApp, Task>? Started { get; init; }

        protected override Window MainWindow() => new("Page", () => Text("Page"));

        protected override void OnStarted()
        {
            Calls.Add("started");
            try
            {
                _ = AppWindow.Current;
                Calls.Add("in a window");
            }
            catch (InvalidOperationException)
            {
                Calls.Add("outside every window");
            }

            ShowMainWindow(); // Nothing to show: no window opens.
            s_lastStart.Value = "started";
            Calls.Add("uri launcher " + (UriLauncher.IsSupported ? "supported" : "unsupported"));
            if (Started is { } started)
                _ = started(this);
        }
    }

    [TestMethod]
    public void RunStartsTheApplicationOutsideEveryWindowAndReturnsWhenItQuits()
    {
        int uiThread = Environment.CurrentManagedThreadId;
        var platform = new WindowlessPlatform();
        var app = new ServerApp
        {
            Started = async app =>
            {
                await Task.Delay(1); // A timer of .NET's, outside every window: it resumes through the platform's queue.
                app.Calls.Add("resumed on the UI thread " + (Environment.CurrentManagedThreadId == uiThread));
                await app.Quit(3);
            },
        };
        int ended = 0;
        app.Ending += () => ended++;

        int exitCode = App.Run(app, platform);

        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(1, ended);
        Assert.IsTrue(platform.QuitRequested);
        CollectionAssert.AreEqual(
            new[] { "started", "outside every window", "uri launcher unsupported", "resumed on the UI thread True" },
            app.Calls);
        Assert.AreEqual("started", platform.Settings["windowlessLastStart"], "settings are the application's platform's");
    }

    [TestMethod]
    public void AHostThatOwnsTheLoopStartsItOnceThroughTheSession()
    {
        var platform = new WindowlessPlatform();
        var app = new ServerApp();
        using (AppSession session = App.Start(app, platform))
        {
            session.OpenMainWindow();
            session.OpenMainWindow();
            session.OpenNewWindow();
            Assert.AreEqual(1, app.Calls.Count(c => c == "started"));
            Assert.IsFalse(app.HasOpenWindows);
            platform.Drain();
            Assert.IsFalse(platform.QuitRequested, "with no window open, the application runs on");
        }

        Assert.ThrowsExactly<InvalidOperationException>(() => App.Current);
    }

    [TestMethod]
    public void WindowsOnOtherPlatformsComingAndGoingNeitherEndTheApplicationNorStayReferenced()
    {
        var platform = new WindowlessPlatform();
        var app = new ServerApp();
        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();

        var closed = new List<WeakReference>();
        for (int i = 0; i < 3; i++)
            closed.Add(OpenAndClosePage(app));

        platform.Drain();
        Assert.IsFalse(platform.QuitRequested);
        Assert.IsFalse(app.HasOpenWindows);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsTrue(closed.TrueForAll(w => !w.IsAlive), "a closed page's window is not kept by the application");

        using TestPlatform last = new(new TestOptions { PaintsIntoSink = true });
        WindowHost open = app.OpenMainWindow(last);
        Assert.IsFalse(open.IsClosed, "a page opens again after every page has closed");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenAndClosePage(App app)
    {
        using TestPlatform page = new(new TestOptions { PaintsIntoSink = true });
        WindowHost host = app.OpenMainWindow(page);
        page.DrainPosted();
        host.Close();
        return new WeakReference(host);
    }
}
