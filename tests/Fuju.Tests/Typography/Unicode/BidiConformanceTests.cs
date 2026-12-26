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
        var runs = new BidiRun[256];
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
                    ok = SameOrder(lineLevels.AsSpan(0, input.Length), runs, expectedLevels, expectedOrder);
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
                if (expectedLevels[i] >= 0 && expectedLevels[i] != lineLevels[starts[i]])
                {
                    ok = false;
                }

                if (starts[i] + 1 < text.Length && char.IsHighSurrogate(text[starts[i]]) && lineLevels[starts[i] + 1] != lineLevels[starts[i]])
                {
                    ok = false;   // both halves of a pair share a level
                }
            }

            ok &= SameOrder(lineLevels.AsSpan(0, text.Length), runs, expectedLevels, expectedOrder, starts);

            if (!ok)
            {
                failed++;
                if (failed <= 20)
                {
                    failures.Append(line).Append(" | got paragraph ").Append(paragraph.Level).Append(", levels");
                    for (int i = 0; i < starts.Count; i++)
                    {
                        failures.Append(' ').Append(lineLevels[starts[i]]);
                    }

                    failures.AppendLine();
                }
            }
        }

        TestContext.WriteLine($"BidiCharacterTest.txt: {cases - failed} of {cases} cases pass");
        Assert.IsTrue(cases > 90_000, "the test file was not read");
        Assert.AreEqual(0, failed, "failing cases:\n" + failures);
    }

    // BidiTest gives one level per class. BidiCharacterTest uses UTF-16, but its expected order counts code points.
    private static bool SameOrder(ReadOnlySpan<byte> levels, BidiRun[] runs, int[] expectedLevels, int[] expectedOrder,
        List<int>? starts = null)
    {
        int count = BidiResolver.GetVisualRuns(levels, runs);
        int next = 0, covered = 0;
        for (int r = 0; r < count; r++)
        {
            BidiRun run = runs[r];
            int first = run.Start, end = run.Start + run.Length;
            if (starts is not null)
            {
                first = starts.BinarySearch(first);
                end = end == levels.Length ? starts.Count : starts.BinarySearch(end);
                if (first < 0 || end < 0)
                    return false; // A run splits a surrogate pair.
            }

            covered += end - first;
            for (int i = 0; i < end - first; i++)
            {
                int index = run.IsRightToLeft ? end - 1 - i : first + i;
                if (expectedLevels[index] < 0)
                    continue;
                if (next >= expectedOrder.Length || expectedOrder[next++] != index)
                    return false;
            }
        }

        return covered == expectedLevels.Length && next == expectedOrder.Length;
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
