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

    // Keep internal helpers for TagTests (#tag-tests) while running the rest without pixel checks.
    [TestMethod]
    public void EveryExampleRuns()
    {
        Design previousDesign = AppTheme.Design;
        try
        {
            using (var ui = UITest.Mount(() => Fuju.UI.Column(Basics.StorageCard()).Padding(8), new Size(300, 200)))
            {
                ui.SetThemeMode(ThemeMode.Dark);
                ui.RunAnimations();
            }

            using (var ui = UITest.Mount(() => Basics.DropZone(), new Size(200, 100)))
                ui.RunAnimations();

            using (var ui = UITest.Mount(() => Basics.Swatches(), new Size(200, 100)))
            {
                ui.SetThemeMode(ThemeMode.Dark);
                ui.RunAnimations();
            }

            using (var ui = UITest.Mount(() => Basics.Heading()))
                Assert.AreEqual(20, ui.FindByTestId<TextNode>("title").TextSize);

            using (var ui = UITest.Mount(() => Fuju.UI.Column(Basics.Toast()).Padding(40), new Size(300, 200)))
                ui.FindByTestId("toast");

            using (var ui = UITest.Mount(() => Fuju.UI.Column(Basics.Faded()), new Size(200, 100)))
                Assert.AreEqual(0.5f, ui.FindByTestId("faded").GroupOpacity);

            var open = new Signal<bool>(false);
            using (var ui = UITest.Mount(() => Fuju.UI.Column(Basics.Badge(() => open.Value)).Padding(20), new Size(200, 100)))
            {
                Node chevron = ui.FindByTestId("chevron");
                Rect upright = chevron.BoundsInWindow;
                open.Value = true;
                ui.RunAnimations();
                Rect turned = chevron.BoundsInWindow;
                Assert.AreEqual(upright.Width, turned.Height, 0.01f, "turned a quarter, about its centre");
                Assert.AreEqual(upright.Height, turned.Width, 0.01f);
                ui.Click(chevron);
            }

            int opened = 0;
            using (var ui = UITest.Mount(() => Fuju.UI.Column(States.ListRow("Inbox", () => opened++)).Padding(8), new Size(200, 100)))
            {
                ui.Hover(ui.FindByTestId("row"));
                ui.Tab();
                ui.Press(Key.Enter);
                Assert.AreEqual(1, opened);
            }

            Assert.ThrowsExactly<InvalidOperationException>(() => States.Jumpy());

            using (var ui = UITest.Mount(() => TagList.Labels()))
                Assert.IsTrue(TagStyles.Default.IsFrozen);

            Assert.AreEqual(Color.Hex(0x6B2FBA), Theme.Light.Get(BrandColors.Brand));

            UITest.Run(new BrandApp(), ui => ui.Click(ui.FindByText("Dark")));

            using (var ui = UITest.Mount(() => Panels.Player(), new Size(300, 200)))
                ui.FindByTestId("dark-panel");

            UITest.Run(new PaperApp(), ui =>
            {
                Assert.AreSame(PaperDesign.Instance, AppTheme.Design);
                ui.Click(ui.FindByTestId("file"));
                ui.FindByText("Open");
            });
        }
        finally
        {
            AppTheme.Design = previousDesign;
        }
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
}
