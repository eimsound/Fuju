using System.Text;
using System.Text.RegularExpressions;

namespace Fuju.Docs.Tests.Snippets;

/// <summary>Every relative link in README.md and under docs/ leads to a file that exists, and to a heading it has.</summary>
[TestClass]
public sealed partial class LinkTests
{
    /// <summary>
    /// Targets that may be missing: the gallery application is being written beside the guide and is linked before it
    /// lands on main.
    /// </summary>
    private static readonly string[] AllowedMissing = ["samples/Gallery"];

    [GeneratedRegex(@"(?<!\!)\[[^\]]*\]\((?<target>[^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^(#{1,6})\s+(?<title>.+?)\s*$")]
    private static partial Regex Heading();

    [TestMethod]
    public void EveryRelativeLinkResolves()
    {
        string root = SnippetSync.FindRoot(AppContext.BaseDirectory);
        var pages = Directory.EnumerateFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories).ToList();
        pages.Add(Path.Combine(root, "README.md"));
        var anchors = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var problems = new List<string>();

        foreach (string page in pages.Order(StringComparer.Ordinal))
        {
            string relative = Path.GetRelativePath(root, page).Replace('\\', '/');
            string[] lines = File.ReadAllText(page).Replace("\r\n", "\n").Split('\n');
            bool fence = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                    fence = !fence;
                if (fence)
                    continue;
                foreach (Match match in Link().Matches(StripCode(lines[i])))
                {
                    string target = match.Groups["target"].Value;
                    if (target.Contains("://", StringComparison.Ordinal) || target.StartsWith("mailto:", StringComparison.Ordinal))
                        continue;
                    string file = target, anchor = "";
                    int hash = target.IndexOf('#');
                    if (hash >= 0)
                    {
                        file = target[..hash];
                        anchor = target[(hash + 1)..];
                    }
                    string full = file.Length == 0 ? page : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page)!, Uri.UnescapeDataString(file)));
                    string fullRelative = Path.GetRelativePath(root, full).Replace('\\', '/');
                    if (!File.Exists(full) && !Directory.Exists(full))
                    {
                        if (!AllowedMissing.Any(a => fullRelative.StartsWith(a, StringComparison.Ordinal)))
                            problems.Add($"{relative}:{i + 1}: {target}: no such file.");
                        continue;
                    }
                    if (anchor.Length > 0 && full.EndsWith(".md", StringComparison.Ordinal) && !AnchorsOf(full, anchors).Contains(anchor))
                        problems.Add($"{relative}:{i + 1}: {target}: no heading with that anchor.");
                }
            }
        }
        if (problems.Count > 0)
            Assert.Fail(string.Join('\n', problems));
    }

    private static string StripCode(string line) => Regex.Replace(line, "`[^`]*`", "``");

    private static HashSet<string> AnchorsOf(string path, Dictionary<string, HashSet<string>> cache)
    {
        if (cache.TryGetValue(path, out var known))
            return known;
        var anchors = new HashSet<string>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        bool fence = false;
        foreach (string line in File.ReadAllText(path).Replace("\r\n", "\n").Split('\n'))
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
                fence = !fence;
            Match match = Heading().Match(line);
            if (fence || !match.Success)
                continue;
            string slug = Slug(match.Groups["title"].Value);
            int n = counts.GetValueOrDefault(slug);
            counts[slug] = n + 1;
            anchors.Add(n == 0 ? slug : $"{slug}-{n}");
        }
        cache[path] = anchors;
        return anchors;
    }

    /// <summary>GitHub's anchor for a heading: lower case, spaces to hyphens, other punctuation removed.</summary>
    private static string Slug(string title)
    {
        title = Regex.Replace(title, @"\[([^\]]*)\]\([^)]*\)", "$1");
        var text = new StringBuilder();
        foreach (char c in title.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_')
                text.Append(c);
            else if (c == ' ')
                text.Append('-');
        }
        return text.ToString();
    }
}
