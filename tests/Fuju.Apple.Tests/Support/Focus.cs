using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Support;

/// <summary>Keeps every window the tests open from activating the application: the tests must never take the focus.</summary>
[TestClass]
public sealed class Focus
{
    [AssemblyInitialize]
    public static void NeverActivate(TestContext context) => MacApplication.OpensWindowsInactive = true;
}
