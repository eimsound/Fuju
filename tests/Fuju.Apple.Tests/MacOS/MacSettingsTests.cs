using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// The application's settings in its user defaults: the test host's domain, whose file the test deletes again if it
/// created it.
/// </summary>
[TestClass]
public sealed class MacSettingsTests
{
    [TestMethod]
    public void AValueIsStoredReadBackAndRemoved()
    {
        using var platform = new ApplePlatform();
        IPlatformSettingsStore store = platform;
        string key = "fuju.test." + Guid.NewGuid().ToString("N");
        using var domain = UserDefaultsDomain.Track();
        try
        {
            Assert.IsNull(store.ReadSetting(key));
            store.WriteSetting(key, "one\ntwo é 🙂");
            Assert.AreEqual("one\ntwo é 🙂", store.ReadSetting(key));
            Assert.AreEqual("one\ntwo é 🙂", MacSettings.Read(key));
        }
        finally
        {
            store.WriteSetting(key, null);
        }

        Assert.IsNull(store.ReadSetting(key));
    }
}
