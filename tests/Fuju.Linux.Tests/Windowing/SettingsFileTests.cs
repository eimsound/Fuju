namespace Fuju.Linux.Tests.Windowing;

/// <summary>The application settings file on Linux (<c>$XDG_CONFIG_HOME/&lt;id&gt;/settings</c>).</summary>
[TestClass]
public sealed class SettingsFileTests
{
    [TestMethod]
    public void ValuesWithLineBreaksBackslashesAndEqualsSignsRoundTrip()
    {
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "settings-test-" + Guid.NewGuid().ToString("N"));
        string file = System.IO.Path.Combine(directory, "settings");
        try
        {
            var settings = new Dictionary<string, string>
            {
                ["plain"] = "value",
                ["key=with\\equals"] = "line one\nline two\r\\ end = here",
                ["empty"] = "",
            };
            LinuxPlatform.WriteSettingsFile(file, settings);
            Assert.StartsWith("fuju-settings 1\n", File.ReadAllText(file));
            Assert.IsFalse(File.Exists(file + ".tmp"), "the temporary file replaced the settings");

            Dictionary<string, string> read = LinuxPlatform.ReadSettingsFile(file);
            CollectionAssert.AreEquivalent(settings, read);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void AMissingOrForeignFileIsEmpty()
    {
        string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "settings-test-" + Guid.NewGuid().ToString("N"));
        Assert.IsEmpty(LinuxPlatform.ReadSettingsFile(file));
        File.WriteAllText(file, "something else\nkey=value\n");
        try
        {
            Assert.IsEmpty(LinuxPlatform.ReadSettingsFile(file));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
