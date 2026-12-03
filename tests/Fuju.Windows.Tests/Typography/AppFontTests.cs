using Fuju.Tests.TestFonts;
using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

/// <summary>Fonts an application loads on DirectWrite (<see cref="AppFontChecks"/>).</summary>
[TestClass]
public sealed class AppFontTests
{
    [TestMethod]
    public void LoadedFacesResolveByNameWeightAndSlant()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.LoadedFacesResolveByNameWeightAndSlant(text);
    }
}
