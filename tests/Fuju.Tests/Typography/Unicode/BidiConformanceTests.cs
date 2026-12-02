using System.Globalization;
using System.Text;
using Fuju.Typography.Unicode;

namespace Fuju.Tests.Typography.Unicode;

/// <summary>Runs <c>BidiTest.txt</c> and <c>BidiCharacterTest.txt</c> in full, through rule L2.</summary>
[TestClass]
public sealed class BidiConformanceTests
{
    private static readonly string[] ClassNames =
        ["L", "R", "AL", "EN", "ES", "ET", "AN", "CS", "NSM", "BN", "B", "S", "WS", "ON", "LRE", "LRO", "RLE", "RLO", "PDF", "LRI", "RLI", "FSI", "PDI"];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void BidiTestPassesInFull()
    {
        var resolver = new BidiResolver();
        int[] expectedLevels = [];
        int[] expectedOrder = [];
        var levels = new byte[256];
        var lineLevels = new byte[256];
        var order = new int[256];
        var classes = new List<BidiClass>();
        int cases = 0, failed = 0;
        var failures = new StringBuilder();

        foreach (string raw in UnicodeTestData.ReadLines("BidiTest.txt"))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (line.StartsWith("@Levels:", StringComparison.Ordinal))
            {
                expectedLevels = ParseLevels(line["@Levels:".Length..]);
                continue;
            }

            if (line.StartsWith("@Reorder:", StringComparison.Ordinal))
            {
                expectedOrder = ParseInts(line["@Reorder:".Length..]);
                continue;
            }

            if (line[0] == '@')
            {
                continue;
            }

            string[] parts = line.Split(';');
            classes.Clear();
            foreach (string name in parts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                classes.Add((BidiClass)Array.IndexOf(ClassNames, name));
            }

            int bits = int.Parse(parts[1].Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            BidiClass[] input = classes.ToArray();
            foreach ((int bit, BidiParagraphDirection direction) in new[] { (1, BidiParagraphDirection.Auto), (2, BidiParagraphDirection.LeftToRight), (4, BidiParagraphDirection.RightToLeft) })
            {
                if ((bits & bit) == 0)
                {
                    continue;
                }

                cases++;
                BidiParagraph paragraph = resolver.ResolveParagraphOfClasses(input, direction, levels);
                bool ok = paragraph.Length == input.Length;
                BidiResolver.ResolveLineLevelsOfClasses(input, levels, paragraph.Level, lineLevels);
                for (int i = 0; i < input.Length && ok; i++)
                {
                    ok = expectedLevels[i] < 0 || expectedLevels[i] == lineLevels[i];
                }

                if (ok)
                {
                    BidiResolver.GetVisualOrder(lineLevels.AsSpan(0, input.Length), order);
                    int next = 0;
                    for (int i = 0; i < input.Length && ok; i++)
                    {
                        if (expectedLevels[order[i]] < 0)
                        {
                            continue;
                        }

                        ok = next < expectedOrder.Length && expectedOrder[next++] == order[i];
                    }

                    ok &= next == expectedOrder.Length;
                }

                if (!ok)
                {
                    failed++;
                    if (failed <= 20)
                    {
                        failures.Append(line).Append(" direction ").Append(direction).Append(": got");
                        for (int i = 0; i < input.Length; i++)
                        {
                            failures.Append(' ').Append(lineLevels[i]);
                        }

                        failures.AppendLine();
                    }
                }
            }
        }

        TestContext.WriteLine($"BidiTest.txt: {cases - failed} of {cases} cases pass");
        Assert.IsTrue(cases > 700_000, "the test file was not read");
        Assert.AreEqual(0, failed, "failing cases:\n" + failures);
    }

    [TestMethod]
    public void BidiCharacterTestPassesInFull()
    {
        var resolver = new BidiResolver();
        var levels = new byte[512];
        var lineLevels = new byte[512];
        var perCodePoint = new byte[512];
        var order = new int[512];
        var runs = new BidiRun[512];
        var starts = new List<int>();
        int cases = 0, failed = 0;
        var failures = new StringBuilder();

        foreach (string line in UnicodeTestData.ReadLines("BidiCharacterTest.txt"))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] fields = line.Split(';');
            starts.Clear();
            string text = UnicodeTestData.ToUtf16(fields[0].Split(' ', StringSplitOptions.RemoveEmptyEntries), starts);
            var direction = fields[1].Trim() switch
            {
                "0" => BidiParagraphDirection.LeftToRight,
                "1" => BidiParagraphDirection.RightToLeft,
                _ => BidiParagraphDirection.Auto,
            };
            int expectedParagraph = int.Parse(fields[2], CultureInfo.InvariantCulture);
            int[] expectedLevels = ParseLevels(fields[3]);
            int[] expectedOrder = ParseInts(fields[4]);
            cases++;

            BidiParagraph paragraph = resolver.ResolveParagraph(text, direction, levels);
            BidiResolver.ResolveLineLevels(text, levels, paragraph.Level, lineLevels);
            bool ok = paragraph.Level == expectedParagraph && paragraph.Length == text.Length;
            for (int i = 0; i < starts.Count; i++)
            {
                perCodePoint[i] = lineLevels[starts[i]];
                if (expectedLevels[i] >= 0 && expectedLevels[i] != perCodePoint[i])
                {
                    ok = false;
                }

                if (starts[i] + 1 < text.Length && char.IsHighSurrogate(text[starts[i]]) && lineLevels[starts[i] + 1] != lineLevels[starts[i]])
                {
                    ok = false;   // both halves of a pair share a level
                }
            }

            // Per-position order (L2).
            BidiResolver.GetVisualOrder(perCodePoint.AsSpan(0, starts.Count), order);
            ok &= SameOrder(order.AsSpan(0, starts.Count), expectedLevels, expectedOrder);

            // The same order from the visual runs of the UTF-16 levels.
            int runCount = BidiResolver.GetVisualRuns(lineLevels.AsSpan(0, text.Length), runs);
            int written = 0;
            for (int r = 0; r < runCount; r++)
            {
                BidiRun run = runs[r];
                int first = starts.BinarySearch(run.Start);
                int last = starts.BinarySearch(run.Start + run.Length - 1);
                if (last < 0)
                {
                    last = ~last - 1;
                }

                for (int k = 0; k <= last - first; k++)
                {
                    order[written++] = run.IsRightToLeft ? last - k : first + k;
                }
            }

            ok &= written == starts.Count && SameOrder(order.AsSpan(0, written), expectedLevels, expectedOrder);

            if (!ok)
            {
                failed++;
                if (failed <= 20)
                {
                    failures.Append(line).Append(" | got paragraph ").Append(paragraph.Level).Append(", levels");
                    for (int i = 0; i < starts.Count; i++)
                    {
                        failures.Append(' ').Append(perCodePoint[i]);
                    }

                    failures.AppendLine();
                }
            }
        }

        TestContext.WriteLine($"BidiCharacterTest.txt: {cases - failed} of {cases} cases pass");
        Assert.IsTrue(cases > 90_000, "the test file was not read");
        Assert.AreEqual(0, failed, "failing cases:\n" + failures);
    }

    private static bool SameOrder(ReadOnlySpan<int> order, int[] expectedLevels, int[] expectedOrder)
    {
        int next = 0;
        foreach (int index in order)
        {
            if (expectedLevels[index] < 0)
            {
                continue;
            }

            if (next >= expectedOrder.Length || expectedOrder[next++] != index)
            {
                return false;
            }
        }

        return next == expectedOrder.Length;
    }

    private static int[] ParseLevels(string text)
    {
        string[] tokens = text.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var result = new int[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
        {
            result[i] = tokens[i] == "x" ? -1 : int.Parse(tokens[i], CultureInfo.InvariantCulture);
        }

        return result;
    }

    private static int[] ParseInts(string text)
    {
        string[] tokens = text.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var result = new int[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
        {
            result[i] = int.Parse(tokens[i], CultureInfo.InvariantCulture);
        }

        return result;
    }
}
