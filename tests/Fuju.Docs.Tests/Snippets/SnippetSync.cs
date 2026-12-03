using System.Text;
using System.Text.RegularExpressions;
using Fuju.Snippets;

namespace Fuju.Docs.Tests.Snippets;

/// <summary>
/// Copies regions of source files into the Markdown pages under <c>docs/</c>, into <c>README.md</c> and into the packages' readme
/// (<c>src/Fuju.PackageReadme.md</c>, whose snippet comments are left out when it is packed), and finds where a page and its sources
/// disagree.
/// </summary>
/// <remarks>
/// <para>A page names a region with an HTML comment and holds a copy of it, which GitHub shows as it is:</para>
/// <code>
/// &lt;!-- snippet: tests/Fuju.Docs.Tests/Guide/Start/Counter.cs#counter --&gt;
/// ```csharp
/// ...the region, as last copied...
/// ```
/// &lt;!-- endsnippet --&gt;
/// </code>
/// <para>
/// Everything between the two comments is rewritten from the source. The path is relative to the repository root;
/// without <c>#name</c> the whole file is copied. In the source a region is delimited by comment lines
/// <c>// snippet: name</c> and <c>// endsnippet: name</c> (<c>#</c> or <c>&lt;!-- --&gt;</c> comments work too).
/// Regions may nest or overlap; marker lines of other regions inside a region are left out of the copy, and the
/// copy is dedented by its common indentation.
/// </para>
/// <para>
/// Two more rules keep the guide honest: a <c>csharp</c> code block on a page under <c>docs/guide</c> must be a
/// snippet (code written only in the page is code nobody compiles), and every region declared in this project must
/// appear on some page.
/// </para>
/// </remarks>
internal static partial class SnippetSync
{
    /// <summary>The environment variable that makes the test rewrite the pages instead of failing.</summary>
    public const string UpdateVariable = "FUJU_UPDATE_SNIPPETS";

    private const string ProjectDirectory = "tests/Fuju.Docs.Tests";

    [GeneratedRegex(@"^\s*<!--\s*snippet:\s*(?<path>[^#\s]+)(#(?<name>[\w.-]+))?\s*-->\s*$")]
    private static partial Regex PageStart();

    [GeneratedRegex(@"^\s*<!--\s*endsnippet\s*-->\s*$")]
    private static partial Regex PageEnd();

    [GeneratedRegex(@"^\s*```\s*(csharp|cs|c#)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CSharpFence();

    /// <summary>The repository root: the nearest directory above <paramref name="start"/> that holds <c>docs/guide</c>.</summary>
    public static string FindRoot(string start)
    {
        for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
        {
            if (IsRoot(directory.FullName))
                return directory.FullName;
        }

        throw new InvalidOperationException(
            $"No repository root (a directory with docs/guide and {ProjectDirectory}) above {start}. " +
            "Run the tests from inside the repository.");
    }

    private static bool IsRoot(string directory) =>
        Directory.Exists(Path.Combine(directory, "docs", "guide")) &&
        Directory.Exists(Path.Combine(directory, "tests", "Fuju.Docs.Tests"));

    /// <summary>
    /// Brings every page under <c>docs/</c> up to date with its sources, writing the pages when
    /// <paramref name="write"/> is set. Returns the problems found: pages that differ (unless written), regions that
    /// are missing, unterminated or unused, and C# blocks that are not snippets.
    /// </summary>
    public static List<string> Run(string root, bool write)
    {
        var problems = new List<string>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var cache = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        foreach (string page in Directory.EnumerateFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Append(Path.Combine(root, "README.md")).Append(Path.Combine(root, "src", "Fuju.PackageReadme.md")))
        {
            string relativePage = Relative(root, page);
            string original = CodeSnippets.NormaliseLineEndings(File.ReadAllText(page));
            string updated = Rewrite(root, relativePage, original, cache, used, problems);
            if (updated == original)
                continue;
            if (write)
                File.WriteAllText(page, updated);
            else
                problems.Add($"{relativePage}: differs from its sources ({FirstDifference(original, updated)}). Run tools/docs/snippets.sh.");
        }

        // Every region declared in this project is shown somewhere.
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, ProjectDirectory), "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string relative = Relative(root, file);
            if (relative.Contains("/bin/") || relative.Contains("/obj/") || !IsSource(relative))
                continue;
            foreach (string name in Regions(root, relative, cache, problems).Keys)
            {
                if (name != "" && !used.Contains(relative + "#" + name))
                    problems.Add($"{relative}: region '{name}' is not shown on any page under docs/.");
            }
        }
        return problems;
    }

    private static bool IsSource(string path) =>
        path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".csproj", StringComparison.Ordinal) ||
        path.EndsWith(".props", StringComparison.Ordinal) || path.EndsWith(".targets", StringComparison.Ordinal) ||
        path.EndsWith(".sh", StringComparison.Ordinal) || path.EndsWith(".json", StringComparison.Ordinal);

    private static string Rewrite(string root, string page, string text, Dictionary<string, Dictionary<string, string>> cache, HashSet<string> used, List<string> problems)
    {
        string[] lines = text.Split('\n');
        var output = new StringBuilder(text.Length);
        bool inGuide = page.StartsWith("docs/guide/", StringComparison.Ordinal);
        bool inFence = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            Match start = PageStart().Match(line);
            if (!start.Success)
            {
                if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    if (!inFence && inGuide && CSharpFence().IsMatch(line))
                        problems.Add($"{page}:{i + 1}: a C# block that is not a snippet; put the code in {ProjectDirectory} and include it.");
                    inFence = !inFence;
                }
                Append(output, line, i == lines.Length - 1);
                continue;
            }

            int end = i + 1;
            while (end < lines.Length && !PageEnd().IsMatch(lines[end]))
                end++;
            if (end == lines.Length)
            {
                problems.Add($"{page}:{i + 1}: snippet without <!-- endsnippet -->.");
                Append(output, line, i == lines.Length - 1);
                continue;
            }

            string path = start.Groups["path"].Value;
            string name = start.Groups["name"].Value;
            string? content = null;
            Dictionary<string, string> regions = Regions(root, path, cache, problems);
            if (!File.Exists(Path.Combine(root, path)))
                problems.Add($"{page}:{i + 1}: {path} does not exist.");
            else if (!regions.TryGetValue(name, out content))
                problems.Add($"{page}:{i + 1}: {path} has no region '{name}'.");
            used.Add(path + "#" + name);

            output.Append(line).Append('\n');
            if (content != null)
            {
                output.Append("```").Append(Language(path)).Append('\n');
                if (content.Length > 0)
                    output.Append(content).Append('\n');
                output.Append("```\n");
            }
            else
            {
                for (int k = i + 1; k < end; k++)
                    output.Append(lines[k]).Append('\n');
            }
            Append(output, lines[end], end == lines.Length - 1);
            i = end;
        }
        return output.ToString();
    }

    private static void Append(StringBuilder output, string line, bool last)
    {
        output.Append(line);
        if (!last)
            output.Append('\n');
    }

    /// <summary>The regions of a file by name, and the whole file under the empty name.</summary>
    private static Dictionary<string, string> Regions(string root, string path, Dictionary<string, Dictionary<string, string>> cache, List<string> problems)
    {
        if (cache.TryGetValue(path, out var known))
            return known;

        string full = Path.Combine(root, path);
        if (!File.Exists(full))
        {
            var empty = new Dictionary<string, string>(StringComparer.Ordinal);
            cache[path] = empty;
            return empty;
        }

        SnippetExtractionResult result = CodeSnippets.ExtractRegions(File.ReadAllText(full));
        cache[path] = result.Regions;
        foreach (SnippetProblem problem in result.Problems)
            problems.Add(problem.Format(path));
        return result.Regions;
    }

    private static string Language(string path) => System.IO.Path.GetExtension(path) switch
    {
        ".cs" => "csharp",
        ".csproj" or ".props" or ".targets" or ".slnx" or ".xml" => "xml",
        ".json" => "json",
        ".sh" => "sh",
        ".ps1" => "powershell",
        _ => "text",
    };

    private static string FirstDifference(string a, string b)
    {
        string[] x = a.Split('\n'), y = b.Split('\n');
        int n = Math.Min(x.Length, y.Length);
        for (int i = 0; i < n; i++)
        {
            if (x[i] != y[i])
                return $"line {i + 1}";
        }
        return $"line {n + 1}";
    }

    private static string Relative(string root, string path) => System.IO.Path.GetRelativePath(root, path).Replace('\\', '/');
}
