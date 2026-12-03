using Fuju.Theming;

namespace Fuju.Tests.Theming;

/// <summary>
/// Metric and text-style tokens across variants and layout-invalidation comparison.
/// </summary>
[TestClass]
public sealed class VariantTokenTests
{
    private static class Family
    {
        public static readonly MetricToken Stroke = MetricToken.Define(1, 1, 2);
        public static readonly TextStyleToken Label = TextStyleToken.Define(
            new TextStyle(null, 14, 20, 400), new TextStyle(null, 14, 20, 600), new TextStyle(null, 16, 22, 700));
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
}
