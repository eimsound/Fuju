using Fuju.Snippets;

namespace Fuju.Docs.Tests.Snippets;

/// <summary>
/// Unit tests for the shared <see cref="CodeSnippets"/> extraction, marker stripping and formatting engine,
/// and for <see cref="SnippetSync"/> page verification.
/// </summary>
[TestClass]
public sealed class CodeSnippetsTests
{
    private static string Mark(string commentPrefix, string keyword, string name, string suffix = "") =>
        commentPrefix + " " + keyword + " " + name + suffix;

    private static string JoinLines(params string[] lines) => string.Join('\n', lines);

    [TestMethod]
    public void NormaliseLineEndingsConvertsCrLfToLf()
    {
        Assert.AreEqual("a\nb\nc\n", CodeSnippets.NormaliseLineEndings("a\r\nb\r\nc\r\n"));
        Assert.AreEqual("a\nb", CodeSnippets.NormaliseLineEndings("a\nb"));
    }

    [TestMethod]
    public void FormatDedentsCommonSpacesAndTrimsBlankLinesAndTrailingSpaces()
    {
        string input = string.Join("\r\n",
            "",
            "    ",
            "    public sealed class Counter   ",
            "    {",
            "        public int Value { get; set; }  ",
            "        ",
            "        public void Increment() => Value++;\t",
            "    }",
            "   ",
            "");

        string expected = JoinLines(
            "public sealed class Counter",
            "{",
            "    public int Value { get; set; }",
            "",
            "    public void Increment() => Value++;",
            "}");

        Assert.AreEqual(expected, CodeSnippets.Format(input));
    }

    [TestMethod]
    public void FormatDedentsCommonTabsAndPreservesRelativeTabs()
    {
        string input = JoinLines(
            "\t\tpublic void Run()",
            "\t\t{",
            "\t\t\tStep();",
            "\t\t}");

        string expected = JoinLines(
            "public void Run()",
            "{",
            "\tStep();",
            "}");

        Assert.AreEqual(expected, CodeSnippets.Format(input));
    }

    [TestMethod]
    public void FormatHandlesMixedSpacesAndTabsByCommonPrefix()
    {
        string input = JoinLines(
            "  \tvar a = 1;",
            "  \t\tvar b = 2;");

        string expected = JoinLines(
            "var a = 1;",
            "\tvar b = 2;");

        Assert.AreEqual(expected, CodeSnippets.Format(input));

        string incompatible = JoinLines(
            "\tvar a = 1;",
            "    var b = 2;");
        Assert.AreEqual(incompatible, CodeSnippets.Format(incompatible));
    }

    [TestMethod]
    public void FormatBlankLinesInsideBlockDoNotPreventDedenting()
    {
        string input = JoinLines(
            "        first();",
            "  ",
            "        second();");

        string expected = JoinLines(
            "first();",
            "",
            "second();");

        Assert.AreEqual(expected, CodeSnippets.Format(input));
    }

    [TestMethod]
    public void FormatEmptyOrWhitespaceOnlyReturnsEmpty()
    {
        Assert.AreEqual("", CodeSnippets.Format(""));
        Assert.AreEqual("", CodeSnippets.Format("   \r\n\t\r\n  "));
    }

    [TestMethod]
    public void FormatStripsSnippetMarkersBeforeCalculatingCommonIndentation()
    {
        string input = JoinLines(
            Mark("//", "snippet:", "outer"),
            "        " + Mark("//", "snippet:", "inner"),
            "        Button(\"Save\", Save)",
            Mark("//", "endsnippet:", "inner"),
            "            .Width(120);",
            Mark("#", "snippet:", "tag"),
            Mark("<!--", "endsnippet:", "tag", " -->"),
            Mark("//", "endsnippet:", "outer"));

        string expected = JoinLines(
            "Button(\"Save\", Save)",
            "    .Width(120);");

        Assert.AreEqual(expected, CodeSnippets.Format(input));
    }

    [TestMethod]
    public void FormatCanKeepMarkersWhenStripMarkersIsFalse()
    {
        string markerLine = Mark("//", "snippet:", "kept");
        string input = JoinLines(
            "    " + markerLine,
            "    int x = 1;");

        string expected = JoinLines(
            markerLine,
            "int x = 1;");

        Assert.AreEqual(expected, CodeSnippets.Format(input, stripMarkers: false));
    }

    [TestMethod]
    public void TryParseMarkerAcceptsValidCommentForms()
    {
        Assert.IsTrue(CodeSnippets.TryParseMarker(Mark("//", "snippet:", "counter"), out bool isEnd, out string name));
        Assert.IsFalse(isEnd);
        Assert.AreEqual("counter", name);

        Assert.IsTrue(CodeSnippets.TryParseMarker("    " + Mark("//", "endsnippet:", "test-1.a_b") + "   ", out isEnd, out name));
        Assert.IsTrue(isEnd);
        Assert.AreEqual("test-1.a_b", name);

        Assert.IsTrue(CodeSnippets.TryParseMarker("\t#snippet:no-space", out isEnd, out name));
        Assert.IsFalse(isEnd);
        Assert.AreEqual("no-space", name);

        Assert.IsTrue(CodeSnippets.TryParseMarker("  " + Mark("<!--", "snippet:", "xml-block", " -->  "), out isEnd, out name));
        Assert.IsFalse(isEnd);
        Assert.AreEqual("xml-block", name);

        Assert.IsTrue(CodeSnippets.TryParseMarker(Mark("<!--", "endsnippet:", "xml-block", "-->"), out isEnd, out name));
        Assert.IsTrue(isEnd);
        Assert.AreEqual("xml-block", name);
    }

    [TestMethod]
    public void TryParseMarkerRejectsInvalidForms()
    {
        Assert.IsFalse(CodeSnippets.TryParseMarker("", out _, out _));
        Assert.IsFalse(CodeSnippets.TryParseMarker("#region helpers", out _, out _));
        Assert.IsFalse(CodeSnippets.TryParseMarker("  // just a comment", out _, out _));
        Assert.IsFalse(CodeSnippets.TryParseMarker(Mark("//", "snippet:", ""), out _, out _));
        Assert.IsFalse(CodeSnippets.TryParseMarker(Mark("//", "snippet:", "two words"), out _, out _));
        Assert.IsFalse(CodeSnippets.TryParseMarker(Mark("<!--", "snippet:", "unclosed"), out _, out _));
        Assert.IsFalse(CodeSnippets.TryParseMarker(Mark("//", "snippet:", "trail", " extra"), out _, out _));
        Assert.IsFalse(CodeSnippets.TryParseMarker("string s = \"" + Mark("//", "snippet:", "inline") + "\";", out _, out _));
    }

    [TestMethod]
    public void ExtractRegionsExtractsWholeFileNestedAndOverlappingRegions()
    {
        string source = JoinLines(
            "using Fuju;",
            "",
            Mark("//", "snippet:", "outer"),
            "public sealed class Demo",
            "{",
            "    " + Mark("//", "snippet:", "inner"),
            "    public void Run()",
            "    {",
            "        " + Mark("//", "snippet:", "overlap"),
            "        First();",
            "    " + Mark("//", "endsnippet:", "inner"),
            "        Second();",
            "        " + Mark("//", "endsnippet:", "overlap"),
            "    }",
            "}",
            Mark("//", "endsnippet:", "outer"),
            "");

        SnippetExtractionResult result = CodeSnippets.ExtractRegions(source);

        Assert.IsEmpty(result.Problems);
        Assert.AreEqual(JoinLines(
            "using Fuju;",
            "",
            "public sealed class Demo",
            "{",
            "    public void Run()",
            "    {",
            "        First();",
            "        Second();",
            "    }",
            "}"), result.Regions[""]);

        Assert.AreEqual(JoinLines(
            "public sealed class Demo",
            "{",
            "    public void Run()",
            "    {",
            "        First();",
            "        Second();",
            "    }",
            "}"), result.Regions["outer"]);

        Assert.AreEqual(JoinLines(
            "public void Run()",
            "{",
            "    First();"), result.Regions["inner"]);

        Assert.AreEqual(JoinLines(
            "First();",
            "Second();"), result.Regions["overlap"]);
    }

    [TestMethod]
    public void ExtractRegionsHandlesEmptyAndWhitespaceOnlyRegions()
    {
        string source = JoinLines(
            Mark("//", "snippet:", "empty"),
            "    ",
            Mark("//", "endsnippet:", "empty"));

        SnippetExtractionResult result = CodeSnippets.ExtractRegions(source);

        Assert.IsEmpty(result.Problems);
        Assert.AreEqual("", result.Regions["empty"]);
        Assert.AreEqual("", result.Regions[""]);
    }

    [TestMethod]
    public void ExtractRegionsReportsDuplicateUnclosedAndOrphanedMarkersWithLineNumbers()
    {
        string source = JoinLines(
            Mark("//", "snippet:", "dup"),
            "int a = 1;",
            Mark("//", "snippet:", "dup"),
            "int b = 2;",
            Mark("//", "endsnippet:", "dup"),
            Mark("//", "endsnippet:", "orphan"),
            Mark("//", "snippet:", "unclosed"),
            "int c = 3;");

        SnippetExtractionResult result = CodeSnippets.ExtractRegions(source);

        Assert.HasCount(3, result.Problems);
        Assert.AreEqual(new SnippetProblem(3, "region 'dup' is declared twice."), result.Problems[0]);
        Assert.AreEqual("sample.cs:3: region 'dup' is declared twice.", result.Problems[0].Format("sample.cs"));
        Assert.AreEqual(new SnippetProblem(6, "endsnippet 'orphan' without its start."), result.Problems[1]);
        Assert.AreEqual(new SnippetProblem(0, "region 'unclosed' has no endsnippet."), result.Problems[2]);
        Assert.AreEqual("sample.cs: region 'unclosed' has no endsnippet.", result.Problems[2].Format("sample.cs"));
    }

    [TestMethod]
    public void SnippetSyncRewritesAndVerifiesTemporaryRepository()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "fuju-snippet-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(tempRoot, "docs", "guide"));
            Directory.CreateDirectory(Path.Combine(tempRoot, "tests", "Fuju.Docs.Tests"));

            string demoPath = Path.Combine(tempRoot, "tests", "Fuju.Docs.Tests", "Demo.cs");
            File.WriteAllText(demoPath, JoinLines(
                "public sealed class Demo",
                "{",
                "    " + Mark("//", "snippet:", "shown"),
                "    public int Count => 42;",
                "    " + Mark("//", "endsnippet:", "shown"),
                "    " + Mark("//", "snippet:", "unused"),
                "    public int Unused => 0;",
                "    " + Mark("//", "endsnippet:", "unused"),
                "}") + "\n");

            string guidePath = Path.Combine(tempRoot, "docs", "guide", "intro.md");
            File.WriteAllText(guidePath, JoinLines(
                "# Intro",
                "",
                "<!-- snippet: tests/Fuju.Docs.Tests/Demo.cs#shown -->",
                "```csharp",
                "stale();",
                "```",
                "<!-- endsnippet -->",
                "",
                "```csharp",
                "untracked();",
                "```",
                "") + "\n");

            string readmePath = Path.Combine(tempRoot, "README.md");
            File.WriteAllText(readmePath, JoinLines(
                "<!-- snippet: tests/Fuju.Docs.Tests/Demo.cs -->",
                "<!-- endsnippet -->") + "\n");

            List<string> checkProblems = SnippetSync.Run(tempRoot, write: false);
            Assert.IsTrue(checkProblems.Exists(static p => p.Contains("docs/guide/intro.md: differs from its sources", StringComparison.Ordinal)));
            Assert.IsTrue(checkProblems.Exists(static p => p.Contains("a C# block that is not a snippet", StringComparison.Ordinal)));
            Assert.IsTrue(checkProblems.Exists(static p => p.Contains("region 'unused' is not shown", StringComparison.Ordinal)));

            // Remove the untracked fence and mark the unused region used to verify a clean sync roundtrip.
            File.WriteAllText(guidePath, JoinLines(
                "# Intro",
                "",
                "<!-- snippet: tests/Fuju.Docs.Tests/Demo.cs#shown -->",
                "```csharp",
                "stale();",
                "```",
                "<!-- endsnippet -->",
                "",
                "<!-- snippet: tests/Fuju.Docs.Tests/Demo.cs#unused -->",
                "<!-- endsnippet -->") + "\n");

            List<string> writeProblems = SnippetSync.Run(tempRoot, write: true);
            Assert.IsEmpty(writeProblems, string.Join('\n', writeProblems));

            string expectedGuide = JoinLines(
                "# Intro",
                "",
                "<!-- snippet: tests/Fuju.Docs.Tests/Demo.cs#shown -->",
                "```csharp",
                "public int Count => 42;",
                "```",
                "<!-- endsnippet -->",
                "",
                "<!-- snippet: tests/Fuju.Docs.Tests/Demo.cs#unused -->",
                "```csharp",
                "public int Unused => 0;",
                "```",
                "<!-- endsnippet -->") + "\n";
            Assert.AreEqual(expectedGuide, File.ReadAllText(guidePath).Replace("\r\n", "\n"));

            List<string> verified = SnippetSync.Run(tempRoot, write: false);
            Assert.IsEmpty(verified, string.Join('\n', verified));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
