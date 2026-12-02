using Fuju.Apple.Interop;

namespace Fuju.Apple.Tests.Interop;

[TestClass]
public sealed class DirectBindingTests
{
    [TestMethod]
    public void SystemFrameworkImportsResolve()
    {
        double now = CoreFoundation.CFAbsoluteTimeGetCurrent();
        Assert.IsTrue(now > 0);
    }
}
