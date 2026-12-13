using Fuju.Typography;

namespace Fuju.Tests.Typography;

/// <summary>
/// Incremental layout: a text edited in place (<see cref="StringTextSource.BeginReplace"/>,
/// <see cref="TextLayout.EditParagraphs"/>) lays out to exactly what a fresh layout of the final text gives (lines,
/// runs, glyphs, advances), under many random and targeted edits, and an append to a long wrapped paragraph shapes
/// only its tail and rebuilds only its last lines.
/// </summary>
[TestClass]
public sealed class TextLayoutEditTests
{
    private const float Size = 14;

    /// <summary>
    /// A shaper with the features that make incremental layout hard: Arabic letters take narrower forms where they
    /// join a neighbour (looking past the run when <see cref="UsesContext"/>, as HarfBuzz does, or only inside it, as
    /// Core Text does, so that a piece cut at a line break differs from the whole run), "fi" is one ligature glyph,
    /// "V" kerns after "A", and font 3 is wide and tall. Every other code unit is one glyph of half the size, but the
    /// full-width punctuation marks, the middle dot and the ideographic space, which are as wide as the size: an opening
    /// mark's outline is the end half of its square and a closing mark's the start half, as a Chinese or Japanese font
    /// draws them, so that the layout trims the blank between two.
    /// </summary>
    internal sealed class ShapingTextSystem : ITextSystem
    {
        public bool UsesContext { get; init; }

        public List<ShapingRun> Runs { get; } = [];

        public FontId ResolveFont(in FontDescriptor descriptor) => new(descriptor.Weight >= 600 ? 3 : 1);

        public FontMetrics GetFontMetrics(FontId font, float size)
        {
            float ascent = font.Value == 3 ? size : size * 0.8f;
            return new FontMetrics(ascent, size * 0.2f, 0, size * 0.1f, size / 14, size * 0.3f, size / 14);
        }

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX) => default;

        private static bool Joins(char c) => c is >= 'ؠ' and <= 'ي';

        private static bool IsFullWidth(char c) => c is '「' or '『' or '（' or '」' or '』' or '）' or '、' or '。' or '・' or '\u3000';

        public bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in System.Numerics.Matrix3x2 transform)
        {
            char c = (char)glyph;
            float advance = IsFullWidth(c) || font.Value == 3 ? size : size / 2;
            (float left, float right) = c is '「' or '『' or '（' ? (advance / 2, advance) : c is '」' or '』' or '）' or '、' or '。' ? (0, advance / 2) : (0, advance);
            if (c is ' ' or '\u3000')
                return true;
            path.MoveTo(left, -size * 0.8f).LineTo(right, -size * 0.8f).LineTo(right, 0).LineTo(left, 0).Close();
            return true;
        }

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
        {
            Runs.Add(run);
            float advance = run.Font.Value == 3 ? run.Size : run.Size / 2;
            int start = run.Start;
            int end = run.Start + run.Length;
            int lo = UsesContext ? 0 : start;
            int hi = UsesContext ? text.Length : end;

            // Clusters in logical order: (first character, length, glyph, advance, kern).
            Span<(int At, int Length, ushort Glyph, float Advance, float Kern)> clusters = stackalloc (int, int, ushort, float, float)[run.Length];
            int n = 0;
            for (int i = start; i < end;)
            {
                char c = text[i];
                if (c == 'f' && i + 1 < end && text[i + 1] == 'i' && !run.IsRightToLeft)
                {
                    clusters[n++] = (i, 2, 0xFB01, advance * 1.5f, 0);
                    i += 2;
                    continue;
                }

                float a = IsFullWidth(c) ? run.Size : advance;
                ushort glyph = c;
                if (Joins(c))
                {
                    int forms = (i > lo && Joins(text[i - 1]) ? 1 : 0) + (i + 1 < hi && Joins(text[i + 1]) ? 1 : 0);
                    a = forms == 2 ? advance * 0.75f : forms == 1 ? advance * 0.875f : advance;
                    glyph = (ushort)(c + (forms * 0x1000));
                }

                float kern = c == 'V' && i > start && text[i - 1] == 'A' ? -1 : 0;
                clusters[n++] = (i, 1, glyph, a, kern);
                i++;
            }

            float x = 0;
            for (int k = 0; k < n; k++)
            {
                var cluster = clusters[run.IsRightToLeft ? n - 1 - k : k];
                output.Add(new ShapedGlyph { Font = run.Font, Glyph = cluster.Glyph, X = x + cluster.Kern, Y = 0, Cluster = cluster.At });
                x += cluster.Advance;
            }

            output.EndRun(x);
        }
    }

    private static TextLayoutParams Parameters(float width, TextWrapping wrapping, int maxLines = 0, bool rightToLeft = false,
        TextDirection direction = TextDirection.Auto, bool justify = false, TextBreaker? breaker = null) => new()
        {
            Direction = direction,
            RightToLeft = rightToLeft,
            DefaultFont = new FontId(1),
            DefaultSize = Size,
            DefaultStyle = 0,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = wrapping,
                Breaker = breaker ?? (wrapping == TextWrapping.NoWrap ? null : UnicodeTextBreaker.Instance),
                MaxLines = maxLines,
                Ellipsis = maxLines > 0,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
                Justifier = justify ? ParagraphLayout.Justifier : null,
            },
        };

    /// <summary>
    /// Style spans that follow the text: each '*' toggles a wide, bold-looking style (style 2) on and off, and a
    /// paragraph break turns it off; the rest is style 1. A paragraph's styles depend on its own text only. When
    /// <paramref name="decorated"/>, the wide spans have padding at their ends, and each U+FFFC is an inline object of
    /// its own (style 3) whose size, padding and alignment follow its place in the text.
    /// </summary>
    private static StyleSpan[] StylesOf(ReadOnlySpan<char> text, bool decorated = false)
    {
        var spans = new List<StyleSpan>();
        bool wide = false;
        int start = 0;
        int paragraph = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            bool separator = i < text.Length && TextSource.IsSeparator(text[i]);
            bool inline = decorated && i < text.Length && text[i] == '\uFFFC';
            if (i < text.Length && text[i] != '*' && !separator && !inline)
                continue;
            if (inline)
            {
                if (i > start)
                    spans.Add(Styled(start, i, wide, decorated));
                int local = i - paragraph;
                spans.Add(new StyleSpan(i, 1, new FontId(1), Size, 3)
                {
                    Object = (byte)(1 + (local % 4)),
                    ObjectWidth = 10 + (local % 3 * 7),
                    ObjectHeight = 6 + (local % 5 * 6),
                    ObjectBaseline = 4 + (local % 4),
                    PaddingStart = local % 2,
                    PaddingEnd = 2,
                });
                start = i + 1;
                continue;
            }

            int end = i < text.Length ? i + 1 : i;
            if (end > start || i == text.Length)
                spans.Add(Styled(start, end, wide, decorated));
            wide = !wide && !separator;
            start = end;
            if (separator)
                paragraph = end;
        }

        return spans.ToArray();
    }

    private static StyleSpan Styled(int start, int end, bool wide, bool padded)
    {
        var span = new StyleSpan(start, end - start, new FontId(wide ? 3 : 1), Size, wide ? 2 : 1);
        if (padded && wide)
        {
            span = span with { PaddingStart = 3, PaddingEnd = 5 };
        }

        return span;
    }

    /// <summary>An edited source and its layout, next to the text as a string.</summary>
    private sealed class Edited
    {
        public readonly StringTextSource Source = new();
        public readonly TextLayout Layout;
        public string Text;
        private readonly bool _styled;
        private readonly bool _decorated;

        public Edited(string text, bool styled, bool decorated = false)
        {
            Text = text;
            _styled = styled || decorated;
            _decorated = decorated;
            Source.SetText(text);
            if (_styled)
                Source.SetStyles(StylesOf(text, decorated));
            Layout = new TextLayout(Source);
        }

        public void Replace(int start, int removed, string inserted, bool asString = false)
        {
            Text = string.Concat(Text.AsSpan(0, start), inserted, Text.AsSpan(start + removed));
            ParagraphEdit edit;
            if (asString)
            {
                edit = Source.SetText(Text, start, removed, inserted.Length);
            }
            else
            {
                inserted.AsSpan().CopyTo(Source.BeginReplace(start, removed, inserted.Length));
                edit = Source.EndReplace();
            }

            Assert.AreEqual(Text, Source.Chars.ToString());
            if (_styled)
                Source.SetStyles(StylesOf(Text, _decorated));
            Layout.EditParagraphs(edit.First, edit.Removed, edit.Inserted, edit.LocalStart);
        }

        public TextLayout Fresh(ITextSystem system, in TextLayoutParams parameters)
        {
            var source = new StringTextSource();
            source.SetText(Text);
            if (_styled)
                source.SetStyles(StylesOf(Text, _decorated));
            var layout = new TextLayout(source);
            layout.Layout(system, parameters);
            return layout;
        }
    }

    /// <summary>
    /// Asserts that two layouts are the same, paragraph by paragraph, down to each glyph and advance; the actual
    /// layout's style indices pass through <paramref name="actualStyle"/> first, when given.
    /// </summary>
    internal static void AssertSameLayout(TextLayout expected, TextLayout actual, string what, Func<int, int>? actualStyle = null)
    {
        actualStyle ??= static s => s;
        Assert.AreEqual(expected.ParagraphCount, actual.ParagraphCount, what + ": paragraphs");
        Assert.AreEqual(expected.LineCount, actual.LineCount, what + ": lines");
        Assert.AreEqual(expected.Width, actual.Width, what + ": width");
        Assert.AreEqual(expected.Height, actual.Height, what + ": height");
        Assert.AreEqual(expected.IsTruncated, actual.IsTruncated, what + ": truncated");
        for (int p = 0; p < expected.ParagraphCount; p++)
        {
            ParagraphLayout e = expected.Paragraph(p);
            ParagraphLayout a = actual.Paragraph(p);
            string at = what + ", paragraph " + p;
            Assert.AreEqual(expected.ParagraphStart(p), actual.ParagraphStart(p), at + ": start");
            Assert.AreEqual(expected.ParagraphTop(p), actual.ParagraphTop(p), at + ": top");
            Assert.AreEqual(e.Length, a.Length, at + ": length");
            Assert.AreEqual(e.Level, a.Level, at + ": level");
            Assert.AreEqual(e.Width, a.Width, at + ": width");
            Assert.AreEqual(e.LineCount, a.LineCount, at + ": lines");
            Assert.AreEqual(e.IsTruncated, a.IsTruncated, at + ": truncated");
            for (int i = 0; i < e.Length; i++)
                Assert.AreEqual(e.AdvanceAt(i), a.AdvanceAt(i), at + ": advance of character " + i);
            for (int l = 0; l < e.LineCount; l++)
            {
                LayoutLine el = e.LineAt(l);
                LayoutLine al = a.LineAt(l);
                string line = at + ", line " + l;
                Assert.AreEqual((el.Start, el.End, el.ContentEnd, el.RunCount, el.Reach, el.EndsWithLineBreak), (al.Start, al.End, al.ContentEnd, al.RunCount, al.Reach, al.EndsWithLineBreak), line);
                Assert.AreEqual((el.FullWidth, el.TrailingWidth, el.Top, el.Height, el.Baseline), (al.FullWidth, al.TrailingWidth, al.Top, al.Height, al.Baseline), line + ": metrics");
                ReadOnlySpan<VisualRun> er = e.RunsOf(el);
                ReadOnlySpan<VisualRun> ar = a.RunsOf(al);
                for (int r = 0; r < er.Length; r++)
                {
                    VisualRun x = er[r];
                    VisualRun y = ar[r];
                    string run = line + ", run " + r;
                    Assert.AreEqual((x.Start, x.Length, x.Level, x.Style, x.Font, x.Size, x.IsTab, x.IsObject, x.IsEllipsis, x.GlyphCount),
                        (y.Start, y.Length, y.Level, actualStyle(y.Style), y.Font, y.Size, y.IsTab, y.IsObject, y.IsEllipsis, y.GlyphCount), run);
                    Assert.AreEqual((x.X, x.Width), (y.X, y.Width), run + ": position");
                    ReadOnlySpan<ShapedGlyph> eg = e.GlyphsOf(x);
                    ReadOnlySpan<ShapedGlyph> ag = a.GlyphsOf(y);
                    for (int g = 0; g < eg.Length; g++)
                        Assert.AreEqual((eg[g].Glyph, eg[g].Font, eg[g].X, eg[g].Y, eg[g].Cluster), (ag[g].Glyph, ag[g].Font, ag[g].X, ag[g].Y, ag[g].Cluster), run + ", glyph " + g);
                }
            }
        }
    }

    private const string Alphabet = "abcdefghij  klmnfiAVx*\t.,-\nאבגمرحبا 12 中文́😀\r「『（」』）、。・\u3000「」、";

    /// <summary>The alphabet with inline objects (U+FFFC), which decorated styles lay out as boxes.</summary>
    private const string DecoratedAlphabet = Alphabet + "\uFFFC\uFFFC**";

    private static string RandomText(Random random, int length, bool decorated = false)
    {
        string alphabet = decorated ? DecoratedAlphabet : Alphabet;
        var chars = new char[length];
        for (int i = 0; i < length; i++)
            chars[i] = alphabet[random.Next(alphabet.Length)];
        return new string(chars);
    }

    /// <summary>Random edits, mostly appends, each laid out and compared with a fresh layout of the same text.</summary>
    private static void RunRandomEdits(int seed, TextLayoutParams parameters, bool styled, bool usesContext, int steps = 120,
        bool decorated = false)
    {
        var random = new Random(seed);
        var system = new ShapingTextSystem { UsesContext = usesContext };
        var edited = new Edited("", styled, decorated);
        string RandomText(Random random, int length) => TextLayoutEditTests.RandomText(random, length, decorated);
        edited.Layout.Layout(system, parameters);
        for (int step = 0; step < steps; step++)
        {
            int edits = random.Next(3) == 0 ? 2 : 1;
            for (int e = 0; e < edits; e++)
            {
                int length = edited.Text.Length;
                int kind = random.Next(10);
                if (kind < 5 || length == 0)
                {
                    edited.Replace(length, 0, RandomText(random, 1 + random.Next(random.Next(4) == 0 ? 40 : 6)), asString: random.Next(4) == 0);
                }
                else if (kind < 7)
                {
                    int at = random.Next(length + 1);
                    edited.Replace(at, 0, RandomText(random, 1 + random.Next(8)));
                }
                else if (kind < 9)
                {
                    int at = random.Next(length);
                    edited.Replace(at, Math.Min(length - at, 1 + random.Next(10)), "");
                }
                else
                {
                    int at = random.Next(length);
                    edited.Replace(at, Math.Min(length - at, 1 + random.Next(6)), RandomText(random, random.Next(6)), asString: random.Next(2) == 0);
                }
            }

            edited.Layout.Layout(system, parameters);
            AssertSameLayout(edited.Fresh(system, parameters), edited.Layout, $"seed {seed}, step {step}, text \"{edited.Text}\"");
        }
    }

    [TestMethod]
    public void RandomEditsOfPaddedSpansAndInlineObjectsLayOutAsAFreshLayout()
    {
        TextLayoutParams[] parameters =
        [
            Parameters(float.PositiveInfinity, TextWrapping.NoWrap),
            Parameters(70, TextWrapping.Wrap),
            Parameters(55, TextWrapping.WrapAnywhere),
            Parameters(90, TextWrapping.Wrap, justify: true),
            Parameters(70, TextWrapping.Wrap, maxLines: 3),
            Parameters(75, TextWrapping.Wrap, rightToLeft: true, direction: TextDirection.Auto),
        ];
        for (int i = 0; i < parameters.Length; i++)
            RunRandomEdits(600 + i, parameters[i], styled: true, usesContext: i % 2 == 0, decorated: true);
    }

    /// <summary>One paragraph whose text keeps U+2028 as line breaks inside it, as a rich text editor's source does.</summary>
    private sealed class OneParagraph(string text, ParagraphOptions options = default) : TextSource
    {
        public string Text { get; set; } = text;

        public override ParagraphOptions ParagraphOptions(int paragraph) => options;

        public override int ParagraphCount => 1;

        public override int ParagraphStart(int paragraph) => 0;

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => Text;

        public override int SeparatorLength(int paragraph) => 0;
    }

    [TestMethod]
    public void RandomEditsOfAParagraphWithLineBreaksInsideItLayOutAsAFreshLayout()
    {
        const string alphabet = "abcdefghij  klmnfiAVx\t.,-אבגمرحبا 12 中文\u2028\u2028";
        TextLayoutParams[] parameters =
        [
            Parameters(float.PositiveInfinity, TextWrapping.NoWrap),
            Parameters(70, TextWrapping.Wrap),
            Parameters(55, TextWrapping.WrapAnywhere),
            Parameters(90, TextWrapping.Wrap, justify: true),
            Parameters(70, TextWrapping.Wrap, maxLines: 3),
            Parameters(75, TextWrapping.Wrap, rightToLeft: true, direction: TextDirection.Auto),
        ];
        // The paragraph's own formatting too: a first line narrower than the rest, spacing and its own justification.
        var formatted = new ParagraphOptions
        {
            StartIndent = 5, EndIndent = 3, FirstLineIndent = 14, SpaceBefore = 3, SpaceAfter = 2, Alignment = TextAlignment.Justify,
        };
        for (int i = 0; i < 2 * parameters.Length; i++)
        {
            var random = new Random(700 + i);
            var system = new ShapingTextSystem { UsesContext = i % 2 == 0 };
            ParagraphOptions options = i < parameters.Length ? default : formatted;
            var source = new OneParagraph("", options);
            var layout = new TextLayout(source);
            TextLayoutParams laid = parameters[i % parameters.Length];
            if (i >= parameters.Length)
                laid.Lines.Justifier = ParagraphLayout.Justifier; // What UseJustification gives, for the paragraph's Justify.
            layout.Layout(system, laid);
            for (int step = 0; step < 150; step++)
            {
                string text = source.Text;
                int at = random.Next(text.Length + 1);
                int removed = random.Next(3) == 0 ? Math.Min(text.Length - at, random.Next(6)) : 0;
                var inserted = new char[random.Next(4) == 0 ? 0 : 1 + random.Next(8)];
                for (int c = 0; c < inserted.Length; c++)
                    inserted[c] = alphabet[random.Next(alphabet.Length)];
                source.Text = string.Concat(text.AsSpan(0, at), inserted, text.AsSpan(at + removed));
                layout.EditParagraphs(0, 1, 1, at);
                layout.Layout(system, laid);

                var fresh = new TextLayout(new OneParagraph(source.Text, options));
                fresh.Layout(system, laid);
                AssertSameLayout(fresh, layout, $"parameters {i}, step {step}, text \"{source.Text}\"");
            }
        }
    }

    [TestMethod]
    public void EditsThatMakeAndRemoveParagraphBreaksLayOutAsAFreshLayout()
    {
        var system = new ShapingTextSystem();
        TextLayoutParams parameters = Parameters(70, TextWrapping.Wrap);
        var edited = new Edited("first paragraph here\nsecond one\rthird\r\nfourth", styled: true);
        edited.Layout.Layout(system, parameters);
        (int Start, int Removed, string Inserted)[] edits =
        [
            (5, 0, "\n"), // splits the first
            (5, 1, ""), // joins it again
            (32, 0, "\n"), // a lone CR followed by an inserted LF becomes CR LF
            (32, 1, ""),
            (0, 0, "\r\n\r\n"),
            (0, 4, "x"),
            (10, 20, (char)0x2029 + "*wide* "),
            (21, 0, "\u0085"),
        ];
        foreach ((int start, int removed, string inserted) in edits)
        {
            edited.Replace(Math.Min(start, edited.Text.Length), Math.Min(removed, edited.Text.Length - Math.Min(start, edited.Text.Length)), inserted);
            edited.Layout.Layout(system, parameters);
            AssertSameLayout(edited.Fresh(system, parameters), edited.Layout, $"after ({start}, {removed}, \"{inserted}\")");
        }

        // Appending a paragraph keeps the others' layouts.
        ParagraphLayout first = edited.Layout.Paragraph(0);
        edited.Replace(edited.Text.Length, 0, "\nmore");
        edited.Layout.Layout(system, parameters);
        Assert.AreSame(first, edited.Layout.Paragraph(0));
        AssertSameLayout(edited.Fresh(system, parameters), edited.Layout, "a paragraph appended");
    }

    [TestMethod]
    public void ALongRunWithoutSpacesIsCutForShapingBetweenGraphemeClusters()
    {
        // Family emoji of 8 code units each after two letters: the item limit falls after the second joiner of one,
        // before its last person.
        string text = "ab" + string.Concat(Enumerable.Repeat("\U0001F468\u200D\U0001F469\u200D\U0001F467", 300));
        foreach (TextWrapping wrapping in new[] { TextWrapping.Wrap, TextWrapping.NoWrap })
        {
            var system = new ShapingTextSystem();
            var edited = new Edited(text, styled: false);
            edited.Layout.Layout(system, Parameters(200, wrapping));
            Assert.IsGreaterThan(1, system.Runs.Count, "the paragraph is shaped in more than one item");
            foreach (ShapingRun run in system.Runs)
                Assert.IsTrue(Fuju.Typography.Unicode.GraphemeClusters.IsBoundary(text, run.Start), $"{wrapping}: an item starts at {run.Start}, inside a cluster");
        }
    }

    [TestMethod]
    public void AppendingToALongWrappedParagraphShapesOnlyItsTailAndRebuildsOnlyItsLastLines()
    {
        var system = new ShapingTextSystem();
        TextLayoutParams parameters = Parameters(200, TextWrapping.Wrap);
        var edited = new Edited("", styled: false);
        while (edited.Text.Length < 3000)
            edited.Replace(edited.Text.Length, 0, "word " + edited.Text.Length + " ");
        edited.Layout.Layout(system, parameters);
        ParagraphLayout paragraph = edited.Layout.Paragraph(0);
        int lines = paragraph.LineCount;
        Assert.IsGreaterThan(50, lines);

        // The top of every line but the last few, to see which lines were built again.
        var before = new List<LayoutLine>();
        for (int l = 0; l < lines; l++)
            before.Add(paragraph.LineAt(l));

        system.Runs.Clear();
        edited.Replace(edited.Text.Length, 0, "tail");
        edited.Layout.Layout(system, parameters);
        AssertSameLayout(edited.Fresh(new ShapingTextSystem(), parameters), edited.Layout, "after the append");

        // Shaped: the item holding the end (an item is at most 1,024 characters), nothing before it.
        Assert.HasCount(1, system.Runs, "one item shaped again");
        Assert.IsGreaterThan(edited.Text.Length - ParagraphLayout.MaxItemLength - 1, system.Runs[0].Start, "the last item");

        // The lines before the last two are the ones laid out before: the same runs at the same places in the run list.
        int kept = 0;
        for (int l = 0; l < lines - 2; l++)
        {
            LayoutLine line = paragraph.LineAt(l);
            Assert.AreEqual((before[l].Start, before[l].End, before[l].RunStart, before[l].Top), (line.Start, line.End, line.RunStart, line.Top));
            kept++;
        }

        Assert.AreEqual(lines - 2, kept);
    }

    [TestMethod]
    public void AppendingAfterAJoiningWordShapesItsContextAgain()
    {
        // With a shaper that looks past the run, the word before the edit takes another form once an Arabic letter follows.
        var system = new ShapingTextSystem { UsesContext = true };
        TextLayoutParams parameters = Parameters(float.PositiveInfinity, TextWrapping.NoWrap);
        var edited = new Edited("مر*", styled: true);
        edited.Layout.Layout(system, parameters);
        edited.Replace(edited.Text.Length, 0, "حب");
        edited.Layout.Layout(system, parameters);
        AssertSameLayout(edited.Fresh(system, parameters), edited.Layout, "after the append");
    }
}
