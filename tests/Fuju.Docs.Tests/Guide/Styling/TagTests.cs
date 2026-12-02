using Fuju;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;

namespace Styling.Tests;

// snippet: tag-tests
[TestClass]
public sealed class TagTests
{
    [TestMethod]
    public void ClickingATagRunsItsAction()
    {
        using var ui = UITest.Mount(() => new Filters());
        ui.Click(ui.FindByTestId("photos"));
        Assert.AreEqual(1, ui.Find<Filters>().Applied);
    }

    [TestMethod]
    public void TheKeyboardReachesAndActivatesATag()
    {
        using var ui = UITest.Mount(() => new Filters());
        ui.Tab();
        Assert.AreEqual(ui.FindByTestId("photos"), ui.FocusedNode);
        Assert.IsTrue(ui.FocusedNode!.IsFocusVisible, "focus by keyboard shows the focus visual");
        ui.Press(Key.Space);
        Assert.AreEqual(1, ui.Find<Filters>().Applied);
    }

    [TestMethod]
    public void ADisabledTagIgnoresClicksAndLooksDisabled()
    {
        using var ui = UITest.Mount(() => new Filters());
        Filters filters = ui.Find<Filters>();
        filters.CanFilter = false;
        ui.RunAnimations(); // The background fades into the disabled colour over 83 ms.

        ui.Click(ui.FindByTestId("documents"));
        Assert.AreEqual(0, filters.Applied);
        StylingTests.AssertNear(StylingTests.Painted(ui, TagTokens.Fill.Disabled), StylingTests.At(ui, "documents", 4, 10));
    }

    [TestMethod]
    public void InTheDarkThemeATagTakesTheDarkButtonColours()
    {
        using var ui = UITest.Mount(() => new Filters());
        ui.SetThemeMode(ThemeMode.Dark);
        ui.RunAnimations();
        StylingTests.AssertNear(
            StylingTests.Over(Theme.Dark.Get(FluentColors.ButtonBackground), Theme.Dark.Get(FluentColors.SolidBackgroundFillColorBase)),
            StylingTests.At(ui, "photos", 4, 10));
    }

    [TestMethod]
    public void AScreenReaderSeesAButtonNamedByItsLabel()
    {
        using var ui = UITest.Mount(() => new Filters());
        Assert.IsNotNull(ui.FindAccessible(SemanticRole.Button, "Photos"));
    }
}
// endsnippet: tag-tests
