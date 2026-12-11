using Fuju.Testing;
using Fuju.Tests.Async;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

[TestClass]
public sealed class OpenWindowTests
{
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
}
