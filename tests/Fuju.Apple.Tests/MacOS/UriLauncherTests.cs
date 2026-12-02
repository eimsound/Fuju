using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>Opening a URI on macOS, without starting a program: only what the system refuses is asked for.</summary>
[TestClass]
public sealed class UriLauncherTests
{
    [TestMethod]
    public void AUriOfASchemeNoApplicationOpensIsRefusedWithoutAnError()
    {
        MainThread.Invoke(() =>
        {
            using var platform = new ApplePlatform();
            IPlatformUriLauncher launcher = platform;
            Assert.IsTrue(launcher.CanOpenUris);
            Task<bool> opened = launcher.OpenUriAsync(new Uri("fuju-test-no-such-scheme-5d1c7e2a:nothing"), null);
            Assert.IsTrue(opened.IsCompletedSuccessfully);
            Assert.IsFalse(opened.Result);
        }, TimeSpan.FromSeconds(30));
    }
}
