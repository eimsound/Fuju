using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The application's identifier and the places named after it (<see cref="ApplicationIdentity"/>), for this test host,
/// which declares none.
/// </summary>
[TestClass]
public sealed class ApplicationIdentityTests
{
    [TestMethod]
    public void AProgramThatDeclaresNoIdentifierIsNamedByItsAssemblyNotByDotnet()
    {
        // Run as "dotnet Fuju.Windows.Tests.dll", through its own executable, or published: always the program's name.
        Assert.AreEqual("Fuju.Windows.Tests", ApplicationIdentity.Value);
        Assert.AreEqual(@"Software\Fuju.Windows.Tests", ApplicationIdentity.RegistryKey);
        Assert.AreEqual(@"Software\Fuju.Windows.Tests\Settings", Win32AppSettings.KeyPath);
        Assert.AreEqual(@"Software\Fuju.Windows.Tests\Placements", Win32Window.PlacementKeyPath);
        string? local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        string? expected = string.IsNullOrEmpty(local) ? null : Path.Combine(local, "Fuju.Windows.Tests");
        Assert.AreEqual(expected, ApplicationIdentity.DataFolder);
    }
}
