using Fuju.Testing;
using Fuju.Tests.Async;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

[TestClass]
public sealed class AppSessionTests
{
    [TestMethod]
    public void HostDrivenSessionOpensMainWindowResumesAwaitsOnUIThreadAndCleansUpOnDispose()
    {
        int uiThreadId = Environment.CurrentManagedThreadId;
        int afterAwaitThreadId = -1;
        App? afterAwaitApp = null;
        var gate = new TaskCompletionSource();
        StackLayout button = null!;
        var app = new TestApp(() => Column(button = Button("Run", async () =>
        {
            await gate.Task;
            afterAwaitThreadId = Environment.CurrentManagedThreadId;
            afterAwaitApp = App.Current;
        })));
        var platform = new TestPlatform();

        using (AppSession session = App.Start(app, platform))
        {
            Assert.IsEmpty(platform.Windows);

            session.OpenMainWindow();
            session.OpenMainWindow();
            Assert.HasCount(1, platform.Windows, "OpenMainWindow is idempotent.");
            Assert.AreSame(app, App.Current);

            TestWindow window = platform.Windows[0];
            window.Settle();
            window.Click(button);

            Task.Run(gate.SetResult).GetAwaiter().GetResult();
            platform.DrainPosted();
            Assert.AreEqual(uiThreadId, afterAwaitThreadId);
            Assert.AreSame(app, afterAwaitApp);

            Task<bool> quit = app.Quit(7);
            platform.DrainPosted();
            Assert.IsTrue(quit.IsCompletedSuccessfully && quit.Result);
            Assert.IsTrue(platform.QuitRequested);
            Assert.AreEqual(7, session.ExitCode);

            session.Dispose();
            session.Dispose();
            Assert.IsTrue(window.IsClosed);
        }

        Assert.ThrowsExactly<InvalidOperationException>(() => _ = App.Current);
    }

    [TestMethod]
    public void AWindowTheSystemAsksForOpensFromTheMainWindowsDescriptionAndTheLastToCloseEndsTheApplication()
    {
        var app = new TestApp(() => Text("Main"));
        var platform = new TestPlatform();
        using AppSession session = App.Start(app, platform);

        session.OpenNewWindow();
        Assert.HasCount(1, platform.Windows, "before the main window, the system's new window is the main window");
        session.OpenMainWindow();
        Assert.HasCount(1, platform.Windows);

        session.OpenNewWindow();
        Assert.HasCount(2, platform.Windows);
        Assert.AreEqual(platform.Windows[0].Title, platform.Windows[1].Title);

        platform.Windows[0].Close();
        Assert.IsFalse(platform.QuitRequested, "the application runs while a window is open");
        platform.Windows[1].Close();
        Assert.IsTrue(platform.QuitRequested);
    }

    [TestMethod]
    public void TwoSessionsCannotRunAtOnceUntilDisposed()
    {
        var firstPlatform = new TestPlatform();
        var secondPlatform = new TestPlatform();
        var firstApp = new TestApp(() => Stack());
        var secondApp = new TestApp(() => Stack());

        using (AppSession first = App.Start(firstApp, firstPlatform))
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => App.Start(secondApp, secondPlatform));
        }

        using AppSession second = App.Start(secondApp, secondPlatform);
        second.OpenMainWindow();
        Assert.AreSame(secondApp, App.Current);
    }
}
