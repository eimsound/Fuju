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
    public void HanIdeographsFollowTheLanguage()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.HanIdeographsFollowTheLanguage(text, text.ResolveFont(new FontDescriptor(null, 400)));
    }
}
