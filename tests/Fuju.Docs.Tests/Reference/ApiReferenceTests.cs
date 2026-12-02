using Fuju.Docs.Reference;
using Fuju.Docs.Tests.Snippets;

namespace Fuju.Docs.Tests.Reference;

/// <summary>docs/reference is exactly what tools/docs/ApiReference.cs writes from the compiled assemblies.</summary>
[TestClass]
public sealed class ApiReferenceTests
{
    /// <summary>The environment variable that makes the test rewrite the reference instead of failing.</summary>
    public const string UpdateVariable = "FUJU_UPDATE_API_REFERENCE";

    /// <summary>The assemblies documented: those an application references. The platform assemblies are not.</summary>
    private static readonly string[] Assemblies = ["Fuju", "Fuju.Fluent", "Fuju.Testing", "Fuju.Icons.Fluent"];

    private const string Note =
        "It covers the assemblies an application uses directly: `Fuju` (the core), `Fuju.Fluent`, `Fuju.Testing` and " +
        "`Fuju.Icons.Fluent`. The platform assemblies (`Fuju.Apple`, `Fuju.Windows`, `Fuju.Linux`) are not included: " +
        "an application reaches them only through the generated entry point, and they cannot all be built on one system.";

    [TestMethod]
    public void TheReferenceMatchesTheAssemblies()
    {
        string root = SnippetSync.FindRoot(AppContext.BaseDirectory);
        var inputs = new List<ApiReference.Input>();
        foreach (string name in Assemblies)
        {
            string? directory = Locate(root, name);
            if (directory == null)
            {
                Assert.Inconclusive($"{name}.dll and {name}.xml were not found beside the tests or under artifacts/bin/{name}.");
                return;
            }
            inputs.Add(new ApiReference.Input(name, Path.Combine(directory, name + ".dll"), Path.Combine(directory, name + ".xml")));
        }

        SortedDictionary<string, string> pages = ApiReference.Generate(inputs, Note);
        bool write = Environment.GetEnvironmentVariable(UpdateVariable) == "1";
        List<string> problems = ApiReference.Sync(pages, Path.Combine(root, ApiReference.Directory), write);
        if (problems.Count > 0)
            Assert.Fail(string.Join('\n', problems) + "\nRun: sh tools/docs/api-reference.sh");
    }

    /// <summary>
    /// The directory holding the assembly and its XML documentation: beside the tests under the JIT, else the
    /// assembly's own build output (a Native AOT test executable has no assemblies beside it).
    /// </summary>
    private static string? Locate(string root, string name)
    {
        string[] candidates =
        [
            AppContext.BaseDirectory,
            Path.Combine(root, "artifacts", "bin", name, "release"),
            Path.Combine(root, "artifacts", "bin", name, "debug"),
        ];
        foreach (string directory in candidates)
        {
            if (File.Exists(Path.Combine(directory, name + ".dll")) && File.Exists(Path.Combine(directory, name + ".xml")))
                return directory;
        }
        return null;
    }
}
