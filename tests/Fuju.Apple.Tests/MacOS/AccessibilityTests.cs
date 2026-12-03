using Fuju.Accessibility;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// Lazy <see cref="MacAccessibility"/> adapter creation, scale/focus updates, and cleanup on <see cref="MacWindow"/>.
/// </summary>
[TestClass]
public sealed class AccessibilityTests
{
    [TestMethod]
    public void AccessibilityConnectsLazilyTracksScaleAndCleansUpOnWindowClose()
    {
        bool timedOut = false;
        bool lazyBeforeQuery = false;
        bool createdAfterQuery = false;
        bool treeActiveAfterQuery = false;
        bool childrenReturned = false;
        float initialScale = 0;
        float updatedScale = 0;
        bool clearedAfterClose = false;

        MainThread.Invoke(() =>
        {
            using var platform = new ApplePlatform();
            IDisposable? watchdog = null;
            try
            {
                platform.Run(() =>
                {
                    watchdog = RunLoopTimer.After(10, () =>
                    {
                        timedOut = true;
                        platform.Quit();
                    });

                    int clicks = 0;
                    WindowHost host = WindowHost.Open(platform, new Window("Accessibility Test", new Size(200, 120), () => Column(
                        Text("Status"),
                        Text("Trigger").Role(SemanticRole.Button).Clickable(() => clicks++)))
                    {
                        ShowInactive = true,
                    });

                    var macWindow = (MacWindow)host.Window;
                    MacAccessibility? acc = macWindow.Accessibility;
                    Assert.IsNotNull(acc);

                    lazyBeforeQuery = !acc.IsCreated;
                    initialScale = acc.Tree.CoordinateScale;

                    // Before adapter creation, TreeChanged and OnFocusChanged do not materialize the adapter.
                    acc.TreeChanged();
                    acc.OnFocusChanged(true);
                    Assert.IsFalse(acc.IsCreated);

                    // Querying NSView accessibilityChildren creates the AccessKit adapter and activates the tree.
                    nint children = Msg.Id(macWindow.NativeView, ObjC.Sel("accessibilityChildren"u8));
                    childrenReturned = children != 0;
                    createdAfterQuery = acc.IsCreated;
                    treeActiveAfterQuery = acc.Tree.IsActive;

                    acc.OnScaleChanged(2.5f);
                    updatedScale = acc.Tree.CoordinateScale;
                    acc.OnFocusChanged(false);
                    acc.OnFocusChanged(true);
                    acc.TreeChanged();

                    host.Close();
                    clearedAfterClose = macWindow.Accessibility is null;
                    platform.Quit();
                });
            }
            finally
            {
                watchdog?.Dispose();
            }
        }, TimeSpan.FromSeconds(30));

        Assert.IsFalse(timedOut);
        Assert.IsTrue(lazyBeforeQuery);
        Assert.IsTrue(childrenReturned);
        Assert.IsTrue(createdAfterQuery);
        Assert.IsTrue(treeActiveAfterQuery);
        Assert.IsGreaterThan(0f, initialScale);
        Assert.AreEqual(2.5f, updatedScale);
        Assert.IsTrue(clearedAfterClose);
    }
}
