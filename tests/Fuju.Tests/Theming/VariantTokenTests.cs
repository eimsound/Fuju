using Fuju.Animation;
using Fuju.Theming;

namespace Fuju.Tests.Theming;

/// <summary>
/// Metric, text style and motion tokens with a value per variant, and an alias defined before the token it follows.
/// </summary>
[TestClass]
public sealed class VariantTokenTests
{
    private static class Family
    {
        public static readonly MetricToken Stroke = MetricToken.Define(1, 1, 2);
        public static readonly TextStyleToken Label = TextStyleToken.Define(
            new TextStyle(null, 14, 20, 400), new TextStyle(null, 14, 20, 600), new TextStyle(null, 16, 22, 700));
        public static readonly MotionToken Reveal = MotionToken.Define(
            new Motion(TimeSpan.FromMilliseconds(100)), new Motion(TimeSpan.FromMilliseconds(200)), new Motion(TimeSpan.FromMilliseconds(0)));
        public static readonly MetricToken Same = MetricToken.Define(3);
    }

    // The alias comes first, so the token it follows is still default when it is defined.
    private static class Misordered
    {
        public static readonly ColorToken Text = ColorToken.DefineAlias(Base, HighContrastRole.ButtonText);
        public static readonly ColorToken Base = ColorToken.Define(Color.Rgb(1, 2, 3), Color.Rgb(4, 5, 6));
    }

    [TestMethod]
    public void EachVariantTakesItsOwnValue()
    {
        Theme light = Theme.Create(ThemeVariant.Light), dark = Theme.Create(ThemeVariant.Dark), contrast = Theme.Create(ThemeVariant.HighContrast);
        Assert.AreEqual(1, light.Get(Family.Stroke));
        Assert.AreEqual(1, dark.Get(Family.Stroke));
        Assert.AreEqual(2, contrast.Get(Family.Stroke));
        Assert.AreEqual(400, light.Get(Family.Label).Weight);
        Assert.AreEqual(600, dark.Get(Family.Label).Weight);
        Assert.AreEqual(16, contrast.Get(Family.Label).Size);
        Assert.AreEqual(TimeSpan.FromMilliseconds(200), dark.Get(Family.Reveal).Duration);
        Assert.AreEqual(TimeSpan.Zero, contrast.Get(Family.Reveal).Duration);
        Assert.AreEqual(3, contrast.Get(Family.Same));
    }

    [TestMethod]
    public void ASwitchBetweenVariantsWhoseMetricsDifferLaysOutAgain()
    {
        _ = Family.Stroke;
        Theme light = Theme.Create(ThemeVariant.Light), dark = Theme.Create(ThemeVariant.Dark), contrast = Theme.Create(ThemeVariant.HighContrast);
        Assert.IsFalse(light.HasSameMetrics(dark), "the label's weight differs between light and dark");
        Assert.IsFalse(dark.HasSameMetrics(contrast));
        Assert.IsTrue(light.HasSameMetrics(light.WithAccent(Color.Rgb(200, 0, 0))), "an accent change keeps the layout");
    }

    [TestMethod]
    public void AnAliasDefinedBeforeTheTokenItFollowsIsRefusedSayingWhy()
    {
        var error = Assert.ThrowsExactly<TypeInitializationException>(() => _ = Misordered.Text);
        Assert.IsInstanceOfType<ArgumentException>(error.InnerException);
        StringAssert.Contains(error.InnerException!.Message, "declare the token it follows first");
    }
}
