using Fuju.Apple.Typography;
using Fuju.Tests.TestFonts;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

/// <summary>Fonts an application loads, and the language of text, on Core Text (<see cref="AppFontChecks"/>).</summary>
[TestClass]
public sealed class AppFontTests
{
    [TestMethod]
    public void LoadedFacesResolveByNameWeightAndSlant()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.LoadedFacesResolveByNameWeightAndSlant(text);
    }

    [TestMethod]
    public void ACollectionAddsEveryFace()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.ACollectionAddsEveryFace(text);
    }

    [TestMethod]
    public void CharactersTheFontLacksFallBack()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.CharactersTheFontLacksFallBack(text);
    }

    [TestMethod]
    public void HanIdeographsFollowTheLanguage()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.HanIdeographsFollowTheLanguage(text, text.ResolveFont(new FontDescriptor(null, 400)));
    }

    [TestMethod]
    public void TheLanguageChoosesHiraginoOrPingFang()
    {
        using var text = new CoreTextSystem();
        FontId system = text.ResolveFont(new FontDescriptor(null, 400));
        string japanese = text.GetPostScriptName(AppFontChecks.Faces(text, system, "直", "ja")[0]);
        string chinese = text.GetPostScriptName(AppFontChecks.Faces(text, system, "直", "zh-Hans")[0]);
        StringAssert.Contains(japanese, "Hira", "Japanese: Hiragino");
        StringAssert.Contains(chinese, "PingFang", "Simplified Chinese: PingFang");
    }

    [TestMethod]
    public void DataThatIsNotAFontIsRefused()
    {
        using var text = new CoreTextSystem();
        Assert.ThrowsExactly<ArgumentException>(() => text.AddFont(new byte[64]));
    }
}
