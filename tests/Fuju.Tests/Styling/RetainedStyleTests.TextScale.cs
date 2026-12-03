using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>The system's text scale (<see cref="SystemAppearance.TextScale"/>) and interface font, followed live.</summary>
public sealed partial class RetainedStyleTests
{
    [TestMethod]
    public void ANewInterfaceFontResolvesFontsAgainAndTheTextScaleReachesPopups()
    {
        TextNode label = null!, inside = null!;
        var open = new Signal<bool>(true);
        using var ui = Harness.Open(() => Column(
            label = Text("Hello"),
            ShowPopup(() => open.Value, () => inside = Text("In a popup"))), width: 400, height: 300);
        ui.Settle();
        Assert.IsNotNull(inside);
        float size = inside.ResolvedSize;
        int shapes = ui.Text.ShapeCalls;

        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { InterfaceFontFamily = "Cantarell" };
        ui.Settle();
        Assert.IsGreaterThan(shapes, ui.Text.ShapeCalls, "the text is laid out again with the fonts resolved again");
        Assert.AreEqual(size, inside.ResolvedSize, "a new font alone changes no size");

        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { InterfaceFontFamily = "Cantarell", TextScale = 2 };
        ui.Settle();
        Assert.AreEqual(size * 2, inside.ResolvedSize, "a popup follows its window's text scale");
        Assert.AreEqual(label.ResolvedSize, inside.ResolvedSize);

        // A popup opened while the scale is already set lays out at it from the start.
        open.Value = false;
        ui.Settle();
        open.Value = true;
        ui.Settle();
        Assert.AreEqual(size * 2, inside.ResolvedSize, "a new popup takes the scale in effect");
        AppTheme.Reset();
    }
}
