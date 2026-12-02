using Fuju.Platform;
using Fuju.Windows.Interop;
using static Fuju.Windows.Tests.Support.NativeWindows;

namespace Fuju.Windows.Tests.Win32;

public sealed partial class WindowFeatureTests
{
    [TestMethod]
    public void TheSessionsEndIsRefusedAndAskedWhileTheCoreObservesQuitRequests()
    {
        nint unobserved = -1, refused = -1, critical = -1, afterStop = -1;
        int asked = 0;
        With(new WindowOptions("Session", new Size(160, 100)), new Events(), (platform, window) =>
        {
            unobserved = SendMessageW(window.NativeWindow, User32.WM_QUERYENDSESSION, 0, 0);
            platform.ObserveQuitRequests(() => asked++);
            refused = SendMessageW(window.NativeWindow, User32.WM_QUERYENDSESSION, 0, 0);
            SendMessageW(window.NativeWindow, User32.WM_QUERYENDSESSION, 0, 0); // A second window's copy of the broadcast.
            critical = SendMessageW(window.NativeWindow, User32.WM_QUERYENDSESSION, 0, unchecked((nint)User32.ENDSESSION_CRITICAL));
            SendMessageW(window.NativeWindow, User32.WM_ENDSESSION, 0, 0); // The session goes on.
            platform.ObserveQuitRequests(null);
            afterStop = SendMessageW(window.NativeWindow, User32.WM_QUERYENDSESSION, 0, 0);
        });

        Assert.AreNotEqual(0, unobserved, "without an observer the session may end");
        Assert.AreEqual(0, refused, "refused while the application is asked");
        Assert.AreNotEqual(0, critical, "a critical end is let through");
        Assert.IsLessThanOrEqualTo(1, asked, "asked at most once per broadcast (the question is posted)");
        Assert.AreNotEqual(0, afterStop);
    }
}
