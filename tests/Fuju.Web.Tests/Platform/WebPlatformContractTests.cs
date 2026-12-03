using System.Text.RegularExpressions;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Web.Interop;

namespace Fuju.Web.Tests.Platform;

[TestClass]
[DoNotParallelize]
public sealed partial class WebPlatformContractTests
{
    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir, "Fuju.slnx")))
                return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new InvalidOperationException("Could not find Fuju.slnx from test base directory.");
    }

    [TestMethod]
    public void BrowserInteropMatchesJsLibraryCursorsInputModesAndTargets()
    {
        string root = FindRepoRoot();
        string browserCs = File.ReadAllText(Path.Combine(root, "src/Fuju.Web/Interop/Browser.cs"));
        string js = File.ReadAllText(Path.Combine(root, "src/Fuju.Web/js/fuju_web.lib.js"));
        string targets = File.ReadAllText(Path.Combine(root, "src/Fuju.Web/build/Fuju.Web.targets"));

        List<string> imported = [];
        foreach (Match match in BrowserImportPattern().Matches(browserCs))
            imported.Add(match.Groups["name"].Value);
        Assert.IsGreaterThan(25, imported.Count);
        foreach (string symbol in imported)
            Assert.IsTrue(Regex.IsMatch(js, $@"\b{Regex.Escape(symbol)}\s*:"), $"Missing JS export for '{symbol}' in fuju_web.lib.js.");

        Assert.IsTrue(targets.Contains($"<DirectPInvoke Include=\"{Libraries.Browser}\" />", StringComparison.Ordinal));
        Assert.IsTrue(targets.Contains($"<DirectPInvoke Include=\"{Libraries.WebGpu}\" />", StringComparison.Ordinal));
        Assert.IsTrue(targets.Contains("<DirectPInvoke Include=\"fuju_native\" />", StringComparison.Ordinal));

        Match cursorsMatch = Regex.Match(js, @"CURSORS:\s*\[(?<items>[^\]]+)\]", RegexOptions.Singleline);
        Assert.IsTrue(cursorsMatch.Success);
        int cursorCount = cursorsMatch.Groups["items"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
        Assert.AreEqual(Enum.GetValues<CursorShape>().Length, cursorCount, "CURSORS count in fuju_web.lib.js must match CursorShape.");

        Match inputModesMatch = Regex.Match(js, @"INPUT_MODES:\s*\[(?<items>[^\]]+)\]", RegexOptions.Singleline);
        Assert.IsTrue(inputModesMatch.Success);
        int inputModeCount = inputModesMatch.Groups["items"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
        Assert.AreEqual(Enum.GetValues<TextInputPurpose>().Length, inputModeCount, "INPUT_MODES count in fuju_web.lib.js must match TextInputPurpose.");

        // The callback slots: C# registers its function pointers in the order of Browser.Callbacks, and the library
        // calls them by its own names for the same numbers.
        Match slotsMatch = Regex.Match(js, @"// Callback slots[^\n]*\n(?<slots>.*?)\n\s*call\(", RegexOptions.Singleline);
        Assert.IsTrue(slotsMatch.Success);
        Dictionary<string, int> jsSlots = [];
        foreach (Match slot in Regex.Matches(slotsMatch.Groups["slots"].Value, @"(?<name>[A-Z_]+):\s*(?<value>\d+)"))
            jsSlots.Add(slot.Groups["name"].Value.Replace("_", "", StringComparison.Ordinal), int.Parse(slot.Groups["value"].Value, System.Globalization.CultureInfo.InvariantCulture));
        int callbackCount = 0;
        foreach (Match constant in Regex.Matches(browserCs[browserCs.IndexOf("class Callbacks", StringComparison.Ordinal)..], @"public const int (?<name>\w+) = (?<value>\d+);"))
        {
            string name = constant.Groups["name"].Value;
            int value = int.Parse(constant.Groups["value"].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (name == "Count")
            {
                Assert.AreEqual(jsSlots.Count, value, "Browser.Callbacks.Count must be the number of slots in fuju_web.lib.js.");
                continue;
            }

            callbackCount++;
            Assert.IsTrue(jsSlots.TryGetValue(name.ToUpperInvariant(), out int jsValue), $"No slot for Browser.Callbacks.{name} in fuju_web.lib.js.");
            Assert.AreEqual(value, jsValue, $"Browser.Callbacks.{name} and its slot in fuju_web.lib.js differ.");
        }

        Assert.AreEqual(jsSlots.Count, callbackCount);
    }

    [GeneratedRegex(@"\[DllImport\(Libraries\.Browser\)\]\s+public\s+static\s+extern\s+[\w.<>*]+\s+(?<name>fuju_web_\w+)\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex BrowserImportPattern();
}
