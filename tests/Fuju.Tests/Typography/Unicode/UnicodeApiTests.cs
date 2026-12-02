using Fuju.Typography.Unicode;

namespace Fuju.Tests.Typography.Unicode;

/// <summary>The behaviour of the Unicode APIs beyond what the conformance files cover.</summary>
[TestClass]
public sealed class UnicodeApiTests
{
    // ---- Properties ----

    /// <summary>Line break opportunities into an array of the enumeration (fine in tests; see <see cref="LineBreaker"/>).</summary>
    private static void Break(ReadOnlySpan<char> text, LineBreakOpportunity[] result) =>
        LineBreaker.GetOpportunities(text, System.Runtime.InteropServices.MemoryMarshal.AsBytes(result.AsSpan()));

    [TestMethod]
    public void PropertiesMatchTheCharacterDatabase()
    {
        Assert.AreEqual(BidiClass.LeftToRight, UnicodeProperties.GetBidiClass('a'));
        Assert.AreEqual(BidiClass.RightToLeft, UnicodeProperties.GetBidiClass(0x05D0));
        Assert.AreEqual(BidiClass.ArabicLetter, UnicodeProperties.GetBidiClass(0x0627));
        Assert.AreEqual(BidiClass.ArabicLetter, UnicodeProperties.GetBidiClass(0x08A0));
        Assert.AreEqual(BidiClass.RightToLeft, UnicodeProperties.GetBidiClass(0x10FFD), "unassigned code points take the block default");
        Assert.AreEqual(BidiClass.EuropeanTerminator, UnicodeProperties.GetBidiClass(0x20CF));
        Assert.AreEqual(BidiClass.BoundaryNeutral, UnicodeProperties.GetBidiClass(0xE0001));
        Assert.AreEqual(BidiClass.LeftToRight, UnicodeProperties.GetBidiClass(0x110000), "outside the code space");
        Assert.AreEqual(BidiClass.LeftToRight, UnicodeProperties.GetBidiClass(-1));

        Assert.AreEqual(UnicodeScript.Latin, UnicodeProperties.GetScript('a'));
        Assert.AreEqual(UnicodeScript.Han, UnicodeProperties.GetScript(0x4E00));
        Assert.AreEqual(UnicodeScript.Common, UnicodeProperties.GetScript(' '));
        Assert.AreEqual(UnicodeScript.Inherited, UnicodeProperties.GetScript(0x0301));
        Assert.AreEqual(UnicodeScript.Unknown, UnicodeProperties.GetScript(0x10FFFF));

        Assert.AreEqual(LineBreakClass.Alphabetic, UnicodeProperties.GetLineBreakClass('a'));
        Assert.AreEqual(LineBreakClass.Quotation, UnicodeProperties.GetLineBreakClass(0x201C));
        Assert.AreEqual(LineBreakClass.ComplexContext, UnicodeProperties.GetLineBreakClass(0x0E01));
        Assert.AreEqual(LineBreakClass.ComplexContext, UnicodeProperties.GetLineBreakClass(0x0E31), "a Thai mark keeps its SA class");
        Assert.AreEqual(LineBreakClass.UnambiguousHyphen, UnicodeProperties.GetLineBreakClass(0x00AD), "SOFT HYPHEN is HH in Unicode 18");
        Assert.AreEqual(LineBreakClass.BreakAfter, UnicodeProperties.GetLineBreakClass(0x2013), "EN DASH is BA in Unicode 18");
        Assert.AreEqual(LineBreakClass.Ideographic, UnicodeProperties.GetLineBreakClass(0x2FFFD), "unassigned ideographic planes default to ID");

        Assert.AreEqual(GraphemeClusterBreak.RegionalIndicator, UnicodeProperties.GetGraphemeClusterBreak(0x1F1E6));
        Assert.AreEqual(IndicConjunctBreak.Linker, UnicodeProperties.GetIndicConjunctBreak(0x094D));
        Assert.AreEqual(IndicConjunctBreak.Consonant, UnicodeProperties.GetIndicConjunctBreak(0x0915));
        Assert.AreEqual(EastAsianWidth.Wide, UnicodeProperties.GetEastAsianWidth(0x4E00));
        Assert.AreEqual(EastAsianWidth.Narrow, UnicodeProperties.GetEastAsianWidth('a'));

        Assert.IsTrue(UnicodeProperties.IsEmoji(0x1F600));
        Assert.IsTrue(UnicodeProperties.IsEmojiPresentation(0x1F600));
        Assert.IsTrue(UnicodeProperties.IsEmoji('#') && !UnicodeProperties.IsEmojiPresentation('#'));
        Assert.IsTrue(UnicodeProperties.IsEmojiModifier(0x1F3FB));
        Assert.IsTrue(UnicodeProperties.IsEmojiModifierBase(0x1F44B));
        Assert.IsTrue(UnicodeProperties.IsEmojiComponent(0x200D));
        Assert.IsTrue(UnicodeProperties.IsExtendedPictographic(0x1FAFF), "reserved pictographic code points are Extended_Pictographic");
        Assert.IsFalse(UnicodeProperties.IsExtendedPictographic('a'));
    }

    [TestMethod]
    public void BracketsAndMirroring()
    {
        Assert.AreEqual(BidiPairedBracketType.Open, UnicodeProperties.GetBidiPairedBracketType('('));
        Assert.AreEqual(BidiPairedBracketType.Close, UnicodeProperties.GetBidiPairedBracketType(')'));
        Assert.AreEqual(BidiPairedBracketType.None, UnicodeProperties.GetBidiPairedBracketType('<'));
        Assert.AreEqual(')', UnicodeProperties.GetBidiPairedBracket('('));
        Assert.AreEqual(0xFF63, UnicodeProperties.GetBidiPairedBracket(0xFF62));
        Assert.AreEqual('a', UnicodeProperties.GetBidiPairedBracket('a'));

        Assert.AreEqual(')', UnicodeProperties.GetBidiMirroringGlyph('('));
        Assert.AreEqual('>', UnicodeProperties.GetBidiMirroringGlyph('<'));
        Assert.AreEqual('a', UnicodeProperties.GetBidiMirroringGlyph('a'));

        // Unicode 18 maps U+221D PROPORTIONAL TO to a supplementary-plane character and back.
        int mirrored = UnicodeProperties.GetBidiMirroringGlyph(0x221D);
        Assert.IsTrue(mirrored > 0xFFFF);
        Assert.AreEqual(0x221D, UnicodeProperties.GetBidiMirroringGlyph(mirrored));
    }

    [TestMethod]
    public void ScriptExtensions()
    {
        ReadOnlySpan<UnicodeScript> scripts = UnicodeProperties.GetScriptExtensions(0x30FC);
        Assert.AreEqual(2, scripts.Length);
        Assert.AreEqual(UnicodeScript.Hiragana, scripts[0]);
        Assert.AreEqual(UnicodeScript.Katakana, scripts[1]);

        scripts = UnicodeProperties.GetScriptExtensions('a');
        Assert.AreEqual(1, scripts.Length);
        Assert.AreEqual(UnicodeScript.Latin, scripts[0]);
        Assert.AreEqual(UnicodeScript.Unknown, UnicodeProperties.GetScriptExtensions(0x10FFFF)[0]);
        int longest = 0;
        for (int codePoint = 0; codePoint <= 0x10FFFF; codePoint++)
        {
            longest = Math.Max(longest, UnicodeProperties.GetScriptExtensions(codePoint).Length);
        }

        Assert.AreEqual(UnicodeProperties.MaxScriptExtensions, longest);
        Assert.IsTrue(UnicodeProperties.HasScriptExtension(0x0640, UnicodeScript.Arabic));
        Assert.IsTrue(UnicodeProperties.HasScriptExtension(0x0640, UnicodeScript.Syriac));
        Assert.IsFalse(UnicodeProperties.HasScriptExtension(0x0640, UnicodeScript.Latin));

    }

    // ---- Bidi ----

    [TestMethod]
    public void AParagraphEndsAfterItsSeparator()
    {
        var resolver = new BidiResolver();
        var levels = new byte[32];
        string text = "abc\r\nאבג\u2029def";
        BidiParagraph first = resolver.ResolveParagraph(text, BidiParagraphDirection.Auto, levels);
        Assert.AreEqual(new BidiParagraph(5, 0), first, "CR LF is one separator");

        BidiParagraph second = resolver.ResolveParagraph(text.AsSpan(5), BidiParagraphDirection.Auto, levels);
        Assert.AreEqual(new BidiParagraph(4, 1), second);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1, 1 }, levels[..4]);

        BidiParagraph third = resolver.ResolveParagraph(text.AsSpan(9), BidiParagraphDirection.Auto, levels);
        Assert.AreEqual(new BidiParagraph(3, 0), third);
    }

    [TestMethod]
    public void EmptyTextAndExplicitDirections()
    {
        var resolver = new BidiResolver();
        Assert.AreEqual(new BidiParagraph(0, 0), resolver.ResolveParagraph("", BidiParagraphDirection.Auto, []));
        Assert.AreEqual(new BidiParagraph(0, 1), resolver.ResolveParagraph("", BidiParagraphDirection.RightToLeft, []));
        var levels = new byte[3];
        Assert.AreEqual(1, resolver.ResolveParagraph("abc", BidiParagraphDirection.RightToLeft, levels).Level);
        CollectionAssert.AreEqual(new byte[] { 2, 2, 2 }, levels);
        Assert.AreEqual(0, resolver.ResolveParagraph("אבג", BidiParagraphDirection.LeftToRight, levels).Level);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1 }, levels);
    }

    [TestMethod]
    public void BothHalvesOfASurrogatePairShareALevel()
    {
        var resolver = new BidiResolver();
        string text = "a 𞤀𞤁 b";   // Adlam letters are R and take two code units each
        var levels = new byte[text.Length];
        resolver.ResolveParagraph(text, BidiParagraphDirection.LeftToRight, levels);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 1, 1, 1, 1, 0, 0 }, levels);

        var runs = new BidiRun[text.Length];
        int count = BidiResolver.GetVisualRuns(levels, runs);
        CollectionAssert.AreEqual(new[] { new BidiRun(0, 2, 0), new BidiRun(2, 4, 1), new BidiRun(6, 2, 0) }, runs[..count]);
    }

    [TestMethod]
    public void UnpairedSurrogatesAreResolved()
    {
        var resolver = new BidiResolver();
        string text = "\uDC00a\uD800";
        var levels = new byte[text.Length];
        Assert.AreEqual(new BidiParagraph(3, 0), resolver.ResolveParagraph(text, BidiParagraphDirection.Auto, levels));
    }

    [TestMethod]
    public void TrailingWhiteSpaceOfALineTakesTheParagraphLevel()
    {
        var resolver = new BidiResolver();
        string text = "אבג def  ";
        var levels = new byte[text.Length];
        byte paragraph = resolver.ResolveParagraph(text, BidiParagraphDirection.Auto, levels).Level;
        Assert.AreEqual(1, paragraph);
        var line = new byte[text.Length];
        BidiResolver.ResolveLineLevels(text, levels, paragraph, line);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1, 1, 2, 2, 2, 1, 1 }, line);

        // Lines are resolved independently: the first word alone has no trailing space to reset.
        BidiResolver.ResolveLineLevels(text.AsSpan(0, 4), levels, paragraph, line);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1, 1 }, line[..4]);

        // In place.
        BidiResolver.ResolveLineLevels(text, levels, paragraph, levels);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1, 1, 2, 2, 2, 1, 1 }, levels);
    }

    [TestMethod]
    public void VisualRunsOfMixedText()
    {
        var resolver = new BidiResolver();
        string text = "car אבג 123 דה.";
        var levels = new byte[text.Length];
        byte paragraph = resolver.ResolveParagraph(text, BidiParagraphDirection.LeftToRight, levels).Level;
        BidiResolver.ResolveLineLevels(text, levels, paragraph, levels);
        var runs = new BidiRun[text.Length];
        int count = BidiResolver.GetVisualRuns(levels, runs);

        // "car " LTR, then the RTL span "אבג 123 דה" displayed right to left with the number inside it kept LTR, then ".".
        CollectionAssert.AreEqual(
            new[] { new BidiRun(0, 4, 0), new BidiRun(11, 3, 1), new BidiRun(8, 3, 2), new BidiRun(4, 4, 1), new BidiRun(14, 1, 0) },
            runs[..count]);
    }

    [TestMethod]
    public void ShortBuffersAreRejected()
    {
        var resolver = new BidiResolver();
        Assert.ThrowsExactly<ArgumentException>(() => resolver.ResolveParagraph("abc", BidiParagraphDirection.Auto, new byte[2]));
        Assert.ThrowsExactly<ArgumentException>(() => BidiResolver.ResolveLineLevels("abc", new byte[3], 0, new byte[2]));
        Assert.ThrowsExactly<ArgumentException>(() => BidiResolver.GetVisualRuns([0, 1, 0], new BidiRun[2]));
    }

    [TestMethod]
    public void DeepEmbeddingsAreCappedAtMaxDepth()
    {
        var resolver = new BidiResolver();
        string text = string.Concat(Enumerable.Repeat("‫", 200)) + "a" + string.Concat(Enumerable.Repeat("⁧", 200)) + "b";
        var levels = new byte[text.Length];
        resolver.ResolveParagraph(text, BidiParagraphDirection.LeftToRight, levels);
        foreach (byte level in levels)
        {
            Assert.IsTrue(level <= BidiResolver.MaxDepth + 1);
        }
    }

    [TestMethod]
    public void ResolvingAllocatesNothingOnceWarm()
    {
        var resolver = new BidiResolver();
        string text = "The title is ⁧מדריך (גרסה 2)⁩ [שלב 1] and 12.5% — done.";
        var levels = new byte[text.Length];
        var runs = new BidiRun[text.Length];
        RunBidi(resolver, text, levels, runs);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int count = RunBidi(resolver, text, levels, runs);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.IsTrue(count > 3);
    }

    private static int RunBidi(BidiResolver resolver, string text, byte[] levels, BidiRun[] runs)
    {
        byte paragraph = resolver.ResolveParagraph(text, BidiParagraphDirection.Auto, levels).Level;
        BidiResolver.ResolveLineLevels(text, levels, paragraph, levels);
        return BidiResolver.GetVisualRuns(levels, runs);
    }

    // ---- Line breaking ----

    [TestMethod]
    public void LineBreakOpportunitiesPerCodeUnit()
    {
        string text = "Hello, world!\nNext 😀 line";
        var result = new LineBreakOpportunity[text.Length];
        Break(text, result);
        Assert.AreEqual(LineBreakOpportunity.Allowed, result[6], "after the space");
        Assert.AreEqual(LineBreakOpportunity.None, result[5], "between comma and space");
        Assert.AreEqual(LineBreakOpportunity.Mandatory, result[13], "after the line feed");
        int emoji = text.IndexOf('\uD83D');
        Assert.AreEqual(LineBreakOpportunity.None, result[emoji], "inside a surrogate pair");
        Assert.AreEqual(LineBreakOpportunity.Mandatory, result[^1], "end of text");
    }

    [TestMethod]
    public void ThaiWithoutSpacesIsOneUnbreakableWord()
    {
        string text = "สวัสดีครับ ไทย";
        var result = new LineBreakOpportunity[text.Length];
        Break(text, result);
        int space = text.IndexOf(' ');
        for (int i = 0; i < space; i++)
        {
            Assert.AreEqual(LineBreakOpportunity.None, result[i], $"position {i}");
        }

        Assert.AreEqual(LineBreakOpportunity.Allowed, result[space]);
    }

    [TestMethod]
    public void ChineseBreaksBetweenIdeographsButNotBeforeClosingPunctuation()
    {
        string text = "中文，测试。";
        var result = new LineBreakOpportunity[text.Length];
        Break(text, result);
        CollectionAssert.AreEqual(
            new[] { LineBreakOpportunity.Allowed, LineBreakOpportunity.None, LineBreakOpportunity.Allowed, LineBreakOpportunity.Allowed, LineBreakOpportunity.None, LineBreakOpportunity.Mandatory },
            result);
    }

    [TestMethod]
    public void LineBreakingHandlesEdgeCases()
    {
        Break("", []);
        var one = new LineBreakOpportunity[1];
        Break("a", one);
        Assert.AreEqual(LineBreakOpportunity.Mandatory, one[0]);
        Break("\uD800", one);
        Assert.AreEqual(LineBreakOpportunity.Mandatory, one[0]);
        Assert.ThrowsExactly<ArgumentException>(() => Break("ab", new LineBreakOpportunity[1]));

        // A longer buffer is fine; entries past the text are not written.
        var longer = new LineBreakOpportunity[4];
        longer[3] = LineBreakOpportunity.Allowed;
        Break("a b", longer);
        Assert.AreEqual(LineBreakOpportunity.Allowed, longer[3]);
    }

    [TestMethod]
    public void LineBreakingAllocatesNothing()
    {
        string text = "A line with “quotes”, numbers like $(12.35), 日本語の文章、and emoji 👩‍💻 to break.";
        var result = new LineBreakOpportunity[text.Length];
        Break(text, result);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Break(text, result);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // ---- Grapheme clusters ----

    [TestMethod]
    public void CaretMovementSkipsWholeClusters()
    {
        string family = "👨‍👩‍👧";
        string text = "a" + family + "é" + "🇯🇵🇺🇸" + "क्षि" + "\r\n" + "한";
        var forward = new List<int>();
        for (int p = 0; p < text.Length;)
        {
            p = GraphemeClusters.Next(text, p);
            forward.Add(p);
        }

        int afterFamily = 1 + family.Length;
        int afterAccent = afterFamily + 2;
        int afterFlags = afterAccent + 8;
        int afterConjunct = afterFlags + 4;
        CollectionAssert.AreEqual(new[] { 1, afterFamily, afterAccent, afterAccent + 4, afterFlags, afterConjunct, afterConjunct + 2, text.Length }, forward);

        var backward = new List<int>();
        for (int p = text.Length; p > 0;)
        {
            p = GraphemeClusters.Previous(text, p);
            backward.Add(p);
        }

        backward.Reverse();
        CollectionAssert.AreEqual(new[] { 0, 1, afterFamily, afterAccent, afterAccent + 4, afterFlags, afterConjunct, afterConjunct + 2 }, backward);
    }

    [TestMethod]
    public void PositionsInsideClustersAndPairsMoveToTheirEdges()
    {
        string text = "x😀y";
        Assert.IsFalse(GraphemeClusters.IsBoundary(text, 2));
        Assert.AreEqual(3, GraphemeClusters.Next(text, 2));
        Assert.AreEqual(1, GraphemeClusters.Previous(text, 2));
        Assert.AreEqual(0, GraphemeClusters.Previous(text, 0));
        Assert.AreEqual(text.Length, GraphemeClusters.Next(text, text.Length));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GraphemeClusters.Next(text, 5));
    }

    [TestMethod]
    public void GraphemeNavigationAllocatesNothing()
    {
        string text = "👨‍👩‍👧é🇯🇵क्षि";
        Walk(text);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int steps = Walk(text);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(8, steps);
    }

    private static int Walk(string text)
    {
        int steps = 0;
        for (int p = 0; p < text.Length; p = GraphemeClusters.Next(text, p))
        {
            steps++;
        }

        for (int p = text.Length; p > 0; p = GraphemeClusters.Previous(text, p))
        {
            steps++;
        }

        return steps;
    }
}
