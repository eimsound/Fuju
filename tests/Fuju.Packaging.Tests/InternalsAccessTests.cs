using System.Xml.Linq;

namespace Fuju.Packaging.Tests;

/// <summary>
/// Who may see the core's internals (the <c>InternalsVisibleTo</c> items of <c>src/Fuju/Fuju.csproj</c>): every
/// test project of the framework except those that stand in for an application, and nothing an
/// application uses.
/// </summary>
[TestClass]
public sealed class InternalsAccessTests
{
    /// <summary>
    /// The projects under tests/ and tools/ that build against the public API only, as an application does: the
    /// tests of Fuju.Testing (an application's view of the framework) and the browser projects (tests/Fuju.Web.Counter, whose assembly is Counter; the browser
    /// test application and its tests, which see Fuju.Web's internals but not the core's). Every other project there is
    /// listed in Fuju.csproj.
    /// </summary>
    private static readonly string[] PublicApiOnly =
    [
        "Fuju.Testing.Tests", "Fuju.Testing.Gpu.Tests", "Fuju.Packaging.Tests", "Fuju.Docs.Tests",
        "Counter", "Fuju.Web.TestApp", "Fuju.Web.Tests",
    ];

    /// <summary>The assemblies an application references or ships with.</summary>
    private static readonly string[] ApplicationAssemblies =
        ["Fuju.Fluent", "Fuju.Testing", "Fuju.Apple", "Fuju.Windows", "Fuju.Linux", "Fuju.Native", "Fuju.Sdk", "Fuju.Templates", "Fuju.Generators", "Fuju.Icons.Fluent"];

    private static string AssemblyName(string project) =>
        XDocument.Load(project).Descendants("AssemblyName").Select(static e => e.Value).FirstOrDefault()
        ?? Path.GetFileNameWithoutExtension(project);

    private static List<string> TestAssemblies()
    {
        var names = new List<string>();
        foreach (string directory in new[] { "tests", "tools" })
        {
            foreach (string project in Directory.EnumerateFiles(Path.Combine(MSBuild.Root, directory), "*.csproj", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(MSBuild.Root, project).Replace('\\', '/');
                if (relative.Contains("/obj/", StringComparison.Ordinal) || relative.Contains("/bin/", StringComparison.Ordinal))
                    continue;
                names.Add(AssemblyName(project));
            }
        }

        return names;
    }

    private static List<string> Granted() =>
        XDocument.Load(Path.Combine(MSBuild.Root, "src/Fuju/Fuju.csproj")).Descendants("InternalsVisibleTo")
            .Select(static e => e.Attribute("Include")!.Value).ToList();

    [TestMethod]
    public void EveryTestProjectExceptTheApplicationShapedOnesSeesTheCoresInternals()
    {
        List<string> projects = TestAssemblies();
        foreach (string name in PublicApiOnly)
            CollectionAssert.Contains(projects, name, "a project listed as public-API-only exists");

        CollectionAssert.AreEquivalent(projects.Except(PublicApiOnly).ToArray(), Granted(),
            "a new test project goes into Fuju.csproj's InternalsVisibleTo or, if it stands in for an application, into PublicApiOnly");
    }

    [TestMethod]
    public void NothingAnApplicationUsesSeesTheCoresInternals()
    {
        List<string> granted = Granted();
        foreach (string name in ApplicationAssemblies)
            CollectionAssert.DoesNotContain(granted, name);
        foreach (string project in Directory.EnumerateFiles(Path.Combine(MSBuild.Root, "src"), "*.csproj", SearchOption.AllDirectories))
            CollectionAssert.DoesNotContain(granted, AssemblyName(project), project);
        foreach (string project in Directory.EnumerateFiles(Path.Combine(MSBuild.Root, "samples"), "*.csproj", SearchOption.AllDirectories))
            CollectionAssert.DoesNotContain(granted, AssemblyName(project), project);
    }
}
