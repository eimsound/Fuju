using Microsoft.CodeAnalysis.CSharp;

namespace Fuju.Generators.Tests;

[TestClass]
public sealed class IncrementalityTests
{
    private const string Component = """
        using Fuju;
        using static Fuju.UI;
        namespace MyApp;
        public sealed partial class Counter : Component
        {
            [State] public partial int Count { get; set; }

            protected override Node Build() => Text(() => $"Clicked {Count} times");
        }
        """;

    private const string Look = """
        using Fuju;
        namespace MyApp;
        public static partial class Look
        {
            /// <summary>Sets the caption.</summary>
            [Modifier]
            public static TextNode Caption(this TextNode node, string text)
            {
                node.Content = text;
                return node;
            }
        }
        """;

    private static readonly string Platform = Fakes.Platform("Fuju.Apple.ApplePlatform");

    private static GeneratorDriver RunOnce(Compilation compilation, out GeneratorDriver driver)
    {
        driver = Harness.Driver(Harness.MacApp, new StateGenerator(), new EntryPointGenerator(), new ModifierGenerator());
        driver = driver.RunGenerators(compilation);
        return driver;
    }

    private static Compilation Replace(Compilation compilation, int index, string text)
    {
        SyntaxTree old = compilation.SyntaxTrees.ElementAt(index);
        return compilation.ReplaceSyntaxTree(old, CSharpSyntaxTree.ParseText(text, Harness.ParseOptions, old.FilePath));
    }

    /// <summary>The reasons of every output of the tracked steps and of the source outputs.</summary>
    private static List<(string Step, IncrementalStepRunReason Reason)> Reasons(GeneratorDriverRunResult result)
    {
        var reasons = new List<(string, IncrementalStepRunReason)>();
        foreach (GeneratorRunResult generator in result.Results)
        {
            foreach (var (name, steps) in generator.TrackedSteps)
            {
                if (!name.StartsWith("Fuju.", StringComparison.Ordinal))
                    continue;
                foreach (IncrementalGeneratorRunStep step in steps)
                {
                    foreach (var (_, reason) in step.Outputs)
                        reasons.Add((name, reason));
                }
            }

            foreach (var (_, steps) in generator.TrackedOutputSteps)
            {
                foreach (IncrementalGeneratorRunStep step in steps)
                {
                    foreach (var (_, reason) in step.Outputs)
                        reasons.Add(("output", reason));
                }
            }
        }

        return reasons;
    }

    [TestMethod]
    public void EditingABuildBodyRunsNoPipelineAgain()
    {
        Compilation compilation = Harness.Compile([Component, Look, Fakes.App, Platform], OutputKind.ConsoleApplication);
        RunOnce(compilation, out GeneratorDriver driver);

        // The edits Hot Reload sessions consist of: a component's Build, a modifier's body, the app's window.
        Compilation edited = Replace(compilation, 0, Component.Replace("Clicked {Count} times", "Pressed {Count} times", StringComparison.Ordinal));
        edited = Replace(edited, 1, Look.Replace("node.Content = text;", "node.Content = text + \"!\";", StringComparison.Ordinal));
        edited = Replace(edited, 2, Fakes.App.Replace("\"Todo\"", "\"Todos\"", StringComparison.Ordinal));
        GeneratorDriverRunResult result = driver.RunGenerators(edited).GetRunResult();

        List<(string Step, IncrementalStepRunReason Reason)> reasons = Reasons(result);
        Assert.IsTrue(reasons.Count > 0);
        foreach ((string step, IncrementalStepRunReason reason) in reasons)
        {
            Assert.IsTrue(
                reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
                step + " ran again: " + reason);
        }
    }

    [TestMethod]
    public void AddingAStatePropertyRegeneratesOnlyThatProperty()
    {
        Compilation compilation = Harness.Compile([Component, Look, Fakes.App, Platform], OutputKind.ConsoleApplication);
        RunOnce(compilation, out GeneratorDriver driver);

        Compilation edited = Replace(compilation, 0, Component.Replace(
            "[State] public partial int Count { get; set; }",
            "[State] public partial int Count { get; set; }\n    [State] public partial bool Done { get; set; }",
            StringComparison.Ordinal));
        GeneratorDriverRunResult result = driver.RunGenerators(edited).GetRunResult();

        var model = result.Results.Single(static r => r.Generator.GetGeneratorType() == typeof(StateGenerator))
            .TrackedSteps[StateGenerator.ModelStep].SelectMany(static s => s.Outputs).Select(static o => o.Reason).ToArray();
        // The existing property's model is reused (cached or recomputed equal); only the new one is new.
        Assert.AreEqual(1, model.Count(static r => r == IncrementalStepRunReason.New));
        Assert.AreEqual(1, model.Count(static r => r is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged));
        Assert.AreEqual(2, model.Length);

        foreach (var (step, reason) in Reasons(result).Where(static r => r.Step.StartsWith("Fuju.Main", StringComparison.Ordinal) || r.Step.StartsWith("Fuju.Modifier", StringComparison.Ordinal)))
            Assert.IsTrue(reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged, step + " ran again: " + reason);
    }

    [TestMethod]
    public void OutputIsDeterministicAndIndependentOfFileOrder()
    {
        string other = """
            namespace MyApp;
            public static partial class Look
            {
                [Fuju.Modifier] public static Fuju.TextNode Tone(this Fuju.TextNode node, Fuju.Color color) => node;
            }
            """;
        Dictionary<string, string> Render(params string[] sources) =>
            Harness.Sources(Harness.Generate(Harness.Compile(sources, OutputKind.ConsoleApplication), Harness.MacApp).Result);

        // Two runs over the same input give the same files, byte for byte.
        Dictionary<string, string> first = Render(Component, Look, other, Fakes.App, Platform);
        Dictionary<string, string> again = Render(Component, Look, other, Fakes.App, Platform);
        CollectionAssert.AreEquivalent(first.Keys.ToArray(), again.Keys.ToArray());
        foreach ((string hint, string text) in first)
            Assert.AreEqual(text, again[hint], hint);

        // The same declarations in a different file order give the same texts (hint names follow the files).
        Dictionary<string, string> reordered = Render(other, Look, Component, Fakes.App, Platform);
        CollectionAssert.AreEquivalent(
            first.Values.Order(StringComparer.Ordinal).ToArray(),
            reordered.Values.Order(StringComparer.Ordinal).ToArray());
        Assert.AreEqual(4, first.Count); // Count, the entry point, and one modifier file per source file.
    }

    [TestMethod]
    public void RegisteredPlatformEntryStaysIncrementalWhenMethodBodiesChange()
    {
        MetadataReference customRef = Harness.CompileReference("Vendor.Web",
            "[assembly: Fuju.Platform.PlatformEntry(\"browser\", typeof(Vendor.Web.CustomPlatform), Fuju.Platform.PlatformEntryKind.Async)]\n"
            + Fakes.Platform("Vendor.Web.CustomPlatform",
                extra: "public static System.Threading.Tasks.Task<int> RunAsync(Fuju.App app) => System.Threading.Tasks.Task.FromResult(0);"));
        var webProps = new Dictionary<string, string>
        {
            ["build_property.OutputType"] = "Exe",
            ["build_property.RuntimeIdentifier"] = "browser-wasm",
        };
        Compilation compilation = Harness.Compile([Component, Fakes.App], OutputKind.ConsoleApplication, extraReferences: [customRef]);
        GeneratorDriver driver = Harness.Driver(webProps, new StateGenerator(), new EntryPointGenerator(), new ModifierGenerator());
        driver = driver.RunGenerators(compilation);

        Compilation edited = Replace(compilation, 1, Fakes.App.Replace("\"Todo\"", "\"Notes\"", StringComparison.Ordinal));
        GeneratorDriverRunResult result = driver.RunGenerators(edited).GetRunResult();
        List<(string Step, IncrementalStepRunReason Reason)> reasons = Reasons(result);
        Assert.IsTrue(reasons.Count > 0);
        foreach ((string step, IncrementalStepRunReason reason) in reasons)
        {
            Assert.IsTrue(
                reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
                step + " ran again: " + reason);
        }
    }
}
