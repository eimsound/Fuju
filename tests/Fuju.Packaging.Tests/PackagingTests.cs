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

    private static string SdkApp(string properties = "", string imports = "") =>
        WriteScratchProject("SdkApp", $"""
            <Project>
              <Import Project="{Src("Fuju.Sdk/Sdk/Sdk.props")}" />
              <PropertyGroup><FujuVersion>9.9.9</FujuVersion>{properties}</PropertyGroup>
              <Import Project="{Src("Fuju.Sdk/Sdk/Sdk.targets")}" />
              {imports}
            </Project>
            """);

    [TestMethod]
    [DataRow("net11.0", "", "", "linux-bionic-arm64", "android", "Fuju.Android")]
    [DataRow("net11.0-windows", "windows", "Fuju.Windows", "linux-x64", "linux", "Fuju.Linux")]
    [DataRow("net11.0-windows10.0.19041.0", "windows", "Fuju.Windows", "win-x64", "windows", "Fuju.Windows")]
    [DataRow("net11.0-macos", "macos", "Fuju.Apple", "osx-arm64", "macos", "Fuju.Apple")]
    [DataRow("net11.0-linux", "linux", "Fuju.Linux", "win-x64", "windows", "Fuju.Windows")]
    [DataRow("net11.0-MacOS27.0", "macos", "Fuju.Apple", "iossimulator-arm64", "ios", "Fuju.iOS")]
    [DataRow("net11.0-browser", "browser", "Fuju.Web", "browser-wasm", "browser", "Fuju.Web")]
    [DataRow("net11.0-android", "android", "Fuju.Android", "win-x64", "windows", "Fuju.Windows")]
    [DataRow("net11.0-ios", "ios", "Fuju.iOS", "linux-arm64", "linux", "Fuju.Linux")]
    public void TheSdkSelectsThePlatformAndNativePackagesTogether(string framework, string platform, string package,
        string rid, string ridPlatform, string ridPackage)
    {
        string project = SdkApp($"<TargetFramework>{framework}</TargetFramework>",
            $"<Import Project=\"{Src("Fuju.Generators/build/Fuju.Generators.props")}\" />\n<Import Project=\"{Src("Fuju.Web/build/Fuju.Web.targets")}\" />");
        (string host, string hostPackage) = OperatingSystem.IsWindows() ? ("windows", "Fuju.Windows")
            : OperatingSystem.IsMacOS() ? ("macos", "Fuju.Apple") : ("linux", "Fuju.Linux");

        // Run Fuju's restore check directly so the host need not have every mobile and desktop workload installed.
        void Check(Dictionary<string, string> inputs, string expected, string expectedPackage, string native)
        {
            Evaluation app = MSBuild.Evaluate(project, inputs,
                ["_FujuAppPlatform", "_FujuAppPlatformSource", "_FujuNativeRid", "NETCoreSdkPortableRuntimeIdentifier",
                 "_FujuWebApplies", "UsingMicrosoftNETSdkWebAssembly"],
                ["PackageReference", "CompilerVisibleProperty"], target: "_FujuCheckSdkPlatform");
            Assert.AreEqual(expected, app.Property("_FujuAppPlatform"));
            CollectionAssert.IsSubsetOf(new[] { "_FujuAppPlatform", "_FujuAppPlatformSource" }, app.Items("CompilerVisibleProperty"));
            if (inputs.ContainsKey("FujuPlatform"))
                Assert.AreEqual("FujuPlatform=" + expected, app.Property("_FujuAppPlatformSource"));
            else if (inputs.ContainsKey("RuntimeIdentifier"))
                Assert.AreEqual(native, app.Property("_FujuAppPlatformSource"));
            else if (framework != "net11.0")
                Assert.AreEqual("target platform " + expected, app.Property("_FujuAppPlatformSource").ToLowerInvariant());
            Assert.AreEqual(expected == "browser", app.Property("_FujuWebApplies") == "true");
            Assert.AreEqual(expected == "browser", app.Property("UsingMicrosoftNETSdkWebAssembly") == "true");
            if (native == "" && expected == host)
                native = app.Property("NETCoreSdkPortableRuntimeIdentifier");
            Assert.AreEqual(native, app.Property("_FujuNativeRid"));

            var references = new List<string> { "Fuju", "Fuju.Fluent", expectedPackage };
            if (native != "")
                references.Add("Fuju.Native." + native);
            else if (expected == "android")
                references.AddRange(["Fuju.Native.android-arm64", "Fuju.Native.android-x64"]);
            else if (expected == "ios")
                references.AddRange(["Fuju.Native.ios-arm64", "Fuju.Native.iossimulator-arm64"]);
            CollectionAssert.AreEquivalent(references, app.Items("PackageReference").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)));
        }

        if (platform == "browser" || (platform is "windows" or "macos" or "linux" && platform != host))
        {
            var error = Assert.Throws<InvalidOperationException>(() => MSBuild.Evaluate(project, null,
                ["_FujuAppPlatform", "_FujuNativeRid"], target: "CollectPackageReferences"));
            StringAssert.Contains(error.Message, platform == "browser" ? "-r browser-wasm" : "requires an explicit RuntimeIdentifier");
            StringAssert.Contains(error.Message, platform);
        }
        else
            Check([], platform == "" ? host : platform, package == "" ? hostPackage : package, "");

        Check(new() { ["RuntimeIdentifier"] = rid }, ridPlatform, ridPackage, rid);
        Check(new() { ["RuntimeIdentifier"] = rid, ["FujuPlatform"] = ridPlatform }, ridPlatform, ridPackage, rid);
        if (platform == "browser")
            Check(new() { ["FujuPlatform"] = "browser" }, "browser", "Fuju.Web", "browser-wasm");
        else
            Check(new() { ["FujuPlatform"] = host }, host, hostPackage, "");
    }

    [TestMethod]
    [DataRow("<RuntimeIdentifier>freebsd-x64</RuntimeIdentifier>", "Unsupported RuntimeIdentifier 'freebsd-x64'")]
    [DataRow("<TargetFramework>net11.0-maccatalyst</TargetFramework>", "Unsupported Fuju platform 'target platform maccatalyst'")]
    [DataRow("<FujuPlatform>amiga</FujuPlatform>", "FujuPlatform=amiga")]
    [DataRow("<FujuPlatform>windows</FujuPlatform><RuntimeIdentifier>osx-arm64</RuntimeIdentifier>", "FujuPlatform=windows conflicts with RuntimeIdentifier=osx-arm64")]
    [DataRow("<RuntimeIdentifier>browser-wasm</RuntimeIdentifier>", "Microsoft.NET.Sdk.WebAssembly")]
    [DataRow("<FujuPlatform>browser</FujuPlatform>", "-p:FujuPlatform=browser")]
    public void InvalidPlatformInputsStopRestore(string properties, string message)
    {
        string project = SdkApp("<TargetFramework>net11.0-windows</TargetFramework>" + properties);
        var error = Assert.Throws<InvalidOperationException>(() =>
            MSBuild.Evaluate(project, null, ["_FujuAppPlatform"], target: "CollectPackageReferences"));
        StringAssert.Contains(error.Message, message);
    }

    [TestMethod]
    public void CrossDesktopBuildsNeverTakeTheHostsNativeLibrary()
    {
        string platform = OperatingSystem.IsWindows() ? "macos" : "windows";
        var inputs = new Dictionary<string, string> { ["TargetPlatformIdentifier"] = platform };
        foreach (string optOut in new[] { "FujuNativePackage", "FujuReferencePackages" })
        {
            string project = SdkApp($"<{optOut}>false</{optOut}>");
            Evaluation app = MSBuild.Evaluate(project, inputs, ["_FujuAppPlatform", "_FujuNativeRid"],
                ["PackageReference"], target: "_FujuCheckSdkPlatform");
            Assert.AreEqual(platform, app.Property("_FujuAppPlatform"));
            Assert.AreEqual("", app.Property("_FujuNativeRid"));
            Assert.IsFalse(app.Items("PackageReference").Exists(r => r.StartsWith("Fuju.Native.", StringComparison.Ordinal)));
        }

        // A publish can infer the host RID after selection, even when the app manages its own references.
        var publish = new Dictionary<string, string>(inputs) { ["FujuReferencePackages"] = "false", ["_IsPublishing"] = "true" };
        var inferred = Assert.Throws<InvalidOperationException>(() =>
            MSBuild.Evaluate(SdkApp(), publish, ["RuntimeIdentifier"], target: "_FujuCheckSdkPlatform"));
        StringAssert.Contains(inferred.Message, "requires an explicit RuntimeIdentifier");

        inputs["FujuReferencePackages"] = "false";
        var error = Assert.Throws<InvalidOperationException>(() =>
            MSBuild.Evaluate(MSBuild.RepositoryApp, inputs, ["_FujuNativeRid"], target: "_FujuCheckSdkPlatform"));
        StringAssert.Contains(error.Message, "requires an explicit RuntimeIdentifier");
    }

    [TestMethod]
    public void NativePackagesAndArchivesUseTheSameTargetWithOrWithoutSdkSelection()
    {
        string host = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";
        string other = host == "windows" ? "macos" : "windows";
        string hostRid = System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier;
        string project = WriteScratchProject("NativePackages", $"""
            <Project>
              <PropertyGroup>
                <NETCoreSdkPortableRuntimeIdentifier>{hostRid}</NETCoreSdkPortableRuntimeIdentifier>
                <FujuReferencePackages>false</FujuReferencePackages>
              </PropertyGroup>
              <Import Project="{Src("Fuju.Sdk/Sdk/Fuju.Platform.Selection.targets")}" Condition="'$(FujuPlatform)' != ''" />
              <PropertyGroup Condition="'$(FujuPlatform)' == 'ios'"><RuntimeIdentifier>ios-arm64</RuntimeIdentifier></PropertyGroup>
              <Import Project="{hostRid}/buildTransitive/Fuju.Native.{hostRid}.targets" />
              <Import Project="ios-arm64/buildTransitive/Fuju.Native.ios-arm64.targets" />
            </Project>
            """);
        string directory = Path.GetDirectoryName(project)!;
        foreach (string rid in new[] { hostRid, "ios-arm64" })
        {
            string build = Directory.CreateDirectory(Path.Combine(directory, rid, "buildTransitive")).FullName;
            File.Copy(Src("Fuju.Native/Fuju.Native.Package.targets"), Path.Combine(build, $"Fuju.Native.{rid}.targets"));
            foreach (string file in new[] { "Fuju.Native.targets", "Fuju.Native.Archives.targets" })
                File.Copy(Path.Combine(MSBuild.Root, "native/build", file), Path.Combine(build, file));
        }

        void Check(string framework, string platform, string expectedRid)
        {
            var inputs = new Dictionary<string, string> { ["TargetFramework"] = framework, ["FujuPlatform"] = platform };
            Evaluation app = MSBuild.Evaluate(project, inputs, ["_FujuNativeRid", "FujuNativeDir"]);
            Assert.AreEqual(expectedRid, app.Property("_FujuNativeRid"));
            string expectedDir = expectedRid == "" ? "" : Path.Combine(directory, expectedRid, "native") + Path.DirectorySeparatorChar;
            Assert.AreEqual(expectedDir, app.Property("FujuNativeDir"));
        }

        Check("net11.0-" + other, "", "");
        Check("net11.0-browser", "", "");
        Check("net11.0-" + host, "", hostRid);
        Check("net11.0", other, "");
        Check("net11.0-ios", "ios", "ios-arm64");
    }

    [TestMethod]
    [DataRow("win-x64", "Fuju.Windows")]
    [DataRow("osx-arm64", "Fuju.Apple")]
    [DataRow("linux-x64", "Fuju.Linux")]
    public void TheSdkReferencesTheCoreFluentAndExactlyOnePlatformPackage(string rid, string platformPackage)
    {
        Evaluation app = MSBuild.Evaluate(SdkApp(), new Dictionary<string, string> { ["RuntimeIdentifier"] = rid },
            ["OutputType", "PublishAot", "InvariantGlobalization", "TargetFramework", "InvariantTimezone",
             "PackageLicenseExpression", "PackageLicenseFile", "Copyright", "PackageReadmeFile"],
            ["PackageReference", "RuntimeHostConfigurationOption"]);
        AssertSystemTimeZone(app);
        foreach (string property in new[] { "PackageLicenseExpression", "PackageLicenseFile", "Copyright", "PackageReadmeFile" })
            Assert.AreEqual("", app.Property(property), "An application inherits no licence or readme from Fuju.Sdk.");

        List<string> references = app.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal));
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", platformPackage + "|9.9.9", "Fuju.Native." + rid + "|9.9.9" }, references);
        Assert.AreEqual("WinExe", app.Property("OutputType"));
        Assert.AreEqual("true", app.Property("PublishAot"));
        Assert.AreEqual("true", app.Property("InvariantGlobalization"));
        Assert.AreEqual("net11.0", app.Property("TargetFramework"));
    }

    [TestMethod]
    public void FujuFluentFalseOmitsTheSdkReference()
    {
        Evaluation app = MSBuild.Evaluate(SdkApp("<FujuFluent>false</FujuFluent>"), null, [], ["PackageReference"]);
        List<string> references = app.Items("PackageReference");
        CollectionAssert.Contains(references, "Fuju");
        CollectionAssert.DoesNotContain(references, "Fuju.Fluent");
    }

    [TestMethod]
    [DataRow("", true)]
    [DataRow("<FujuFluent>false</FujuFluent>", false)]
    public void FujuFluentControlsTheUsingsAndDesignEvenForATransitiveReference(string properties, bool enabled)
    {
        // NuGet imports the buildTransitive targets even when only a component package references Fuju.Fluent.
        string project = SdkApp(properties, $"<Import Project=\"{Src("Fuju.Fluent/build/Fuju.Fluent.targets")}\" />");
        Evaluation app = MSBuild.Evaluate(project, null, [], ["Using", "Compile"], target: "FujuFluentInstallDesign");

        const string initializer = "Fuju.Fluent.Design.g.cs";
        string[] generated = Directory.GetFiles(Path.GetDirectoryName(project)!, initializer, SearchOption.AllDirectories);
        Assert.AreEqual(enabled ? 1 : 0, generated.Length);
        Assert.AreEqual(enabled, app.Items("Compile").Exists(path => Path.GetFileName(path) == initializer));
        List<string> usings = app.Items("Using", "Static").FindAll(u => u.StartsWith("Fuju.Fluent", StringComparison.Ordinal));
        CollectionAssert.AreEquivalent(enabled ? new[] { "Fuju.Fluent|", "Fuju.Fluent.FluentUI|true" } : Array.Empty<string>(), usings);
    }

    [TestMethod]
    [DataRow("android", "android-arm64", "android-x64", "Fuju.Android", "30.0")]
    [DataRow("ios", "ios-arm64", "iossimulator-arm64", "Fuju.iOS", "27.0")]
    public void TheSdkConfiguresMobileTargets(string platform, string device, string emulator, string package, string minimum)
    {
        string project = SdkApp($"<TargetFramework>net11.0-{platform}</TargetFramework>");
        Evaluation app = MSBuild.Evaluate(project, new Dictionary<string, string> { ["RuntimeIdentifier"] = device },
            ["OutputType", "AndroidApplication", "SupportedOSPlatformVersion", "PublishAot"], ["PackageReference"]);
        if (platform == "android" && app.Property("AndroidApplication") == "true")
            Assert.AreNotEqual("WinExe", app.Property("OutputType"));
        else
            Assert.AreEqual("Exe", app.Property("OutputType"));
        Assert.AreEqual(minimum, app.Property("SupportedOSPlatformVersion"));
        Assert.AreEqual("false", app.Property("PublishAot"));
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", package + "|9.9.9", "Fuju.Native." + device + "|9.9.9" },
            app.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)));

        Evaluation release = MSBuild.Evaluate(project, new Dictionary<string, string> { ["RuntimeIdentifier"] = emulator, ["Configuration"] = "Release" },
            ["PublishAot"], ["PackageReference"]);
        Assert.AreEqual("true", release.Property("PublishAot"));
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", package + "|9.9.9", "Fuju.Native." + emulator + "|9.9.9" },
            release.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheSdkConfiguresWebTarget()
    {
        string project = SdkApp(imports: $"<Import Project=\"{Src("Fuju.Web/build/Fuju.Web.targets")}\" />");
        Evaluation web = MSBuild.Evaluate(project, new Dictionary<string, string> { ["RuntimeIdentifier"] = "browser-wasm" },
            ["UsingMicrosoftNETSdkWebAssembly", "OutputType", "PublishAot", "InvariantGlobalization", "TargetFramework", "InvariantTimezone"],
            ["PackageReference", "RuntimeHostConfigurationOption"]);
        AssertSystemTimeZone(web);
        Assert.AreEqual("true", web.Property("UsingMicrosoftNETSdkWebAssembly"));
        Assert.AreEqual("Exe", web.Property("OutputType"));
        Assert.AreEqual("false", web.Property("PublishAot"));
        Assert.AreEqual("true", web.Property("InvariantGlobalization"));
        Assert.AreEqual("net11.0", web.Property("TargetFramework"));
        CollectionAssert.AreEquivalent(new[] { "Fuju|9.9.9", "Fuju.Fluent|9.9.9", "Fuju.Web|9.9.9", "Fuju.Native.browser-wasm|9.9.9" },
            web.Items("PackageReference", "Version").FindAll(r => r.StartsWith("Fuju", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheSdkAcceptsAThirdPartyPlatformPackageAndRequiresItsVersion()
    {
        string project = SdkApp("<FujuPlatformPackage>Vendor.Web</FujuPlatformPackage><FujuPlatformPackageVersion>1.2.3</FujuPlatformPackageVersion>");

        Evaluation web = MSBuild.Evaluate(project, new Dictionary<string, string> { ["RuntimeIdentifier"] = "browser-wasm" },
            ["UsingMicrosoftNETSdkWebAssembly"], ["PackageReference"]);
        Assert.AreEqual("true", web.Property("UsingMicrosoftNETSdkWebAssembly"));
        List<string> refs = web.Items("PackageReference", "Version");
        CollectionAssert.Contains(refs, "Fuju|9.9.9");
        CollectionAssert.Contains(refs, "Fuju.Fluent|9.9.9");
        CollectionAssert.Contains(refs, "Vendor.Web|1.2.3");
        CollectionAssert.Contains(refs, "Fuju.Native.browser-wasm|9.9.9");
        Assert.IsFalse(refs.Exists(r => r.StartsWith("Fuju.Web|", StringComparison.Ordinal)));

        string missingVersion = SdkApp("<FujuPlatformPackage>Vendor.Web</FujuPlatformPackage>");
        InvalidOperationException error = Assert.ThrowsExactly<InvalidOperationException>(
            () => MSBuild.Evaluate(missingVersion, new Dictionary<string, string> { ["RuntimeIdentifier"] = "browser-wasm" },
                ["FujuPlatformPackage"], target: "_FujuCheckPlatformPackageVersion"));
        StringAssert.Contains(error.Message, "FujuPlatformPackageVersion");

        // Scoped to one platform, it leaves the others their own package.
        string scoped = SdkApp("<FujuPlatformPackage>Vendor.Web</FujuPlatformPackage><FujuPlatformPackageVersion>1.2.3</FujuPlatformPackageVersion><FujuPlatformPackagePlatform>browser</FujuPlatformPackagePlatform>");
        List<string> mac = MSBuild.Evaluate(scoped, new Dictionary<string, string> { ["RuntimeIdentifier"] = "osx-arm64" }, [], ["PackageReference"])
            .Items("PackageReference", "Version");
        CollectionAssert.Contains(mac, "Fuju.Apple|9.9.9");
        Assert.IsFalse(mac.Exists(r => r.StartsWith("Vendor.Web|", StringComparison.Ordinal)));
        CollectionAssert.Contains(
            MSBuild.Evaluate(scoped, new Dictionary<string, string> { ["RuntimeIdentifier"] = "browser-wasm" }, [], ["PackageReference"]).Items("PackageReference", "Version"),
            "Vendor.Web|1.2.3");

        // A version without the package is reported, not ignored.
        string versionOnly = SdkApp("<FujuPlatformPackageVersion>1.2.3</FujuPlatformPackageVersion>");
        InvalidOperationException warning = Assert.ThrowsExactly<InvalidOperationException>(
            () => MSBuild.Evaluate(versionOnly, new Dictionary<string, string> { ["RuntimeIdentifier"] = "osx-arm64", ["MSBuildTreatWarningsAsErrors"] = "true" },
                [], target: "_FujuCheckPlatformPackageWithoutId"));
        StringAssert.Contains(warning.Message, "FUJU1001");
        StringAssert.Contains(warning.Message, "without FujuPlatformPackage");

        // A project that sets the package for some runtime identifiers only and the version for all says so with NoWarn.
        MSBuild.Evaluate(versionOnly, new Dictionary<string, string> { ["RuntimeIdentifier"] = "osx-arm64", ["MSBuildTreatWarningsAsErrors"] = "true", ["NoWarn"] = "FUJU1001" },
            ["FujuPlatformPackageVersion"], target: "_FujuCheckPlatformPackageWithoutId");

        InvalidOperationException misspelt = Assert.ThrowsExactly<InvalidOperationException>(
            () => MSBuild.Evaluate(scoped, new Dictionary<string, string> { ["RuntimeIdentifier"] = "osx-arm64", ["FujuPlatformPackagePlatform"] = "web" },
                [], target: "_FujuCheckPlatformPackagePlatform"));
        StringAssert.Contains(misspelt.Message, "not a platform");
    }

    // InvariantTimezone makes local time UTC, independently of invariant globalization.
    private static void AssertSystemTimeZone(Evaluation app)
    {
        Assert.AreNotEqual("true", app.Property("InvariantTimezone"));
        CollectionAssert.DoesNotContain(app.Items("RuntimeHostConfigurationOption", "Value"), "System.TimeZoneInfo.Invariant|true");
    }

    [TestMethod]
    public void WindowsGetsTheApplicationsDeclaredNameAndIdentifier()
    {
        var windows = new Dictionary<string, string> { ["RuntimeIdentifier"] = "win-x64" };
        string gallery = Path.Combine(MSBuild.Root, "samples/Gallery/Gallery/Gallery.csproj");

        // The Gallery imports the platform's build files before Microsoft.NET.Sdk's targets.
        Evaluation app = MSBuild.Evaluate(gallery, windows, ["AssemblyTitle", "Product", "InvariantTimezone"], ["RuntimeHostConfigurationOption"]);
        AssertSystemTimeZone(app);
        Assert.AreEqual("Fuju Gallery", app.Property("AssemblyTitle"));
        Assert.AreEqual("Fuju Gallery", app.Property("Product"));
        CollectionAssert.Contains(app.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Windows.ApplicationId|dev.fuju.gallery", "FujuBundleIdentifier");
        var linuxId = new Dictionary<string, string>(windows) { ["FujuApplicationId"] = "org.example.Gallery" };
        Evaluation identified = MSBuild.Evaluate(gallery, linuxId, [], ["RuntimeHostConfigurationOption"]);
        CollectionAssert.Contains(identified.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Windows.ApplicationId|org.example.Gallery", "FujuApplicationId first, as on Linux");

        // A package's build files come after them, when the SDK has defaulted both to the assembly name.
        string after = "<Project>\n  <Import Project=\"Sdk.props\" Sdk=\"Microsoft.NET.Sdk\" />\n"
            + "  <PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>WinExe</OutputType><AssemblyName>Notes</AssemblyName>{0}</PropertyGroup>\n"
            + "  <Import Project=\"Sdk.targets\" Sdk=\"Microsoft.NET.Sdk\" />\n"
            + "  <Import Project=\"" + Src("Fuju.Windows/build/Fuju.Windows.Packaging.targets") + "\" />\n</Project>";
        app = MSBuild.Evaluate(WriteScratchProject("Notes", after.Replace("{0}", "<FujuAppName>Notes &amp; Lists</FujuAppName>", StringComparison.Ordinal)),
            null, ["AssemblyTitle", "Product", "ApplicationManifest", "FujuPackageDependsOn"]);
        StringAssert.EndsWith(app.Property("ApplicationManifest"), "fuju-windows.manifest");
        StringAssert.Contains(app.Property("FujuPackageDependsOn"), "FujuPackageWindowsExe");
        Assert.AreEqual("Notes & Lists", app.Property("AssemblyTitle"));
        Assert.AreEqual("Notes & Lists", app.Property("Product"));
        app = MSBuild.Evaluate(WriteScratchProject("Notes", after.Replace("{0}", "<FujuAppName>Notes &amp; Lists</FujuAppName><AssemblyTitle>Own title</AssemblyTitle>", StringComparison.Ordinal)), null, ["AssemblyTitle", "Product"]);
        Assert.AreEqual("Own title", app.Property("AssemblyTitle"), "the project's own title stays");

        // With neither declared the program uses its own name.
        Evaluation plain = MSBuild.Evaluate(MSBuild.RepositoryApp, windows, ["AssemblyTitle", "InvariantTimezone"], ["RuntimeHostConfigurationOption"]);
        AssertSystemTimeZone(plain);
        Assert.AreEqual("App", plain.Property("AssemblyTitle"));
        Assert.IsFalse(plain.Items("RuntimeHostConfigurationOption").Exists(item => item.StartsWith("Fuju.Windows.ApplicationId", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void PublishDefaultsAndTheTestingSwitchComeFromTheFrameworksBuildFiles()
    {
        Evaluation app = MSBuild.Evaluate(MSBuild.RepositoryApp, new Dictionary<string, string> { ["FujuVersionPrefix"] = "9.9.9" },
            ["_FujuAppPlatform", "OptimizationPreference", "InvariantTimezone", "VersionPrefix", "UseSizeOptimizedLinq"], ["RuntimeHostConfigurationOption"]);
        string host = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";
        Assert.AreEqual(host, app.Property("_FujuAppPlatform"), "Without a runtime identifier the platform is the build machine's.");
        AssertSystemTimeZone(app);
        Assert.AreNotEqual("9.9.9", app.Property("VersionPrefix"), "An application keeps its own version.");
        Assert.AreEqual("Speed", app.Property("OptimizationPreference"));
        CollectionAssert.Contains(app.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Background.TrackPending|false");

        // LINQ for speed in Release only: a Debug build's runtimeconfig.json stays as it was.
        Assert.AreEqual("false", MSBuild.Evaluate(MSBuild.RepositoryApp, new Dictionary<string, string> { ["Configuration"] = "Release" },
            ["UseSizeOptimizedLinq"]).Property("UseSizeOptimizedLinq"));
        Assert.AreNotEqual("false", app.Property("UseSizeOptimizedLinq"));

        // A publish without -r: the defaults are read after the SDK has inferred the target, so per-target settings apply.
        Evaluation publish = MSBuild.Evaluate(MSBuild.RepositoryApp, new Dictionary<string, string> { ["_IsPublishing"] = "true" },
            ["_FujuPublishRuntimeIdentifier", "RuntimeIdentifier"]);
        Assert.AreNotEqual("", publish.Property("_FujuPublishRuntimeIdentifier"));
        Assert.AreEqual(publish.Property("RuntimeIdentifier"), publish.Property("_FujuPublishRuntimeIdentifier"));

        Evaluation tests = MSBuild.Evaluate(Path.Combine(MSBuild.Root, "tests/Fuju.Testing.Tests/Fuju.Testing.Tests.csproj"), null,
            ["FujuTesting"], ["RuntimeHostConfigurationOption"]);
        Assert.AreEqual("true", tests.Property("FujuTesting"));
        CollectionAssert.Contains(tests.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Background.TrackPending|true");
    }

    [TestMethod]
    [DataRow("linux-x64", "Release", "", "x86-64-v3")]
    [DataRow("win-x64", "Debug", "", "")]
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
    public void AWindowsLibraryGetsNoApplicationManifest()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Library</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.Windows/build/Fuju.Windows.Packaging.targets") + "\" /></Project>";
        Evaluation library = MSBuild.Evaluate(WriteScratchProject("WinLib", body), null, ["ApplicationManifest"]);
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
    public void AndroidImportsTheNativeLibraryFromItsPackageAndTakesAPngIcon()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0-android</TargetFramework><OutputType>Exe</OutputType><FujuIcon>{0}</FujuIcon></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.Android/build/Fuju.Android.targets") + "\" /></Project>";
        Evaluation app = MSBuild.Evaluate(WriteScratchProject("AndroidIconApp", body.Replace("{0}", "Assets/icon.png", StringComparison.Ordinal)),
            new Dictionary<string, string> { ["RuntimeIdentifier"] = "android-arm64", ["PublishAot"] = "true" },
            ["_FujuNativeTargetsImported"], ["DirectPInvoke", "AndroidResource", "AndroidManifestOverlay"]);
        Assert.AreEqual("", app.Property("_FujuNativeTargetsImported"));
        CollectionAssert.IsSubsetOf(new[] { "fuju_native", "libc", "dl", "log" }, app.Items("DirectPInvoke"));
        CollectionAssert.Contains(app.Items("AndroidResource", "Link"), "Assets/icon.png|Resources/mipmap-xxxhdpi/fuju_icon.png");
        // Beside the overlay every application has (the queries for the document pickers).
        Assert.ContainsSingle(app.Items("AndroidManifestOverlay").Where(o => File.ReadAllText(o).Contains("android:icon=\"@mipmap/fuju_icon\"", StringComparison.Ordinal)));

        // An icon in a format Android does not take is left to the project.
        Evaluation other = MSBuild.Evaluate(WriteScratchProject("AndroidIcoApp", body.Replace("{0}", "Assets/icon.ico", StringComparison.Ordinal)),
            new Dictionary<string, string> { ["RuntimeIdentifier"] = "android-arm64" }, [], ["AndroidManifestOverlay"]);
        Assert.IsFalse(other.Items("AndroidManifestOverlay").Any(o => File.ReadAllText(o).Contains("android:icon", StringComparison.Ordinal)));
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
    public void ADirectWebReferenceChecksTheSdkForABrowserExecutableWithoutARid()
    {
        string project = WriteScratchProject("Browser", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net11.0-browser</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>
              <Import Project="{Src("Fuju.Web/build/Fuju.Web.targets")}" />
            </Project>
            """);
        var error = Assert.Throws<InvalidOperationException>(() =>
            MSBuild.Evaluate(project, null, ["_FujuWebApplies"], target: "_FujuWebCheckSdk"));
        StringAssert.Contains(error.Message, "without Microsoft.NET.Sdk.WebAssembly");
    }

    [TestMethod]
    public void TheWebBuildFilesTakeTheNativeLibraryFromItsPackageOutsideTheRepository()
    {
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju.Web/build/Fuju.Web.targets") + "\" /></Project>";
        Evaluation app = MSBuild.Evaluate(WriteScratchProject("WebApp", body), new Dictionary<string, string> { ["RuntimeIdentifier"] = "browser-wasm" },
            ["_FujuNativeTargetsImported", "FujuPackageDependsOn"], ["DirectPInvoke"]);
        Assert.AreEqual("", app.Property("_FujuNativeTargetsImported"));
        StringAssert.Contains(app.Property("FujuPackageDependsOn"), "FujuPackageWeb");
        CollectionAssert.IsSubsetOf(new[] { "fuju_web", "wgpu_native", "fuju_native" }, app.Items("DirectPInvoke"));

        // Transitive import into a non-browser desktop project leaves desktop defaults untouched.
        Evaluation desktop = MSBuild.Evaluate(WriteScratchProject("WebDesktopConsumer", body), new Dictionary<string, string> { ["RuntimeIdentifier"] = "linux-x64" },
            ["FujuPackageDependsOn"], ["DirectPInvoke"]);
        Assert.IsFalse(desktop.Property("FujuPackageDependsOn").Contains("FujuPackageWeb", StringComparison.Ordinal));
        CollectionAssert.DoesNotContain(desktop.Items("DirectPInvoke"), "fuju_web");
    }

    [TestMethod]
    public void AnExecutableWithoutTheNativeLibraryItNeedsStopsBeforeItCompiles()
    {
        // Outside the repository, as an application or its test project is: Fuju.targets imported, no Fuju.Native.<rid>.
        string body = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>{0}</OutputType></PropertyGroup>"
            + "<Import Project=\"" + Path.Combine(MSBuild.Root, "native/build/Fuju.Native.Archives.targets") + "\" />"
            + "<Import Project=\"" + Src("Fuju/build/Fuju.targets") + "\" /></Project>";
        string exe = WriteScratchProject("NoNative", body.Replace("{0}", "Exe", StringComparison.Ordinal));
        InvalidOperationException error = Assert.ThrowsExactly<InvalidOperationException>(
            () => MSBuild.Evaluate(exe, null, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary"));
        StringAssert.Contains(error.Message, "Fuju's native library did not reach NoNative");
        StringAssert.Contains(error.Message, "Fuju.Native." + System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier);

        var cross = new Dictionary<string, string> { ["TargetPlatformIdentifier"] = OperatingSystem.IsWindows() ? "macos" : "windows" };
        var missingRid = Assert.ThrowsExactly<InvalidOperationException>(
            () => MSBuild.Evaluate(exe, cross, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary"));
        StringAssert.Contains(missingRid.Message, "requires a target RuntimeIdentifier");

        // With the package's build file imported, without accessibility (macOS and Windows), or for a library: no error.
        Assert.AreEqual("true", MSBuild.Evaluate(exe, new Dictionary<string, string> { ["_FujuNativeTargetsImported"] = "true" }, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary").Property("FujuNativeRequired"));
        Assert.AreEqual("", MSBuild.Evaluate(exe, new Dictionary<string, string> { ["FujuAccessibility"] = "false" }, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary").Property("FujuNativeRequired"));
        string library = WriteScratchProject("NoNativeLibrary", body.Replace("{0}", "Library", StringComparison.Ordinal));
        Assert.AreEqual("true", MSBuild.Evaluate(library, null, ["FujuNativeRequired"], target: "_FujuCheckNativeLibrary").Property("FujuNativeRequired"));
    }

    [TestMethod]
    public void TheTemplatesUseThePackedVersionAndLeavePackageSourcesToTheApplication()
    {
        foreach (string content in Directory.EnumerateDirectories(Src("Fuju.Templates/content")))
        {
            Assert.IsFalse(File.Exists(Path.Combine(content, "nuget.config")), content);
            using JsonDocument template = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, ".template.config/template.json")));
            JsonElement version = template.RootElement.GetProperty("symbols").GetProperty("fujuVersion");
            string token = version.GetProperty("replaces").GetString()!;
            using JsonDocument global = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "global.json")));
            Assert.AreEqual(token, global.RootElement.GetProperty("msbuild-sdks").GetProperty("Fuju.Sdk").GetString(), content);
            XDocument tests = XDocument.Load(Path.Combine(content, "MyApp.Tests/MyApp.Tests.csproj"));
            Assert.AreEqual(token, tests.Descendants("PackageReference").Single(p => (string?)p.Attribute("Include") == "Fuju.Testing").Attribute("Version")!.Value, content);
            foreach (JsonElement output in template.RootElement.GetProperty("primaryOutputs").EnumerateArray())
            {
                string path = Path.Combine(content, output.GetProperty("path").GetString()!);
                Assert.IsTrue(File.Exists(path), path);
                Assert.IsFalse(XDocument.Load(path).Descendants("InvariantTimezone").Any(), path);
            }
        }

        // A build of one phone's application selects one framework explicitly. Both must be offered by the template.
        XDocument mobile = XDocument.Load(Src("Fuju.Templates/content/fuju-mobile/MyApp/MyApp.csproj"));
        string frameworks = string.Join(";", mobile.Descendants("TargetFrameworks").Select(e => e.Value));
        StringAssert.Contains(frameworks, "net11.0-android");
        StringAssert.Contains(frameworks, "net11.0-ios");
    }

    [TestMethod]
    public void TheAnalyzerSeesEachModuleDeclarationFileOnce()
    {
        string project = WriteScratchProject("Component", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <Import Project="{Src("Fuju.Generators/build/Fuju.Generators.props")}" />
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <FujuFrameworkAssembly>true</FujuFrameworkAssembly>
              </PropertyGroup>
              <ItemGroup><AdditionalFiles Include="build/Explicit.targets" Origin="Project" /></ItemGroup>
              <Import Project="{Src("Fuju/build/Fuju.targets")}" />
            </Project>
            """);
        string build = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(project)!, "build")).FullName;
        File.WriteAllText(Path.Combine(build, "Explicit.targets"), "<Project />");
        File.WriteAllText(Path.Combine(build, "Implicit.targets"), "<Project />");

        Evaluation component = MSBuild.Evaluate(project, null, [], ["AdditionalFiles"]);
        CollectionAssert.AreEquivalent(new[] { "Explicit.targets|Project", "Implicit.targets|" },
            component.Items("AdditionalFiles", "Origin").Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public void NativeArchivesOnBothSidesOfTheImportKeepTheirOwnRootsWhenFujuChangesVariantOrOptsOut()
    {
        string directory = MSBuild.UniqueDirectory("Archives");
        string project = Path.Combine(directory, "Archives.csproj");
        string targets = Path.Combine(MSBuild.Root, "native/build/Fuju.Native.targets");
        File.WriteAllText(project, $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <OutputType>Exe</OutputType>
                <PublishAot>true</PublishAot>
                <FujuNativeDir>core</FujuNativeDir>
                <FujuSvgText>false</FujuSvgText>
              </PropertyGroup>
              <ItemGroup><FujuNativeArchive Include="early" Root="first/" /></ItemGroup>
              <Import Project="{targets}" />
              <ItemGroup><FujuNativeArchive Include="late" Root="second" /></ItemGroup>
            </Project>
            """);

        const string target = "x86_64-unknown-linux-gnu";
        string Archive(string root, string subdirectory, string module)
        {
            string path = Directory.CreateDirectory(Path.Combine(directory, root, subdirectory)).FullName;
            string archive = Path.Combine(path, "lib" + module + ".a");
            File.WriteAllText(archive, "");
            return archive;
        }

        string early = Archive("first", target, "early");
        string late = Archive("second", target, "late");
        var properties = new Dictionary<string, string> { ["RuntimeIdentifier"] = "linux-x64" };
        Evaluation Read() => MSBuild.Evaluate(project, properties, [], ["DirectPInvoke", "NativeLibrary"], target: "FujuNativeCheck");

        StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => Read()).Message, "sh native/build.sh " + target + " notext");
        string core = Archive("core", Path.Combine("variants", target + "-notext"), "fuju_native");
        Evaluation all = Read();
        CollectionAssert.AreEquivalent(new[] { "early", "fuju_native", "late" }, all.Items("DirectPInvoke"));
        CollectionAssert.AreEquivalent(new[] { early, core, late }, all.Items("NativeLibrary"));

        properties.Remove("RuntimeIdentifier");
        properties["NETCoreSdkRuntimeIdentifier"] = "ubuntu.24.04-x64";
        properties["NETCoreSdkPortableRuntimeIdentifier"] = "linux-x64";
        properties["FujuNativeEnabled"] = "false";
        Evaluation components = Read();
        CollectionAssert.AreEquivalent(new[] { "early", "late" }, components.Items("DirectPInvoke"));
        CollectionAssert.AreEquivalent(new[] { early, late }, components.Items("NativeLibrary"));
    }

    [TestMethod]
    public void AndroidWithoutASingleRidCollectsEachRequestedAbiVariantAndPresentOptionalComponent()
    {
        string directory = MSBuild.UniqueDirectory("AndroidArchives");
        string project = Path.Combine(directory, "Archives.proj");
        string targets = Path.Combine(MSBuild.Root, "native/build/Fuju.Native.Archives.targets");
        string package = Path.Combine(MSBuild.Root, "src/Fuju.Native/Fuju.Native.Package.targets");
        foreach (string rid in new[] { "android-arm64", "android-x64" })
        {
            string build = Directory.CreateDirectory(Path.Combine(directory, rid, "build")).FullName;
            File.Copy(package, Path.Combine(build, $"Fuju.Native.{rid}.targets"));
        }

        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup>
                <TargetPlatformIdentifier>android</TargetPlatformIdentifier>
                <AndroidApplication>true</AndroidApplication>
                <RuntimeIdentifiers>android-arm64;android-x64</RuntimeIdentifiers>
              </PropertyGroup>
              <Import Project="{targets}" />
              <Import Project="android-arm64/build/Fuju.Native.android-arm64.targets" />
              <Import Project="android-x64/build/Fuju.Native.android-x64.targets" />
              <ItemGroup>
                <FujuNativeArchive Include="codec" Root="{directory}" />
                <FujuNativeArchive Include="optional" Root="{directory}" Required="false" />
              </ItemGroup>
            </Project>
            """);

        const string arm = "aarch64-linux-android";
        const string x64 = "x86_64-linux-android";
        string Library(string root, string subdirectory, string module, string abi)
        {
            string path = Path.Combine(Directory.CreateDirectory(Path.Combine(directory, root, subdirectory)).FullName, "lib" + module + ".so");
            File.WriteAllText(path, "");
            return path + "|" + abi;
        }

        string armCore = Library("android-arm64/native", arm, "fuju_native", "arm64-v8a");
        string x64Core = Library("android-x64/native", x64, "fuju_native", "x86_64");
        string armCodec = Library("", arm, "codec", "arm64-v8a");
        string x64Codec = Library("", x64, "codec", "x86_64");
        // The optional component is built for one ABI only: the other leaves it out without an error.
        string armOptional = Library("", arm, "optional", "arm64-v8a");
        var properties = new Dictionary<string, string>();
        List<string> Read() =>
            MSBuild.Evaluate(project, properties, [], ["AndroidNativeLibrary"], target: "FujuNativeCheck").Items("AndroidNativeLibrary", "Abi");

        CollectionAssert.AreEquivalent(new[] { armCore, armCodec, armOptional, x64Core, x64Codec }, Read());

        properties["RuntimeIdentifiers"] = "android-x64";
        CollectionAssert.AreEquivalent(new[] { x64Core, x64Codec }, Read());

        // Without SVG text each package's library comes from its variant, which is required.
        properties.Remove("RuntimeIdentifiers");
        properties["FujuSvgText"] = "false";
        string missing = Path.Combine(directory, "android-arm64", "native", "variants", arm + "-notext", "libfuju_native.so");
        StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => Read()).Message, "Missing Android native library " + missing);
        string armText = Library(Path.Combine("android-arm64", "native", "variants"), arm + "-notext", "fuju_native", "arm64-v8a");
        string x64Text = Library(Path.Combine("android-x64", "native", "variants"), x64 + "-notext", "fuju_native", "x86_64");
        CollectionAssert.AreEquivalent(new[] { armText, armCodec, armOptional, x64Text, x64Codec }, Read());

        properties.Remove("FujuSvgText");
        properties["FujuNativeEnabled"] = "false";
        CollectionAssert.AreEquivalent(new[] { armCodec, armOptional, x64Codec }, Read());
    }

    [TestMethod]
    public void FujuSceneRenderingDefaultsToTrueAndOptOutTrimsSceneSwitch()
    {
        Evaluation enabled = MSBuild.Evaluate(MSBuild.RepositoryApp, null, ["FujuSceneRendering"], ["RuntimeHostConfigurationOption"]);
        Assert.AreEqual("true", enabled.Property("FujuSceneRendering"));
        CollectionAssert.Contains(enabled.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.SceneRendering.IsSupported|true");
        CollectionAssert.Contains(enabled.Items("RuntimeHostConfigurationOption", "Trim"), "Fuju.SceneRendering.IsSupported|true");

        Evaluation disabled = MSBuild.Evaluate(MSBuild.RepositoryApp,
            new Dictionary<string, string> { ["FujuSceneRendering"] = "false" },
            [], ["RuntimeHostConfigurationOption"]);
        CollectionAssert.Contains(disabled.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.SceneRendering.IsSupported|false");
        CollectionAssert.Contains(disabled.Items("RuntimeHostConfigurationOption", "Trim"), "Fuju.SceneRendering.IsSupported|true");
    }
}
