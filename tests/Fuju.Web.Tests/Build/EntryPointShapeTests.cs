using Fuju.Platform;

namespace Fuju.Web.Tests.Build;

/// <summary>
/// The shape the [Main] generator's browser entry point calls (src/Fuju.Generators/EntryPoint, kind Browser:
/// <c>Task&lt;int&gt; Main() =&gt; global::Fuju.Web.WebPlatform.RunAsync(new App())</c>), checked against the real
/// type. The generator's own tests compile against a fake; tests/Fuju.Web.Counter compiles the real thing.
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
        Assert.AreEqual("Fuju.Web", typeof(WebPlatform).Assembly.GetName().Name);
    }

    [TestMethod]
    public void WithoutATextSystemTextSystemThrowsNotSupported()
    {
        // The constructor touches no browser API; StartAsync is what connects to the page.
        using var platform = new WebPlatform();
        Assert.ThrowsExactly<NotSupportedException>(() => _ = platform.TextSystem);
        Assert.AreEqual(WebBackend.Automatic, platform.Backend);
    }
}
