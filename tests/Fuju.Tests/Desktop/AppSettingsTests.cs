using Fuju.Testing;
using Fuju.Tests.Async;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>The application's settings: typed, tracked, stored through the platform, defaults where nothing is stored.</summary>
[TestClass]
public sealed class AppSettingsTests
{
    [TestMethod]
    public void ASettingReadsTheStoredValueTracksAndWritesThrough()
    {
        Setting<bool> grid = AppSettings.Bool("grid", true);
        Setting<int> count = AppSettings.Int("count", 3);
        Setting<double> zoom = AppSettings.Double("zoom", 1);
        Setting<string> name = AppSettings.String("name", "none");
        var seen = new List<string>();
        UITest.Run(new TestApp(() => Text(() =>
        {
            string text = grid.Value + " " + count.Value + " " + zoom.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + name.Value;
            seen.Add(text);
            return text;
        })), ui =>
        {
            Assert.AreEqual("False 3 1.5 a=b\nc", seen[^1], "stored values win over the defaults; a bad one is ignored");

            grid.Value = true;
            name.Value = "next";
            ui.RunUntilIdle();
            Assert.AreEqual("True 3 1.5 next", seen[^1]);
            Assert.AreEqual("true", ui.Platform.Settings["grid"]);
            Assert.AreEqual("next", ui.Platform.Settings["name"]);

            zoom.Reset();
            ui.RunUntilIdle();
            Assert.IsFalse(ui.Platform.Settings.ContainsKey("zoom"));
            Assert.AreEqual(1, zoom.Value);
        }, new TestOptions
        {
            Settings = new() { ["grid"] = "false", ["count"] = "many", ["zoom"] = "1.5", ["name"] = "a=b\nc" },
        });
    }

    [TestMethod]
    public void WithoutAStoreASettingKeepsItsDefaultAndWhatIsWritten()
    {
        Setting<int> count = AppSettings.Int("pending-count", 3);
        Assert.AreEqual(3, count.Value);
        count.Value = 4;
        Assert.AreEqual(4, count.Value);

        Setting<int> cleared = AppSettings.Int("pending-reset", 7);
        cleared.Value = 12;
        cleared.Reset();
        Assert.AreEqual(7, cleared.Value);

        // Once a store attaches, pending pre-launch writes and resets flush over stored values.
        UITest.Run(new TestApp(() => Text(() => count.Value + " " + cleared.Value)), ui =>
        {
            Assert.AreEqual(4, count.Value);
            Assert.AreEqual("4", ui.Platform.Settings["pending-count"]);
            Assert.AreEqual(7, cleared.Value);
            Assert.IsFalse(ui.Platform.Settings.ContainsKey("pending-reset"));
        }, new TestOptions
        {
            Settings = new() { ["pending-count"] = "99", ["pending-reset"] = "88" },
        });

        // A later run with a different store reloads from that new store.
        UITest.Run(new TestApp(() => Text(() => count.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))), ui =>
        {
            Assert.AreEqual(42, count.Value);
        }, new TestOptions
        {
            Settings = new() { ["pending-count"] = "42" },
        });
    }
}
