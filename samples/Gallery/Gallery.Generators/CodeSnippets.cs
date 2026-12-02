using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fuju.Snippets;

/// <summary>A structural problem found while extracting snippet regions from source text.</summary>
internal readonly struct SnippetProblem : IEquatable<SnippetProblem>
{
    /// <summary>Creates a problem at a 1-based line number, or line <c>0</c> for file-wide problems.</summary>
    public SnippetProblem(int line, string message)
    {
        Line = line;
        Message = message ?? throw new ArgumentNullException(nameof(message));
    }

    /// <summary>The 1-based line number where the problem occurred, or <c>0</c> when no single line applies.</summary>
    public int Line { get; }

    /// <summary>The human-readable description of the problem.</summary>
    public string Message { get; }

    /// <summary>Formats the problem with an optional source path.</summary>
    public string Format(string path = "")
    {
        if (string.IsNullOrEmpty(path))
            return Line > 0 ? "line " + Line.ToString(CultureInfo.InvariantCulture) + ": " + Message : Message;
        return Line > 0 ? path + ":" + Line.ToString(CultureInfo.InvariantCulture) + ": " + Message : path + ": " + Message;
    }

    /// <inheritdoc/>
    public bool Equals(SnippetProblem other) => Line == other.Line && string.Equals(Message, other.Message, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SnippetProblem other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => unchecked((Line * 397) ^ StringComparer.Ordinal.GetHashCode(Message));

    public static bool operator ==(SnippetProblem left, SnippetProblem right) => left.Equals(right);

    public static bool operator !=(SnippetProblem left, SnippetProblem right) => !left.Equals(right);
}

/// <summary>The extracted regions and any marker problems found in a source text.</summary>
internal sealed class SnippetExtractionResult
{
    /// <summary>Creates an extraction result.</summary>
    public SnippetExtractionResult(Dictionary<string, string> regions, List<SnippetProblem> problems)
    {
        Regions = regions ?? throw new ArgumentNullException(nameof(regions));
        Problems = problems ?? throw new ArgumentNullException(nameof(problems));
    }

    /// <summary>
    /// Extracted snippets keyed by region name, with the whole marker-stripped source stored under <c>""</c>.
    /// </summary>
    public Dictionary<string, string> Regions { get; }

    /// <summary>Boundary marker errors found while scanning the source.</summary>
    public List<SnippetProblem> Problems { get; }
}

/// <summary>
/// Shared extraction, marker stripping, dedenting and formatting rules for both Gallery examples and documentation
/// code snippets.
/// </summary>
internal static class CodeSnippets
{
    /// <summary>Normalises Windows CRLF line endings to LF.</summary>
    public static string NormaliseLineEndings(string text)
    {
        if (text is null)
            throw new ArgumentNullException(nameof(text));
        return text.Replace("\r\n", "\n");
    }

    /// <summary>
    /// Normalises line endings, strips any snippet boundary markers when <paramref name="stripMarkers"/> is set,
    /// trims leading and trailing blank lines, removes common leading indentation, and trims trailing whitespace on
    /// every line. Returns text joined by <c>\n</c> without a trailing newline, or <c>""</c> when nothing remains.
    /// </summary>
    public static string Format(string source, bool stripMarkers = true)
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));
        if (source.Length == 0)
            return "";

        string[] lines = NormaliseLineEndings(source).TrimEnd('\n').Split('\n');
        return FormatLines(lines, stripMarkers);
    }

    /// <summary>
    /// Formats a sequence of lines using the shared snippet rules: optional marker stripping, leading and trailing
    /// blank line trimming, common indentation removal, and per-line trailing whitespace trimming.
    /// </summary>
    public static string FormatLines(IReadOnlyList<string> lines, bool stripMarkers = true)
    {
        if (lines is null)
            throw new ArgumentNullException(nameof(lines));

        IReadOnlyList<string> effective = lines;
        if (stripMarkers)
        {
            var filtered = new List<string>(lines.Count);
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                if (!TryParseMarker(line, out _, out _))
                    filtered.Add(line);
            }

            effective = filtered;
        }

        int first = 0;
        int last = effective.Count - 1;
        while (first <= last && IsBlank(effective[first]))
            first++;
        while (last >= first && IsBlank(effective[last]))
            last--;
        if (first > last)
            return "";

        string referenceLine = effective[first];
        int commonIndent = LeadingIndentLength(referenceLine);
        for (int i = first + 1; i <= last && commonIndent > 0; i++)
        {
            string line = effective[i];
            if (IsBlank(line))
                continue;
            int limit = Math.Min(commonIndent, line.Length);
            int matched = 0;
            while (matched < limit && line[matched] == referenceLine[matched])
                matched++;
            commonIndent = matched;
        }

        var output = new StringBuilder();
        for (int i = first; i <= last; i++)
        {
            if (i > first)
                output.Append('\n');
            string line = effective[i];
            if (IsBlank(line))
                continue;

            int end = line.Length;
            while (end > commonIndent && char.IsWhiteSpace(line[end - 1]))
                end--;
            output.Append(line, commonIndent, end - commonIndent);
        }

        return output.ToString();
    }

    /// <summary>
    /// Extracts every named snippet region (<c>snippet: name</c> ... <c>endsnippet: name</c>) and the whole
    /// marker-stripped source under <c>""</c>. Supports nested and overlapping regions and reports structural marker
    /// problems.
    /// </summary>
    public static SnippetExtractionResult ExtractRegions(string source)
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));

        var regions = new Dictionary<string, string>(StringComparer.Ordinal);
        var problems = new List<SnippetProblem>();
        string[] lines = NormaliseLineEndings(source).TrimEnd('\n').Split('\n');

        var open = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var openOrder = new List<string>();
        var whole = new List<string>(lines.Length);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (TryParseMarker(line, out bool isEnd, out string name))
            {
                if (!isEnd)
                {
                    if (open.ContainsKey(name) || regions.ContainsKey(name))
                        problems.Add(new SnippetProblem(i + 1, "region '" + name + "' is declared twice."));
                    open[name] = new List<string>();
                    if (!openOrder.Contains(name))
                        openOrder.Add(name);
                }
                else
                {
                    if (!open.TryGetValue(name, out List<string>? body) || body is null)
                    {
                        problems.Add(new SnippetProblem(i + 1, "endsnippet '" + name + "' without its start."));
                    }
                    else
                    {
                        open.Remove(name);
                        openOrder.Remove(name);
                        regions[name] = FormatLines(body, stripMarkers: false);
                    }
                }

                continue;
            }

            whole.Add(line);
            foreach (List<string> body in open.Values)
                body.Add(line);
        }

        for (int i = 0; i < openOrder.Count; i++)
            problems.Add(new SnippetProblem(0, "region '" + openOrder[i] + "' has no endsnippet."));

        regions[""] = FormatLines(whole, stripMarkers: false);
        return new SnippetExtractionResult(regions, problems);
    }

    /// <summary>
    /// Parses a single source line as a snippet boundary marker (<c>// snippet: name</c>, <c>// endsnippet: name</c>,
    /// or the <c>#</c> and <c>&lt;!-- --&gt;</c> equivalents).
    /// </summary>
    public static bool TryParseMarker(string line, out bool isEnd, out string name)
    {
        isEnd = false;
        name = "";
        if (string.IsNullOrEmpty(line))
            return false;

        int i = 0;
        while (i < line.Length && char.IsWhiteSpace(line[i]))
            i++;

        bool isHtmlComment = false;
        if (MatchAt(line, i, "<!--"))
        {
            isHtmlComment = true;
            i += 4;
        }
        else if (MatchAt(line, i, "//"))
        {
            i += 2;
        }
        else if (i < line.Length && line[i] == '#')
        {
            i += 1;
        }
        else
        {
            return false;
        }

        while (i < line.Length && char.IsWhiteSpace(line[i]))
            i++;

        if (MatchAt(line, i, "snippet:"))
        {
            isEnd = false;
            i += 8;
        }
        else if (MatchAt(line, i, "endsnippet:"))
        {
            isEnd = true;
            i += 11;
        }
        else
        {
            return false;
        }

        while (i < line.Length && char.IsWhiteSpace(line[i]))
            i++;

        int nameStart = i;
        while (i < line.Length && IsNameChar(line[i]) && (!isHtmlComment || !MatchAt(line, i, "-->")))
            i++;

        if (i == nameStart)
            return false;

        string parsedName = line.Substring(nameStart, i - nameStart);

        while (i < line.Length && char.IsWhiteSpace(line[i]))
            i++;

        if (isHtmlComment)
        {
            if (!MatchAt(line, i, "-->"))
                return false;
            i += 3;
            while (i < line.Length && char.IsWhiteSpace(line[i]))
                i++;
        }

        if (i != line.Length)
            return false;

        name = parsedName;
        return true;
    }

    private static bool MatchAt(string text, int index, string value) =>
        index + value.Length <= text.Length && string.CompareOrdinal(text, index, value, 0, value.Length) == 0;

    private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-';

    private static bool IsBlank(string line)
    {
        for (int i = 0; i < line.Length; i++)
        {
            if (!char.IsWhiteSpace(line[i]))
                return false;
        }

        return true;
    }

    private static int LeadingIndentLength(string line)
    {
        int i = 0;
        while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
            i++;
        return i;
    }
}
