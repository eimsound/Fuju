using System.Collections.Concurrent;
using System.Text.Json;
using System.Xml.Linq;

namespace Fuju.Packaging.Tests;

[TestClass]
public sealed class PackagingTests
{
    private static string Src(string path) => Path.Combine(MSBuild.Root, "src", path);

    private static string WriteScratchProject(string name, string body)
    {
        string path = Path.Combine(MSBuild.UniqueDirectory(name), name + ".csproj");
        File.WriteAllText(path, body);
        return path;
    }

    [TestMethod]
    [DataRow("win-x64", "", "windows")]
    [DataRow("win-arm64", "", "windows")]
    [DataRow("osx-arm64", "", "macos")]
    [DataRow("linux-x64", "", "linux")]
    [DataRow("linux-bionic-arm64", "", "android")]
    [DataRow("android-arm64", "", "android")]
    [DataRow("android-x64", "", "android")]
    [DataRow("ios-arm64", "", "ios")]
    [DataRow("iossimulator-arm64", "", "ios")]
    [DataRow("browser-wasm", "", "browser")]
    [DataRow("osx-arm64", "windows", "windows")]
    public void ThePlatformFollowsTheEntryPointGeneratorsRule(string rid, string fujuPlatform, string expected)
    {
        string project = WriteScratchProject("Selection", "<Project><Import Project=\"" + Src("Fuju.Sdk/Sdk/Fuju.Platform.Selection.targets") + "\" /><Target Name=\"Build\" /></Project>");
        var properties = new Dictionary<string, string> { ["RuntimeIdentifier"] = rid };
        if (fujuPlatform.Length > 0)
            properties["FujuPlatform"] = fujuPlatform;
        Assert.AreEqual(expected, MSBuild.Evaluate(project, properties, ["_FujuAppPlatform"]).Property("_FujuAppPlatform"));
    }

    [TestMethod]
    public void WithoutARuntimeIdentifierThePlatformIsTheBuildMachines()
    {
        string project = WriteScratchProject("Selection", "<Project><Import Project=\"" + Src("Fuju.Sdk/Sdk/Fuju.Platform.Selection.targets") + "\" /><Target Name=\"Build\" /></Project>");
        string expected = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";
        Assert.AreEqual(expected, MSBuild.Evaluate(project, null, ["_FujuAppPlatform"]).Property("_FujuAppPlatform"));
    }

    [TestMethod]
    [DataRow("win-x64", "Fuju.Windows")]
    [DataRow("osx-arm64", "Fuju.Apple")]
    [DataRow("linux-arm64", "Fuju.Linux")]
    [DataRow("linux-x64", "Fuju.Linux")]
    public void TheSdkReferencesTheCoreFluentAndExactlyOnePlatformPackage(string rid, string platformPackage)
    {
        string project = WriteScratchProject("SdkApp", "<Project>\n  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.props") + "\" />\n"
            + "  <PropertyGroup><FujuVersion>9.9.9</FujuVersion></PropertyGroup>\n"
            + "  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.targets") + "\" />\n</Project>");
        Evaluation app = MSBuild.Evaluate(project, new Dictionary<string, string> { ["RuntimeIdentifier"] = rid },
            ["OutputType", "PublishAot", "InvariantGlobalization", "TargetFramework"], ["PackageReference"]);

        List<string> references = app.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal));
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", platformPackage + "|9.9.9", "Fuju.Native." + rid + "|9.9.9" }, references);
        Assert.AreEqual("WinExe", app.Property("OutputType"));
        Assert.AreEqual("true", app.Property("PublishAot"));
        Assert.AreEqual("true", app.Property("InvariantGlobalization"));
        Assert.AreEqual("net11.0", app.Property("TargetFramework"));
    }

    [TestMethod]
    public void WithoutFluentTheSdkReferencesNoDesign()
    {
        string project = WriteScratchProject("SdkPlainApp", "<Project>\n  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.props") + "\" />\n"
            + "  <PropertyGroup><FujuVersion>9.9.9</FujuVersion><FujuFluent>false</FujuFluent></PropertyGroup>\n"
            + "  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.targets") + "\" />\n</Project>");
        Evaluation app = MSBuild.Evaluate(project, new Dictionary<string, string> { ["RuntimeIdentifier"] = "osx-arm64" }, [], ["PackageReference"]);
        List<string> references = app.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal));
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Apple|9.9.9", "Fuju.Native.osx-arm64|9.9.9" }, references);
    }

    [TestMethod]
    public void TheSdkConfiguresMobileTargets()
    {
        string body = "<Project>\n  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.props") + "\" />\n"
            + "  <PropertyGroup><TargetFramework>{0}</TargetFramework><FujuVersion>9.9.9</FujuVersion></PropertyGroup>\n"
            + "  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.targets") + "\" />\n</Project>";
        string androidProject = WriteScratchProject("SdkAndroid", body.Replace("{0}", "net11.0-android", StringComparison.Ordinal));
        string iosProject = WriteScratchProject("SdkIos", body.Replace("{0}", "net11.0-ios", StringComparison.Ordinal));

        Evaluation androidArm64 = MSBuild.Evaluate(androidProject, new Dictionary<string, string> { ["RuntimeIdentifier"] = "android-arm64" },
            ["OutputType", "AndroidApplication", "SupportedOSPlatformVersion", "PublishAot"], ["PackageReference"]);
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", "Fuju.Android|9.9.9", "Fuju.Native.android-arm64|9.9.9" },
            androidArm64.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)));
        Assert.AreNotEqual("WinExe", androidArm64.Property("OutputType"));
        Assert.IsTrue(
            androidArm64.Property("AndroidApplication") == "true" || androidArm64.Property("OutputType") == "Exe",
            $"Expected AndroidApplication=true or OutputType=Exe, got AndroidApplication='{androidArm64.Property("AndroidApplication")}', OutputType='{androidArm64.Property("OutputType")}'.");
        Assert.AreEqual("30.0", androidArm64.Property("SupportedOSPlatformVersion"));
        Assert.AreEqual("false", androidArm64.Property("PublishAot"));

        Evaluation androidRelease = MSBuild.Evaluate(androidProject, new Dictionary<string, string> { ["RuntimeIdentifier"] = "android-arm64", ["Configuration"] = "Release" },
            ["PublishAot"]);
        Assert.AreEqual("true", androidRelease.Property("PublishAot"));

        Evaluation androidX64 = MSBuild.Evaluate(androidProject, new Dictionary<string, string> { ["RuntimeIdentifier"] = "android-x64" },
            ["OutputType"], ["PackageReference"]);
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", "Fuju.Android|9.9.9", "Fuju.Native.android-x64|9.9.9" },
            androidX64.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)));

        Evaluation androidMulti = MSBuild.Evaluate(androidProject, null, ["OutputType"], ["PackageReference"]);
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", "Fuju.Android|9.9.9", "Fuju.Native.android-arm64|9.9.9", "Fuju.Native.android-x64|9.9.9" },
            androidMulti.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)));

        foreach (string iosRid in new[] { "ios-arm64", "iossimulator-arm64" })
        {
            Evaluation ios = MSBuild.Evaluate(iosProject, new Dictionary<string, string> { ["RuntimeIdentifier"] = iosRid },
                ["OutputType", "SupportedOSPlatformVersion", "PublishAot"], ["PackageReference"]);
            CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", "Fuju.iOS|9.9.9", "Fuju.Native." + iosRid + "|9.9.9" },
                ios.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)), iosRid);
            Assert.AreEqual("Exe", ios.Property("OutputType"), iosRid);
            Assert.AreEqual("27.0", ios.Property("SupportedOSPlatformVersion"), iosRid);
            Assert.AreEqual("false", ios.Property("PublishAot"), iosRid + ": the iOS workload has Native AOT in Release only");

            Evaluation iosRelease = MSBuild.Evaluate(iosProject, new Dictionary<string, string> { ["RuntimeIdentifier"] = iosRid, ["Configuration"] = "Release" },
                ["PublishAot"]);
            Assert.AreEqual("true", iosRelease.Property("PublishAot"), iosRid);
        }
    }

    [TestMethod]
    public void TheSdkConfiguresWebTarget()
    {
        string project = WriteScratchProject("SdkWeb", "<Project>\n  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.props") + "\" />\n"
            + "  <PropertyGroup><FujuVersion>9.9.9</FujuVersion></PropertyGroup>\n"
            + "  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.targets") + "\" />\n</Project>");

        Evaluation web = MSBuild.Evaluate(project, new Dictionary<string, string> { ["RuntimeIdentifier"] = "browser-wasm" },
            ["UsingMicrosoftNETSdkWebAssembly", "OutputType", "PublishAot", "InvariantGlobalization", "TargetFramework"], ["PackageReference"]);
        Assert.AreEqual("true", web.Property("UsingMicrosoftNETSdkWebAssembly"));
        Assert.AreEqual("Exe", web.Property("OutputType"));
        Assert.AreEqual("false", web.Property("PublishAot"));
        Assert.AreEqual("true", web.Property("InvariantGlobalization"));
        Assert.AreEqual("net11.0", web.Property("TargetFramework"));
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", "Fuju.Web|9.9.9", "Fuju.Native.browser-wasm|9.9.9" },
            web.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void OnlyTheFrameworksPackagesArePackable()
    {
        var candidates = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string solution in new[] { "Fuju.slnx", "Fuju.Windows.slnx", "Fuju.Linux.slnx", "Fuju.Android.slnx", "Fuju.iOS.slnx" })
        {
            foreach (XElement project in XDocument.Load(Path.Combine(MSBuild.Root, solution)).Descendants("Project"))
            {
                string relative = project.Attribute("Path")!.Value;
                if (!relative.StartsWith("src/", StringComparison.Ordinal))
                    continue;
                string path = Path.Combine(MSBuild.Root, relative);
                candidates.TryAdd(Path.GetFileNameWithoutExtension(path), path);
            }
        }

        var packable = new ConcurrentBag<string>();
        Parallel.ForEach(candidates, candidate =>
        {
            if (MSBuild.Evaluate(candidate.Value, null, ["IsPackable"]).Property("IsPackable") == "true")
                packable.Add(candidate.Key);
        });

        var list = packable.ToList();
        // Fuju.Native is packable only where native/out holds the library for the build machine.
        list.Remove("Fuju.Native");
        CollectionAssert.AreEquivalent(new[] { "Fuju", "Fuju.Fluent", "Fuju.Apple", "Fuju.Windows", "Fuju.Linux", "Fuju.Android", "Fuju.iOS", "Fuju.Web", "Fuju.Testing", "Fuju.Icons.Fluent", "Fuju.Sdk", "Fuju.Templates" }, list);
    }

    [TestMethod]
    public void SamplesAndTestsAreNotPackable()
    {
        Parallel.Invoke(
            () => Assert.AreEqual("false", MSBuild.Evaluate(Path.Combine(MSBuild.Root, "tests/Fuju.Tests/Fuju.Tests.csproj"), null, ["IsPackable"]).Property("IsPackable")),
            () => Assert.AreEqual("false", MSBuild.Evaluate(MSBuild.RepositoryApp, null, ["IsPackable"]).Property("IsPackable")));
    }

    [TestMethod]
    public void TheFrameworkHasOneVersionAndApplicationsKeepTheirOwn()
    {
        Evaluation core = MSBuild.Evaluate(Src("Fuju/Fuju.csproj"), null, ["Version", "PackageVersion"]);
        StringAssert.StartsWith(core.Property("Version"), "0.1.0");
        Assert.AreEqual(core.Property("Version"), MSBuild.Evaluate(Src("Fuju.Testing/Fuju.Testing.csproj"), null, ["Version"]).Property("Version"));
        Assert.AreEqual("1.0.0", MSBuild.Evaluate(MSBuild.RepositoryApp, null, ["Version"]).Property("Version"));
        Assert.AreEqual("0.2.0", MSBuild.Evaluate(Src("Fuju/Fuju.csproj"), new Dictionary<string, string> { ["FujuRelease"] = "true", ["FujuVersionPrefix"] = "0.2.0" }, ["Version"]).Property("Version"));
    }

    [TestMethod]
    [DataRow("osx-arm64")]
    [DataRow("win-x64")]
    [DataRow("linux-x64")]
    [DataRow("browser-wasm")]
    public void LocalTimeIsTheSystemsByDefault(string rid)
    {
        // System.TimeZoneInfo.Invariant (InvariantTimezone) makes TimeZoneInfo.Local UTC, so DateTime.Now would differ
        // from the system's clock wherever the user is not in UTC. No build file of Fuju's may turn it on for an application.
        var properties = new Dictionary<string, string> { ["RuntimeIdentifier"] = rid, ["FujuVersion"] = "9.9.9" };
        string sdkApp = WriteScratchProject("LocalTime", "<Project>\n  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.props") + "\" />\n"
            + "  <Import Project=\"" + Src("Fuju.Sdk/Sdk/Sdk.targets") + "\" />\n"
            + (rid == "browser-wasm" ? "  <Import Project=\"" + Src("Fuju.Web/build/Fuju.Web.targets") + "\" />\n" : "")
            + "</Project>");
        string[] projects = [sdkApp, MSBuild.RepositoryApp, Path.Combine(MSBuild.Root, "samples/Gallery/Gallery/Gallery.csproj")];
        foreach (string project in rid == "browser-wasm" ? [sdkApp] : projects)
        {
            Evaluation app = MSBuild.Evaluate(project, properties, ["InvariantTimezone", "MSBuildProjectName"], ["RuntimeHostConfigurationOption"]);
            Assert.AreNotEqual("true", app.Property("InvariantTimezone"), project);
            CollectionAssert.DoesNotContain(app.Items("RuntimeHostConfigurationOption", "Value"), "System.TimeZoneInfo.Invariant|true", project);
        }

        XDocument template = XDocument.Load(Src("Fuju.Templates/content/fuju/FujuApp/FujuApp.csproj"));
        Assert.IsFalse(template.Descendants("InvariantTimezone").Any(), "The template leaves local time as the system has it.");
    }

    [TestMethod]
    public void TheDeclaredNameIsTheWindowsFileDescription()
    {
        var windows = new Dictionary<string, string> { ["RuntimeIdentifier"] = "win-x64" };
        string gallery = Path.Combine(MSBuild.Root, "samples/Gallery/Gallery/Gallery.csproj");

        // The Gallery imports the platform's build files before Microsoft.NET.Sdk's targets.
        Evaluation app = MSBuild.Evaluate(gallery, windows, ["AssemblyTitle", "Product"]);
        Assert.AreEqual("Fuju Gallery", app.Property("AssemblyTitle"));
        Assert.AreEqual("Fuju Gallery", app.Property("Product"));

        // A package's build files come after them, when the SDK has defaulted both to the assembly name.
        string after = "<Project>\n  <Import Project=\"Sdk.props\" Sdk=\"Microsoft.NET.Sdk\" />\n"
            + "  <PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>WinExe</OutputType><AssemblyName>Notes</AssemblyName>{0}</PropertyGroup>\n"
            + "  <Import Project=\"Sdk.targets\" Sdk=\"Microsoft.NET.Sdk\" />\n"
            + "  <Import Project=\"" + Src("Fuju.Windows/build/Fuju.Windows.Packaging.targets") + "\" />\n</Project>";
        app = MSBuild.Evaluate(WriteScratchProject("Notes", after.Replace("{0}", "<FujuAppName>Notes &amp; Lists</FujuAppName>", StringComparison.Ordinal)), null, ["AssemblyTitle", "Product"]);
        Assert.AreEqual("Notes & Lists", app.Property("AssemblyTitle"));
        Assert.AreEqual("Notes & Lists", app.Property("Product"));
        app = MSBuild.Evaluate(WriteScratchProject("Notes", after.Replace("{0}", "<FujuAppName>Notes &amp; Lists</FujuAppName><AssemblyTitle>Own title</AssemblyTitle>", StringComparison.Ordinal)), null, ["AssemblyTitle", "Product"]);
        Assert.AreEqual("Own title", app.Property("AssemblyTitle"), "the project's own title stays");

        // Without FujuAppName: the assembly name, as before.
        Assert.AreEqual("App", MSBuild.Evaluate(MSBuild.RepositoryApp, windows, ["AssemblyTitle", "Product"]).Property("AssemblyTitle"));
    }

    [TestMethod]
    public void TheDeclaredNameIsTheMacApplicationMenus()
    {
        var mac = new Dictionary<string, string> { ["RuntimeIdentifier"] = "osx-arm64" };
        string gallery = Path.Combine(MSBuild.Root, "samples/Gallery/Gallery/Gallery.csproj");
        string plain = MSBuild.RepositoryApp;
        CollectionAssert.Contains(MSBuild.Evaluate(gallery, mac, ["FujuAppName", "MSBuildProjectName"], ["RuntimeHostConfigurationOption"]).Items("RuntimeHostConfigurationOption", "Value"),
            "Fuju.Apple.AppName|Fuju Gallery");
        Assert.IsFalse(MSBuild.Evaluate(plain, mac, ["FujuAppName", "MSBuildProjectName"], ["RuntimeHostConfigurationOption"]).Items("RuntimeHostConfigurationOption")
            .Exists(item => item.StartsWith("Fuju.Apple.AppName", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void WindowsGetsTheIdentifierTheApplicationDeclaresForTheOtherSystems()
    {
        var windows = new Dictionary<string, string> { ["RuntimeIdentifier"] = "win-x64" };
        string gallery = Path.Combine(MSBuild.Root, "samples/Gallery/Gallery/Gallery.csproj");
        string plain = MSBuild.RepositoryApp;
        string[] names = ["FujuBundleIdentifier", "MSBuildProjectName"];

        CollectionAssert.Contains(MSBuild.Evaluate(gallery, windows, names, ["RuntimeHostConfigurationOption"]).Items("RuntimeHostConfigurationOption", "Value"),
            "Fuju.Windows.ApplicationId|dev.fuju.gallery", "FujuBundleIdentifier");
        var linuxId = new Dictionary<string, string>(windows) { ["FujuApplicationId"] = "org.example.Gallery" };
        CollectionAssert.Contains(MSBuild.Evaluate(gallery, linuxId, names, ["RuntimeHostConfigurationOption"]).Items("RuntimeHostConfigurationOption", "Value"),
            "Fuju.Windows.ApplicationId|org.example.Gallery", "FujuApplicationId first, as on Linux");
        Assert.IsFalse(MSBuild.Evaluate(plain, windows, names, ["RuntimeHostConfigurationOption"]).Items("RuntimeHostConfigurationOption")
            .Exists(item => item.StartsWith("Fuju.Windows.ApplicationId", StringComparison.Ordinal)), "none declared: the program uses its own name");
    }

    [TestMethod]
    public void PublishDefaultsAndTheTestingSwitchComeFromTheFrameworksBuildFiles()
    {
        Evaluation app = MSBuild.Evaluate(MSBuild.RepositoryApp, new Dictionary<string, string> { ["RuntimeIdentifier"] = "osx-arm64" },
            ["OptimizationPreference", "FujuTesting"], ["RuntimeHostConfigurationOption"]);
        Assert.AreEqual("Speed", app.Property("OptimizationPreference"));
        CollectionAssert.Contains(app.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Background.TrackPending|false");

        // LINQ for speed in Release only: a Debug build's runtimeconfig.json stays as it was.
        Assert.AreEqual("false", MSBuild.Evaluate(MSBuild.RepositoryApp, new Dictionary<string, string> { ["Configuration"] = "Release" },
            ["UseSizeOptimizedLinq"]).Property("UseSizeOptimizedLinq"));
        Assert.AreNotEqual("false", MSBuild.Evaluate(MSBuild.RepositoryApp, null,
            ["UseSizeOptimizedLinq"]).Property("UseSizeOptimizedLinq"));

        // A publish without -r: the defaults are read after the SDK has inferred the target, so per-target settings apply.
        Evaluation publish = MSBuild.Evaluate(MSBuild.RepositoryApp, new Dictionary<string, string> { ["_IsPublishing"] = "true" },
            ["_FujuPublishRuntimeIdentifier", "RuntimeIdentifier"]);
        Assert.AreNotEqual("", publish.Property("_FujuPublishRuntimeIdentifier"));
        Assert.AreEqual(publish.Property("RuntimeIdentifier"), publish.Property("_FujuPublishRuntimeIdentifier"));

        Evaluation tests = MSBuild.Evaluate(Path.Combine(MSBuild.Root, "tests/Fuju.Testing.Tests/Fuju.Testing.Tests.csproj"), null,
            ["FujuTesting", "OptimizationPreference"], ["RuntimeHostConfigurationOption"]);
        Assert.AreEqual("true", tests.Property("FujuTesting"));
        CollectionAssert.Contains(tests.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Background.TrackPending|true");
    }

    [TestMethod]
    [DataRow("win-x64", "Release", "", "x86-64-v3")]
    [DataRow("linux-x64", "Release", "", "x86-64-v3")]
    [DataRow("win-x64", "Debug", "", "")]
    [DataRow("osx-arm64", "Release", "", "")]
    [DataRow("linux-arm64", "Release", "", "")]
    [DataRow("win-x64", "Release", "x86-64-v2", "x86-64-v2")]
    public void X64ReleasePublishesHaveTheAvx2BaselineUnlessTheApplicationSetsAnother(string rid, string configuration, string own, string expected)
    {
        // Set in a target (the runtime identifier may come from the project file), so read after running it.
        var properties = new Dictionary<string, string> { ["RuntimeIdentifier"] = rid, ["Configuration"] = configuration };
        if (own.Length > 0)
            properties["IlcInstructionSet"] = own;
        Evaluation app = MSBuild.Evaluate(MSBuild.RepositoryApp, properties, ["IlcInstructionSet"], target: "_FujuReleaseInstructionSet");
        Assert.AreEqual(expected, app.Property("IlcInstructionSet"));
    }

    [TestMethod]
    public void TheInstructionSetMessageShipsNextToTheReleaseSettings()
    {
        // Fuju.ReleaseOptimisation.props compiles the file from its own directory; the Fuju package ships build/ as buildTransitive/.
        Assert.IsTrue(File.Exists(Src("Fuju/build/release-instruction-set-message.c")));
        StringAssert.Contains(File.ReadAllText(Src("Fuju/build/Fuju.ReleaseOptimisation.props")), "$(MSBuildThisFileDirectory)release-instruction-set-message.c");
        StringAssert.Contains(File.ReadAllText(Src("Fuju/build/Fuju.Publish.targets")), "$(MSBuildThisFileDirectory)Fuju.ReleaseOptimisation.props");
    }

    [TestMethod]
    public void TheWindowsBuildFilesEmbedAManifestInExecutablesOnly()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>{0}</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.Windows/build/Fuju.Windows.Packaging.targets") + "\" /></Project>";
        Evaluation exe = MSBuild.Evaluate(WriteScratchProject("WinApp", body.Replace("{0}", "WinExe", StringComparison.Ordinal)), null, ["ApplicationManifest", "FujuPackageDependsOn"]);
        StringAssert.EndsWith(exe.Property("ApplicationManifest"), "fuju-windows.manifest");
        StringAssert.Contains(exe.Property("FujuPackageDependsOn"), "FujuPackageWindowsExe");
        Evaluation library = MSBuild.Evaluate(WriteScratchProject("WinLib", body.Replace("{0}", "Library", StringComparison.Ordinal)), null, ["ApplicationManifest", "OutputType"]);
        Assert.AreEqual("", library.Property("ApplicationManifest"));
    }

    [TestMethod]
    public void TheLinuxBuildFilesTakeTheNativeLibraryFromItsPackageOutsideTheRepository()
    {
        // A project outside the repository, as an application's is: there Fuju.Native.<rid> imports the native library's
        // build file, so Fuju.Linux's must not import it from a repository path.
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.Linux/build/Fuju.Linux.targets") + "\" /></Project>";
        Evaluation app = MSBuild.Evaluate(WriteScratchProject("LinuxApp", body), new Dictionary<string, string> { ["RuntimeIdentifier"] = "linux-arm64", ["PublishAot"] = "true" },
            ["_FujuNativeTargetsImported", "FujuPackageDependsOn", "LinkerFlavor"], ["DirectPInvoke"]);
        Assert.AreEqual("", app.Property("_FujuNativeTargetsImported"));
        StringAssert.Contains(app.Property("FujuPackageDependsOn"), "FujuPackageLinux");
        Assert.AreEqual("lld", app.Property("LinkerFlavor"));
        CollectionAssert.IsSubsetOf(new[] { "libc", "fuju_native" }, app.Items("DirectPInvoke"));

        // In the repository the same file imports it from native/build/.
        Evaluation tests = MSBuild.Evaluate(Path.Combine(MSBuild.Root, "tests/Fuju.Linux.Tests/Fuju.Linux.Tests.csproj"), new Dictionary<string, string> { ["RuntimeIdentifier"] = "linux-arm64" },
            ["_FujuNativeTargetsImported", "FujuPackageDependsOn"]);
        Assert.AreEqual("true", tests.Property("_FujuNativeTargetsImported"));
    }

    [TestMethod]
    public void TheAndroidBuildFilesTakeTheNativeLibraryFromItsPackageOutsideTheRepository()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0-android</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.Android/build/Fuju.Android.targets") + "\" /></Project>";
        Evaluation app = MSBuild.Evaluate(WriteScratchProject("AndroidApp", body), new Dictionary<string, string> { ["RuntimeIdentifier"] = "android-arm64", ["PublishAot"] = "true" },
            ["_FujuNativeTargetsImported"], ["DirectPInvoke"]);
        Assert.AreEqual("", app.Property("_FujuNativeTargetsImported"));
        CollectionAssert.IsSubsetOf(new[] { "fuju_native", "libc", "dl", "log" }, app.Items("DirectPInvoke"));
    }

    [TestMethod]
    public void TheAndroidBuildFilesMakeAPngFujuIconTheApplicationsIcon()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0-android</TargetFramework><OutputType>Exe</OutputType><FujuIcon>{0}</FujuIcon></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.Android/build/Fuju.Android.targets") + "\" /></Project>";
        Evaluation app = MSBuild.Evaluate(WriteScratchProject("AndroidIconApp", body.Replace("{0}", "Assets/icon.png", StringComparison.Ordinal)),
            new Dictionary<string, string> { ["RuntimeIdentifier"] = "android-arm64" }, [], ["AndroidResource", "AndroidManifestOverlay"]);
        CollectionAssert.Contains(app.Items("AndroidResource", "Link"), "Assets/icon.png|Resources/mipmap-xxxhdpi/fuju_icon.png");
        string overlay = app.Items("AndroidManifestOverlay").Single();
        StringAssert.Contains(File.ReadAllText(overlay), "android:icon=\"@mipmap/fuju_icon\"");

        // An icon in a format Android does not take is left to the project.
        Evaluation other = MSBuild.Evaluate(WriteScratchProject("AndroidIcoApp", body.Replace("{0}", "Assets/icon.ico", StringComparison.Ordinal)),
            new Dictionary<string, string> { ["RuntimeIdentifier"] = "android-arm64" }, [], ["AndroidManifestOverlay"]);
        Assert.IsEmpty(other.Items("AndroidManifestOverlay"));
    }

    [TestMethod]
    public void TheIosBuildFilesMakeAPngFujuIconTheAppIconUnlessTheProjectNamesOne()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0-ios</TargetFramework><OutputType>Exe</OutputType>{0}</PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.iOS/build/Fuju.iOS.targets") + "\" /></Project>";
        string AppIcon(string name, string properties) =>
            MSBuild.Evaluate(WriteScratchProject(name, body.Replace("{0}", properties, StringComparison.Ordinal)),
                new Dictionary<string, string> { ["RuntimeIdentifier"] = "iossimulator-arm64" }, ["AppIcon"]).Property("AppIcon");

        Assert.AreEqual("AppIcon", AppIcon("IosIconApp", "<FujuIcon>Assets/icon.png</FujuIcon>"));
        Assert.AreEqual("Mine", AppIcon("IosOwnIconApp", "<FujuIcon>Assets/icon.png</FujuIcon><AppIcon>Mine</AppIcon>"));
        Assert.AreEqual("", AppIcon("IosNoIconApp", ""));

        // Every Fuju application runs on iPad as well: a window lays out at any size.
        StringAssert.Contains(File.ReadAllText(Src("Fuju.iOS/build/Fuju.iOS.Scene.plist")), "<key>UIDeviceFamily</key>\n\t<array>\n\t\t<integer>1</integer>\n\t\t<integer>2</integer>");
    }

    [TestMethod]
    public void TheIosBuildFilesTakeTheNativeLibraryFromItsPackageOutsideTheRepository()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0-ios</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.iOS/build/Fuju.iOS.targets") + "\" /></Project>";
        Evaluation app = MSBuild.Evaluate(WriteScratchProject("IosApp", body), new Dictionary<string, string> { ["RuntimeIdentifier"] = "ios-arm64", ["PublishAot"] = "true" },
            ["_FujuNativeTargetsImported"], ["DirectPInvoke"]);
        Assert.AreEqual("", app.Property("_FujuNativeTargetsImported"));
        CollectionAssert.IsSubsetOf(new[] { "fuju_native", "/System/Library/Frameworks/Metal.framework/Metal" }, app.Items("DirectPInvoke"));
    }

    [TestMethod]
    public void TheWebBuildFilesTakeTheNativeLibraryFromItsPackageOutsideTheRepository()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.Web/build/Fuju.Web.targets") + "\" /></Project>";
        Evaluation app = MSBuild.Evaluate(WriteScratchProject("WebApp", body), new Dictionary<string, string> { ["RuntimeIdentifier"] = "browser-wasm" },
            ["_FujuNativeTargetsImported", "_FujuWebApplies", "FujuPackageDependsOn"], ["DirectPInvoke"]);
        Assert.AreEqual("", app.Property("_FujuNativeTargetsImported"));
        Assert.AreEqual("true", app.Property("_FujuWebApplies"));
        StringAssert.Contains(app.Property("FujuPackageDependsOn"), "FujuPackageWeb");
        CollectionAssert.IsSubsetOf(new[] { "fuju_web", "wgpu_native", "fuju_native" }, app.Items("DirectPInvoke"));

        // Transitive import into a non-browser desktop project leaves desktop defaults untouched.
        Evaluation desktop = MSBuild.Evaluate(WriteScratchProject("WebDesktopConsumer", body), new Dictionary<string, string> { ["RuntimeIdentifier"] = "linux-x64" },
            ["_FujuWebApplies", "FujuPackageDependsOn"], ["DirectPInvoke"]);
        Assert.AreEqual("", desktop.Property("_FujuWebApplies"));
        Assert.IsFalse(desktop.Property("FujuPackageDependsOn").Contains("FujuPackageWeb", StringComparison.Ordinal));
        CollectionAssert.DoesNotContain(desktop.Items("DirectPInvoke"), "fuju_web");
    }

    [TestMethod]
    public void AnExecutableWithoutTheNativeLibraryItNeedsStopsBeforeItCompiles()
    {
        // Outside the repository, as an application or its test project is: Fuju.targets imported, no Fuju.Native.<rid>.
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>{0}</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju/build/Fuju.targets") + "\" /></Project>";
        string exe = WriteScratchProject("NoNative", body.Replace("{0}", "Exe", StringComparison.Ordinal));
        InvalidOperationException error = Assert.ThrowsExactly<InvalidOperationException>(
            () => MSBuild.Evaluate(exe, null, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary"));
        StringAssert.Contains(error.Message, "Fuju's native library did not reach NoNative");
        StringAssert.Contains(error.Message, "Fuju.Native." + System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier);

        // With the package's build file imported, without accessibility (macOS and Windows), or for a library: no error.
        Assert.AreEqual("true", MSBuild.Evaluate(exe, new Dictionary<string, string> { ["_FujuNativeTargetsImported"] = "true" }, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary").Property("FujuNativeRequired"));
        Assert.AreEqual("", MSBuild.Evaluate(exe, new Dictionary<string, string> { ["FujuAccessibility"] = "false" }, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary").Property("FujuNativeRequired"));
        string library = WriteScratchProject("NoNativeLibrary", body.Replace("{0}", "Library", StringComparison.Ordinal));
        Assert.AreEqual("true", MSBuild.Evaluate(library, null, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary").Property("FujuNativeRequired"));
    }

    [TestMethod]
    public void TheTemplateCarriesNoPathOfTheMachineThatPackedIt()
    {
        string content = Src("Fuju.Templates/content/fuju");
        Assert.IsFalse(File.Exists(Path.Combine(content, "nuget.config")), "an application restores from its author's sources");
        using JsonDocument template = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, ".template.config/template.json")));
        foreach (JsonProperty symbol in template.RootElement.GetProperty("symbols").EnumerateObject())
            Assert.AreNotEqual("parameter", symbol.Value.GetProperty("type").GetString(), symbol.Name + ": a value only the packing machine knows");
        string project = File.ReadAllText(Src("Fuju.Templates/Fuju.Templates.csproj"));
        StringAssert.DoesNotMatch(project, new System.Text.RegularExpressions.Regex("PackageOutputPath|GetFullPath"));
        // The test file has what the first test that presses a key needs.
        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "FujuApp.Tests/CounterTests.cs")), "using Fuju.Platform;");
    }

    [TestMethod]
    public void TheTemplateCarriesTheFrameworkVersionIntoTheApplication()
    {
        string content = Src("Fuju.Templates/content/fuju");
        using JsonDocument template = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, ".template.config/template.json")));
        JsonElement root = template.RootElement;
        Assert.AreEqual("fuju", root.GetProperty("shortName").GetString());
        Assert.AreEqual("FujuApp", root.GetProperty("sourceName").GetString());
        JsonElement version = root.GetProperty("symbols").GetProperty("fujuVersion");
        Assert.AreEqual("@FUJU_VERSION@", version.GetProperty("parameters").GetProperty("value").GetString(), "replaced when packing");
        string placeholder = version.GetProperty("replaces").GetString()!;

        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "global.json")), "\"Fuju.Sdk\": \"" + placeholder + "\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "FujuApp.Tests/FujuApp.Tests.csproj")), "Include=\"Fuju.Testing\" Version=\"" + placeholder + "\"");
        foreach (JsonElement output in root.GetProperty("primaryOutputs").EnumerateArray())
            Assert.IsTrue(File.Exists(Path.Combine(content, output.GetProperty("path").GetString()!)));

        // Its entry point is generated from [Main], which on Windows marks Main [STAThread] (OLE drag and drop and the
        // shell's file dialogs need a single-threaded apartment); a hand-written Main would have to do that itself.
        string main = File.ReadAllText(Path.Combine(content, "FujuApp/MainApp.cs"));
        StringAssert.Contains(main, "[Main]");
        Assert.IsFalse(main.Contains("static void Main", StringComparison.Ordinal) || main.Contains("static int Main", StringComparison.Ordinal),
            "The template has no hand-written Main.");

        // The application sets what a Fuju application needs, visibly.
        XDocument app = XDocument.Load(Path.Combine(content, "FujuApp/FujuApp.csproj"));
        Assert.AreEqual("Fuju.Sdk", app.Root!.Attribute("Sdk")!.Value);
        foreach ((string name, string value) in new[] { ("OutputType", "WinExe"), ("PublishAot", "true"), ("InvariantGlobalization", "true") })
            Assert.AreEqual(value, app.Descendants(name).Single().Value, name);
    }

    [TestMethod]
    public void TheMobileTemplateCarriesTheFrameworkVersionAndNoMachinePaths()
    {
        string content = Src("Fuju.Templates/content/fuju-mobile");
        Assert.IsFalse(File.Exists(Path.Combine(content, "nuget.config")), "an application restores from its author's sources");
        using JsonDocument template = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, ".template.config/template.json")));
        JsonElement root = template.RootElement;
        Assert.AreEqual("fuju-mobile", root.GetProperty("shortName").GetString());
        Assert.AreEqual("FujuApp", root.GetProperty("sourceName").GetString());
        foreach (JsonProperty symbol in root.GetProperty("symbols").EnumerateObject())
            Assert.AreNotEqual("parameter", symbol.Value.GetProperty("type").GetString(), symbol.Name + ": a value only the packing machine knows");

        JsonElement version = root.GetProperty("symbols").GetProperty("fujuVersion");
        Assert.AreEqual("@FUJU_VERSION@", version.GetProperty("parameters").GetProperty("value").GetString(), "replaced when packing");
        string placeholder = version.GetProperty("replaces").GetString()!;

        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "global.json")), "\"Fuju.Sdk\": \"" + placeholder + "\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "FujuApp.Tests/FujuApp.Tests.csproj")), "Include=\"Fuju.Testing\" Version=\"" + placeholder + "\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "FujuApp.Tests/CounterTests.cs")), "using Fuju.Platform;");
        foreach (JsonElement output in root.GetProperty("primaryOutputs").EnumerateArray())
            Assert.IsTrue(File.Exists(Path.Combine(content, output.GetProperty("path").GetString()!)));

        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "FujuApp/MainApp.cs")), "[Main]");
        XDocument app = XDocument.Load(Path.Combine(content, "FujuApp/FujuApp.csproj"));
        Assert.AreEqual("Fuju.Sdk", app.Root!.Attribute("Sdk")!.Value);
        string tfms = string.Join(";", app.Descendants("TargetFrameworks").Select(e => e.Value));
        StringAssert.Contains(tfms, "net11.0-android");
        StringAssert.Contains(tfms, "net11.0-ios");
    }

    [TestMethod]
    public void TheWebTemplateCarriesTheFrameworkVersionAndNoMachinePaths()
    {
        string content = Src("Fuju.Templates/content/fuju-web");
        Assert.IsFalse(File.Exists(Path.Combine(content, "nuget.config")), "an application restores from its author's sources");
        using JsonDocument template = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, ".template.config/template.json")));
        JsonElement root = template.RootElement;
        Assert.AreEqual("fuju-web", root.GetProperty("shortName").GetString());
        Assert.AreEqual("FujuApp", root.GetProperty("sourceName").GetString());
        foreach (JsonProperty symbol in root.GetProperty("symbols").EnumerateObject())
            Assert.AreNotEqual("parameter", symbol.Value.GetProperty("type").GetString(), symbol.Name + ": a value only the packing machine knows");

        JsonElement version = root.GetProperty("symbols").GetProperty("fujuVersion");
        Assert.AreEqual("@FUJU_VERSION@", version.GetProperty("parameters").GetProperty("value").GetString(), "replaced when packing");
        string placeholder = version.GetProperty("replaces").GetString()!;

        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "global.json")), "\"Fuju.Sdk\": \"" + placeholder + "\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "FujuApp.Tests/FujuApp.Tests.csproj")), "Include=\"Fuju.Testing\" Version=\"" + placeholder + "\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "FujuApp.Tests/CounterTests.cs")), "using Fuju.Platform;");
        foreach (JsonElement output in root.GetProperty("primaryOutputs").EnumerateArray())
            Assert.IsTrue(File.Exists(Path.Combine(content, output.GetProperty("path").GetString()!)));

        StringAssert.Contains(File.ReadAllText(Path.Combine(content, "FujuApp/MainApp.cs")), "[Main]");
        XDocument app = XDocument.Load(Path.Combine(content, "FujuApp/FujuApp.csproj"));
        StringAssert.Contains(app.ToString(), "Sdk=\"Fuju.Sdk\"");
        StringAssert.Contains(app.ToString(), "browser-wasm");
    }

    [TestMethod]
    [DataRow("osx-arm64", "aarch64-apple-darwin")]
    [DataRow("ios-arm64", "aarch64-apple-ios")]
    [DataRow("iossimulator-arm64", "aarch64-apple-ios-sim")]
    [DataRow("linux-arm64", "aarch64-unknown-linux-gnu")]
    [DataRow("linux-x64", "x86_64-unknown-linux-gnu")]
    [DataRow("linux-bionic-arm64", "aarch64-linux-android")]
    [DataRow("android-arm64", "aarch64-linux-android")]
    [DataRow("android-x64", "x86_64-linux-android")]
    [DataRow("win-x64", "x86_64-pc-windows-msvc")]
    [DataRow("browser-wasm", "wasm32-unknown-emscripten")]
    public void NativePackageMapsEveryRuntimeIdentifierToItsRustTarget(string rid, string expectedTarget)
    {
        Evaluation pkg = MSBuild.Evaluate(Src("Fuju.Native/Fuju.Native.csproj"),
            new Dictionary<string, string> { ["FujuNativeRid"] = rid },
            ["PackageId", "_FujuNativeTarget"]);
        Assert.AreEqual("Fuju.Native." + rid, pkg.Property("PackageId"));
        Assert.AreEqual(expectedTarget, pkg.Property("_FujuNativeTarget"));
    }

    [TestMethod]
    public void NativeTargetsRespectSvgTextVariantAndOptOut()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Path.Combine(MSBuild.Root, "native/build/Fuju.Native.targets") + "\" /></Project>";
        string proj = WriteScratchProject("NativeOpts", body);

        Evaluation notext = MSBuild.Evaluate(proj,
            new Dictionary<string, string> { ["RuntimeIdentifier"] = "linux-x64", ["FujuSvgText"] = "false" },
            ["FujuNativeVariant", "_FujuNativeOut", "_FujuNativeBuildCommand"]);
        Assert.AreEqual("notext", notext.Property("FujuNativeVariant"));
        StringAssert.EndsWith(notext.Property("_FujuNativeOut").Replace('\\', '/'), "variants/x86_64-unknown-linux-gnu-notext/");
        StringAssert.Contains(notext.Property("_FujuNativeBuildCommand"), "notext");

        Evaluation disabled = MSBuild.Evaluate(proj,
            new Dictionary<string, string> { ["RuntimeIdentifier"] = "linux-x64", ["FujuNativeEnabled"] = "false", ["PublishAot"] = "true" },
            ["_FujuNativeActive"], ["DirectPInvoke", "NativeLibrary"]);
        Assert.AreEqual("", disabled.Property("_FujuNativeActive"));
        CollectionAssert.DoesNotContain(disabled.Items("DirectPInvoke"), "fuju_native");
        Assert.IsEmpty(disabled.Items("NativeLibrary"));
    }

    [TestMethod]
    [DataRow("net11.0-ios", "Fuju.iOS/build/Fuju.iOS.targets", "iossimulator-arm64")]
    [DataRow("net11.0-android", "Fuju.Android/build/Fuju.Android.targets", "android-arm64")]
    public void MobileTargetsForwardAppNameAndBundleIdentifierUnlessOverridden(string tfm, string targets, string rid)
    {
        string template = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>" + tfm + "</TargetFramework><OutputType>Exe</OutputType>{0}</PropertyGroup>"
            + "<Import Project=\"" + Src(targets) + "\" /></Project>";

        Evaluation derived = MSBuild.Evaluate(
            WriteScratchProject("MobileIdDerived", template.Replace("{0}", "<FujuBundleIdentifier>com.example.App</FujuBundleIdentifier><FujuAppName>My App</FujuAppName>", StringComparison.Ordinal)),
            new Dictionary<string, string> { ["RuntimeIdentifier"] = rid },
            ["ApplicationId", "ApplicationTitle"]);
        Assert.AreEqual("com.example.App", derived.Property("ApplicationId"));
        Assert.AreEqual("My App", derived.Property("ApplicationTitle"));

        Evaluation overridden = MSBuild.Evaluate(
            WriteScratchProject("MobileIdOwn", template.Replace("{0}", "<FujuBundleIdentifier>com.example.App</FujuBundleIdentifier><FujuAppName>My App</FujuAppName><ApplicationId>own.id</ApplicationId><ApplicationTitle>Own Title</ApplicationTitle>", StringComparison.Ordinal)),
            new Dictionary<string, string> { ["RuntimeIdentifier"] = rid },
            ["ApplicationId", "ApplicationTitle"]);
        Assert.AreEqual("own.id", overridden.Property("ApplicationId"));
        Assert.AreEqual("Own Title", overridden.Property("ApplicationTitle"));
    }
}
