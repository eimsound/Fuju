using Fuju.Testing;
using Fuju.Tests.Async;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

[TestClass]
public sealed class OpenWindowTests
{
    [TestMethod]
    public void OpenWindowCreatesIndependentTopLevelWindowWithPosition()
    {
        var platform = new TestPlatform();
        WindowHost source = WindowHost.Open(platform, new Window("Main", new Size(400, 300), () => Text("Main")));
        TestWindow sourceWin = platform.Windows[0];
        sourceWin.Settle();

        WindowHost second = source.OpenWindow(
            new Window("Detached", new Size(320, 240), () => Text("Detached"))
            {
                Position = new Point(260, 140),
                Direction = LayoutDirection.RightToLeft,
            });
        Assert.HasCount(2, platform.Windows);
        TestWindow secondWin = platform.Windows[1];
        secondWin.Settle();

        Assert.AreEqual("Detached", secondWin.Title);
        Assert.AreEqual(new Size(320, 240), secondWin.Size);
        Assert.AreEqual(new Point(260, 140), secondWin.Position);
        Assert.AreEqual(LayoutDirection.RightToLeft, second.Direction);
        Assert.IsFalse(second.IsClosed);

        source.Close();
        Assert.IsTrue(source.IsClosed);
        Assert.IsFalse(second.IsClosed, "Independent window remains open after the source window closes.");

        second.Close();
        Assert.IsTrue(second.IsClosed);
    }

    [TestMethod]
    public void WhereTheApplicationHasOneWindowNoOtherOpens()
    {
        var platform = new TestPlatform(new TestOptions { SupportsMultipleWindows = false });
        var open = new Signal<bool>(false);
        WindowHost main = WindowHost.Open(platform, new Window("Main", new Size(400, 300), () =>
            Column(Text("Main"), ShowWindow(() => open.Value, new Window("Settings", new Size(300, 200), () => Text("Settings"))))));
        platform.Windows[0].Settle();
        Assert.IsFalse(main.CanOpenWindows);

        open.Value = true;
        platform.Windows[0].Settle();
        Assert.HasCount(1, platform.Windows, "a declared window does not open");

        Assert.ThrowsExactly<NotSupportedException>(() => main.OpenWindow(new Window("Detached", new Size(300, 200), () => Text("Tab"))));
        Assert.HasCount(1, platform.Windows);
        main.Close();
    }

    [TestMethod]
    public void OpenWindowParticipatesInAppSessionLifetime()
    {
        var platform = new TestPlatform();
        var app = new TestApp(() => Text("Main"));

        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();
        TestWindow mainWin = platform.Windows[0];
        var mainHost = (WindowHost)mainWin.Events;
        mainWin.Settle();

        WindowHost detached = mainHost.OpenWindow(new Window("Detached", new Size(300, 200), () => Text("Tab")));
        TestWindow detachedWin = platform.Windows[1];
        detachedWin.Settle();

        mainHost.Close();
        Assert.IsTrue(app.HasOpenWindows);
        Assert.IsFalse(platform.QuitRequested, "App must stay running while the independent window is open.");

        detached.Close();
        Assert.IsFalse(app.HasOpenWindows);
        Assert.IsTrue(platform.QuitRequested, "Closing the last independent window quits the app.");
    }

    [TestMethod]
    public void PreviewScrollRunsBeforeChildScrollAndCancelsWhenHandled()
    {
        var log = new List<string>();
        bool consume = true;
        ScrollViewNode scroller = null!;

        using var ui = Harness.Open(() =>
            Column(
                scroller = ScrollView(
                        Column(
                            Text("Top"),
                            Spacer().Height(600),
                            Text("Bottom")).Width(200))
                    .Width(200)
                    .Height(150)
                    .OnScroll(_ => log.Add("child-scroll")))
                .OnPreviewScroll(e =>
                {
                    log.Add("preview");
                    if (consume)
                        e.Handled = true;
                }),
            width: 300, height: 200);

        ui.Window.Scroll(50, 50, 0, 60);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "preview" }, log);
        Assert.AreEqual(0f, scroller.ScrollOffset.Y, "Handled preview scroll must stop child ScrollView from scrolling.");

        log.Clear();
        consume = false;
        ui.Window.Scroll(50, 50, 0, 60);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "preview", "child-scroll" }, log);
        Assert.IsGreaterThan(0f, scroller.ScrollOffset.Y, "Unhandled preview scroll allows child ScrollView to scroll.");
    }

    [TestMethod]
    public void PreviewScrollSkipsDisabledNodes()
    {
        var log = new List<string>();
        using var ui = Harness.Open(() =>
            Column(
                Stack(
                        Stack().Width(80).Height(80))
                    .OnPreviewScroll(_ => log.Add("disabled-preview"))
                    .Enabled(false))
                .OnPreviewScroll(_ => log.Add("outer-preview")),
            width: 200, height: 200);

        ui.Window.Scroll(20, 20, 0, 10);
        CollectionAssert.AreEqual(new[] { "outer-preview" }, log);
    }
}
