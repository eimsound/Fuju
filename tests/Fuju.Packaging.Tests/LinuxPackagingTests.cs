using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Fuju.Linux.Packaging;

namespace Fuju.Packaging.Tests;

/// <summary>
/// Fuju.Linux's application id (Fuju.Linux.ApplicationId.targets) and what packaging writes besides the executable
/// (Fuju.Linux.Packaging.targets and .cs): the icons, the desktop entry, the metainfo and the Flatpak manifest. The
/// targets that write them need neither Linux nor a published executable, so these run on every system; the tarball
/// and the launched application are checked by tools/delivery/e2e-linux.sh.
/// </summary>
[TestClass]
public sealed class LinuxPackagingTests
{
    private static readonly string[] IconSizes = ["16", "24", "32", "48", "64", "128", "256", "512"];

    private static string Src(string path) => Path.Combine(MSBuild.Root, "src", path);

    /// <summary>A project outside the repository that imports the core's and Fuju.Linux's build files, as an application's package references do.</summary>
    private static string LinuxApp(string name, string properties = "")
    {
        string path = Path.Combine(MSBuild.UniqueDirectory(name), name + ".csproj");
        File.WriteAllText(path, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType>"
            + "<RuntimeIdentifier>linux-arm64</RuntimeIdentifier><PublishAot>true</PublishAot>" + properties + "</PropertyGroup>"
            + "<Import Project=\"" + Src("Fuju/build/Fuju.targets") + "\" />"
            + "<Import Project=\"" + Src("Fuju.Linux/build/Fuju.Linux.targets") + "\" /></Project>");
        return path;
    }

    /// <summary>Runs the targets that write share/ and the manifest into a package directory of the project's own, and returns it.</summary>
    private static string Package(string project, Dictionary<string, string>? properties = null)
    {
        string directory = Path.Combine(Path.GetDirectoryName(project)!, "package") + "/";
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
        properties ??= [];
        properties["FujuPackageDir"] = directory;
        MSBuild.Evaluate(project, properties, ["FujuApplicationId"], target: "FujuLinuxDesktopFiles;FujuLinuxFlatpakManifest");
        return directory;
    }

    private static string TestIcon(string name, int size)
    {
        // Opaque blue with a transparent border a quarter of the size wide, so that resizing is visible at the edges.
        var image = new Rgba(size, size);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside = x >= size / 4 && x < size * 3 / 4 && y >= size / 4 && y < size * 3 / 4;
                int i = (y * size + x) * 4;
                image.Pixels[i] = inside ? (byte)0 : (byte)255; // the transparent pixels' colour must not bleed in
                image.Pixels[i + 1] = inside ? (byte)120 : (byte)255;
                image.Pixels[i + 2] = inside ? (byte)212 : (byte)255;
                image.Pixels[i + 3] = inside ? (byte)255 : (byte)0;
            }
        }

        string path = Path.Combine(MSBuild.UniqueDirectory("icon"), name);
        File.WriteAllBytes(path, Png.Encode(image));
        return path;
    }

    [TestMethod]
    public void TheDeclaredNameReachesTheProgramOnlyWhenOneIsDeclared()
    {
        Evaluation named = MSBuild.Evaluate(LinuxApp("Named", "<AssemblyName>notes</AssemblyName><FujuAppName>Notes &amp; Lists</FujuAppName>"),
            null, ["FujuAppName"], ["RuntimeHostConfigurationOption"]);
        CollectionAssert.Contains(named.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Linux.AppName|Notes & Lists");

        // Without one the program falls back to the executable's name itself.
        Evaluation unnamed = MSBuild.Evaluate(LinuxApp("Unnamed", "<AssemblyName>notes</AssemblyName>"), null, ["FujuAppName"], ["RuntimeHostConfigurationOption"]);
        Assert.IsFalse(unnamed.Items("RuntimeHostConfigurationOption").Exists(item => item.StartsWith("Fuju.Linux.AppName", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow("", "", "My App.Core-2", "com.example.My_App.Core-2")]
    [DataRow("", "com.example.notes", "Notes", "com.example.notes")]
    [DataRow("org.example.Notes", "com.example.other", "Notes", "org.example.Notes")]
    public void TheApplicationIdDefaultsFromTheBundleIdentifierOrTheAssemblyName(string own, string bundle, string assembly, string expected)
    {
        string properties = "<AssemblyName>" + assembly + "</AssemblyName>"
            + (own.Length != 0 ? "<FujuApplicationId>" + own + "</FujuApplicationId>" : "")
            + (bundle.Length != 0 ? "<FujuBundleIdentifier>" + bundle + "</FujuBundleIdentifier>" : "");
        Evaluation app = MSBuild.Evaluate(LinuxApp("IdDefault", properties), null, ["FujuApplicationId"], ["RuntimeHostConfigurationOption"], target: "FujuCheckApplicationId");
        Assert.AreEqual(expected, app.Property("FujuApplicationId"));
        CollectionAssert.Contains(app.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Linux.ApplicationId|" + expected);
    }

    [TestMethod]
    [DataRow("", "", "Notes", "com.example.Notes")]
    [DataRow("", "", "My App.Core-2", "com.example.My_App.Core-2")]
    [DataRow("", "", "Tool.3d", "com.example.Tool._3d")]
    [DataRow("", "com.example.notes", "Notes", "com.example.notes")]
    [DataRow("", "com.my-company.note-app", "Notes", "com.my_company.note-app")]
    [DataRow("", "com.example.2048", "Notes", "com.example._2048")]
    [DataRow("org.example.Notes", "com.example.other", "Notes", "org.example.Notes")]
    public void DerivedApplicationIdMatchesTheTargetsRules(string own, string bundle, string assembly, string expected)
    {
        string value = own.Length != 0 ? own : bundle.Length != 0 ? bundle : "com.example." + assembly;
        if (own.Length == 0)
        {
            value = Regex.Replace(value, "[^A-Za-z0-9_.-]", "_");
            value = Regex.Replace(value, @"-(?=.*\.)", "_");
            value = Regex.Replace(value, @"(^|\.)([0-9])", "$1_$2");
        }

        Assert.AreEqual(expected, value);
    }

    [TestMethod]
    public void ValidIdPassesMSBuildCheckAndInvalidIdStopsTheBuild()
    {
        Evaluation app = MSBuild.Evaluate(LinuxApp("IdValid", "<FujuApplicationId>org.example.my-notes</FujuApplicationId>"), null, ["FujuApplicationId"], target: "FujuCheckApplicationId");
        Assert.AreEqual("org.example.my-notes", app.Property("FujuApplicationId"));

        var failure = Assert.ThrowsExactly<InvalidOperationException>(() =>
            MSBuild.Evaluate(LinuxApp("IdInvalid", "<FujuApplicationId>org.my-company.Notes</FujuApplicationId>"), null, ["FujuApplicationId"], target: "FujuCheckApplicationId"));
        StringAssert.Contains(failure.Message, "FujuApplicationId is 'org.my-company.Notes', which is not a valid application id");
    }

    [TestMethod]
    [DataRow("org.example.Notes", true)]
    [DataRow("org.example.my-notes", true)]
    [DataRow("io.github.some_one.Notes2", true)]
    [DataRow("_1.a.b", true)]
    [DataRow("a.b.-c", true)]
    [DataRow("org.example", false)]
    [DataRow("Notes", false)]
    [DataRow("org.my-company.Notes", false)]
    [DataRow("org.example.2048", false)]
    [DataRow("org..Notes", false)]
    [DataRow(".org.example.Notes", false)]
    [DataRow("org.example.Notes.", false)]
    [DataRow("org.example.Nötes", false)]
    [DataRow("org.example.My Notes", false)]
    public void ApplicationIdPatternMatchesFlatpakRules(string id, bool expectedValid)
    {
        string targets = File.ReadAllText(Src("Fuju.Linux/build/Fuju.Linux.ApplicationId.targets"));
        Match match = Regex.Match(targets, @"IsMatch\('\$\(FujuApplicationId\)', '([^']+)'\)");
        Assert.IsTrue(match.Success, "pattern present in Fuju.Linux.ApplicationId.targets");
        bool valid = id.Length <= 255 && Regex.IsMatch(id, match.Groups[1].Value);
        Assert.AreEqual(expectedValid, valid, id);
    }

    [TestMethod]
    public void TooLongIdPatternIsRejected()
    {
        string id = "org.example." + new string('a', 244);
        Assert.AreEqual(256, id.Length);
        string targets = File.ReadAllText(Src("Fuju.Linux/build/Fuju.Linux.ApplicationId.targets"));
        StringAssert.Contains(targets, "$(FujuApplicationId.Length) &lt;= 255");
        Match match = Regex.Match(targets, @"IsMatch\('\$\(FujuApplicationId\)', '([^']+)'\)");
        Assert.IsTrue(Regex.IsMatch(id, match.Groups[1].Value));
        Assert.IsFalse(id.Length <= 255);
    }

    [TestMethod]
    public void AnInvalidBundleIdentifierIsNamedInTheError()
    {
        var failure = Assert.ThrowsExactly<InvalidOperationException>(() =>
            MSBuild.Evaluate(LinuxApp("IdFromBundle", "<FujuBundleIdentifier>example.notes</FujuBundleIdentifier>"), null, ["FujuApplicationId"], target: "FujuCheckApplicationId"));
        StringAssert.Contains(failure.Message, "FujuApplicationId (from FujuBundleIdentifier 'example.notes') is 'example.notes'");
    }

    [TestMethod]
    public void TheTemplatesIdIsItsBundleIdentifier()
    {
        // dotnet new fuju -n Hello: the template's bundle identifier com.example.<name in lower case> is a valid id as it is.
        string csproj = File.ReadAllText(Src("Fuju.Templates/content/fuju/FujuApp/FujuApp.csproj"));
        StringAssert.Contains(csproj, "<FujuBundleIdentifier>com.example.fujuappbundle</FujuBundleIdentifier>");
        Evaluation app = MSBuild.Evaluate(LinuxApp("Hello", "<FujuBundleIdentifier>com.example.hello</FujuBundleIdentifier>"), null, ["FujuApplicationId"], target: "FujuCheckApplicationId");
        Assert.AreEqual("com.example.hello", app.Property("FujuApplicationId"));
    }

    [TestMethod]
    public void ThePackageNamesItsFilesAfterTheIdAndDescribesTheApplication()
    {
        string extras = MSBuild.UniqueDirectory("notes-extra");
        string extraEntry = Path.Combine(extras, "entry.txt");
        File.WriteAllText(extraEntry, "MimeType=text/plain;\n");
        string extraMetainfo = Path.Combine(extras, "metainfo.xml");
        File.WriteAllText(extraMetainfo, "<!-- extra --><screenshots><screenshot type=\"default\"><image>https://example.org/s.png</image></screenshot></screenshots>\n<keywords><keyword>notes</keyword></keywords>");
        string project = LinuxApp("Notes", "<Version>2.1.0-beta</Version><FujuAppName>Notes &amp; Lists</FujuAppName><FujuApplicationId>org.example.Notes</FujuApplicationId>"
            + "<FujuAppSummary>Write notes &lt;fast&gt;</FujuAppSummary><FujuAppDescription>First paragraph,\nwrapped.\n\nSecond one.</FujuAppDescription>"
            + "<PackageLicenseExpression>MIT</PackageLicenseExpression><Company>Example Ltd</Company><PackageProjectUrl>https://example.org/notes</PackageProjectUrl>"
            + "<FujuAppReleaseDate>2026-11-01</FujuAppReleaseDate><FujuLinuxCategories>Office;Utility</FujuLinuxCategories><FujuLinuxKeywords>notes;lists;</FujuLinuxKeywords>"
            + "<FujuDesktopEntry>" + extraEntry + "</FujuDesktopEntry><FujuMetainfo>" + extraMetainfo + "</FujuMetainfo>");
        string package = Package(project, new() { ["FujuIcon"] = TestIcon("notes-icon.png", 1024) });
        string share = Path.Combine(package, "Notes & Lists-2.1.0-linux-arm64", "share");

        string entry = File.ReadAllText(Path.Combine(share, "applications", "org.example.Notes.desktop"));
        Assert.AreEqual("[Desktop Entry]\nType=Application\nVersion=1.5\nName=Notes & Lists\nComment=Write notes <fast>\nExec=Notes\nIcon=org.example.Notes\nTerminal=false\n"
            + "Categories=Office;Utility;\nKeywords=notes;lists;\nStartupWMClass=org.example.Notes\nMimeType=text/plain;\n", entry);

        XElement component = XDocument.Load(Path.Combine(share, "metainfo", "org.example.Notes.metainfo.xml")).Root!;
        Assert.AreEqual("desktop-application", component.Attribute("type")!.Value);
        Assert.AreEqual("org.example.Notes", component.Element("id")!.Value);
        Assert.AreEqual("CC0-1.0", component.Element("metadata_license")!.Value);
        Assert.AreEqual("MIT", component.Element("project_license")!.Value);
        Assert.AreEqual("Notes & Lists", component.Element("name")!.Value);
        Assert.AreEqual("Write notes <fast>", component.Element("summary")!.Value);
        CollectionAssert.AreEqual(new[] { "First paragraph, wrapped.", "Second one." }, component.Element("description")!.Elements("p").Select(p => p.Value).ToArray());
        Assert.AreEqual("org.example", component.Element("developer")!.Attribute("id")!.Value);
        Assert.AreEqual("Example Ltd", component.Element("developer")!.Element("name")!.Value);
        Assert.AreEqual("https://example.org/notes", component.Elements("url").Single(u => u.Attribute("type")!.Value == "homepage").Value);
        Assert.AreEqual("org.example.Notes.desktop", component.Elements("launchable").Single(l => l.Attribute("type")!.Value == "desktop-id").Value);
        Assert.AreEqual("Notes", component.Element("provides")!.Element("binary")!.Value);
        Assert.AreEqual("oars-1.1", component.Element("content_rating")!.Attribute("type")!.Value);
        XElement release = component.Element("releases")!.Element("release")!;
        Assert.AreEqual("2.1.0", release.Attribute("version")!.Value);
        Assert.AreEqual("2026-11-01", release.Attribute("date")!.Value);
        Assert.AreEqual("https://example.org/s.png", component.Element("screenshots")!.Element("screenshot")!.Element("image")!.Value);
        Assert.AreEqual("notes", component.Element("keywords")!.Element("keyword")!.Value);

        // Every size from the 1024 x 1024 PNG, resized and named after the id; nothing else.
        string hicolor = Path.Combine(share, "icons", "hicolor");
        CollectionAssert.AreEquivalent(IconSizes.Select(s => s + "x" + s + "/apps/org.example.Notes.png").ToArray(),
            Directory.GetFiles(hicolor, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(hicolor, f).Replace('\\', '/')).ToArray());
        foreach (string size in IconSizes)
        {
            Rgba icon = Png.Decode(File.ReadAllBytes(Path.Combine(hicolor, size + "x" + size, "apps", "org.example.Notes.png")));
            int n = int.Parse(size, System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual(n, icon.Width);
            Assert.AreEqual(n, icon.Height);
            int centre = (n / 2 * n + n / 2) * 4;
            CollectionAssert.AreEqual(new byte[] { 0, 120, 212, 255 }, icon.Pixels[centre..(centre + 4)], size);
            CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 0 }, icon.Pixels[0..4], size);
        }

        // The Flatpak manifest next to the tree (its contents: TheFlatpakManifestInstallsThePackageOnTheFreedesktopRuntime).
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(package, "org.example.Notes.json")));
        JsonElement root = manifest.RootElement;
        Assert.AreEqual("org.example.Notes", root.GetProperty("id").GetString());
        Assert.AreEqual("Notes", root.GetProperty("command").GetString());
    }

    [TestMethod]
    public void WithoutSettingsTheMetainfoHasItsDefaults()
    {
        string package = Package(LinuxApp("Plain", "<Version>1.0.0</Version>"), new() { ["FujuAppReleaseDate"] = "2026-01-02" });
        string share = Path.Combine(package, "Plain-1.0.0-linux-arm64", "share");
        string entry = File.ReadAllText(Path.Combine(share, "applications", "com.example.Plain.desktop"));
        Assert.AreEqual("[Desktop Entry]\nType=Application\nVersion=1.5\nName=Plain\nExec=Plain\nIcon=com.example.Plain\nTerminal=false\n"
            + "Categories=Utility;\nStartupWMClass=com.example.Plain\n", entry, "no Comment without a summary of the application's own");

        XElement component = XDocument.Load(Path.Combine(share, "metainfo", "com.example.Plain.metainfo.xml")).Root!;
        Assert.AreEqual("An application made with Fuju", component.Element("summary")!.Value);
        Assert.AreEqual("An application made with Fuju", component.Element("description")!.Element("p")!.Value);
        Assert.IsNull(component.Element("project_license"));
        Assert.IsNull(component.Element("developer"), "Company and Authors are only the assembly name");
        Assert.IsNull(component.Element("url"));
        Assert.AreEqual("1.0.0", component.Element("releases")!.Element("release")!.Attribute("version")!.Value);

        // The default icon: the SVG as the scalable icon and every PNG size from its rendering.
        string hicolor = Path.Combine(share, "icons", "hicolor");
        Assert.AreEqual(File.ReadAllText(Src("Fuju.Linux/build/Fuju.Linux.DefaultIcon.svg")), File.ReadAllText(Path.Combine(hicolor, "scalable", "apps", "com.example.Plain.svg")));
        foreach (string size in IconSizes)
            Assert.AreEqual(int.Parse(size, System.Globalization.CultureInfo.InvariantCulture), Png.Decode(File.ReadAllBytes(Path.Combine(hicolor, size + "x" + size, "apps", "com.example.Plain.png"))).Width);
    }

    [TestMethod]
    public void AnSvgIconIsTheScalableIconAndIsRenderedWhereRsvgConvertIsInstalled()
    {
        string svg = Path.Combine(MSBuild.UniqueDirectory("svg-icon"), "own-icon.svg");
        File.WriteAllText(svg, "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"64\" height=\"64\"><rect width=\"64\" height=\"64\" fill=\"#107C10\"/></svg>");
        string package = Package(LinuxApp("Svg", "<Version>1.0.0</Version>"), new Dictionary<string, string> { ["FujuIcon"] = svg });
        string hicolor = Path.Combine(package, "Svg-1.0.0-linux-arm64", "share", "icons", "hicolor");
        Assert.AreEqual(File.ReadAllText(svg), File.ReadAllText(Path.Combine(hicolor, "scalable", "apps", "com.example.Svg.svg")));

        bool rsvg = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Any(d => File.Exists(Path.Combine(d, "rsvg-convert")));
        string[] pngs = Directory.GetDirectories(hicolor).Select(Path.GetFileName).Where(d => d != "scalable").ToArray()!;
        if (!rsvg)
        {
            Assert.AreEqual(0, pngs.Length, "without rsvg-convert only the scalable icon");
            return;
        }

        CollectionAssert.AreEquivalent(IconSizes.Select(s => s + "x" + s).ToArray(), pngs);
        Rgba large = Png.Decode(File.ReadAllBytes(Path.Combine(hicolor, "512x512", "apps", "com.example.Svg.png")));
        int centre = (256 * 512 + 256) * 4;
        CollectionAssert.AreEqual(new byte[] { 0x10, 0x7C, 0x10, 255 }, large.Pixels[centre..(centre + 4)]);
    }

    [TestMethod]
    public void AnIconSmallerThanASizeIsNotEnlarged()
    {
        string package = Package(LinuxApp("Small", "<Version>1.0.0</Version>"), new() { ["FujuIcon"] = TestIcon("small-icon.png", 64) });
        string hicolor = Path.Combine(package, "Small-1.0.0-linux-arm64", "share", "icons", "hicolor");
        CollectionAssert.AreEquivalent(new[] { "16x16", "24x24", "32x32", "48x48", "64x64" }, Directory.GetDirectories(hicolor).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public void AnIconThatIsNotSquareStopsTheBuild()
    {
        string path = Path.Combine(MSBuild.UniqueDirectory("wide-icon"), "wide-icon.png");
        File.WriteAllBytes(path, Png.Encode(new Rgba(64, 32)));
        var failure = Assert.ThrowsExactly<InvalidOperationException>(() => Package(LinuxApp("Wide", "<Version>1.0.0</Version>"), new() { ["FujuIcon"] = path }));
        StringAssert.Contains(failure.Message, "is 64 x 32; an icon must be square");
    }

    [TestMethod]
    public void TheFlatpakManifestInstallsThePackageOnTheFreedesktopRuntime()
    {
        string project = LinuxApp("Flat", "<Version>1.0.0</Version><FujuApplicationId>org.example.Flat</FujuApplicationId>");
        string package = Path.Combine(Path.GetDirectoryName(project)!, "package") + "/";
        Directory.CreateDirectory(package);
        // A stand-in for the tarball, so that the manifest takes it and its checksum.
        File.WriteAllText(Path.Combine(package, "Flat-1.0.0-linux-arm64.tar.gz"), "tarball");
        MSBuild.Evaluate(project, new Dictionary<string, string> { ["FujuPackageDir"] = package, ["FujuFlatpakFinishArgs"] = "--filesystem=xdg-documents" }, ["FujuApplicationId"], target: "FujuLinuxFlatpakManifest");

        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(package, "org.example.Flat.json")));
        JsonElement root = manifest.RootElement;
        Assert.AreEqual("org.example.Flat", root.GetProperty("id").GetString());
        Assert.AreEqual("org.freedesktop.Platform", root.GetProperty("runtime").GetString());
        Assert.AreEqual("26.08", root.GetProperty("runtime-version").GetString());
        Assert.AreEqual("org.freedesktop.Sdk", root.GetProperty("sdk").GetString());
        Assert.AreEqual("Flat", root.GetProperty("command").GetString());
        CollectionAssert.AreEqual(new[] { "--socket=wayland", "--socket=fallback-x11", "--share=ipc", "--device=dri", "--talk-name=org.a11y.Bus", "--filesystem=xdg-documents" },
            root.GetProperty("finish-args").EnumerateArray().Select(a => a.GetString()).ToArray());
        JsonElement module = root.GetProperty("modules").EnumerateArray().Single();
        Assert.AreEqual("simple", module.GetProperty("buildsystem").GetString());
        CollectionAssert.AreEqual(new[] { "install -Dm755 bin/'Flat' /app/bin/'Flat'", "mkdir -p /app/share", "cp -R share/. /app/share/" },
            module.GetProperty("build-commands").EnumerateArray().Select(a => a.GetString()).ToArray());
        JsonElement source = module.GetProperty("sources").EnumerateArray().Single();
        Assert.AreEqual("archive", source.GetProperty("type").GetString());
        Assert.AreEqual("Flat-1.0.0-linux-arm64.tar.gz", source.GetProperty("path").GetString());
        Assert.AreEqual(0, source.GetProperty("strip-components").GetInt32());
        Assert.AreEqual(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("tarball"u8)), source.GetProperty("sha256").GetString());
        Assert.AreEqual("aarch64", source.GetProperty("only-arches").EnumerateArray().Single().GetString());

        // Without a tarball, from the tree; FujuFlatpak=false: none.
        MSBuild.Evaluate(project, new Dictionary<string, string> { ["FujuPackageDir"] = package, ["FujuLinuxArchive"] = "none", ["RuntimeIdentifier"] = "linux-x64" }, ["FujuApplicationId"], target: "FujuLinuxFlatpakManifest");
        using (JsonDocument tree = JsonDocument.Parse(File.ReadAllText(Path.Combine(package, "org.example.Flat.json"))))
        {
            JsonElement dir = tree.RootElement.GetProperty("modules")[0].GetProperty("sources")[0];
            Assert.AreEqual("dir", dir.GetProperty("type").GetString());
            Assert.AreEqual("Flat-1.0.0-linux-x64", dir.GetProperty("path").GetString());
            Assert.AreEqual("x86_64", dir.GetProperty("only-arches")[0].GetString());
        }

        File.Delete(Path.Combine(package, "org.example.Flat.json"));
        MSBuild.Evaluate(project, new Dictionary<string, string> { ["FujuPackageDir"] = package, ["FujuFlatpak"] = "false" }, ["FujuApplicationId"], target: "FujuLinuxFlatpakManifest");
        Assert.IsFalse(File.Exists(Path.Combine(package, "org.example.Flat.json")));
    }

    [TestMethod]
    public void DisablingFujuAccessibilityTrimsTheSwitchAndOmitsTheA11yBusFromFlatpak()
    {
        string enabledProject = LinuxApp("A11yOn", "<Version>1.0.0</Version><FujuApplicationId>org.example.A11yOn</FujuApplicationId>");
        Evaluation enabled = MSBuild.Evaluate(enabledProject, null, ["FujuAccessibility", "FujuNativeRequired"], ["RuntimeHostConfigurationOption"]);
        Assert.AreEqual("true", enabled.Property("FujuAccessibility"));
        Assert.AreEqual("true", enabled.Property("FujuNativeRequired"));
        CollectionAssert.Contains(enabled.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Accessibility.IsSupported|true");
        CollectionAssert.Contains(enabled.Items("RuntimeHostConfigurationOption", "Trim"), "Fuju.Accessibility.IsSupported|true");

        string disabledProject = LinuxApp("A11yOff", "<Version>1.0.0</Version><FujuApplicationId>org.example.A11yOff</FujuApplicationId><FujuAccessibility>false</FujuAccessibility>");
        Evaluation disabled = MSBuild.Evaluate(disabledProject, null, ["FujuAccessibility", "FujuNativeRequired"], ["RuntimeHostConfigurationOption"]);
        Assert.AreEqual("false", disabled.Property("FujuAccessibility"));
        Assert.AreEqual("", disabled.Property("FujuNativeRequired"));
        CollectionAssert.Contains(disabled.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Accessibility.IsSupported|false");
        CollectionAssert.Contains(disabled.Items("RuntimeHostConfigurationOption", "Trim"), "Fuju.Accessibility.IsSupported|true");

        Evaluation inRepo = MSBuild.Evaluate(Path.Combine(MSBuild.Root, "samples/Counter/Counter.csproj"),
            new Dictionary<string, string> { ["RuntimeIdentifier"] = "linux-arm64", ["FujuAccessibility"] = "false" },
            ["FujuAccessibility", "FujuNativeRequired"], ["RuntimeHostConfigurationOption"]);
        Assert.AreEqual("true", inRepo.Property("FujuNativeRequired"), "Linux still requires fuju_native for wgpu and text");
        CollectionAssert.Contains(inRepo.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.Accessibility.IsSupported|false");

        string package = Path.Combine(Path.GetDirectoryName(disabledProject)!, "package") + "/";
        Directory.CreateDirectory(package);
        MSBuild.Evaluate(disabledProject, new Dictionary<string, string> { ["FujuPackageDir"] = package, ["FujuLinuxArchive"] = "none" },
            ["FujuApplicationId"], target: "FujuLinuxFlatpakManifest");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(package, "org.example.A11yOff.json")));
        CollectionAssert.AreEqual(new[] { "--socket=wayland", "--socket=fallback-x11", "--share=ipc", "--device=dri" },
            manifest.RootElement.GetProperty("finish-args").EnumerateArray().Select(a => a.GetString()).ToArray());
    }

    [TestMethod]
    public void TheDesktopEntryEscapesAndQuotesWhatItMust()
    {
        var app = new LinuxAppInfo { Id = "org.example.A", Executable = "My App", Name = "Back\\slash\nNew line", Summary = "S", Categories = "Utility", MetadataLicense = "CC0-1.0" };
        Assert.IsNull(app.Problem());
        string entry = app.DesktopEntry();
        StringAssert.Contains(entry, "Name=Back\\\\slash\\nNew line\n");
        StringAssert.Contains(entry, "Exec=\"My App\"\n");
        foreach (string bad in new[] { "a\"b", "a$b", "a%b", "a`b", "a\\b" })
            Assert.IsNotNull(new LinuxAppInfo { Executable = bad }.Problem(), bad);

        // A Comment of the application's own lines wins over the summary.
        app.SummaryGiven = true;
        app.DesktopEntryExtra = "Comment=Own\n";
        Assert.AreEqual(1, app.DesktopEntry().Split('\n').Count(l => l.StartsWith("Comment=", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheReleaseDateFollowsSourceDateEpoch()
    {
        Assert.AreEqual("2023-11-14", LinuxAppInfo.Today("1700000000"));
        Assert.AreEqual(DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), LinuxAppInfo.Today(null));
    }

    [TestMethod]
    public void PngsRoundTripAndResizeInPremultipliedAlpha()
    {
        var image = new Rgba(3, 2);
        byte[] pixels = [1, 2, 3, 4, 250, 251, 252, 253, 0, 0, 0, 0, 9, 8, 7, 255, 100, 0, 200, 128, 255, 255, 255, 255];
        pixels.CopyTo(image.Pixels, 0);
        CollectionAssert.AreEqual(pixels, Png.Decode(Png.Encode(image)).Pixels);

        // Half-opaque red beside transparent white, 2 x 1 to 1 x 1: the average is red at half the alpha, with no white in it.
        var pair = new Rgba(2, 1);
        new byte[] { 255, 0, 0, 128, 255, 255, 255, 0 }.CopyTo(pair.Pixels, 0);
        CollectionAssert.AreEqual(new byte[] { 255, 0, 0, 64 }, Resampler.Resize(pair, 1).Pixels);

        // A non-integer reduction weighs each source pixel by its coverage: 3 to 2, values 0, 90, 180 -> 30, 150.
        var row = new Rgba(3, 3);
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 3; x++)
                new byte[] { (byte)(x * 90), 0, 0, 255 }.CopyTo(row.Pixels, (y * 3 + x) * 4);
        Rgba two = Resampler.Resize(row, 2);
        Assert.AreEqual(30, two.Pixels[0]);
        Assert.AreEqual(150, two.Pixels[4]);
    }

    [TestMethod]
    public void TheDecoderReadsPalettesGreyAndInterlacedImages()
    {
        // Hand-made PNGs: a 2 x 2 palette image with tRNS, and the same as 8-bit grey with alpha, interlaced (Adam7).
        byte[] palette = BuildPng(2, 2, depth: 1, colour: 3, interlace: 0, [0, 0b0100_0000, 0, 0b1000_0000],
            ("PLTE", [255, 0, 0, 0, 0, 255]), ("tRNS", [255, 0]));
        Rgba p = Png.Decode(palette);
        CollectionAssert.AreEqual(new byte[] { 255, 0, 0, 255, 0, 0, 255, 0, 0, 0, 255, 0, 255, 0, 0, 255 }, p.Pixels);

        // Adam7 of a 2 x 2 image: pass 1 holds (0,0), pass 6 (1,0), pass 7 row (0..1, 1). Grey + alpha, 8 bits.
        byte[] interlaced = BuildPng(2, 2, depth: 8, colour: 4, interlace: 1, [0, 10, 11, /* pass 6 */ 0, 20, 21, /* pass 7 */ 0, 30, 31, 40, 41]);
        Rgba i = Png.Decode(interlaced);
        CollectionAssert.AreEqual(new byte[] { 10, 10, 10, 11, 20, 20, 20, 21, 30, 30, 30, 31, 40, 40, 40, 41 }, i.Pixels);
    }

    private static byte[] BuildPng(int width, int height, int depth, int colour, int interlace, byte[] scanlines, params (string Type, byte[] Data)[] chunks)
    {
        using var file = new MemoryStream();
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        byte[] header = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header, width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = (byte)depth;
        header[9] = (byte)colour;
        header[12] = (byte)interlace;
        Chunk(file, "IHDR", header);
        foreach ((string type, byte[] data) in chunks)
            Chunk(file, type, data);
        using var compressed = new MemoryStream();
        using (var zlib = new System.IO.Compression.ZLibStream(compressed, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(scanlines);
        Chunk(file, "IDAT", compressed.ToArray());
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    private static void Chunk(Stream file, string type, byte[] data)
    {
        // The decoder does not check CRCs, so a zero one does.
        byte[] length = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        file.Write(length);
        file.Write(System.Text.Encoding.ASCII.GetBytes(type));
        file.Write(data);
        file.Write(new byte[4]);
    }
}
