using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Fuju.Build;

namespace Fuju.Packaging.Tests;

/// <summary>
/// What a component declares for the systems (Fuju.Platform's declaration attributes), read by the core's build file
/// (Fuju.Declarations.targets) from the assemblies an application references, by project and by package alike, and
/// written where each system reads it.
/// </summary>
[TestClass]
public sealed class DeclarationTests
{
    private static string Src(string path) => Path.Combine(MSBuild.Root, "src", path);

    // A stand-in component: the attributes by their names, as the core's build file reads them, without Fuju itself.
    private const string ComponentSource = """
        [assembly: Fuju.Platform.AppleUsageDescription("NSCameraUsageDescription")]
        [assembly: Fuju.Platform.MacEntitlement("com.apple.security.device.camera")]
        [assembly: Fuju.Platform.AppleFramework("CoreMedia")]
        [assembly: Fuju.Platform.FlatpakPermission("--device=all")]
        namespace Fuju.Platform
        {
            [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)] public sealed class AppleUsageDescriptionAttribute(string key) : System.Attribute { public string Key => key; }
            [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)] public sealed class MacEntitlementAttribute(string key) : System.Attribute { public string Key => key; }
            [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)] public sealed class AppleFrameworkAttribute(string name) : System.Attribute { public string Name => name; }
            [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)] public sealed class FlatpakPermissionAttribute(string argument) : System.Attribute { public string Argument => argument; }
        }
        namespace Camera { public static class Lens { public static int Count => 1; } }
        """;

    private static readonly Lazy<(string Project, string Feed)> s_component = new(WriteComponent);

    private static (string, string) WriteComponent()
    {
        string directory = MSBuild.UniqueDirectory("Camera");
        string project = Path.Combine(directory, "Camera.csproj");
        File.WriteAllText(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework>"
            + "<PackageId>Stand.In.Camera</PackageId><Version>1.1.0</Version><FujuNativeEnabled>false</FujuNativeEnabled></PropertyGroup>"
            + "<ItemGroup><FujuWebScriptLibrary Include=\"js/stand_in_camera.lib.js\" /></ItemGroup>"
            + "<Import Project=\"" + Src("Fuju/build/Fuju.targets") + "\" /></Project>");
        File.WriteAllText(Path.Combine(directory, "Camera.cs"), ComponentSource);
        Directory.CreateDirectory(Path.Combine(directory, "js"));
        File.WriteAllText(Path.Combine(directory, "js", "stand_in_camera.lib.js"), "mergeInto(LibraryManager.library, {});");
        string feed = Path.Combine(directory, "feed");
        Run("pack \"" + project + "\" -o \"" + feed + "\" -nologo", directory);
        return (project, feed);
    }

    private static void Run(string arguments, string directory)
    {
        var start = new ProcessStartInfo("dotnet", arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = directory };
        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("dotnet " + arguments + " failed:\n" + output);
    }

    /// <summary>An application outside the repository that references the component and imports the core's build file and others.</summary>
    private static string App(string name, string reference, string items, params string[] imports)
    {
        string directory = MSBuild.UniqueDirectory(name);
        string path = Path.Combine(directory, name + ".csproj");
        string text = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType>"
            + "<FujuNativeEnabled>false</FujuNativeEnabled><UseAppHost>false</UseAppHost>"
            + "<RestoreAdditionalProjectSources>" + s_component.Value.Feed + "</RestoreAdditionalProjectSources>"
            + "<RestorePackagesPath>$(MSBuildProjectDirectory)/obj/packages</RestorePackagesPath></PropertyGroup>"
            + "<ItemGroup>" + reference + items + "</ItemGroup>"
            + "<Import Project=\"" + Src("Fuju/build/Fuju.targets") + "\" />";
        foreach (string import in imports)
            text += "<Import Project=\"" + Src(import) + "\" />";
        File.WriteAllText(path, text + "</Project>");
        File.WriteAllText(Path.Combine(directory, "Program.cs"), "System.Console.WriteLine(Camera.Lens.Count);");
        return path;
    }

    private static string ByProject => "<ProjectReference Include=\"" + s_component.Value.Project + "\" />";

    private const string ByPackage = "<PackageReference Include=\"Stand.In.Camera\" Version=\"1.1.0\" />";

    [TestMethod]
    public void AComponentsDeclarationsAndScriptsReachTheApplicationByProjectAndByPackage()
    {
        string[] expected = ["NSCameraUsageDescription|AppleUsageDescription", "com.apple.security.device.camera|MacEntitlement", "CoreMedia|AppleFramework", "--device=all|FlatpakPermission"];
        // Only this test builds the component by project reference. Other consumers read its package in their own directories.
        foreach (string reference in new[] { ByProject, ByPackage })
        {
            Evaluation app = MSBuild.Evaluate(App("Scripted", reference, "", "Fuju.Web/build/Fuju.Web.targets"), null, [],
                ["FujuDeclaration", "_FujuWebScriptLibraryFile"], "_FujuWebFindScriptLibraries", restore: true);
            CollectionAssert.AreEquivalent(expected, app.Items("FujuDeclaration", "Kind"), reference);
            CollectionAssert.AreEqual(new[] { "Camera", "Camera", "Camera", "Camera" }, app.Items("FujuDeclaration", "Source").Select(item => item.Split('|')[1]).ToArray());

            string library = app.Items("_FujuWebScriptLibraryFile", "Module").Single();
            StringAssert.EndsWith(library, "stand_in_camera.lib.js|stand_in_camera", reference);
            Assert.IsTrue(File.Exists(library.Split('|')[0]), library);
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("<None Include=\"js/scripted.lib.js\" Pack=\"true\" PackagePath=\"fuju/web\" Condition=\"'$(TargetFramework)' == ''\" />")]
    public void AComponentOfSeveralTargetFrameworksPacksItsScriptOnce(string own)
    {
        // As NuGet imports the Fuju package: buildTransitive/ in the build of a target framework, buildMultiTargeting/
        // in the build that packs them.
        string directory = MSBuild.UniqueDirectory("Several");
        string project = Path.Combine(directory, "Scripted.csproj");
        File.WriteAllText(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFrameworks>net11.0;netstandard2.0</TargetFrameworks>"
            + "<Version>1.0.0</Version><TreatWarningsAsErrors>true</TreatWarningsAsErrors><FujuNativeEnabled>false</FujuNativeEnabled></PropertyGroup>"
            + "<ItemGroup><FujuWebScriptLibrary Include=\"js/scripted.lib.js\" />" + own + "</ItemGroup>"
            + "<Import Project=\"" + Src("Fuju/build/Fuju.targets") + "\" Condition=\"'$(TargetFramework)' != ''\" />"
            + "<Import Project=\"" + Src("Fuju/build/Fuju.ComponentPack.targets") + "\" Condition=\"'$(TargetFramework)' == ''\" /></Project>");
        File.WriteAllText(Path.Combine(directory, "Scripted.cs"), "public static class Scripted { }");
        Directory.CreateDirectory(Path.Combine(directory, "js"));
        File.WriteAllText(Path.Combine(directory, "js", "scripted.lib.js"), "addToLibrary({});");
        Run("pack \"" + project + "\" -o \"" + directory + "\" -nologo", directory);

        using ZipArchive package = ZipFile.OpenRead(Path.Combine(directory, "Scripted.1.0.0.nupkg"));
        CollectionAssert.AreEqual(new[] { "fuju/web/scripted.lib.js" },
            package.Entries.Select(entry => entry.FullName).Where(name => name.EndsWith(".js", StringComparison.Ordinal)).ToArray());
    }

    [TestMethod]
    public void TheFujuPackageHasThePackingFileForBothKindsOfBuild()
    {
        List<string> files = MSBuild.Evaluate(Src("Fuju/Fuju.csproj"), null, [], ["None"]).Items("None", "PackagePath");
        string[] paths = [.. files.Where(file => file.Contains("Fuju.ComponentPack.targets|", StringComparison.Ordinal)).Select(file => file.Split('|')[1]).Where(path => path.Length > 0)];
        CollectionAssert.AreEquivalent(new[] { "buildTransitive/", "buildMultiTargeting/Fuju.targets" }, paths);
    }

    [TestMethod]
    public void TheFlatpakManifestIncludesTheComponentsPermission()
    {
        string linux = App("Flat", ByPackage, "", "Fuju.Linux/build/Fuju.Linux.targets");
        string package = Path.Combine(Path.GetDirectoryName(linux)!, "package") + "/";
        Directory.CreateDirectory(package);
        File.WriteAllText(Path.Combine(package, "Flat-1.0.0-linux-arm64.tar.gz"), "tarball");
        MSBuild.Evaluate(linux, new Dictionary<string, string> { ["FujuPackageDir"] = package, ["FujuApplicationId"] = "org.example.Flat", ["RuntimeIdentifier"] = "linux-arm64", ["Version"] = "1.0.0" },
            ["MSBuildProjectName"], target: "ResolveAssemblyReferences;FujuLinuxFlatpakManifest", restore: true);
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(package, "org.example.Flat.json")));
        CollectionAssert.Contains(manifest.RootElement.GetProperty("finish-args").EnumerateArray().Select(a => a.GetString()).ToArray(), "--device=all");
    }

    [TestMethod]
    public void ADeclaredUsageDescriptionNeedsTheApplicationsTextAndTheApplicationsEntitlementsWin()
    {
        const string Packaging = "Fuju.Apple/build/Fuju.Apple.Packaging.targets";
        var failure = Assert.ThrowsExactly<InvalidOperationException>(() =>
            MSBuild.Evaluate(App("Silent", ByPackage, "", Packaging), null, ["MSBuildProjectName"], target: "ResolveAssemblyReferences;_FujuMacDeclarations", restore: true));
        StringAssert.Contains(failure.Message, "Camera uses what the system asks the user about");
        StringAssert.Contains(failure.Message, "<FujuUsageDescription Include=\"NSCameraUsageDescription\"");

        string own = Path.Combine(MSBuild.UniqueDirectory("Entitlements"), "own.entitlements");
        File.WriteAllText(own, UsageDescriptions.Plist("\n\t<key>com.apple.security.device.camera</key>\n\t<false/>\n\t<key>com.apple.security.network.client</key>\n\t<true/>"));
        string told = App("Told", ByPackage, "<FujuUsageDescription Include=\"NSCameraUsageDescription\" Text=\"Scans notes &amp; receipts.\" />"
            + "<FujuUsageDescription Include=\"NSMicrophoneUsageDescription\" Text=\"Records notes.\" />", Packaging);
        Evaluation app = MSBuild.Evaluate(told, new Dictionary<string, string> { ["FujuCodesignEntitlements"] = own },
            ["_FujuPlistUsage", "_FujuMacEntitlements"], target: "ResolveAssemblyReferences;_FujuMacDeclarations", restore: true);
        StringAssert.StartsWith(app.Property("_FujuPlistUsage"), "\n\t<key>NSCameraUsageDescription</key>\n\t<string>Scans notes &amp; receipts.</string>");

        // The application turned the camera off itself: its value stays, and nothing is added twice. A use the
        // application describes itself (the microphone) brings the hardened runtime's entitlement for it.
        string merged = File.ReadAllText(Path.Combine(Path.GetDirectoryName(told)!, app.Property("_FujuMacEntitlements")));
        List<XElement> entries = [.. XDocument.Parse(merged).Root!.Element("dict")!.Elements()];
        CollectionAssert.AreEqual(new[] { "key", "false", "key", "true", "key", "true" }, entries.Select(e => e.Name.LocalName).ToArray());
        Assert.AreEqual("com.apple.security.device.audio-input", entries[4].Value);
        // As codesign reads it: no empty internal subset after the DOCTYPE, and <true/> without a space.
        Assert.IsFalse(merged.Contains("[]") || merged.Contains("<true />"), merged);

        // A key the application's own Info.plist entries already have is left to them.
        Assert.AreEqual("", UsageDescriptions.Entries([new("NSCameraUsageDescription", "Scans.")], "<key>NSCameraUsageDescription</key><string>Own.</string>"));
        Assert.AreEqual(0, UsageDescriptions.Problems([new("NSCameraUsageDescription", "Camera")], [], "<key>NSCameraUsageDescription</key>").Count);
    }
}
