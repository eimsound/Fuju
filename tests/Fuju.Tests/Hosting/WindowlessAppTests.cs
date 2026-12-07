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
    public void StateOutsideEveryWindowRunsItsEffectsFromThePlatformsQueueOnePostPerChange()
    {
        var signal = new Signal<int>(0);
        var runs = new List<int>();
        var platform = new WindowlessPlatform();
        var app = new ServerApp { Started = _ => { Effect.Start(() => runs.Add(signal.Value)); return Task.CompletedTask; } };
        using TestPlatform page = new(new TestOptions { PaintsIntoSink = true });
        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();
        platform.Drain();

        int posts = platform.PostCount;
        signal.Value = 1;
        signal.Value = 2;
        Assert.AreEqual(posts + 1, platform.PostCount, "one post for the changes made before it runs");
        Assert.AreEqual(1, platform.Drain());
        CollectionAssert.AreEqual(new[] { 0, 2 }, runs);
        Assert.AreEqual(0, platform.Drain(), "nothing more is posted: no spin");

        // A window on another platform may not draw for a long time (a page in a background tab): the queue runs it still.
        app.OpenMainWindow(page);
        page.DrainPosted();
        signal.Value = 3;
        platform.Drain();
        CollectionAssert.AreEqual(new[] { 0, 2, 3 }, runs);
    }

    [TestMethod]
    public void StateOutsideEveryWindowRunsWhileAPageHasWorkWaitingForAFrameOrClosedWithIt()
    {
        var shared = new Signal<int>(0);
        var pageState = new Signal<int>(0);
        var runs = new List<int>();
        var platform = new WindowlessPlatform();
        var app = new ServerApp { Started = _ => { Effect.Start(() => runs.Add(shared.Value)); return Task.CompletedTask; } };
        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();
        platform.Drain();

        using TestPlatform page = new(new TestOptions { PaintsIntoSink = true });
        WindowHost window = app.OpenMainWindow(page);
        Effect? pageEffect = null;
        Scope.Activation activation = window.RootScope.Enter();
        try
        {
            pageEffect = Effect.Start(() => _ = pageState.Value); // The page's own work, which waits for its frame.
        }
        finally
        {
            Scope.Exit(activation);
        }

        pageState.Value = 1; // The page has work waiting for a frame it does not draw (a background tab).
        shared.Value = 1;
        platform.Drain();
        CollectionAssert.AreEqual(new[] { 0, 1 }, runs, "the page's waiting work does not hold the application's back");

        pageState.Value = 2;
        window.Close(); // The page leaves with its work still waiting.
        shared.Value = 2;
        platform.Drain();
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, runs);
        Assert.IsTrue(pageEffect!.IsDisposed);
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
