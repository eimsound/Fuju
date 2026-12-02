using Fuju.Platform;
using Fuju.Typography;
using Fuju.Web.Imaging;
using Fuju.Web.Typography;

namespace Fuju.Web.Tests.Build;

/// <summary>
/// The shape the [Main] generator's browser entry point calls (src/Fuju.Generators/EntryPoint, kind Browser:
/// <c>Task&lt;int&gt; Main() =&gt; global::Fuju.Web.WebPlatform.RunAsync(new App())</c>), checked against the real
/// type. The generator's own tests compile against a fake.
/// </summary>
[TestClass]
public sealed class EntryPointShapeTests
{
    [TestMethod]
    public void RunAsyncTakesAnAppAndReturnsTheExitCode()
    {
        Func<App, Task<int>> run = WebPlatform.RunAsync;
        Assert.IsNotNull(run);
        Assert.IsTrue(typeof(IPlatform).IsAssignableFrom(typeof(WebPlatform)));
        Assert.IsTrue(typeof(IPlatformUriLauncher).IsAssignableFrom(typeof(WebPlatform)));
        Assert.IsTrue(typeof(IPlatformSettingsStore).IsAssignableFrom(typeof(WebPlatform)));
        Assert.AreEqual("Fuju.Web", typeof(WebPlatform).Assembly.GetName().Name);
    }

    [TestMethod]
    public void PlatformExposesBuiltInCapabilitiesWithoutTouchPageApiBeforeStart()
    {
        // The constructor touches no browser API; StartAsync is what connects to the page.
        using var platform = new WebPlatform();
        Assert.AreEqual(WebBackend.Automatic, platform.Backend);
        Assert.IsInstanceOfType<WebImageDecoder>(platform.ImageDecoder);
        Assert.IsTrue(platform.ImageDecoder!.IsAsynchronous);
        Assert.IsTrue(typeof(ITextSystem).IsAssignableFrom(typeof(WebTextSystem)));
        Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(typeof(WebTextSystem)));

        string prefix = WebPlatform.ResolveSettingsPrefix();
        Assert.IsFalse(string.IsNullOrWhiteSpace(prefix));
        Assert.AreNotEqual("Fuju", prefix);
        string settingsKey = platform.SettingsKey("theme");
        Assert.AreEqual(prefix + ".settings.theme", settingsKey);
        Assert.IsFalse(settingsKey.StartsWith("fuju.settings.", StringComparison.OrdinalIgnoreCase));
    }
}
