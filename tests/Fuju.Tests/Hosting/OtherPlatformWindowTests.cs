using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// Windows an application opens on a second platform beside its own (<see cref="App.OpenMainWindow(IPlatform)"/>):
/// closed with the application, outside its lifetime, not asked before it quits, and served by their own platform.
/// </summary>
[TestClass]
public sealed class OtherPlatformWindowTests
{
    /// <summary>An application that opens its main window on <see cref="Other"/> as well, when it starts.</summary>
    private sealed class TwoPlatformApp(TestPlatform other, Func<Node> content) : App
    {
        public TestPlatform Other => other;

        public WindowHost? Guest { get; private set; }

        public int CanCloseCalls { get; private set; }

        public int LastWindowClosedCalls { get; private set; }

        protected override Window MainWindow() => new("Main", new Size(300, 200), content)
        {
            CanClose = () =>
            {
                CanCloseCalls++;
                return true;
            },
        };

        protected override void OnStarted() => Guest = OpenMainWindow(other);

        protected override void OnLastWindowClosed() => LastWindowClosedCalls++;
    }

    private static TestPlatform Remote() => new(new TestOptions { PaintsIntoSink = true });

    [TestMethod]
    public void TheWindowAndThoseItOpensAreClosedWithTheApplicationAndTheirScopesDisposed()
    {
        using TestPlatform remote = Remote();
        var app = new TwoPlatformApp(remote, () => Text("Shown"));
        var platform = new TestPlatform();
        WindowHost opened;
        using (AppSession session = App.Start(app, platform))
        {
            session.OpenMainWindow();
            Assert.HasCount(1, platform.Windows);
            Assert.HasCount(1, remote.Windows, "opened on the other platform, from the main window's description");
            Assert.AreEqual("Main", remote.Windows[0].Title);
            opened = app.Guest!.OpenWindow(new Window("More", () => Text("More")));
            Assert.HasCount(2, remote.Windows, "a window opened from it stays on its platform");
            Assert.HasCount(1, platform.Windows);
        }

        Assert.IsTrue(remote.Windows[0].IsClosed);
        Assert.IsTrue(remote.Windows[1].IsClosed);
        Assert.IsTrue(app.Guest!.RootScope.IsDisposed);
        Assert.IsTrue(opened.RootScope.IsDisposed);
    }

    [TestMethod]
    public void ItsWindowsDoNotCountAsTheApplicationsWindows()
    {
        using TestPlatform remote = Remote();
        var app = new TwoPlatformApp(remote, () => Text("Shown"));
        var platform = new TestPlatform();
        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();
        WindowHost more = app.Guest!.OpenWindow(new Window("More", () => Text("More")));

        more.AppWindow.Hide();
        Assert.IsFalse(platform.ObservesReopenRequests, "the user's request for the application never brings back another platform's window");

        platform.Windows[0].Close();
        Assert.IsFalse(app.HasOpenWindows, "only the other platform's windows are open");
        Assert.IsTrue(platform.QuitRequested, "the application's last window closed");
        Assert.IsFalse(more.IsClosed);
    }

    [TestMethod]
    public void WhereTheApplicationRunsOnWithoutWindowsTheLastOfItsOwnIsWhatCloses()
    {
        using TestPlatform remote = Remote();
        var app = new TwoPlatformApp(remote, () => Text("Shown"));
        var platform = new TestPlatform { BehavesAsMacOS = true };
        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();

        platform.Windows[0].Close();
        Assert.AreEqual(1, app.LastWindowClosedCalls);
        Assert.IsFalse(remote.Windows[0].IsClosed);
        app.Guest!.Close();
        Assert.AreEqual(1, app.LastWindowClosedCalls, "closing another platform's window is not the last window closing");
        Assert.IsFalse(platform.QuitRequested);
    }

    [TestMethod]
    public void QuittingDoesNotAskItsWindows()
    {
        using TestPlatform remote = Remote();
        var app = new TwoPlatformApp(remote, () => Text("Shown"));
        var platform = new TestPlatform();
        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();

        Task<bool> quit = app.Quit();
        platform.DrainPosted();
        Assert.IsTrue(quit.IsCompletedSuccessfully && quit.Result);
        Assert.AreEqual(1, app.CanCloseCalls, "the application's own window is asked; the other platform's is not");
    }

    [TestMethod]
    public void ALinkOpenedInItsWindowOpensOnItsPlatform()
    {
        using TestPlatform remote = Remote();
        StackLayout? button = null;
        // The guest window is built after the main window, so the button kept is the guest's.
        var app = new TwoPlatformApp(remote, () => button = Button("Open", () => _ = UriLauncher.Open("https://example.com/")));
        var platform = new TestPlatform();
        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();

        TestWindow window = remote.Windows[0];
        window.Settle();
        window.Click(button!);
        Assert.HasCount(1, remote.OpenedUris);
        Assert.IsEmpty(platform.OpenedUris);

        Assert.IsTrue(UriLauncher.Open("https://example.com/outside").Result);
        Assert.HasCount(1, platform.OpenedUris, "outside every window, the application's platform");
    }

    [TestMethod]
    public void TheApplicationsTextSystemAndDecoderAreItsPlatformsOwnWithoutAWindow()
    {
        using TestPlatform remote = Remote();
        var app = new TwoPlatformApp(remote, () => Text("Shown"));
        var platform = new TestPlatform { BehavesAsMacOS = true, ImageDecoder = new FakeImageDecoder() };
        using (AppSession session = App.Start(app, platform))
        {
            session.OpenMainWindow();
            platform.Windows[0].Close();
            Assert.IsFalse(app.HasOpenWindows, "the application runs on without a window of its own");
            Assert.AreSame(platform.TextSystem, app.TextSystem);
            Assert.AreSame(platform.ImageDecoder, app.ImageDecoder);
        }

        Assert.ThrowsExactly<InvalidOperationException>(() => app.TextSystem);
        Assert.ThrowsExactly<InvalidOperationException>(() => app.ImageDecoder);
    }

    [TestMethod]
    public void TheApplicationEndingIsRaisedBeforeItsWindowsOnAnotherPlatformClose()
    {
        using TestPlatform remote = Remote();
        var app = new TwoPlatformApp(remote, () => Text("Shown"));
        var platform = new TestPlatform();
        var events = new List<string>();
        app.Ending += () => events.Add(remote.Windows[0].IsClosed ? "ending after the guest closed" : "ending");
        using (AppSession session = App.Start(app, platform))
        {
            session.OpenMainWindow();
            WindowHost more = app.Guest!.OpenWindow(new Window("More", () => Text("More")));
            more.Closed += _ => events.Add("closed by the application's code");
            more.Close();
            app.Guest!.Closed += _ => events.Add(platform.Windows[0].IsClosed ? "guest closed after the application's own" : "guest closed");

            Task<bool> quit = app.Quit();
            platform.DrainPosted();
            Assert.IsTrue(quit.Result);
            Assert.HasCount(1, events, "asking to quit is not the end yet; the event loop ends first");
        }

        Assert.AreEqual("closed by the application's code; ending; guest closed", string.Join("; ", events));
    }
}
