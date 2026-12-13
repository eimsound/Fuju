using System.Globalization;
using Fuju.Testing;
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
    [DataRow(512)]
    [DataRow(0)]
    public void LazyShapingMatchesEagerLayoutAcrossEditsAndWidthChanges(int kept)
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
        lazy.ShapedParagraphsKept = kept;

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

        // Kept none, a layout releases those out of view, which keep their heights, and are shaped again when asked for.
        lazy.Layout(textSystem, Params(160));
        Assert.AreEqual(kept == 0, !lazy.IsShapedUnchecked(11));
        AssertSame();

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

        // Edits around released paragraphs, then a view of the first lines only.
        lazy.SetViewRange(0, 40);
        lazy.Layout(textSystem, Params(100));
        string insertion = "New one\nNew two that wraps around the narrow width\n";
        foreach (StringTextSource source in new[] { eagerSource, lazySource })
            insertion.AsSpan().CopyTo(source.BeginReplace(source.ParagraphStart(9), 0, insertion.Length));
        ParagraphEdit edit = eagerSource.EndReplace();
        eager.ReplaceParagraphs(edit.First, edit.Removed, edit.Inserted);
        edit = lazySource.EndReplace();
        lazy.ReplaceParagraphs(edit.First, edit.Removed, edit.Inserted);
        foreach (StringTextSource source in new[] { eagerSource, lazySource })
            source.BeginReplace(source.ParagraphStart(1), source.ParagraphStart(3) - source.ParagraphStart(1), 0);
        edit = eagerSource.EndReplace();
        eager.ReplaceParagraphs(edit.First, edit.Removed, edit.Inserted);
        edit = lazySource.EndReplace();
        lazy.ReplaceParagraphs(edit.First, edit.Removed, edit.Inserted);
        eager.Layout(textSystem, Params(100));
        lazy.Layout(textSystem, Params(100));
        for (int p = 0; p < lazySource.ParagraphCount; p++)
            _ = lazy.Paragraph(p);
        lazy.Layout(textSystem, Params(100));
        AssertSame();

        // Everything that reads a released paragraph shapes it again: the caret, hit-testing, ranges, line movement.
        void AssertSame()
        {
            Assert.AreEqual(eager.TotalHeight, lazy.TotalHeight, 0.01);
            for (int p = 0; p < lazySource.ParagraphCount; p++)
                Assert.AreEqual(eager.ParagraphTop(p), lazy.ParagraphTop(p), 0.01, "top of " + p);
            int last = lazySource.ParagraphCount - 1;
            int end = lazySource.ParagraphStart(last) + lazySource.ParagraphText(last).Length;
            for (int i = 0; i <= end; i += 7)
            {
                var position = new TextPosition(i);
                Assert.AreEqual(eager.CaretRect(position), lazy.CaretRect(position), "caret at " + i);
                Assert.AreEqual(eager.TryMoveToLine(position, 30, true, out TextPosition down), lazy.TryMoveToLine(position, 30, true, out TextPosition lazyDown));
                Assert.AreEqual(down, lazyDown, "down from " + i);
                Rect caret = eager.CaretRect(position);
                Assert.AreEqual(eager.HitTest(new Point(caret.X + 3, caret.Y + 2)), lazy.HitTest(new Point(caret.X + 3, caret.Y + 2)), "hit near " + i);
            }

            Span<Rect> eagerRects = stackalloc Rect[64], lazyRects = stackalloc Rect[64];
            int count = eager.GetRangeRects(3, end - 3, eagerRects);
            Assert.AreEqual(count, lazy.GetRangeRects(3, end - 3, lazyRects));
            Assert.IsTrue(eagerRects[..count].SequenceEqual(lazyRects[..count]), "range rectangles");
        }
    }

    [TestMethod]
    public void ScrollingALongDocumentHoldsTheViewAndTheParagraphsKeptAndAllocatesNothingOnceWarm()
    {
        var textSystem = new TestTextSystem();
        var source = new StringTextSource();
        source.SetText(string.Join('\n', Enumerable.Range(0, 20_000).Select(i => $"line {i,6} of a document scrolled from top to bottom")));
        var layout = new TextLayout(source);
        layout.UseLazyShaping();
        layout.ShapedParagraphsKept = 100;
        var parameters = new TextLayoutParams
        {
            Direction = TextDirection.Auto,
            DefaultFont = new FontId(1),
            DefaultSize = 14,
            Lines = new LineOptions { MaxWidth = 2000, Wrapping = TextWrapping.Wrap, Breaker = UnicodeTextBreaker.Instance, LineHeight = float.NaN, TabWidth = float.NaN },
        };
        layout.SetViewRange(0, 300);
        layout.Layout(textSystem, parameters);
        int inView = layout.HeldParagraphsUnchecked;
        Assert.IsTrue(inView is > 5 and < 100, inView.ToString(CultureInfo.InvariantCulture));

        // Every paragraph asked for, as a scan between two layouts: those held stay bounded all along.
        int most = 0;
        for (int p = 0; p < source.ParagraphCount; p++)
        {
            _ = layout.Paragraph(p);
            most = Math.Max(most, layout.HeldParagraphsUnchecked);
        }

        Assert.IsLessThanOrEqualTo(inView + 100 + (100 / 8) + 1, most);
        double[] tops = [.. Enumerable.Range(0, source.ParagraphCount + 1).Select(layout.ParagraphTop)];
        layout.Layout(textSystem, parameters);
        Assert.IsLessThanOrEqualTo(inView + 100 + (100 / 8), layout.HeldParagraphsUnchecked);
        Assert.IsFalse(layout.IsShapedUnchecked(10_000), "released");
        Assert.AreEqual(tops[10_000], layout.ParagraphTop(10_000), "a released paragraph keeps its height");
        Assert.AreEqual(tops[^1], layout.TotalHeight);
        Assert.AreEqual("line  10000 of a document scrolled from top to bottom".Length, layout.Paragraph(10_000).Lines[0].End, "shaped again");

        // Scrolling down a screen at a time through paragraphs released before: the layouts released are shaped again.
        double y = 0;
        void Scroll(int screens)
        {
            for (int i = 0; i < screens; i++)
            {
                y += 300;
                layout.SetViewRange(y, y + 300);
                layout.Layout(textSystem, parameters);
                for (int p = layout.ParagraphAtY(y); p < source.ParagraphCount && layout.ParagraphTop(p) < y + 300; p++)
                    _ = layout.Paragraph(p).LineCount; // as painting reads them
            }
        }

        Scroll(20);
        Allocations.AssertNone(4, _ => Scroll(10), "scrolling through paragraphs shaped again");
        Assert.IsLessThanOrEqualTo(inView + 100 + (100 / 8) + 1, layout.HeldParagraphsUnchecked);
        Assert.AreEqual(tops[^1], layout.TotalHeight);
    }
}
