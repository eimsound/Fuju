using System.Globalization;
using Fuju.Fluent;
using Fuju.Input;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Localization;

[TestClass]
public sealed class NumberFormatTests
{
    [TestMethod]
    [DataRow("en-US", "1,234,567.5", "46%", "-5")]
    [DataRow("en-IN", "12,34,567.5", "46%", "-5")]
    [DataRow("hi-IN", "12,34,567.5", "46%", "-5")]
    [DataRow("ta-LK", "12,34,567.5", "46%", "-5")]
    [DataRow("bn-BD", "১২,৩৪,৫৬৭.৫", "৪৬%", "-৫")]
    [DataRow("de-DE", "1.234.567,5", "46\u00a0%", "-5")]
    [DataRow("fr-FR", "1\u202f234\u202f567,5", "46\u00a0%", "-5")]
    [DataRow("sv-SE", "1\u00a0234\u00a0567,5", "46\u00a0%", "\u22125")]
    [DataRow("tr-TR", "1.234.567,5", "%46", "-5")]
    [DataRow("eu-ES", "1.234.567,5", "%\u00a046", "\u22125")]
    [DataRow("ar-EG", "١٬٢٣٤٬٥٦٧٫٥", "٤٦٪\u061c", "\u061c-٥")]
    [DataRow("he-IL", "1,234,567.5", "46%", "\u200e-5")]
    public void ANumberIsWrittenAsItsRegionWritesIt(string region, string number, string percent, string negative)
    {
        var locale = new UiLocale("en", region);
        Assert.AreEqual(number, locale.FormatNumber(1234567.5, "N1"));
        Assert.AreEqual(percent, locale.FormatNumber(0.46, "P0"));
        Assert.AreEqual(negative, locale.FormatNumber(-5));
        Assert.AreEqual(-1234567.5, double.Parse((-1234567.5).ToString("N1", locale.Numbers), NumberStyles.Number, locale.Numbers));
    }

    [TestMethod]
    public void AShortNumberHasNoSeparatorWhereTheRegionLeavesItOut()
    {
        var spain = new UiLocale("en", "es-ES");
        Assert.AreEqual("2500,75", spain.FormatNumber(2500.75, "N2"));
        Assert.AreEqual("-2500", spain.FormatNumber(-2500m, "#,##0"));
        Assert.AreEqual("12.500", spain.FormatNumber(12500, "N0"));
        Assert.AreEqual("n.º 7 / 2500", spain.FormatNumber(2500, "'n.º 7 / '#,##0"));
        Assert.AreEqual("2.500", new UiLocale("en", "es-MX").FormatNumber(2500, "N0").Replace(',', '.'));
    }

    [TestMethod]
    [DataRow("en-US", 12_900d, "12.9K")]
    [DataRow("en-US", 950_000d, "950K")]
    [DataRow("en-US", 999_960d, "1M")]
    [DataRow("en-US", -2_500_000d, "-2.5M")]
    [DataRow("en-US", 12.34, "12.3")]
    [DataRow("en-IN", 25_00_000d, "25L")]
    [DataRow("en-IN", 12_900_000d, "1.3Cr")]
    [DataRow("tr-TR", 12_900_000d, "12,9\u00a0Mn")]
    [DataRow("zh-CN", 12_900_000d, "1290万")]
    [DataRow("de-DE", 12_900d, "12.900")]
    [DataRow("de-DE", 12_900_000d, "12,9\u00a0Mio.")]
    [DataRow("zh-CN", 12_900d, "1.3万")]
    [DataRow("es-ES", 2_000_000_000d, "2000\u00a0M")]
    [DataRow("es-ES", 20_000_000_000d, "20\u00a0mil\u00a0M")]
    [DataRow("ar-EG", 5_000d, "٥\u00a0آلاف")]
    [DataRow("ar-EG", 20_000d, "٢٠\u00a0ألف")]
    public void ALargeNumberIsWrittenBrieflyInTheLanguagesUnits(string locale, double value, string expected) =>
        Assert.AreEqual(expected, new UiLocale(locale).FormatCompact(value));

    [TestMethod]
    [DataRow("en-US", 500_000d, 2_000_000d, "0.5M")]
    [DataRow("en-US", -12_900_000d, 950d, "-12,900,000")]
    [DataRow("zh-CN", 5_000d, 120_000d, "0.5万")]
    [DataRow("de-DE", 500_000d, -2_000_000d, "0,5\u00a0Mio.")]
    public void NumbersSideBySideShareTheUnitOfOneOfThem(string locale, double value, double reference, string expected) =>
        Assert.AreEqual(expected, new UiLocale(locale).FormatCompactAs(value, reference));

    [TestMethod]
    [DataRow("hi-IN", "12,34,567.5", 1234567.5)]
    [DataRow("hi-IN", "1,234,567", 1234567.0)]
    [DataRow("hi-IN", "1,23,4567", null)]
    [DataRow("en-US", "12,34,567", null)]
    [DataRow("fa-IR", "\u200e\u2212۱٬۲۳۴", -1234.0)]
    public void TheNumberBoxReadsTheGroupsOfTheRegion(string region, string typed, double? expected)
    {
        Assert.AreEqual(expected ?? 1, Commit(region, null, typed));
    }

    [TestMethod]
    [DataRow("en-US", "50%", 0.5)]
    [DataRow("fr-FR", "1,1\u00a0%", 0.011)]
    [DataRow("tr-TR", "%50", 0.5)]
    [DataRow("ar-EG", "٥٠٪\u061c", 0.5)]
    [DataRow("en-US", "0.25", 0.25)]
    public void ANumberBoxOfPercentagesReadsWhatItWrites(string region, string typed, double expected) =>
        Assert.AreEqual(expected, Commit(region, "P0", typed));

    private static double Commit(string region, string? format, string typed)
    {
        var value = new Signal<double>(1);
        NumberBoxNode box = null!;
        using var ui = Harness.Open(() => Column(box = NumberBox(() => value.Value, v => value.Value = v, numberFormat: format))
            .Provide(UiLocale.Key, new UiLocale("en", region)), 300, 200);
        box.Field.Focus();
        box.Field.Text = typed;
        ui.Window.Press(Key.FromNamed(NamedKey.Enter));
        ui.Pump();
        return value.Value;
    }

    [TestMethod]
    public void ABadgeAndAPagerCountInTheDigitsOfTheRegionInUse()
    {
        var locale = new Signal<UiLocale>(new UiLocale("en", "en-US"));
        InfoBadgeNode badge = null!;
        PagerControlNode pager = null!;
        using var ui = Harness.Open(() => Column(badge = InfoBadge(120), pager = PagerControl(() => 5, () => 0, static _ => { }, PagerControlDisplayMode.ButtonPanel)).Provide(UiLocale.Key, locale), 600, 200);
        Find<TextNode>(badge, static t => t.Content == "99+");
        Find<TextNode>(pager, static t => t.Content == "4");
        locale.Value = new UiLocale("en", "ar-EG");
        ui.Pump();
        Find<TextNode>(badge, static t => t.Content == "٩٩+");
        Find<TextNode>(pager, static t => t.Content == "٤");
    }

    [TestMethod]
    [DataRow("en-US", null, "April 3", "2:05:09 PM", "Apr 3", "Apr 2026")]
    [DataRow("en-GB", null, "3 April", "14:05:09", "3 Apr", "Apr 2026")]
    [DataRow("en-US", true, "April 3", "14:05:09", "Apr 3", "Apr 2026")]
    [DataRow("zh-CN", false, "4月3日", "下午2:05:09", "4月3日", "2026年4月")]
    [DataRow("fi-FI", null, "3. huhtikuuta", "14.05.09", "3.4.", "huhti 2026")]
    [DataRow("fr-CA", null, "3 avril", "14 h 05 min 09 s", "3 avr.", "avr. 2026")]
    [DataRow("ru-RU", null, "3 апреля", "14:05:09", "3 апр.", "апр. 2026 г.")]
    public void EveryStandardFormatOfADateAndATimeIsTheLocales(string locale, bool? clock, string day, string time, string shortDay, string shortMonth)
    {
        UiDateFormats dates = new UiLocale(locale, locale, clock).Dates;
        var moment = new DateTime(2026, 4, 3, 14, 5, 9);
        Assert.AreEqual(day, moment.ToString("M", dates.Format));
        Assert.AreEqual(time, moment.ToString("T", dates.Format));
        Assert.EndsWith(time, moment.ToString("F", dates.Format));
        Assert.EndsWith(time, moment.ToString("G", dates.Format));
        Assert.AreEqual(shortDay, moment.ToString(dates.AbbreviatedMonthDayPattern, dates.Format));
        Assert.AreEqual(shortMonth, moment.ToString(dates.AbbreviatedYearMonthPattern, dates.Format));
    }
}
