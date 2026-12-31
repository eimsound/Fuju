using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// The application's presence in the Dock (<see cref="MacApplication.ShowsInDock"/>), in the activation policies AppKit
/// is given. <see cref="Unseen"/> records them and keeps the test process out of the Dock.
/// </summary>
[TestClass]
public sealed class DockTests
{
    /// <summary>
    /// The Dock keeps the icon of an application that comes back while its icon is still being taken away and then
    /// leaves again or ends, so coming back waits, and leaving meanwhile calls it off.
    /// </summary>
    [TestMethod]
    public void AnApplicationComesBackToTheDockOnlyOnceTheDockHasTakenItsIconAway()
    {
        using var platform = new ApplePlatform();
        MacApplication application = MacApplication.Instance;
        List<long> policies = Unseen.ActivationPolicies;
        bool timedOut = false, readsBack = false, readsLeft = true;
        int atOnce = -1, whileOut = -1;
        double left = 0, returned = 0;
        MainThread.Invoke(() =>
        {
            using IDisposable watchdog = RunLoopTimer.After(10, () =>
            {
                timedOut = true;
                platform.Quit();
            });
            platform.Run(() =>
            {
                application.ShowsInDock = true;
                bool InTheDock() => policies[^1] == AppKit.ActivationPolicyRegular;
                RunLoopTimer.When(InTheDock, () =>
                {
                    int before = policies.Count;
                    application.ShowsInDock = false;
                    left = QuartzCore.CACurrentMediaTime();
                    application.ShowsInDock = true;
                    readsBack = application.ShowsInDock;
                    atOnce = policies.Count - before;

                    application.ShowsInDock = false; // Called off, and asked for once more.
                    readsLeft = application.ShowsInDock;
                    application.ShowsInDock = true;
                    RunLoopTimer.When(InTheDock, () =>
                    {
                        returned = QuartzCore.CACurrentMediaTime();
                        whileOut = policies.Skip(before).Count(p => p == AppKit.ActivationPolicyRegular);
                        platform.Quit();
                    });
                });
            });
        }, TimeSpan.FromSeconds(30));

        Assert.IsFalse(timedOut);
        Assert.AreEqual(1, atOnce, "leaving takes effect at once, coming back does not");
        Assert.IsTrue(readsBack, "a return still to come reads as asked");
        Assert.IsFalse(readsLeft);
        Assert.AreEqual(1, whileOut, "one return for both requests");
        Assert.IsGreaterThanOrEqualTo(MacApplication.DockReturnSeconds, returned - left);
    }
}
