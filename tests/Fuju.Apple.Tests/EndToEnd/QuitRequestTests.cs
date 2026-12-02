using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using static Fuju.UI;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// <c>-[NSApplication terminate:]</c> (Cmd+Q, the Dock's Quit) through <see cref="App.Quit"/>: asked of the window's
/// <see cref="Window.CanClose"/>, refused while it says no, and quitting when it agrees, with <see cref="App.Run"/>
/// returning normally.
/// </summary>
[TestClass]
public sealed class QuitRequestTests
{
    private sealed class AskingApp(Func<bool> mayClose) : App
    {
        public int Asked;

        protected override Window MainWindow() => new("Asks", new Size(200, 100), () => Stack())
        {
            ShowInactive = true,
            CanClose = () =>
            {
                Asked++;
                return mayClose();
            },
        };
    }

    [TestMethod]
    public void TerminateAsksTheWindowAndQuitsOnlyWhenItAgrees()
    {
        using var platform = new ApplePlatform();
        bool mayClose = false, timedOut = false, openAfterRefusal = false;
        var app = new AskingApp(() => mayClose);
        int exit = -1;
        MainThread.Invoke(() =>
        {
            nint nsApp = MacApplication.Instance.NativeApplication;
            var timers = new List<IDisposable>
            {
                RunLoopTimer.After(10, () =>
                {
                    timedOut = true;
                    platform.Quit();
                }),
                RunLoopTimer.After(0.3, () => Msg.Void(nsApp, AppKit.Sel.Terminate, 0)),
                RunLoopTimer.After(0.6, () =>
                {
                    openAfterRefusal = MacApplication.Instance.Windows.Count == 1;
                    mayClose = true;
                    Msg.Void(nsApp, AppKit.Sel.Terminate, 0);
                }),
            };
            try
            {
                exit = App.Run(app, platform);
            }
            finally
            {
                foreach (IDisposable timer in timers)
                    timer.Dispose();
            }
        }, TimeSpan.FromSeconds(30));

        Assert.IsFalse(timedOut, "the second terminate: ended the application");
        Assert.IsTrue(openAfterRefusal, "the first was refused and the window stayed");
        Assert.AreEqual(2, app.Asked);
        Assert.AreEqual(0, exit);
    }
}
