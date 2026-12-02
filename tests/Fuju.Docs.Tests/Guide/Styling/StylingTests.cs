using Fuju;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Theming;

namespace Styling.Tests;

[TestClass]
public sealed class StylingTests
{
    /// <summary>What a colour token looks like over the window's background in the window's theme.</summary>
    internal static Pixel Painted(UITest ui, ColorToken token) => Over(ui.Theme.Get(token), ui.Theme.Get(FluentColors.SolidBackgroundFillColorBase));

    internal static Pixel Over(Color top, Color bottom) => Pixel.Of(new Color(
        top.R * top.A + bottom.R * (1 - top.A),
        top.G * top.A + bottom.G * (1 - top.A),
        top.B * top.A + bottom.B * (1 - top.A),
        1));

    internal static void AssertNear(Pixel expected, Pixel actual, string? message = null) =>
        Assert.IsLessThanOrEqualTo(2, Pixel.Distance(expected, actual), $"expected {expected}, got {actual}. {message}");

    internal static Pixel At(UITest ui, string id, float dx, float dy)
    {
        Rect bounds = UITest.BoundsOf(ui.FindByTestId(id));
        return ui.Capture()[(int)(bounds.X + dx), (int)(bounds.Y + dy)];
    }

    [TestMethod]
    public void TheCardTakesItsColoursFromTheThemeInEffect()
    {
        using var ui = UITest.Mount(() => Fuju.UI.Column(Basics.StorageCard()).Padding(8), new Size(300, 200));
        AssertNear(Painted(ui, FluentColors.CardBackgroundFillColorDefault), At(ui, "card", 10, 6));

        ui.SetThemeMode(ThemeMode.Dark);
        ui.RunAnimations();
        Assert.AreEqual(ThemeVariant.Dark, ui.Theme.Variant);
        AssertNear(Painted(ui, FluentColors.CardBackgroundFillColorDefault), At(ui, "card", 10, 6), "the same node, repainted in the dark theme");
    }

    [TestMethod]
    public void ATokenFollowsTheThemeAndAFixedColourDoesNot()
    {
        using var ui = UITest.Mount(() => Basics.Swatches(), new Size(200, 100));
        Pixel lightToken = At(ui, "token", 20, 20);
        Pixel lightFixed = At(ui, "fixed", 20, 20);
        AssertNear(Pixel.Of(Color.Hex(0xFFF4CE)), lightFixed);

        ui.SetThemeMode(ThemeMode.Dark);
        ui.RunAnimations();
        Assert.AreNotEqual(lightToken, At(ui, "token", 20, 20));
        Assert.AreEqual(lightFixed, At(ui, "fixed", 20, 20));
    }

    [TestMethod]
    public void TextInheritsSizeAndColourFromItsAncestors()
    {
        using var ui = UITest.Mount(() => Basics.Heading());
        Assert.AreEqual(20, ui.FindByTestId<TextNode>("title").TextSize);
        Assert.AreEqual(12, ui.FindByTestId<TextNode>("count").TextSize, "its own size wins");
    }

    [TestMethod]
    public void AnElevatedNodeCastsAShadowBelowIt()
    {
        using var ui = UITest.Mount(() => Fuju.UI.Column(Basics.Toast()).Padding(40), new Size(300, 200));
        Rect toast = UITest.BoundsOf(ui.FindByTestId("toast"));
        Image image = ui.Capture();
        Pixel background = Pixel.Of(ui.Theme.Get(FluentColors.SolidBackgroundFillColorBase));
        Pixel below = image[(int)(toast.X + toast.Width / 2), (int)toast.Bottom + 4];
        Assert.IsLessThan(background.R, below.R, "darker than the window just below the node");
        Assert.AreEqual(background, image[5, 5], "and nothing far away");
    }

    [TestMethod]
    public void OpacityFadesTheNodeAndItsContentAsOneLayer()
    {
        using var ui = UITest.Mount(() => Fuju.UI.Column(Basics.Faded()), new Size(200, 100));
        AssertNear(Over(Color.Black.WithAlpha(0.5f), ui.Theme.Get(FluentColors.SolidBackgroundFillColorBase)), At(ui, "faded", 4, 4));
    }

    [TestMethod]
    public void StateStylesFollowThePointerAndTheKeyboard()
    {
        int opened = 0;
        using var ui = UITest.Mount(() => Fuju.UI.Column(States.ListRow("Inbox", () => opened++)).Padding(8), new Size(200, 100));
        Node row = ui.FindByTestId("row");
        AssertNear(Painted(ui, FluentColors.SubtleFillColorTransparent), At(ui, "row", 4, 4));

        ui.Hover(row);
        AssertNear(Painted(ui, FluentColors.SubtleFillColorSecondary), At(ui, "row", 4, 4), "hover");

        ui.Unhover();
        ui.Tab();
        Assert.IsTrue(row.IsFocusVisible, "focus that arrives by keyboard shows the focus visual");
        ui.Press(Key.Enter);
        Assert.AreEqual(1, opened);
    }

    [TestMethod]
    public void AStateStyleThatChangesLayoutThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => States.Jumpy());
    }

    [TestMethod]
    public void ASharedStyleIsFrozenOnceANodeUsesIt()
    {
        using var ui = UITest.Mount(() => TagList.Labels());
        Assert.IsTrue(TagStyles.Default.IsFrozen);
        Assert.AreEqual(new Insets(8, 2), ui.FindByTestId("draft").ContentPadding, "the style's padding is applied to the node");
        Assert.ThrowsExactly<InvalidOperationException>(() => TagStyles.Default.Background(Color.White));
    }

    [TestMethod]
    public void ApplicationTokensHaveAValuePerVariant()
    {
        Assert.AreEqual(Color.Hex(0x6B2FBA), Theme.Light.Get(BrandColors.Brand));
        Assert.AreEqual(Color.Hex(0xB38CEB), Theme.Dark.Get(BrandColors.Brand));
        Assert.AreEqual(HighContrastColors.Default.Highlight, Theme.HighContrast.Get(BrandColors.Brand));
        Assert.AreEqual(Theme.Dark.Get(FluentColors.LayerFillColorDefault), Theme.Dark.Get(BrandColors.Panel));
        Assert.AreEqual(HighContrastColors.Default.Window, Theme.HighContrast.Get(BrandColors.Panel));

        Color mine = Color.Hex(0x0F6CBD);
        Assert.AreEqual(mine, Theme.Light.With(b => b.Set(BrandColors.Brand, mine)).Get(BrandColors.Brand), "a theme can change it");
    }

    [TestMethod]
    public void TheApplicationSetsItsAccentAndThemes()
    {
        UITest.Run(new BrandApp(), ui =>
        {
            Assert.AreEqual(Color.Hex(0xFAF7FF), ui.Theme.Get(FluentColors.SolidBackgroundFillColorBase));
            Assert.AreEqual(Color.Hex(0x6B2FBA), ui.Theme.Accent);

            ui.Click(ui.FindByText("Dark"));
            Assert.AreEqual(ThemeVariant.Dark, ui.Theme.Variant);
            Assert.AreEqual(Color.Hex(0x6B2FBA), ui.Theme.Accent, "the accent carries over");
        });
    }

    // snippet: follow-system
    [TestMethod]
    public void TheThemeFollowsTheSystemUnlessTheApplicationChooses()
    {
        using var ui = UITest.Mount(() => new Settings());
        Assert.AreEqual(ThemeVariant.Light, ui.Theme.Variant);

        ui.Appearance = new SystemAppearance(IsDark: true);
        Assert.AreEqual(ThemeVariant.Dark, ui.Theme.Variant);

        ui.Appearance = new SystemAppearance(IsDark: false, IsHighContrast: true);
        Assert.AreEqual(ThemeVariant.HighContrast, ui.Theme.Variant);

        ui.Click(ui.FindByText("Light"));
        Assert.AreEqual(ThemeVariant.Light, ui.Theme.Variant, "the application's choice wins");
    }
    // endsnippet: follow-system

    [TestMethod]
    public void ASubtreeCanUseAnotherVariant()
    {
        using var ui = UITest.Mount(() => Panels.Player(), new Size(300, 200));
        Pixel panel = At(ui, "dark-panel", 4, 4);
        AssertNear(Pixel.Of(Theme.Dark.Get(FluentColors.SolidBackgroundFillColorBase)), panel);
        AssertNear(Pixel.Of(Theme.Light.Get(FluentColors.SolidBackgroundFillColorBase)), ui.Capture()[290, 190], "the window stays light");
    }

    [TestMethod]
    public void ADesignGivesTheCoresTokensItsValuesAndShapesTheCoresMenus()
    {
        Design previous = AppTheme.Design;
        AppTheme.Design = PaperDesign.Instance;
        try
        {
            Assert.AreEqual(Color.Hex(0xF3EDF7), Theme.Light.Get(ThemeColors.Surface));
            Assert.AreEqual(12, Theme.Light.Get(ThemeMetrics.CornerRadius));
            using var ui = UITest.Mount(Designs.Editor, new Size(320, 240));
            ui.Click(ui.FindByTestId("file"));
            Node open = ui.FindByText("Open");
            Assert.IsGreaterThanOrEqualTo(40, open.Parent!.Bounds.Height, "the design's item height");
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }
}
