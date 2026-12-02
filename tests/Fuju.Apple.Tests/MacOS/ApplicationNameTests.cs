using System.Diagnostics;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>The name the application menu's items carry (<see cref="MacApplication.ApplicationName"/>).</summary>
[TestClass]
public sealed class ApplicationNameTests
{
    [TestMethod]
    public void TheBundlesNameComesFirstThenTheDeclaredNameThenTheProcesss()
    {
        Assert.AreEqual("Fuju Gallery", MacApplication.ResolveApplicationName("Fuju Gallery", "Gallery Bundle", "Declared", "Gallery"));
        Assert.AreEqual("Gallery Bundle", MacApplication.ResolveApplicationName(null, "Gallery Bundle", "Declared", "Gallery"));
        Assert.AreEqual("Fuju Gallery", MacApplication.ResolveApplicationName(" ", "", "Fuju Gallery", "Gallery"), "FujuAppName outside a bundle");
        Assert.AreEqual("Gallery", MacApplication.ResolveApplicationName(null, null, null, "Gallery"), "built without FujuAppName");
    }

    [TestMethod]
    public void OnlyAnApplicationBundleIsOne()
    {
        Assert.IsTrue(MacApplication.IsApplicationBundle("/Applications/Fuju Gallery.app"));
        Assert.IsTrue(MacApplication.IsApplicationBundle("/tmp/x/Fuju Gallery.APP/"));
        Assert.IsFalse(MacApplication.IsApplicationBundle("/usr/local/share/dotnet"));
        Assert.IsFalse(MacApplication.IsApplicationBundle(null));
    }

    [TestMethod]
    public void TheTestHostWithoutADeclaredNameIsNamedAfterItsProcess()
    {
        string name = "";
        MainThread.Invoke(() => name = MacApplication.ApplicationName, TimeSpan.FromSeconds(30));
        Assert.IsNull(AppContext.GetData(MacApplication.AppNameConfiguration));
        Assert.AreEqual(Process.GetCurrentProcess().ProcessName, name);
    }
}
