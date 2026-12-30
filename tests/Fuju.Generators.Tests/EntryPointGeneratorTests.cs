using System.Globalization;
namespace Fuju.Generators.Tests;

[TestClass]
public sealed class EntryPointGeneratorTests
{
    private static Dictionary<string, string> Build(string? rid = null, string? sdkRid = "osx-arm64", string outputType = "Exe", string? platform = null, string? generate = null, string? targetPlatform = null)
    {
        var properties = new Dictionary<string, string> { ["build_property.OutputType"] = outputType };
        if (rid is not null)
            properties["build_property.RuntimeIdentifier"] = rid;
        if (targetPlatform is not null)
            properties["build_property.TargetPlatformIdentifier"] = targetPlatform;
        if (sdkRid is not null)
            properties["build_property.NETCoreSdkRuntimeIdentifier"] = sdkRid;
        if (platform is not null)
            properties["build_property.FujuPlatform"] = platform;
        if (generate is not null)
            properties["build_property.FujuGenerateEntryPoint"] = generate;
        return properties;
    }

    private static (Compilation Output, Dictionary<string, string> Sources) Generate(IReadOnlyDictionary<string, string> properties, params string[] sources)
    {
        OutputKind kind = properties.TryGetValue("build_property.OutputType", out string? type) && type == "Exe"
            ? OutputKind.ConsoleApplication
            : OutputKind.DynamicallyLinkedLibrary;
        var (output, result) = Harness.Generate(Harness.Compile(sources, kind), properties, new EntryPointGenerator());
        return (output, Harness.Sources(result));
    }

    [TestMethod]
    public void MacOSMainCreatesApplePlatformAndRunsTheApp()
    {
        var (output, sources) = Generate(Build(rid: "osx-arm64"), Fakes.App, Fakes.Platform("Fuju.Apple.ApplePlatform"));

        string source = sources[EntryPointGenerator.HintName];
        StringAssert.Contains(source, "using var platform = new global::Fuju.Apple.ApplePlatform();");
        StringAssert.Contains(source, "return global::Fuju.App.Run(new global::MyApp.TodoApp(), platform);");
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void WindowsMainNamesOnlyTheWindowsPlatform()
    {
        // Both platforms referenced: the target decides, and only its type appears in the output.
        var (output, sources) = Generate(
            Build(rid: "win-x64"), Fakes.App, Fakes.Platform("Fuju.Apple.ApplePlatform"), Fakes.Platform("Fuju.Windows.WindowsPlatform", disposable: false));

        string source = sources[EntryPointGenerator.HintName];
        StringAssert.Contains(source, "new global::Fuju.Windows.WindowsPlatform()");
        StringAssert.Contains(source, "    [global::System.STAThread]\n    private static int Main()\n", "OLE needs a single-threaded apartment.");
        Assert.IsFalse(source.Contains("Apple", StringComparison.Ordinal));
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void TheSelectedPlatformControlsGenerationAndDiagnosticsEvenWhenBuildPropertiesChange()
    {
        var properties = Build(rid: "linux-x64", platform: "macos", targetPlatform: "ios");
        properties["build_property._FujuAppPlatform"] = "windows";
        var (output, sources) = Generate(properties, Fakes.App, Fakes.Platform("Fuju.Windows.WindowsPlatform"));
        StringAssert.Contains(sources[EntryPointGenerator.HintName], "new global::Fuju.Windows.WindowsPlatform()");
        Harness.AssertCompiles(output);

        properties["build_property._FujuAppPlatformSource"] = "target platform Windows";
        Diagnostic missing = Harness.Analyze([Fakes.App], properties, kind: OutputKind.ConsoleApplication).Single();
        Assert.AreEqual("FUJU0012", missing.Id);
        StringAssert.Contains(missing.GetMessage(CultureInfo.InvariantCulture), "target platform Windows");
        StringAssert.Contains(missing.GetMessage(CultureInfo.InvariantCulture), "Fuju.Windows.WindowsPlatform");

        properties["build_property._FujuAppPlatform"] = "amiga";
        properties["build_property._FujuAppPlatformSource"] = "FujuPlatform=amiga";
        Diagnostic unknown = Harness.Analyze([Fakes.App], properties, kind: OutputKind.ConsoleApplication).Single();
        Assert.AreEqual("FUJU0013", unknown.Id);
        StringAssert.Contains(unknown.GetMessage(CultureInfo.InvariantCulture), "FujuPlatform=amiga");
    }

    [TestMethod]
    [DataRow("Windows", "Fuju.Windows.WindowsPlatform")]
    [DataRow("macos", "Fuju.Apple.ApplePlatform")]
    [DataRow("linux", "Fuju.Linux.LinuxPlatform")]
    [DataRow("browser", "Fuju.Web.WebPlatform")]
    public void WithoutSdkSelectionTheFrameworkPrecedesTheBuildHost(string platform, string type)
    {
        var properties = Build(targetPlatform: platform, sdkRid: "linux-x64");
        Diagnostic missing = Harness.Analyze([Fakes.App], properties, kind: OutputKind.ConsoleApplication).Single();
        Assert.AreEqual("FUJU0012", missing.Id);
        StringAssert.Contains(missing.GetMessage(CultureInfo.InvariantCulture), "target platform " + platform);
        StringAssert.Contains(missing.GetMessage(CultureInfo.InvariantCulture), type);
    }

    [TestMethod]
    public void WithoutARuntimeIdentifierTheSdksOwnDecides()
    {
        var (_, mac) = Generate(Build(sdkRid: "osx-arm64"), Fakes.App, Fakes.Platform("Fuju.Apple.ApplePlatform"), Fakes.Platform("Fuju.Windows.WindowsPlatform"));
        StringAssert.Contains(mac[EntryPointGenerator.HintName], "Fuju.Apple.ApplePlatform");

        var (_, windows) = Generate(Build(sdkRid: "win-arm64"), Fakes.App, Fakes.Platform("Fuju.Apple.ApplePlatform"), Fakes.Platform("Fuju.Windows.WindowsPlatform"));
        StringAssert.Contains(windows[EntryPointGenerator.HintName], "Fuju.Windows.WindowsPlatform");
    }

    [TestMethod]
    public void FujuPlatformOverridesTheRuntimeIdentifier()
    {
        var (_, sources) = Generate(Build(rid: "osx-arm64", platform: "linux"), Fakes.App, Fakes.Platform("Fuju.Linux.LinuxPlatform"));
        StringAssert.Contains(sources[EntryPointGenerator.HintName], "new global::Fuju.Linux.LinuxPlatform()");
    }

    [TestMethod]
    public void AndroidGeneratesAMainActivity()
    {
        string stubs = """
            namespace Android.App
            {
                [System.AttributeUsage(System.AttributeTargets.Class)]
                public sealed class ActivityAttribute : System.Attribute
                {
                    public bool MainLauncher { get; set; }
                    public bool Exported { get; set; }
                    public Android.Content.PM.ConfigChanges ConfigurationChanges { get; set; }
                    public Android.Content.PM.LaunchMode LaunchMode { get; set; }
                }

                [System.AttributeUsage(System.AttributeTargets.Class, AllowMultiple = true)]
                public sealed class IntentFilterAttribute(string[] actions) : System.Attribute
                {
                    public string[] Actions { get; } = actions;
                    public string[]? Categories { get; set; }
                    public string? DataMimeType { get; set; }
                }
            }
            namespace Android.Content.PM
            {
                [System.Flags]
                public enum ConfigChanges
                {
                    Locale = 512,
                    LayoutDirection = 1024,
                    Orientation = 1,
                    ScreenSize = 2,
                    ScreenLayout = 4,
                    SmallestScreenSize = 8,
                    UiMode = 16,
                    Density = 32,
                    Keyboard = 64,
                    KeyboardHidden = 128,
                    FontScale = 256,
                }

                public enum LaunchMode
                {
                    Multiple,
                    SingleTop,
                    SingleTask,
                }
            }
            namespace Fuju.Android
            {
                public abstract class FujuActivity
                {
                    protected abstract Fuju.App CreateApp();
                    protected virtual System.Type WindowActivity => GetType();
                }
            }
            """;
        string platform = Fakes.Platform("Fuju.Android.AndroidPlatform");
        var (output, sources) = Generate(Build(rid: "android-arm64", outputType: "Library"), Fakes.App, platform, stubs);

        string activity = sources[EntryPointGenerator.HintName];
        StringAssert.Contains(activity, "public sealed class MainActivity : global::Fuju.Android.FujuActivity");
        StringAssert.Contains(activity, "CreateApp() => new global::MyApp.TodoApp()");
        AttributeData manifest = output.GetTypeByMetadataName("Fuju.Generated.MainActivity")!.GetAttributes()
            .Single(a => a.AttributeClass?.Name == "ActivityAttribute");
        var settings = manifest.NamedArguments.ToDictionary(pair => pair.Key, pair => pair.Value.Value);
        Assert.AreEqual(true, settings["MainLauncher"]);
        Assert.AreEqual(true, settings["Exported"]);
        Assert.AreEqual(0x7ff, settings["ConfigurationChanges"], "The activity handles all eleven changes in the Android stub.");
        Harness.AssertCompiles(output);

        // An application that declares document types: one task, an activity for its other windows, and intent filters with their media types, each once.
        Dictionary<string, string> documents = Build(rid: "android-arm64", outputType: "Library");
        documents["build_property._FujuDocumentMediaTypes"] = "text/markdown,text/plain,text/markdown";
        (output, sources) = Generate(documents, Fakes.App, platform, stubs);
        string source = sources[EntryPointGenerator.HintName];
        StringAssert.Contains(source, "LayoutDirection, LaunchMode = global::Android.Content.PM.LaunchMode.SingleTask)]\n");
        foreach (string type in new[] { "text/markdown", "text/plain" })
        {
            StringAssert.Contains(source, "[global::Android.App.IntentFilter(new[] { \"android.intent.action.VIEW\" }, Categories = new[] { \"android.intent.category.DEFAULT\" }, DataMimeType = \"" + type + "\")]\n");
            StringAssert.Contains(source, "[global::Android.App.IntentFilter(new[] { \"android.intent.action.SEND\", \"android.intent.action.SEND_MULTIPLE\" }, Categories = new[] { \"android.intent.category.DEFAULT\" }, DataMimeType = \"" + type + "\")]\n");
        }

        Assert.AreEqual(4, source.Split("IntentFilter(").Length - 1, "each media type once");
        // One instance of a single task: the other windows start an activity of their own.
        StringAssert.Contains(source, "    protected override global::System.Type WindowActivity => typeof(WindowActivity);\n");
        StringAssert.Contains(source, "[global::Android.App.Activity(Exported = false, ConfigurationChanges = ");
        StringAssert.Contains(source, "public sealed class WindowActivity : global::Fuju.Android.FujuActivity\n");
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void IosMainEntersUIApplicationThroughiOSPlatform()
    {
        string platform = Fakes.Platform(
            "Fuju.iOS.iOSPlatform",
            extra: "public static void RunApplication(string[] args, System.Func<Fuju.App> createApp) { }");

        foreach (string rid in new[] { "ios-arm64", "iossimulator-arm64" })
        {
            var (output, sources) = Generate(Build(rid: rid), Fakes.App, platform);
            StringAssert.Contains(sources[EntryPointGenerator.HintName],
                "Main(string[] args) => global::Fuju.iOS.iOSPlatform.RunApplication(args, static () => new global::MyApp.TodoApp())", rid);
            Harness.AssertCompiles(output);
        }
    }

    [TestMethod]
    public void BrowserMainStartsTheAppAsynchronously()
    {
        string platform = Fakes.Platform(
            "Fuju.Web.WebPlatform",
            extra: "public static System.Threading.Tasks.Task<int> RunAsync(Fuju.App app) => System.Threading.Tasks.Task.FromResult(0);");
        var (output, sources) = Generate(Build(rid: "browser-wasm"), Fakes.App, platform);

        StringAssert.Contains(
            sources[EntryPointGenerator.HintName],
            "private static global::System.Threading.Tasks.Task<int> Main() => global::Fuju.Web.WebPlatform.RunAsync(new global::MyApp.TodoApp());");
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void NothingIsGeneratedWhenTurnedOffOrWithoutAnApp()
    {
        var (_, off) = Generate(Build(generate: "false"), Fakes.App, Fakes.Platform("Fuju.Apple.ApplePlatform"));
        Assert.AreEqual(0, off.Count);

        var (_, none) = Generate(Build(), Fakes.Platform("Fuju.Apple.ApplePlatform"));
        Assert.AreEqual(0, none.Count);

        Assert.AreEqual(0, Harness.Analyze([Fakes.App], Build(generate: "false"), kind: OutputKind.ConsoleApplication).Length);
    }

    [TestMethod]
    public void ProblemsAreReported()
    {
        string apple = Fakes.Platform("Fuju.Apple.ApplePlatform");
        string Ids(IReadOnlyDictionary<string, string> properties, OutputKind kind, params string[] sources) =>
            string.Join(",", Harness.Ids(Harness.Analyze(sources, properties, kind: kind)));
        const OutputKind Exe = OutputKind.ConsoleApplication;

        Assert.AreEqual("", Ids(Build(), Exe, Fakes.App, apple));
        Assert.AreEqual("FUJU0010", Ids(Build(), Exe, "[Fuju.Main] public abstract class A : Fuju.App { }", apple));
        Assert.AreEqual("FUJU0010", Ids(Build(), Exe, "[Fuju.Main] public sealed class A { }", apple));
        Assert.AreEqual("FUJU0010", Ids(Build(), Exe, "[Fuju.Main] public sealed class A(int x) : Fuju.App { protected override Fuju.Window MainWindow() => null!; }", apple));
        Assert.AreEqual("FUJU0011", Ids(Build(), Exe, Fakes.App, "[Fuju.Main] public sealed class Zed : Fuju.App { protected override Fuju.Window MainWindow() => null!; }", apple));
        void CheckSource(Dictionary<string, string> properties, string id, string source)
        {
            Diagnostic diagnostic = Harness.Analyze([Fakes.App, apple], properties, kind: Exe).Single();
            Assert.AreEqual(id, diagnostic.Id);
            StringAssert.Contains(diagnostic.GetMessage(CultureInfo.InvariantCulture), source);
        }

        CheckSource(Build(rid: "win-x64", targetPlatform: "ios"), "FUJU0012", "win-x64");
        CheckSource(Build(rid: "freebsd-x64", targetPlatform: "windows"), "FUJU0013", "freebsd-x64");
        CheckSource(Build(targetPlatform: "maccatalyst"), "FUJU0013", "target platform maccatalyst");
        CheckSource(Build(platform: "amiga"), "FUJU0013", "FujuPlatform=amiga");
        Assert.AreEqual("FUJU0015", Ids(Build(outputType: "Library"), OutputKind.DynamicallyLinkedLibrary, Fakes.App, apple));
        Assert.AreEqual("FUJU0016", Ids(Build(), Exe, Fakes.App, Fakes.Platform("Fuju.Apple.ApplePlatform", constructor: "public ApplePlatform(int screens) { }")));
    }

    private static (Compilation Output, Dictionary<string, string> Sources) GenerateWithReferences(
        IReadOnlyDictionary<string, string> properties, IEnumerable<MetadataReference> references, params string[] sources)
    {
        OutputKind kind = properties.TryGetValue("build_property.OutputType", out string? type) && type == "Exe"
            ? OutputKind.ConsoleApplication
            : OutputKind.DynamicallyLinkedLibrary;
        var (output, result) = Harness.Generate(Harness.Compile(sources, kind, extraReferences: references), properties, new EntryPointGenerator());
        return (output, Harness.Sources(result));
    }

    [TestMethod]
    public void RegisteredAsyncPlatformOverridesBuiltInWebPlatform()
    {
        string customSource = "[assembly: Fuju.Platform.PlatformEntry(\"browser\", typeof(Vendor.Web.CustomWebPlatform), Fuju.Platform.PlatformEntryKind.Async)]\n"
            + Fakes.Platform("Vendor.Web.CustomWebPlatform",
                extra: "public static System.Threading.Tasks.Task<int> RunAsync(Fuju.App app) => System.Threading.Tasks.Task.FromResult(0);");
        string builtInSource = Fakes.Platform("Fuju.Web.WebPlatform",
            extra: "public static System.Threading.Tasks.Task<int> RunAsync(Fuju.App app) => System.Threading.Tasks.Task.FromResult(0);");
        MetadataReference customRef = Harness.CompileReference("Vendor.Web", customSource);
        MetadataReference builtInRef = Harness.CompileReference("Fuju.Web", builtInSource);

        var (output, sources) = GenerateWithReferences(Build(rid: "browser-wasm"), [customRef, builtInRef], Fakes.App);

        string generated = sources[EntryPointGenerator.HintName];
        StringAssert.Contains(generated, "private static global::System.Threading.Tasks.Task<int> Main() => global::Vendor.Web.CustomWebPlatform.RunAsync(new global::MyApp.TodoApp());");
        Assert.IsFalse(generated.Contains("Fuju.Web.WebPlatform", StringComparison.Ordinal));
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void RegisteredMainPlatformWorksAndSetsStaThreadOnWindows()
    {
        string linuxSource = "[assembly: Fuju.Platform.PlatformEntry(\"linux\", typeof(Vendor.Linux.CustomLinuxPlatform), Fuju.Platform.PlatformEntryKind.Main)]\n"
            + Fakes.Platform("Vendor.Linux.CustomLinuxPlatform", disposable: true);
        string winSource = "[assembly: Fuju.Platform.PlatformEntry(\"windows\", typeof(Vendor.Windows.CustomWinPlatform), Fuju.Platform.PlatformEntryKind.Main)]\n"
            + Fakes.Platform("Vendor.Windows.CustomWinPlatform", disposable: false);
        MetadataReference linuxRef = Harness.CompileReference("Vendor.Linux", linuxSource);
        MetadataReference winRef = Harness.CompileReference("Vendor.Windows", winSource);

        var (linuxOut, linuxSources) = GenerateWithReferences(Build(rid: "linux-x64"), [linuxRef], Fakes.App);
        StringAssert.Contains(linuxSources[EntryPointGenerator.HintName], "using var platform = new global::Vendor.Linux.CustomLinuxPlatform();");
        StringAssert.Contains(linuxSources[EntryPointGenerator.HintName], "return global::Fuju.App.Run(new global::MyApp.TodoApp(), platform);");
        Harness.AssertCompiles(linuxOut);

        var (winOut, winSources) = GenerateWithReferences(Build(rid: "win-x64"), [winRef], Fakes.App);
        StringAssert.Contains(winSources[EntryPointGenerator.HintName], "[global::System.STAThread]");
        StringAssert.Contains(winSources[EntryPointGenerator.HintName], "var platform = new global::Vendor.Windows.CustomWinPlatform();");
        Harness.AssertCompiles(winOut);
    }

    [TestMethod]
    public void DuplicateAndInvalidPlatformRegistrationsAreReported()
    {
        MetadataReference firstWeb = Harness.CompileReference("Vendor.A",
            "[assembly: Fuju.Platform.PlatformEntry(\"browser\", typeof(Vendor.A.PlatformA), Fuju.Platform.PlatformEntryKind.Async)]\n"
            + Fakes.Platform("Vendor.A.PlatformA", extra: "public static System.Threading.Tasks.Task<int> RunAsync(Fuju.App app) => System.Threading.Tasks.Task.FromResult(0);"));
        MetadataReference secondWeb = Harness.CompileReference("Vendor.B",
            "[assembly: Fuju.Platform.PlatformEntry(\"browser\", typeof(Vendor.B.PlatformB), Fuju.Platform.PlatformEntryKind.Async)]\n"
            + Fakes.Platform("Vendor.B.PlatformB", extra: "public static System.Threading.Tasks.Task<int> RunAsync(Fuju.App app) => System.Threading.Tasks.Task.FromResult(0);"));
        Diagnostic[] duplicate = Harness.Analyze([Fakes.App], Build(rid: "browser-wasm"), kind: OutputKind.ConsoleApplication, extraReferences: [firstWeb, secondWeb]);
        CollectionAssert.AreEqual(new[] { "FUJU0017" }, Harness.Ids(duplicate));

        MetadataReference missingRunAsync = Harness.CompileReference("Vendor.BadAsync",
            "[assembly: Fuju.Platform.PlatformEntry(\"browser\", typeof(Vendor.Bad.BadAsync), Fuju.Platform.PlatformEntryKind.Async)]\n"
            + Fakes.Platform("Vendor.Bad.BadAsync"));
        Diagnostic[] invalidAsync = Harness.Analyze([Fakes.App], Build(rid: "browser-wasm"), kind: OutputKind.ConsoleApplication, extraReferences: [missingRunAsync]);
        CollectionAssert.AreEqual(new[] { "FUJU0018" }, Harness.Ids(invalidAsync));

        MetadataReference missingCtor = Harness.CompileReference("Vendor.BadMain",
            "[assembly: Fuju.Platform.PlatformEntry(\"linux\", typeof(Vendor.Bad.BadMain), Fuju.Platform.PlatformEntryKind.Main)]\n"
            + Fakes.Platform("Vendor.Bad.BadMain", constructor: "public BadMain(int x) { }"));
        Diagnostic[] invalidMain = Harness.Analyze([Fakes.App], Build(rid: "linux-x64"), kind: OutputKind.ConsoleApplication, extraReferences: [missingCtor]);
        CollectionAssert.AreEqual(new[] { "FUJU0018" }, Harness.Ids(invalidMain));
        StringAssert.Contains(invalidMain[0].GetMessage(CultureInfo.InvariantCulture), "no public constructor that takes no arguments");

        // The same type with two kinds is one platform registered wrongly, not two platforms.
        MetadataReference twoKinds = Harness.CompileReference("Vendor.TwoKinds",
            "[assembly: Fuju.Platform.PlatformEntry(\"linux\", typeof(Vendor.Two.Both), Fuju.Platform.PlatformEntryKind.Main)]\n"
            + "[assembly: Fuju.Platform.PlatformEntry(\"linux\", typeof(Vendor.Two.Both), Fuju.Platform.PlatformEntryKind.Async)]\n"
            + Fakes.Platform("Vendor.Two.Both"));
        Diagnostic[] conflicting = Harness.Analyze([Fakes.App], Build(rid: "linux-x64"), kind: OutputKind.ConsoleApplication, extraReferences: [twoKinds]);
        CollectionAssert.AreEqual(new[] { "FUJU0018" }, Harness.Ids(conflicting));
        StringAssert.Contains(conflicting[0].GetMessage(CultureInfo.InvariantCulture), "more than one entry kind");

        // A type the registering assembly takes from an assembly the application does not reference.
        MetadataReference typeAssembly = Harness.CompileReference("Vendor.Types", Fakes.Platform("Vendor.Types.Elsewhere"));
        MetadataReference registering = Harness.Compile(
            ["[assembly: Fuju.Platform.PlatformEntry(\"linux\", typeof(Vendor.Types.Elsewhere), Fuju.Platform.PlatformEntryKind.Main)]"],
            OutputKind.DynamicallyLinkedLibrary, "Vendor.Registers", [typeAssembly]).ToMetadataReference();
        Diagnostic[] unresolved = Harness.Analyze([Fakes.App], Build(rid: "linux-x64"), kind: OutputKind.ConsoleApplication, extraReferences: [registering]);
        CollectionAssert.AreEqual(new[] { "FUJU0018" }, Harness.Ids(unresolved));
        StringAssert.Contains(unresolved[0].GetMessage(CultureInfo.InvariantCulture), "cannot be found");

        MetadataReference unnamed = Harness.CompileReference("Vendor.Unnamed",
            "[assembly: Fuju.Platform.PlatformEntry(\"\", typeof(Vendor.Unnamed.P), Fuju.Platform.PlatformEntryKind.Main)]\n"
            + Fakes.Platform("Vendor.Unnamed.P"));
        Diagnostic[] empty = Harness.Analyze([Fakes.App], Build(rid: "linux-x64"), kind: OutputKind.ConsoleApplication, extraReferences: [unnamed]);
        CollectionAssert.AreEqual(new[] { "FUJU0018" }, Harness.Ids(empty));

        MetadataReference noType = Harness.CompileReference("Vendor.NoType",
            "[assembly: Fuju.Platform.PlatformEntry(\"linux\", null, Fuju.Platform.PlatformEntryKind.Main)]");
        Diagnostic[] typeless = Harness.Analyze([Fakes.App], Build(rid: "linux-x64"), kind: OutputKind.ConsoleApplication, extraReferences: [noType]);
        CollectionAssert.AreEqual(new[] { "FUJU0018" }, Harness.Ids(typeless));
        StringAssert.Contains(typeless[0].GetMessage(CultureInfo.InvariantCulture), "names no platform type");

        // A platform project with an argument that does not compile yet: the compiler reports it there, not FUJU0018 here.
        MetadataReference midEdit = Harness.Compile(
            ["[assembly: Fuju.Platform.PlatformEntry(\"linux\", typeof(Vendor.Edit.P), (Fuju.Platform.PlatformEntryKind)Vendor.Edit.Missing.Kind)]\n"
                + Fakes.Platform("Vendor.Edit.P")],
            OutputKind.DynamicallyLinkedLibrary, "Vendor.Edit").ToMetadataReference();
        Diagnostic[] editing = Harness.Analyze([Fakes.App], Build(rid: "linux-x64"), kind: OutputKind.ConsoleApplication, extraReferences: [midEdit]);
        Assert.IsFalse(Array.IndexOf(Harness.Ids(editing), "FUJU0018") >= 0, string.Join("\n", editing.Select(d => d.ToString())));
    }

    [TestMethod]
    public void APlatformRegisteredInABuiltAssemblyIsStarted()
    {
        var platform = Harness.Compile(
            ["[assembly: Fuju.Platform.PlatformEntry(\"linux\", typeof(Vendor.Built.BuiltPlatform), Fuju.Platform.PlatformEntryKind.Main)]\n"
                + Fakes.Platform("Vendor.Built.BuiltPlatform")],
            OutputKind.DynamicallyLinkedLibrary, "Vendor.Built");
        MetadataReference built = Harness.EmitReference(platform);

        var (output, sources) = GenerateWithReferences(Build(rid: "linux-x64"), [built], Fakes.App);
        StringAssert.Contains(sources[EntryPointGenerator.HintName], "new global::Vendor.Built.BuiltPlatform()");
        Harness.AssertCompiles(output);

        // A type the built assembly takes from one the application does not reference.
        MetadataReference typeAssembly = Harness.EmitReference(
            Harness.Compile([Fakes.Platform("Vendor.BuiltTypes.Elsewhere")], OutputKind.DynamicallyLinkedLibrary, "Vendor.BuiltTypes"));
        MetadataReference registering = Harness.EmitReference(Harness.Compile(
            ["[assembly: Fuju.Platform.PlatformEntry(\"linux\", typeof(Vendor.BuiltTypes.Elsewhere), Fuju.Platform.PlatformEntryKind.Main)]"],
            OutputKind.DynamicallyLinkedLibrary, "Vendor.BuiltRegisters", [typeAssembly]));
        Diagnostic[] unresolved = Harness.Analyze([Fakes.App], Build(rid: "linux-x64"), kind: OutputKind.ConsoleApplication, extraReferences: [registering]);
        CollectionAssert.AreEqual(new[] { "FUJU0018" }, Harness.Ids(unresolved));
        StringAssert.Contains(unresolved[0].GetMessage(CultureInfo.InvariantCulture), "cannot be found");
    }

    [TestMethod]
    public void TargetPlatformIdentifierSelectsMobileTargetsWithoutRuntimeIdentifier()
    {
        string androidPlatform = Fakes.Platform("Fuju.Android.AndroidPlatform");
        string iosPlatform = Fakes.Platform(
            "Fuju.iOS.iOSPlatform",
            extra: "public static void RunApplication(string[] args, System.Func<Fuju.App> createApp) { }");

        Assert.AreEqual("FUJU0012", string.Join(",", Harness.Ids(Harness.Analyze([Fakes.App], Build(targetPlatform: "android", outputType: "Library"), kind: OutputKind.DynamicallyLinkedLibrary))));
        Assert.AreEqual("", string.Join(",", Harness.Ids(Harness.Analyze([Fakes.App, androidPlatform], Build(targetPlatform: "android", outputType: "Library"), kind: OutputKind.DynamicallyLinkedLibrary))),
            "Library output on Android never reports FUJU0015.");

        Assert.AreEqual("FUJU0012", string.Join(",", Harness.Ids(Harness.Analyze([Fakes.App], Build(targetPlatform: "ios", outputType: "Exe"), kind: OutputKind.ConsoleApplication))));
        var (output, sources) = Generate(Build(targetPlatform: "ios", sdkRid: "osx-arm64"), Fakes.App, iosPlatform);
        StringAssert.Contains(sources[EntryPointGenerator.HintName], "Fuju.iOS.iOSPlatform.RunApplication");
        Harness.AssertCompiles(output);
    }
}
