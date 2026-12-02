using Fuju.Typography.Unicode;

namespace Fuju.Tests.Typography.Unicode;

[TestClass]
public sealed class ScriptItemizerTests
{
    private static List<(string Text, UnicodeScript Script)> Runs(string text)
    {
        var result = new List<(string, UnicodeScript)>();
        int covered = 0;
        foreach (ScriptRun run in ScriptItemizer.EnumerateRuns(text))
        {
            Assert.AreEqual(covered, run.Start, "runs are contiguous");
            Assert.IsTrue(run.Length > 0);
            result.Add((text.Substring(run.Start, run.Length), run.Script));
            covered += run.Length;
        }

        Assert.AreEqual(text.Length, covered, "runs cover the text");
        return result;
    }

    [TestMethod]
    public void EmptyTextHasNoRuns() => Assert.AreEqual(0, Runs("").Count);

    [TestMethod]
    public void CommonOnlyTextIsOneCommonRun() =>
        CollectionAssert.AreEqual(new[] { ("123 + 4.", UnicodeScript.Common) }, Runs("123 + 4."));

    [TestMethod]
    public void LeadingCommonTakesTheFollowingScript() =>
        CollectionAssert.AreEqual(new[] { ("12 abc", UnicodeScript.Latin) }, Runs("12 abc"));

    [TestMethod]
    public void SpacesStayWithThePrecedingRun() =>
        CollectionAssert.AreEqual(
            new[] { ("hello ", UnicodeScript.Latin), ("мир", UnicodeScript.Cyrillic) },
            Runs("hello мир"));

    [TestMethod]
    public void BracketsBelongToTheEnclosingText() =>
        CollectionAssert.AreEqual(
            new[] { ("gamma (", UnicodeScript.Latin), ("γ", UnicodeScript.Greek), (") is", UnicodeScript.Latin) },
            Runs("gamma (γ) is"));

    [TestMethod]
    public void NestedBracketsResolveInnermostFirst() =>
        CollectionAssert.AreEqual(
            new[] { ("a [", UnicodeScript.Latin), ("б (", UnicodeScript.Cyrillic), ("γ", UnicodeScript.Greek), (")", UnicodeScript.Cyrillic), ("]", UnicodeScript.Latin) },
            Runs("a [б (γ)]"));

    [TestMethod]
    public void AnUnmatchedClosingBracketIsOrdinaryPunctuation() =>
        CollectionAssert.AreEqual(
            new[] { ("a", UnicodeScript.Latin), ("γ) ", UnicodeScript.Greek), ("b", UnicodeScript.Latin) },
            Runs("aγ) b"));

    [TestMethod]
    public void CanonicallyEquivalentAngleBracketsPair() =>
        CollectionAssert.AreEqual(
            new[] { ("a 〈", UnicodeScript.Latin), ("γ", UnicodeScript.Greek), ("〉", UnicodeScript.Latin) },
            Runs("a 〈γ〉"));

    [TestMethod]
    public void CombiningMarksStayWithTheirBase()
    {
        // U+05B4 HEBREW POINT HIRIQ has Script=Hebrew; on a Latin base it must not start a run.
        CollectionAssert.AreEqual(new[] { ("aִb", UnicodeScript.Latin) }, Runs("aִb"));

        // On a Common base it gives the base its script.
        CollectionAssert.AreEqual(new[] { ("◌ִ", UnicodeScript.Hebrew) }, Runs("◌ִ"));

        // Inherited marks never split.
        CollectionAssert.AreEqual(new[] { ("é̂x", UnicodeScript.Latin) }, Runs("é̂x"));
    }

    [TestMethod]
    public void ScriptExtensionsContinueRunsTheyShare()
    {
        // U+30FC KATAKANA-HIRAGANA PROLONGED SOUND MARK: Script=Common, Script_Extensions={Hira, Kana}.
        CollectionAssert.AreEqual(new[] { ("カー", UnicodeScript.Katakana), ("ab", UnicodeScript.Latin) }, Runs("カーab"));
        CollectionAssert.AreEqual(new[] { ("a", UnicodeScript.Latin), ("ーカ", UnicodeScript.Katakana) }, Runs("aーカ"));

        // U+0640 ARABIC TATWEEL continues Arabic.
        CollectionAssert.AreEqual(new[] { ("بـب", UnicodeScript.Arabic) }, Runs("بـب"));
    }

    [TestMethod]
    public void JapaneseScriptsAreSeparateRuns() =>
        CollectionAssert.AreEqual(
            new[] { ("ひらがな、", UnicodeScript.Hiragana), ("カタカナ", UnicodeScript.Katakana), ("漢字。", UnicodeScript.Han) },
            Runs("ひらがな、カタカナ漢字。"));

    [TestMethod]
    public void SupplementaryCharactersAreDecoded() =>
        CollectionAssert.AreEqual(
            new[] { ("a ", UnicodeScript.Latin), ("𞤀𞤁 😀", UnicodeScript.Adlam) },
            Runs("a 𞤀𞤁 😀"));

    [TestMethod]
    public void UnpairedSurrogatesDoNotThrow() => Assert.AreEqual(1, Runs("a\uD800b\uDC00").Count);

    [TestMethod]
    public void DeepBracketNestingIsBounded()
    {
        string text = new string('(', 100) + "γ" + new string(')', 100);
        Assert.AreEqual(1, Runs(text).Count);
    }

    [TestMethod]
    public void Iso15924CodesMatchTheShortNames()
    {
        Assert.AreEqual(0x4C61746Eu, UnicodeProperties.GetIso15924Code(UnicodeScript.Latin));   // Latn
        Assert.AreEqual(0x48616E69u, UnicodeProperties.GetIso15924Code(UnicodeScript.Han));     // Hani
        Assert.AreEqual(0x5A797979u, UnicodeProperties.GetIso15924Code(UnicodeScript.Common));  // Zyyy
        Assert.AreEqual(0u, UnicodeProperties.GetIso15924Code((UnicodeScript)255));
    }

    [TestMethod]
    public void EnumeratingDoesNotAllocate()
    {
        string text = "gamma (γ) is カーab 𞤀 and (Ελληνικά [русский])";
        Count(text);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int runs = Count(text);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.IsTrue(runs > 5);
    }

    private static int Count(string text)
    {
        int count = 0;
        foreach (ScriptRun run in ScriptItemizer.EnumerateRuns(text))
        {
            count += run.Length > 0 ? 1 : 0;
        }

        return count;
    }
}
