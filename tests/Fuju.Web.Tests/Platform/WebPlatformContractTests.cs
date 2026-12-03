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
    }

    [GeneratedRegex(@"\[DllImport\(Libraries\.Browser\)\]\s+public\s+static\s+extern\s+[\w.<>*]+\s+(?<name>fuju_web_\w+)\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex BrowserImportPattern();
}
