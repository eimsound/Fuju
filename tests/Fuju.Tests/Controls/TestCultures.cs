using System.Globalization;

namespace Fuju.Tests.Controls;

/// <summary>
/// Cultures for the controls' culture tests, made from the invariant culture so they need no culture data: the tests
/// run with <c>InvariantGlobalization</c>, under the JIT and as Native AOT.
/// </summary>
internal static class TestCultures
{
    /// <summary>German's separators, names, first day of the week and date and time patterns.</summary>
    public static CultureInfo German()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        NumberFormatInfo number = culture.NumberFormat;
        number.NumberDecimalSeparator = ",";
        number.NumberGroupSeparator = ".";

        DateTimeFormatInfo date = culture.DateTimeFormat;
        string[] months = ["Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember", ""];
        string[] shortMonths = ["Jan.", "Feb.", "März", "Apr.", "Mai", "Juni", "Juli", "Aug.", "Sept.", "Okt.", "Nov.", "Dez.", ""];
        date.MonthNames = months;
        date.MonthGenitiveNames = months;
        date.AbbreviatedMonthNames = shortMonths;
        date.AbbreviatedMonthGenitiveNames = shortMonths;
        date.DayNames = ["Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag"];
        date.AbbreviatedDayNames = ["So.", "Mo.", "Di.", "Mi.", "Do.", "Fr.", "Sa."];
        date.ShortestDayNames = ["So", "Mo", "Di", "Mi", "Do", "Fr", "Sa"];
        date.FirstDayOfWeek = DayOfWeek.Monday;
        date.LongDatePattern = "dddd, d. MMMM yyyy";
        date.ShortDatePattern = "dd.MM.yyyy";
        date.YearMonthPattern = "MMMM yyyy";
        date.ShortTimePattern = "HH:mm";
        return culture;
    }
}
