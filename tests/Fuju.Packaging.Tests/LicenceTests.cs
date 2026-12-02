using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace Fuju.Packaging.Tests;

/// <summary>
/// The licence (Apache-2.0), NOTICE and THIRD-PARTY-NOTICES at the repository root, and their place in every package.
/// The packed packages themselves are checked by tools/delivery/e2e-macos.sh and e2e-windows.ps1.
/// </summary>
[TestClass]
public sealed class LicenceTests
{
    // The Apache License 2.0 as https://www.apache.org/licenses/LICENSE-2.0.txt serves it.
    private const string ApacheSha256 = "cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30";

    private static readonly string[] Packages =
    [
        "Fuju", "Fuju.Fluent", "Fuju.Apple", "Fuju.Windows", "Fuju.Linux", "Fuju.Android", "Fuju.iOS",
        "Fuju.Web", "Fuju.Testing", "Fuju.Icons.Fluent", "Fuju.Sdk", "Fuju.Templates", "Fuju.Native",
    ];

    private static string Root(string path) => Path.Combine(MSBuild.Root, path);

    private static string Normalise(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimStart('﻿');

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [TestMethod]
    public void TheLicenceIsTheApacheLicenseAsPublished()
    {
        Assert.AreEqual(ApacheSha256, Sha256(Normalise(File.ReadAllText(Root("LICENSE")))));
        Assert.AreEqual("Fuju\nCopyright 2026 Tryanks\n", Normalise(File.ReadAllText(Root("NOTICE"))));
    }

    [TestMethod]
    public void TheThirdPartyNoticesAreCurrent()
    {
        const string Regenerate = " Run: dotnet run --file tools/licenses/ThirdPartyNotices.cs (from the repository root).";
        string text = Normalise(File.ReadAllText(Root("THIRD-PARTY-NOTICES")));
        int inputs = text.LastIndexOf("\n\n" + new string('=', 100) + "\nInputs (", StringComparison.Ordinal);
        Assert.IsTrue(inputs > 0, "THIRD-PARTY-NOTICES has no inputs list." + Regenerate);

        var listed = new HashSet<string>(StringComparer.Ordinal);
        string? bodyHash = null;
        foreach (string line in text[inputs..].Split('\n'))
        {
            if (line.Length < 66 || line[64] != ' ')
                continue;
            string hash = line[..64], path = line[66..];
            if (path == "(this file above the inputs)")
            {
                bodyHash = hash;
                continue;
            }

            listed.Add(path);
            Assert.IsTrue(File.Exists(Root(path)), path + " is gone." + Regenerate);
            Assert.AreEqual(hash, Sha256(Normalise(File.ReadAllText(Root(path)))), path + " has changed since THIRD-PARTY-NOTICES was generated." + Regenerate);
        }

        Assert.AreEqual(bodyHash, Sha256(text[..inputs]), "THIRD-PARTY-NOTICES was edited by hand." + Regenerate);
        CollectionAssert.IsSubsetOf(new[] { "native/Cargo.lock", "tools/licenses/ThirdPartyNotices.cs" }, listed.ToArray());
        foreach (string component in Directory.GetFiles(Root("tools/licenses/components"), "*.txt"))
        {
            string relative = "tools/licenses/components/" + Path.GetFileName(component);
            Assert.IsTrue(listed.Contains(relative), relative + " is not in THIRD-PARTY-NOTICES yet." + Regenerate);
        }
    }

    [TestMethod]
    public void TheGeneratorRejectsLicencesOutsideTheAllowList()
    {
        // The generator's own checks of its expression rules: copyleft and unknown licences fail, choices pick an allowed one.
        var start = new ProcessStartInfo("dotnet", "run --file tools/licenses/ThirdPartyNotices.cs -- --self-test")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = MSBuild.Root,
        };
        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        start.Environment["DOTNET_NOLOGO"] = "1";
        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode, output);
        StringAssert.Contains(output, "SELF-TEST PASS");
    }

    [TestMethod]
    public void EveryPackageCarriesTheLicenceTheNoticesAndAReadme()
    {
        Parallel.ForEach(Packages, package =>
        {
            string project = Root($"src/{package}/{package}.csproj");
            var properties = package == "Fuju.Native" ? new Dictionary<string, string> { ["FujuNativeRid"] = "osx-arm64" } : null;
            Evaluation evaluation = MSBuild.Evaluate(project, properties,
                ["IsPackable", "PackageLicenseExpression", "PackageLicenseFile", "PackageReadmeFile", "Copyright"], ["None"]);
            if (package == "Fuju.Native" && evaluation.Property("IsPackable") != "true")
                return; // native/out has no library for osx-arm64 here; the e2e checks the packed native packages.
            Assert.AreEqual("Apache-2.0", evaluation.Property("PackageLicenseExpression"), package);
            Assert.AreEqual("", evaluation.Property("PackageLicenseFile"), package);
            Assert.AreEqual("README.md", evaluation.Property("PackageReadmeFile"), package);
            Assert.AreEqual("Copyright 2026 Tryanks", evaluation.Property("Copyright"), package);

            List<string> packed = evaluation.Items("None", "Pack").FindAll(i => i.EndsWith("|true", StringComparison.Ordinal));
            foreach (string file in new[] { "LICENSE", "NOTICE", "THIRD-PARTY-NOTICES", "README.md" })
            {
                Assert.IsTrue(packed.Exists(i => Path.GetFileName(i[..i.IndexOf('|', StringComparison.Ordinal)]) == file), package + " packs no " + file);
            }
        });

        // The readme of each package is written from one source.
        string readme = File.ReadAllText(Root("src/Fuju.PackageReadme.md"));
        StringAssert.Contains(readme, "{PackageId}");
        StringAssert.Contains(readme, "{Description}");
    }

    [TestMethod]
    public void AnApplicationGetsNoLicenceFromTheFramework()
    {
        // The template creates the user's application: nothing of Fuju's licence in its files...
        string content = Root("src/Fuju.Templates/content");
        foreach (string file in Directory.GetFiles(content, "*", SearchOption.AllDirectories))
        {
            string name = Path.GetFileName(file);
            Assert.IsFalse(name.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase) || name.StartsWith("NOTICE", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("THIRD-PARTY", StringComparison.OrdinalIgnoreCase), file);
            if (name.EndsWith(".png", StringComparison.Ordinal))
                continue;
            string text = File.ReadAllText(file);
            Assert.IsFalse(text.Contains("Apache", StringComparison.OrdinalIgnoreCase) || text.Contains("PackageLicense", StringComparison.Ordinal)
                || text.Contains("Copyright", StringComparison.Ordinal), file);
        }

        // ...and nothing from Fuju.Sdk, which every application imports.
        string project = Path.Combine(MSBuild.UniqueDirectory("LicenceApp"), "LicenceApp.csproj");
        File.WriteAllText(project, new XDocument(new XElement("Project",
            new XElement("Import", new XAttribute("Project", Root("src/Fuju.Sdk/Sdk/Sdk.props"))),
            new XElement("PropertyGroup", new XElement("FujuVersion", "9.9.9")),
            new XElement("Import", new XAttribute("Project", Root("src/Fuju.Sdk/Sdk/Sdk.targets"))))).ToString());
        Evaluation app = MSBuild.Evaluate(project, new Dictionary<string, string> { ["RuntimeIdentifier"] = "osx-arm64" },
            ["PackageLicenseExpression", "PackageLicenseFile", "Copyright", "PackageReadmeFile"]);
        Assert.AreEqual("", app.Property("PackageLicenseExpression"));
        Assert.AreEqual("", app.Property("PackageLicenseFile"));
        Assert.AreEqual("", app.Property("Copyright"));
        Assert.AreEqual("", app.Property("PackageReadmeFile"));
    }
}
