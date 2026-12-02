using Fuju.Linux.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The application id the windows report (<see cref="DesktopApplicationId"/>) and the directories named after it
/// (<see cref="ApplicationDirectories"/>).
/// </summary>
[TestClass]
public sealed class DesktopApplicationIdTests
{
    [TestMethod]
    public void TheBuildsIdComesFirstThenFlatpaksThenTheExecutablesName()
    {
        Assert.AreEqual("org.example.Notes", DesktopApplicationId.Resolve("org.example.Notes", "com.other.App", "/usr/bin/notes"));
        Assert.AreEqual("com.other.App", DesktopApplicationId.Resolve(null, "com.other.App", "/usr/bin/notes"));
        Assert.AreEqual("com.other.App", DesktopApplicationId.Resolve("", "com.other.App", "/usr/bin/notes"));
        Assert.AreEqual("notes", DesktopApplicationId.Resolve(null, "", "/usr/bin/notes"));
        Assert.AreEqual("Org.Example.Notes", DesktopApplicationId.Resolve(null, null, "/opt/notes/Org.Example.Notes"), "a dotted executable name is whole");
        Assert.AreEqual("Org.Example.Notes", DesktopApplicationId.Resolve(null, null, "/opt/notes/Org.Example.Notes.dll"), "an entry assembly's .dll is not");
        Assert.AreEqual("application", DesktopApplicationId.Resolve(null, null, null));
    }

    [TestMethod]
    public void TheDeclaredNameComesFirstThenTheExecutablesNameThenTheId()
    {
        Assert.AreEqual("Notes & Lists", DesktopApplicationId.ResolveName("Notes & Lists", "/usr/bin/notes", "org.example.Notes"));
        Assert.AreEqual("notes", DesktopApplicationId.ResolveName(null, "/usr/bin/notes", "org.example.Notes"));
        Assert.AreEqual("Notes.App", DesktopApplicationId.ResolveName(null, "/usr/bin/Notes.App", "org.example.Notes"));
        Assert.AreEqual("notes", DesktopApplicationId.ResolveName("", "/usr/bin/notes", "org.example.Notes"));
        Assert.AreEqual("org.example.Notes", DesktopApplicationId.ResolveName(null, null, "org.example.Notes"));
    }

    [TestMethod]
    public void TheBuildPassesTheDeclaredNameToTheProgram()
    {
        // The test project declares FujuAppName; Fuju.Linux.targets passes it as Fuju.Linux.AppName.
        Assert.AreEqual("Fuju Linux Tests", AppContext.GetData(DesktopApplicationId.NameConfigurationName) as string);
        Assert.AreEqual("Fuju Linux Tests", DesktopApplicationId.Name);
    }

    [TestMethod]
    public void TheBuildPassesItsIdToTheProgram()
    {
        // Fuju.Linux.ApplicationId.targets: no FujuBundleIdentifier here, so com.example.<AssemblyName>. Read through
        // the runtime configuration, under the JIT from the runtimeconfig.json and under Native AOT from the executable.
        Assert.AreEqual("com.example.Fuju.Linux.Tests", AppContext.GetData(DesktopApplicationId.ConfigurationName) as string);
        Assert.AreEqual("com.example.Fuju.Linux.Tests", DesktopApplicationId.Value);
    }

    [TestMethod]
    public void TheProgramIsNamedByItsAssemblyNotByDotnet()
    {
        // Run as "dotnet Fuju.Linux.Tests.dll", through its apphost or published: the program's name each way, never the host's.
        Assert.AreEqual("Fuju.Linux.Tests", DesktopApplicationId.Resolve(null, null, DesktopApplicationId.ProgramPath));
    }

    [TestMethod]
    public void TheSettingsAndPlacementsAreKeptInTheApplicationsOwnDirectories()
    {
        string? config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        string? state = Environment.GetEnvironmentVariable("XDG_STATE_HOME");
        string home = Environment.GetEnvironmentVariable("HOME")!;
        string expectedConfig = !string.IsNullOrEmpty(config) && System.IO.Path.IsPathRooted(config) ? config : System.IO.Path.Combine(home, ".config");
        string expectedState = !string.IsNullOrEmpty(state) && System.IO.Path.IsPathRooted(state) ? state : System.IO.Path.Combine(home, ".local", "state");
        Assert.AreEqual(System.IO.Path.Combine(expectedConfig, "com.example.Fuju.Linux.Tests"), ApplicationDirectories.Config);
        Assert.AreEqual(System.IO.Path.Combine(expectedState, "com.example.Fuju.Linux.Tests"), ApplicationDirectories.State);
    }
}
