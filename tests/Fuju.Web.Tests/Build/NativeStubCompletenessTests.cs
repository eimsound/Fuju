using System.Text.RegularExpressions;

namespace Fuju.Web.Tests.Build;

/// <summary>
/// Ensures every desktop-only <c>[LibraryImport("fuju_native")]</c> symbol in the core (AccessKit tree builder
/// and Linux image decoders) has a matching weak trap stub in <c>src/Fuju.Web/native/fuju_web_stubs.c</c> so that
/// linking <c>fuju_native.a</c> for WebAssembly never fails with undefined imports.
/// </summary>
[TestClass]
public sealed partial class NativeStubCompletenessTests
{
    [TestMethod]
    public void EveryDesktopNativeImportHasAWeakBrowserStub()
    {
        string root = FindRepoRoot();
        string stubsPath = Path.Combine(root, "src/Fuju.Web/native/fuju_web_stubs.c");
        string stubs = File.ReadAllText(stubsPath);

        string[] sources =
        [
            Path.Combine(root, "src/Fuju/Imaging/NativeImageDecoder.cs"),
            Path.Combine(root, "src/Fuju/Accessibility/AccessKit/AccessKitNative.cs"),
        ];

        var requiredSymbols = new List<string>();
        foreach (string sourcePath in sources)
        {
            string source = File.ReadAllText(sourcePath);
            foreach (Match m in LibraryImportPattern().Matches(source))
            {
                string explicitName = m.Groups["entry"].Value;
                string methodName = m.Groups["method"].Value;
                string symbol = string.IsNullOrEmpty(explicitName) ? methodName : explicitName;
                requiredSymbols.Add(symbol);
            }
        }

        Assert.IsGreaterThan(80, requiredSymbols.Count, "Expected AccessKit and native decoder imports.");
        foreach (string symbol in requiredSymbols)
        {
            bool defined = Regex.IsMatch(stubs, $@"STUB_(?:VOID|RET)\s*\([^)]*\b{Regex.Escape(symbol)}\b");
            Assert.IsTrue(defined, $"Missing weak browser stub for '{symbol}' in {stubsPath}.");
        }
    }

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

    [GeneratedRegex(@"\[LibraryImport\(Library(?:\s*,\s*EntryPoint\s*=\s*""(?<entry>[^""]+)"")?\)\]\s*(?:public|internal|private)\s+static\s+partial\s+\S+\s+(?<method>\w+)\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex LibraryImportPattern();
}
