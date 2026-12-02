using Fuju.Tests.TestFonts;
using Fuju.Typography;
using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

/// <summary>Fonts an application loads, and the language of text, on DirectWrite (<see cref="AppFontChecks"/>).</summary>
[TestClass]
public sealed class AppFontTests
{
    [TestMethod]
    public void LoadedFacesResolveByNameWeightAndSlant()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.LoadedFacesResolveByNameWeightAndSlant(text);
    }

    [TestMethod]
    public void ACollectionAddsEveryFace()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.ACollectionAddsEveryFace(text);
    }

    [TestMethod]
    public void CharactersTheFontLacksFallBack()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.CharactersTheFontLacksFallBack(text);
    }

    [TestMethod]
    public void HanIdeographsFollowTheLanguage()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.HanIdeographsFollowTheLanguage(text, text.ResolveFont(new FontDescriptor("Segoe UI", 400)));
    }

    [TestMethod]
    public void TheLanguageNamesTheFaceForHan()
    {
        using var text = new DirectWriteTextSystem();
        FontId system = text.ResolveFont(new FontDescriptor("Segoe UI", 400));
        string japanese = text.GetPostScriptName(AppFontChecks.Faces(text, system, "直", "ja")[0]);
        string chinese = text.GetPostScriptName(AppFontChecks.Faces(text, system, "直", "zh-Hans")[0]);
        StringAssert.Contains(japanese, "Yu", "Japanese: Yu Gothic UI (" + japanese + ")");
        StringAssert.Contains(chinese, "YaHei", "Simplified Chinese: Microsoft YaHei UI (" + chinese + ")");
    }

    [TestMethod]
    public void DataThatIsNotAFontIsRefused()
    {
        using var text = new DirectWriteTextSystem();
        Assert.ThrowsExactly<ArgumentException>(() => text.AddFont(new byte[64]));
    }
}
