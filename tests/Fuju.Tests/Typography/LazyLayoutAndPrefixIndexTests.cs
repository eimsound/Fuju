using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Typography;

[TestClass]
public sealed class LazyLayoutAndPrefixIndexTests
{
    [TestMethod]
    public void PrefixIndexMatchesNaivePrefixSumsAcrossRebuildsSplicesZerosAndPowerOfTwoBoundaries()
    {
        var rng = new Random(42);
        var tree = new PrefixIndex<int>();
        var model = new List<int>();

        void AssertEquivalent()
        {
            Assert.AreEqual(model.Count, tree.Count);
            int running = 0;
            for (int i = 0; i <= model.Count; i++)
            {
                Assert.AreEqual(running, tree.Prefix(i), $"Prefix({i}) mismatch");
                if (i < model.Count)
                {
                    Assert.AreEqual(model[i], tree[i], $"Index[{i}] mismatch");
                    running += model[i];
                }
            }
            Assert.AreEqual(running, tree.Total);

            // Check Find against naive scanning across boundaries including 0-weight runs.
            for (int probe = 0; probe <= running + 3; probe++)
            {
                int actual = tree.Find(probe);
                if (model.Count == 0)
                {
                    Assert.AreEqual(0, actual);
                    continue;
                }

                // Prefix(actual) <= probe, and either actual == last index with prefix <= probe (power-of-two tie-breaking
                // picks the greatest index whose prefix <= offset).
                int expected = 0;
                int acc = 0;
                for (int i = 0; i < model.Count; i++)
                {
                    if (acc <= probe)
                        expected = i;
                    acc += model[i];
                }
                Assert.AreEqual(expected, actual, $"Find({probe}) mismatch");
            }
        }

        // Initial rebuild with exact power-of-two size and leading/internal zeros.
        int[] initial = [0, 5, 0, 0, 8, 13, 0, 1];
        initial.AsSpan().CopyTo(tree.BeginRebuild(initial.Length));
        tree.EndRebuild();
        model.AddRange(initial);
        AssertEquivalent();

        // Random point updates and edge/mid splices.
        for (int step = 0; step < 30; step++)
        {
            int op = rng.Next(3);
            if (op == 0 && model.Count > 0)
            {
                int idx = rng.Next(model.Count);
                int val = rng.Next(4) == 0 ? 0 : rng.Next(1, 25);
                tree.Set(idx, val);
                model[idx] = val;
            }
            else if (op == 1)
            {
                int idx = rng.Next(model.Count + 1);
                int maxRem = Math.Min(3, model.Count - idx);
                int rem = maxRem > 0 ? rng.Next(maxRem + 1) : 0;
                int ins = rng.Next(4);
                Span<int> span = tree.BeginSplice(idx, rem, ins);
                var inserted = new int[ins];
                for (int j = 0; j < ins; j++)
                    inserted[j] = span[j] = rng.Next(4) == 0 ? 0 : rng.Next(1, 15);
                tree.EndRebuild();
                model.RemoveRange(idx, rem);
                model.InsertRange(idx, inserted);
            }
            else
            {
                int n = rng.Next(0, 18);
                Span<int> span = tree.BeginRebuild(n);
                model.Clear();
                for (int j = 0; j < n; j++)
                {
                    int val = rng.Next(4) == 0 ? 0 : rng.Next(1, 12);
                    span[j] = val;
                    model.Add(val);
                }
                tree.EndRebuild();
            }

            AssertEquivalent();
        }
    }

    [TestMethod]
    public void LazyShapingMatchesEagerLayoutAcrossEditsAndWidthChanges()
    {
        var textSystem = new TestTextSystem();
        var eagerSource = new StringTextSource();
        var lazySource = new StringTextSource();
        string initial = string.Join('\n', Enumerable.Range(0, 12).Select(i => $"Paragraph {i}: hello world testing wrap"));
        eagerSource.SetText(initial);
        lazySource.SetText(initial);

        var eager = new TextLayout(eagerSource);
        var lazy = new TextLayout(lazySource);
        lazy.UseLazyShaping();

        TextLayoutParams Params(float width) => new()
        {
            Direction = TextDirection.Auto,
            DefaultFont = new FontId(1),
            DefaultSize = 14,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = TextWrapping.Wrap,
                Breaker = UnicodeTextBreaker.Instance,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
            },
        };

        eager.Layout(textSystem, Params(160));
        lazy.SetViewRange(0, 80);
        lazy.Layout(textSystem, Params(160));

        // Only paragraphs near view range are initially shaped lazily.
        Assert.IsTrue(lazy.IsShapedUnchecked(0));
        Assert.IsFalse(lazy.IsShapedUnchecked(11));

        // Forcing Ensure across all paragraphs makes tops & total height match eager layout.
        for (int p = 0; p < lazySource.ParagraphCount; p++)
            _ = lazy.Paragraph(p);
        Assert.AreEqual(eager.TotalHeight, lazy.TotalHeight, 0.01);
        for (int p = 0; p < lazySource.ParagraphCount; p++)
            Assert.AreEqual(eager.ParagraphTop(p), lazy.ParagraphTop(p), 0.01);

        // Replace middle paragraphs (split + insert) on both sources cleanly.
        const string replacement = "Replaced A\nInserted B\nInserted C\n";
        int start = eagerSource.ParagraphStart(3);
        int end = eagerSource.ParagraphStart(5);
        replacement.AsSpan().CopyTo(eagerSource.BeginReplace(start, end - start, replacement.Length));
        ParagraphEdit eEdit = eagerSource.EndReplace();
        eager.ReplaceParagraphs(eEdit.First, eEdit.Removed, eEdit.Inserted);

        replacement.AsSpan().CopyTo(lazySource.BeginReplace(start, end - start, replacement.Length));
        ParagraphEdit lEdit = lazySource.EndReplace();
        lazy.ReplaceParagraphs(lEdit.First, lEdit.Removed, lEdit.Inserted);

        eager.Layout(textSystem, Params(100));
        lazy.SetViewRange(0, 1000);
        lazy.Layout(textSystem, Params(100));
        for (int p = 0; p < lazySource.ParagraphCount; p++)
            _ = lazy.Paragraph(p);

        Assert.AreEqual(eager.TotalHeight, lazy.TotalHeight, 0.01);
        for (int p = 0; p < lazySource.ParagraphCount; p++)
            Assert.AreEqual(eager.ParagraphTop(p), lazy.ParagraphTop(p), 0.01);
    }
}
