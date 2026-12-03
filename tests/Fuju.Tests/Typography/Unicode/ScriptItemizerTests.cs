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
    public void NestedBracketsResolveInnermostFirst() =>
        CollectionAssert.AreEqual(
            new[] { ("a [", UnicodeScript.Latin), ("б (", UnicodeScript.Cyrillic), ("γ", UnicodeScript.Greek), (")", UnicodeScript.Cyrillic), ("]", UnicodeScript.Latin) },
            Runs("a [б (γ)]"));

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
    public void DeepBracketNestingIsBounded()
    {
        string text = new string('(', 100) + "γ" + new string(')', 100);
        Assert.AreEqual(1, Runs(text).Count);
    }
}
