using Fuju.Linux.Typography;
using Fuju.Tests.TestFonts;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>Fonts an application loads, and the language of text, on the Linux text system (<see cref="AppFontChecks"/>).</summary>
[TestClass]
public sealed class AppFontTests
{
    [TestMethod]
    public void LoadedFacesResolveByNameWeightAndSlant()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.LoadedFacesResolveByNameWeightAndSlant(text);
    }

    [TestMethod]
    public void ACollectionAddsEveryFace()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.ACollectionAddsEveryFace(text);
    }

    [TestMethod]
    public void CharactersTheFontLacksFallBack()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.CharactersTheFontLacksFallBack(text);
    }

    [TestMethod]
    public void HanIdeographsFollowTheLanguage()
    {
        using var text = new LinuxTextSystem();
        FontId system = text.ResolveFont(new FontDescriptor(null, 400));
        if (AppFontChecks.Faces(text, system, "直", "ja")[0] == system && text.Describe(system).Path is null)
            Assert.Inconclusive("No CJK font is installed here.");
        AppFontChecks.HanIdeographsFollowTheLanguage(text, text.ResolveFont(new FontDescriptor(null, 400)));
    }

    [TestMethod]
    public void TheLanguageNamesTheFaceForHan()
    {
        using var text = new LinuxTextSystem();
        FontId system = text.ResolveFont(new FontDescriptor(null, 400));
        string japanese = text.FamilyOf(AppFontChecks.Faces(text, system, "直", "ja")[0]);
        string chinese = text.FamilyOf(AppFontChecks.Faces(text, system, "直", "zh-Hans")[0]);
        StringAssert.Contains(japanese, "JP", "Japanese: " + japanese);
        StringAssert.Contains(chinese, "SC", "Simplified Chinese: " + chinese);
    }

    [TestMethod]
    public void DataThatIsNotAFontIsRefused()
    {
        using var text = new LinuxTextSystem();
        Assert.ThrowsExactly<ArgumentException>(() => text.AddFont(new byte[64]));
    }
}
