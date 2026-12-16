using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Fuju.Generators.Tests;

/// <summary>Builds compilations against the BCL and the real Fuju assembly, and runs generators and analyzers on them.</summary>
internal static class Harness
{
    public static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview, DocumentationMode.Diagnose);

    private static readonly Lazy<ImmutableArray<MetadataReference>> s_references = new(LoadReferences);

    /// <summary>Build properties of a desktop application built on macOS without a runtime identifier.</summary>
    public static Dictionary<string, string> MacApp => new()
    {
        ["build_property.OutputType"] = "Exe",
        ["build_property.NETCoreSdkRuntimeIdentifier"] = "osx-arm64",
    };

    public static ImmutableArray<MetadataReference> References => s_references.Value;

    public static CSharpCompilation Compile(IEnumerable<string> sources, OutputKind kind = OutputKind.DynamicallyLinkedLibrary, string name = "Test", IEnumerable<MetadataReference>? extraReferences = null)
    {
        var trees = sources.Select((s, i) => CSharpSyntaxTree.ParseText(s, ParseOptions, path: "/src/File" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".cs"));
        IEnumerable<MetadataReference> references = extraReferences is null ? References : References.AddRange(extraReferences);
        return CSharpCompilation.Create(
            name,
            trees,
            references,
            new CSharpCompilationOptions(kind, nullableContextOptions: NullableContextOptions.Enable, allowUnsafe: true)
                // Test sources are not documented; generated documentation is still checked (bad crefs warn).
                .WithSpecificDiagnosticOptions([new KeyValuePair<string, ReportDiagnostic>("CS1591", ReportDiagnostic.Suppress)]));
    }

    public static MetadataReference CompileReference(string name, params string[] sources)
    {
        CSharpCompilation compilation = Compile(sources, OutputKind.DynamicallyLinkedLibrary, name);
        Diagnostic[] errors = compilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.AreEqual(0, errors.Length, string.Join("\n", errors));
        return compilation.ToMetadataReference();
    }

    public static CSharpCompilation Compile(params string[] sources) => Compile((IEnumerable<string>)sources);

    /// <summary>A reference to the assembly a compilation builds, read from its image as a built package's is.</summary>
    public static MetadataReference EmitReference(Compilation compilation)
    {
        using var image = new MemoryStream();
        Microsoft.CodeAnalysis.Emit.EmitResult result = compilation.Emit(image);
        Assert.IsTrue(result.Success, string.Join("\n", result.Diagnostics));
        return MetadataReference.CreateFromImage(image.ToArray());
    }

    public static GeneratorDriver Driver(IReadOnlyDictionary<string, string>? properties = null, params IIncrementalGenerator[] generators) =>
        CSharpGeneratorDriver.Create(
            generators.Select(GeneratorExtensions.AsSourceGenerator),
            parseOptions: ParseOptions,
            optionsProvider: new Options(properties ?? new Dictionary<string, string>()),
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    /// <summary>Runs the generators; returns the compilation with their output and the run's result.</summary>
    public static (Compilation Output, GeneratorDriverRunResult Result) Generate(
        Compilation compilation, IReadOnlyDictionary<string, string>? properties = null, params IIncrementalGenerator[] generators)
    {
        if (generators.Length == 0)
            generators = [new StateGenerator(), new EntryPointGenerator(), new ModifierGenerator()];
        GeneratorDriver driver = Driver(properties, generators).RunGeneratorsAndUpdateCompilation(compilation, out Compilation output, out _);
        return (output, driver.GetRunResult());
    }

    /// <summary>The generated sources by hint name.</summary>
    public static Dictionary<string, string> Sources(GeneratorDriverRunResult result) =>
        result.Results.SelectMany(static r => r.GeneratedSources).ToDictionary(static s => s.HintName, static s => s.SourceText.ToString());

    /// <summary>Errors and warnings the compiler reports for a compilation.</summary>
    public static Diagnostic[] CompilerProblems(Compilation compilation) =>
        compilation.GetDiagnostics().Where(static d => d.Severity >= DiagnosticSeverity.Warning).ToArray();

    /// <summary>Runs the generators, then the analyzers on the result; returns the analyzers' diagnostics sorted by position.</summary>
    public static Diagnostic[] Analyze(
        IEnumerable<string> sources,
        IReadOnlyDictionary<string, string>? properties = null,
        ImmutableArray<AdditionalText> additionalFiles = default,
        OutputKind kind = OutputKind.DynamicallyLinkedLibrary,
        IEnumerable<MetadataReference>? extraReferences = null)
    {
        (Compilation output, _) = Generate(Compile(sources, kind, extraReferences: extraReferences), properties);
        ImmutableArray<DiagnosticAnalyzer> analyzers =
        [
            new StateAttributeAnalyzer(), new MainAttributeAnalyzer(), new ModifierAttributeAnalyzer(), new NodePropertyNameAnalyzer(),
            new StateAccessorAnalyzer(), new SnapshotAnalyzer(), new BuildAnalyzer(), new NativeAotConstructAnalyzer(), new SizeTrapAnalyzer(),
            new ImplicitUsingClashAnalyzer(), new DesignValueAnalyzer(), new TransitionAnalyzer(),
            new AllocationCounterAnalyzer(),
        ];
        var options = new AnalyzerOptions(additionalFiles.IsDefault ? [] : additionalFiles, new Options(properties ?? new Dictionary<string, string>()));
        Exception? failure = null;
        var withAnalyzers = output.WithAnalyzers(analyzers, new CompilationWithAnalyzersOptions(
            options, (exception, _, _) => failure ??= exception, concurrentAnalysis: false, logAnalyzerExecutionTime: false));
        Diagnostic[] diagnostics = withAnalyzers.GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult()
            .OrderBy(static d => d.Location.SourceSpan.Start).ToArray();
        if (failure is not null)
            throw new InvalidOperationException("An analyzer threw.", failure);
        return diagnostics;
    }

    public static Diagnostic[] Analyze(params string[] sources) => Analyze((IEnumerable<string>)sources);

    /// <summary>The ids of diagnostics, in order.</summary>
    public static string[] Ids(IEnumerable<Diagnostic> diagnostics) => diagnostics.Select(static d => d.Id).ToArray();

    /// <summary>Emits a compilation and loads it into a collectible context; fails the test on errors.</summary>
    public static Assembly Load(Compilation compilation)
    {
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.IsTrue(result.Success, string.Join("\n", result.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)));
        stream.Position = 0;
        var context = new AssemblyLoadContext("generated", isCollectible: true);
        return context.LoadFromStream(stream);
    }

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        string[] platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = new List<MetadataReference>();
        foreach (string path in platform)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (name.StartsWith("System.", StringComparison.Ordinal) || name is "System" or "mscorlib" or "netstandard")
                references.Add(MetadataReference.CreateFromFile(path));
        }

        references.Add(MetadataReference.CreateFromFile(typeof(Node).Assembly.Location));
        return [.. references];
    }

    /// <summary>Build properties as the compiler receives them from MSBuild.</summary>
    private sealed class Options(IReadOnlyDictionary<string, string> global) : AnalyzerConfigOptionsProvider
    {
        private readonly Values _global = new(global);

        public override AnalyzerConfigOptions GlobalOptions => _global;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Values.Empty;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) =>
            textFile is TextFile { Metadata: { } metadata } ? new Values(metadata) : Values.Empty;

        private sealed class Values(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
        {
            public static readonly Values Empty = new(new Dictionary<string, string>());

            public override bool TryGetValue(string key, out string value)
            {
                if (values.TryGetValue(key, out string? found))
                {
                    value = found;
                    return true;
                }

                value = "";
                return false;
            }
        }
    }
}

/// <summary>An additional file given to analyzers.</summary>
internal sealed class TextFile(string path, string text) : AdditionalText
{
    public override string Path { get; } = path;

    public IReadOnlyDictionary<string, string>? Metadata { get; init; }

    public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
}
