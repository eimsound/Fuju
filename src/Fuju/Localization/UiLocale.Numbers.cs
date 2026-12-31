using System.Globalization;

namespace Fuju;

public sealed partial class UiLocale
{
    // The number of digits before the first group separator, less the last group's: 2 writes 2500 and 10.000.
    private int _minimumGrouping;

    /// <summary>
    /// How the region writes numbers, read only, for use with <see cref="double.ToString(IFormatProvider)"/> and
    /// <see cref="double.TryParse(string, IFormatProvider, out double)"/>: the separators, the size of each group of
    /// digits (12,34,567 in India), the minus sign, and the place and spacing of the percent sign (<c>P</c>). These work in
    /// invariant-globalization builds too. Digits are written as ASCII: <see cref="FormatNumber"/> writes a number to show.
    /// </summary>
    public NumberFormatInfo Numbers => _numbers ?? CreateNumbers();

    private NumberFormatInfo CreateNumbers()
    {
        // The decimal and group separators, the minus and percent signs, and a digit for each of: the last and the other
        // groups of a number, of a percentage and of an amount; the positive and negative percent patterns; the minimum.
        string[] data = UiDateFormats.Get(Region, LocaleData.Separators).Split('|');
        string form = data[4];
        _minimumGrouping = form[8] - '0';
        return _numbers = NumberFormatInfo.ReadOnly(new NumberFormatInfo
        {
            NumberDecimalSeparator = data[0],
            NumberGroupSeparator = data[1],
            NumberGroupSizes = Sizes(0),
            NegativeSign = data[2],
            CurrencyDecimalSeparator = data[0],
            CurrencyGroupSeparator = data[1],
            CurrencyGroupSizes = Sizes(4),
            PercentDecimalSeparator = data[0],
            PercentGroupSeparator = data[1],
            PercentGroupSizes = Sizes(2),
            PercentSymbol = data[3],
            PercentPositivePattern = form[6] - '0',
            PercentNegativePattern = char.IsAsciiDigit(form[7]) ? form[7] - '0' : form[7] - 'a' + 10,
        });

        int[] Sizes(int at) => form[at] == form[at + 1] ? [form[at] - '0'] : [form[at] - '0', form[at + 1] - '0'];
    }

    /// <summary>
    /// Writes a number as the region does, in its digits: <see cref="Numbers"/> applied to a .NET format string
    /// (<c>N0</c> for 1,234, <c>P0</c> for 46%, <c>0.##</c>), without a separator where the region writes a short number
    /// without one (2500 but 10.000 in Spain), and a percent sign that stays on the number's line.
    /// </summary>
    /// <typeparam name="T">The type of the number.</typeparam>
    /// <param name="value">The number.</param>
    /// <param name="format">A .NET standard or custom numeric format string; <see langword="null"/> for the general format.</param>
    public string FormatNumber<T>(T value, string? format = null)
        where T : IFormattable
    {
        ArgumentNullException.ThrowIfNull(value);
        NumberFormatInfo numbers = Numbers;
        string text = value.ToString(format, numbers);
        if (_minimumGrouping > 1)
            text = WithoutShortGroups(text, numbers);
        if (format is ['P' or 'p', ..])
            text = text.Replace(' ', '\u00a0');
        return Dates.LocalizeDigits(text);
    }

    private string WithoutShortGroups(string text, NumberFormatInfo numbers)
    {
        // The number is the digits with a separator among them; a format's own words may have digits too.
        string separator = numbers.NumberGroupSeparator;
        int at = -1;
        do
        {
            at = text.IndexOf(separator, at + 1, StringComparison.Ordinal);
            if (at < 0)
                return text;
        }
        while (at == 0 || !char.IsAsciiDigit(text[at - 1]) || at + separator.Length >= text.Length || !char.IsAsciiDigit(text[at + separator.Length]));

        int before = 1;
        while (at > before && char.IsAsciiDigit(text[at - before - 1]))
            before++;
        int end = at + separator.Length;
        while (end < text.Length && char.IsAsciiDigit(text[end]))
            end++;
        bool another = string.CompareOrdinal(text, end, separator, 0, separator.Length) == 0 &&
                       end + separator.Length < text.Length && char.IsAsciiDigit(text[end + separator.Length]);
        return before >= _minimumGrouping || another ? text : text.Remove(at, separator.Length);
    }

    /// <summary>
    /// Writes a large number briefly, with the unit the interface language abbreviates it by: 12.9K in English, 1.3万 in
    /// Chinese, 12,9 Mio. in German, for a chart's axis or a count beside an icon. A number below the first unit, and one the
    /// language has no unit for (12.900 in German), is written whole. The unit's word is the language's; separators and
    /// digits are the region's.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <param name="decimals">The most decimals written, from 0 to 15; zeros at the end are left out.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="decimals"/> is outside its range.</exception>
    public string FormatCompact(double value, int decimals = 1) => FormatCompactAs(value, value, decimals);

    /// <summary>
    /// Writes a number with the unit <see cref="FormatCompact"/> gives another, so that numbers read side by side share
    /// one: beside 2M, 500,000 is 0.5M and not 500K. For the labels of an axis or the values of a list, the reference is
    /// the largest of them.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <param name="reference">The number whose unit is used.</param>
    /// <param name="decimals">The most decimals written, from 0 to 15; zeros at the end are left out.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="decimals"/> is outside its range.</exception>
    public string FormatCompactAs(double value, double reference, int decimals = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(decimals);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(decimals, 15);
        if (!double.IsFinite(value))
            return FormatNumber(value);
        string places = decimals == 0 ? "0" : "0." + new string('#', decimals);

        // Where the application chose the parent language (en), keep the regional form (en-IN) of its units.
        string language = Language == LocaleData.Primary(Region) ? Region : Language;
        (int From, int Size, string Text) unit = (0, 0, "0");
        if (double.IsFinite(reference))
        {
            double written = Math.Round(reference, decimals, MidpointRounding.AwayFromZero);
            foreach (string next in UiDateFormats.Get(language, LocaleData.Compact).Split('|'))
            {
                (int From, int Size, string Text) larger = Unit(next);
                // The number as it is written so far reaches the unit: 999,960 is 1M, not 1,000K.
                if (Math.Abs(written) * Math.Pow(10, unit.Size) < Math.Pow(10, larger.From))
                    break;
                unit = larger;
                written = InUnit(reference);
            }
        }

        double number = unit.From == 0 ? Math.Round(value, decimals, MidpointRounding.AwayFromZero) : InUnit(value);

        // Four digits before a unit are not separated (1290万), as CLDR's compact forms ask.
        string format = unit.Size > 0 && Math.Abs(number) < 10_000 ? places : "#," + places;
        return FormOf(unit.Text, number, language).Replace("0", FormatNumber(number, format), StringComparison.Ordinal);

        double InUnit(double n) => Math.Round(n / Math.Pow(10, unit.Size), unit.Size == 0 ? 0 : decimals, MidpointRounding.AwayFromZero);
    }

    // "10/9: mil M" starts at the tenth power of ten and counts the ninth.
    private static (int From, int Size, string Text) Unit(string unit)
    {
        int colon = unit.IndexOf(':'), slash = unit.IndexOf('/', 0, colon);
        int from = int.Parse(unit.AsSpan(0, slash < 0 ? colon : slash), CultureInfo.InvariantCulture);
        return (from, slash < 0 ? from : int.Parse(unit.AsSpan(slash + 1, colon - slash - 1), CultureInfo.InvariantCulture), unit[(colon + 1)..]);
    }

    // The form for the number's plural category, where the unit has one: "0 thousand~few=0 thousands".
    private static string FormOf(string text, double number, string language)
    {
        string[] forms = text.Split('~');
        if (forms.Length > 1 && number == Math.Floor(number) && Math.Abs(number) < int.MaxValue)
        {
            string category = PluralCategory(language, (int)number);
            for (int i = 1; i < forms.Length; i++)
            {
                if (forms[i].StartsWith(category, StringComparison.Ordinal) && forms[i][category.Length] == '=')
                    return forms[i][(category.Length + 1)..];
            }
        }

        return forms[0];
    }
}
