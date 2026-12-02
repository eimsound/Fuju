using System.Text;
using Fuju.Typography.Unicode;

namespace Fuju.Tests.Typography.Unicode;

/// <summary>Runs <c>GraphemeBreakTest.txt</c> and <c>LineBreakTest.txt</c> in full.</summary>
[TestClass]
public sealed class SegmentationConformanceTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>Line break opportunities into an array of the enumeration (fine in tests; see <see cref="LineBreaker"/>).</summary>
    private static void Break(ReadOnlySpan<char> text, LineBreakOpportunity[] result) =>
        LineBreaker.GetOpportunities(text, System.Runtime.InteropServices.MemoryMarshal.AsBytes(result.AsSpan()));

    [TestMethod]
    public void GraphemeBreakTestPassesInFull()
    {
        int cases = 0;
        var failures = new StringBuilder();
        int failed = 0;
        foreach (string line in UnicodeTestData.ReadLines("GraphemeBreakTest.txt"))
        {
            if (!TryParse(line, out string text, out List<int> starts, out List<bool> breaks))
            {
                continue;
            }

            cases++;
            bool ok = true;

            // IsBoundary at every code point boundary.
            for (int i = 0; i <= starts.Count; i++)
            {
                int position = i == starts.Count ? text.Length : starts[i];
                if (GraphemeClusters.IsBoundary(text, position) != breaks[i])
                {
                    ok = false;
                }
            }

            // Next and Previous walk exactly the expected boundaries.
            var expected = new List<int>();
            for (int i = 0; i <= starts.Count; i++)
            {
                if (breaks[i])
                {
                    expected.Add(i == starts.Count ? text.Length : starts[i]);
                }
            }

            var forward = new List<int> { 0 };
            for (int p = 0; p < text.Length;)
            {
                p = GraphemeClusters.Next(text, p);
                forward.Add(p);
            }

            var backward = new List<int> { text.Length };
            for (int p = text.Length; p > 0;)
            {
                p = GraphemeClusters.Previous(text, p);
                backward.Insert(0, p);
            }

            if (!forward.SequenceEqual(expected) || !backward.SequenceEqual(expected))
            {
                ok = false;
            }

            if (!ok)
            {
                failed++;
                if (failed <= 20)
                {
                    failures.AppendLine(line);
                }
            }
        }

        TestContext.WriteLine($"GraphemeBreakTest.txt: {cases - failed} of {cases} cases pass");
        Assert.IsTrue(cases > 700, "the test file was not read");
        Assert.AreEqual(0, failed, "failing cases:\n" + failures);
    }

    [TestMethod]
    public void LineBreakTestPassesInFull()
    {
        int cases = 0;
        int failed = 0;
        var failures = new StringBuilder();
        var opportunities = new LineBreakOpportunity[256];
        foreach (string line in UnicodeTestData.ReadLines("LineBreakTest.txt"))
        {
            if (!TryParse(line, out string text, out List<int> starts, out List<bool> breaks))
            {
                continue;
            }

            cases++;
            if (opportunities.Length < text.Length)
            {
                opportunities = new LineBreakOpportunity[text.Length * 2];
            }

            Break(text, opportunities);
            bool ok = true;
            for (int i = 1; i <= starts.Count; i++)
            {
                int position = i == starts.Count ? text.Length : starts[i];
                bool actual = opportunities[position - 1] != LineBreakOpportunity.None;
                if (actual != breaks[i])
                {
                    ok = false;
                }
            }

            if (!ok)
            {
                failed++;
                if (failed <= 30)
                {
                    failures.AppendLine(line);
                    failures.Append("    got:");
                    for (int i = 1; i <= starts.Count; i++)
                    {
                        int position = i == starts.Count ? text.Length : starts[i];
                        failures.Append(opportunities[position - 1] != LineBreakOpportunity.None ? " ÷" : " ×");
                    }

                    failures.AppendLine();
                }
            }
        }

        TestContext.WriteLine($"LineBreakTest.txt: {cases - failed} of {cases} cases pass");
        Assert.IsTrue(cases > 19000, "the test file was not read");
        Assert.AreEqual(0, failed, "failing cases:\n" + failures);
    }

    /// <summary>Parses "÷ 0020 × 0308 ÷ # comment": the text, where each code point starts, and whether each boundary breaks.</summary>
    private static bool TryParse(string line, out string text, out List<int> starts, out List<bool> breaks)
    {
        starts = [];
        breaks = [];
        text = "";
        int hash = line.IndexOf('#');
        string data = (hash >= 0 ? line[..hash] : line).Trim();
        if (data.Length == 0)
        {
            return false;
        }

        var hex = new List<string>();
        foreach (string token in data.Split(' ', '\t'))
        {
            if (token.Length == 0)
            {
                continue;
            }

            if (token == "÷")
            {
                breaks.Add(true);
            }
            else if (token == "×")
            {
                breaks.Add(false);
            }
            else
            {
                hex.Add(token);
            }
        }

        text = UnicodeTestData.ToUtf16(hex.ToArray(), starts);
        return true;
    }
}
