using Fuju.Editing;
using Fuju.Typography;

namespace Fuju.Tests.Editing;

[TestClass]
public sealed class TextBoundariesTests
{
    /// <summary>An editor's own document: lines kept apart, each separated from the next by one <c>\n</c>.</summary>
    private sealed class Lines(params string[] lines) : TextSource
    {
        public override int ParagraphCount => lines.Length;

        public override int ParagraphStart(int paragraph)
        {
            int start = 0;
            for (int p = 0; p < paragraph; p++)
                start += lines[p].Length + 1;
            return start;
        }

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => lines[paragraph];

        public override int SeparatorLength(int paragraph) => paragraph < lines.Length - 1 ? 1 : 0;
    }

    [TestMethod]
    public void AnEditorsOwnDocumentStepsAsTheTextBoxesDoAndAParagraphsSpanAsItsSource()
    {
        const string first = "été \U0001F44D\U0001F3FD snake_case, 日本語";
        var source = new Lines(first, "next");
        var core = new StringTextSource();
        core.SetText(first + "\nnext");

        for (int i = 0; i <= source.TotalLength; i++)
        {
            Assert.AreEqual(TextBoundaries.NextGrapheme(core, i), TextBoundaries.NextGrapheme(source, i), $"next grapheme from {i}");
            Assert.AreEqual(TextBoundaries.PreviousGrapheme(core, i), TextBoundaries.PreviousGrapheme(source, i), $"previous grapheme from {i}");
            Assert.AreEqual(TextBoundaries.NextWordStart(core, i), TextBoundaries.NextWordStart(source, i), $"next word start from {i}");
            Assert.AreEqual(TextBoundaries.NextWordEnd(core, i), TextBoundaries.NextWordEnd(source, i), $"next word end from {i}");
            Assert.AreEqual(TextBoundaries.PreviousWordStart(core, i), TextBoundaries.PreviousWordStart(source, i), $"previous word start from {i}");
            Assert.AreEqual(TextBoundaries.WordAt(core, i), TextBoundaries.WordAt(source, i), $"word at {i}");
        }

        // Within the first paragraph, its text alone gives the same boundaries; at its end the span stops where the
        // source steps over the separator.
        for (int i = 0; i < first.Length; i++)
        {
            Assert.AreEqual(TextBoundaries.NextGrapheme(source, i), TextBoundaries.NextGrapheme(first, i), $"next grapheme from {i}");
            Assert.AreEqual(TextBoundaries.PreviousGrapheme(source, i), TextBoundaries.PreviousGrapheme(first, i), $"previous grapheme from {i}");
            Assert.AreEqual(TextBoundaries.SnapToGrapheme(source, i) == i, TextBoundaries.IsGraphemeBoundary(first, i), $"a boundary at {i}");
            Assert.AreEqual(Math.Min(first.Length, TextBoundaries.NextWordStart(source, i)), TextBoundaries.NextWordStart(first, i), $"next word start from {i}");
            Assert.AreEqual(TextBoundaries.NextWordEnd(source, i), TextBoundaries.NextWordEnd(first, i), $"next word end from {i}");
            Assert.AreEqual(TextBoundaries.PreviousWordStart(source, i), TextBoundaries.PreviousWordStart(first, i), $"previous word start from {i}");
            Assert.AreEqual(TextBoundaries.WordAt(source, i), TextBoundaries.WordAt(first, i), $"word at {i}");
        }

        // An accented letter and an emoji with its skin tone are one step each; snake_case and a run of ideographs a word each.
        Assert.AreEqual(2, TextBoundaries.NextGrapheme(first, 0));
        Assert.AreEqual(9, TextBoundaries.NextGrapheme(first, 5));
        Assert.AreEqual((10, 20), TextBoundaries.WordAt(first, 12));
        Assert.AreEqual((first.Length - 3, first.Length), TextBoundaries.WordAt(first, first.Length - 1));
        Assert.AreEqual(first.Length + 1, TextBoundaries.NextGrapheme(source, first.Length));
        Assert.AreEqual(source.TotalLength, TextBoundaries.NextWordEnd(source, int.MaxValue));
        Assert.AreEqual(0, TextBoundaries.PreviousWordStart(source, -5));
    }
}
