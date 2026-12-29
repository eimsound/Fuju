using System.Globalization;

namespace Fuju;

/// <summary>
/// Gregorian dates and times for a locale, independent of the process culture. Month and weekday names,
/// long dates and day periods use the interface language. Numeric dates and week starts use the region.
/// </summary>
public sealed class UiDateFormats
{
    private readonly string[] _narrow;
    private readonly string[] _fields;
    private readonly string _date;
    private readonly string _digits;
    private readonly string _twelveHour;
    private readonly string _twentyFourHour;

    internal UiDateFormats(string language, string region, string? shortDate, bool? clock)
    {
        string territory = LocaleData.RegionOf(region);
        Default24HourClock = !(LocaleData.TwelveHours(region) ?? LocaleData.TwelveHours(territory) ?? false);
        // Where the application chose the parent language (en), keep the regional form (en-GB) of its words.
        if (language == LocaleData.Primary(region))
            language = region;
        string[] names = Get(language, LocaleData.Names).Split('|');
        string[] patterns = Get(language, LocaleData.Patterns).Split('|');
        string numeric = shortDate ?? Get(region, LocaleData.Numeric);
        _digits = Get(region, LocaleData.Digits);
        _fields = Get(language, LocaleData.Fields).Split('|');
        _date = patterns[1];
        AbbreviatedDatePattern = patterns[3];
        _twelveHour = patterns[4];
        _twentyFourHour = patterns[5];
        _narrow = names[7].Split('~');
        string[] months = Months(names[0]);
        string[] abbreviations = Months(names[1]);
        var format = new DateTimeFormatInfo
        {
            MonthNames = months,
            AbbreviatedMonthNames = abbreviations,
            MonthGenitiveNames = names[2].Length == 0 ? months : Months(names[2]),
            AbbreviatedMonthGenitiveNames = names[3].Length == 0 ? abbreviations : Months(names[3]),
            DayNames = names[4].Split('~'),
            AbbreviatedDayNames = names[5].Split('~'),
            ShortestDayNames = names[6].Split('~'),
            AMDesignator = names[8],
            PMDesignator = names[9],
            FirstDayOfWeek = (DayOfWeek)LocaleData.FirstDay(territory),
            LongDatePattern = patterns[0],
            YearMonthPattern = patterns[2],
            ShortDatePattern = numeric,
            ShortTimePattern = TimePattern(clock ?? Default24HourClock),
        };
        Format = DateTimeFormatInfo.ReadOnly(format);
    }

    /// <summary>Read-only Gregorian format data for use with DateOnly and TimeOnly.</summary>
    public DateTimeFormatInfo Format { get; }

    /// <summary>A short, written date with the year, abbreviated month and day.</summary>
    public string AbbreviatedDatePattern { get; }

    /// <summary>Whether this region normally uses a 24-hour clock, before user overrides.</summary>
    internal bool Default24HourClock { get; }

    /// <summary>The word for a year, as a field that has none yet is labelled.</summary>
    public string YearName => _fields[0];

    /// <summary>The word for a month.</summary>
    public string MonthName => _fields[1];

    /// <summary>The word for a day.</summary>
    public string DayName => _fields[2];

    /// <summary>The word for an hour.</summary>
    public string HourName => _fields[3];

    /// <summary>The word for a minute.</summary>
    public string MinuteName => _fields[4];

    /// <summary>The words for the part of the day a 12-hour clock says, AM or PM.</summary>
    public string DayPeriodName => _fields[5];

    /// <summary>The narrow calendar heading for a weekday.</summary>
    public string NarrowDayName(DayOfWeek day) => _narrow[(int)day];

    /// <summary>Writes a date with its month name, optionally including the weekday.</summary>
    public string LongDate(DateOnly date, bool weekday = false) =>
        LocalizeDigits(date.ToString(weekday ? Format.LongDatePattern : _date, Format));

    /// <summary>Writes a numeric Gregorian date in the region's order and digits.</summary>
    public string ShortDate(DateOnly date) => LocalizeDigits(date.ToString(Format.ShortDatePattern, Format));

    /// <summary>
    /// Replaces ASCII digits in a formatted date, time or calendar label with the region's digits.
    /// The .NET formatters write ASCII digits even with a custom <see cref="DateTimeFormatInfo"/>.
    /// </summary>
    public string LocalizeDigits(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_digits == "0123456789" || !text.AsSpan().ContainsAnyInRange('0', '9'))
            return text;

        // Each decimal digit in a numbering system occupies the same number of UTF-16 code units.
        int width = _digits.Length / 10;
        int length = text.Length;
        if (width > 1)
        {
            foreach (char c in text)
            {
                if (char.IsAsciiDigit(c))
                    length++;
            }
        }
        return string.Create(length, new DigitSubstitution(text, _digits, width), static (destination, state) =>
        {
            int pos = 0;
            foreach (char c in state.Text)
            {
                if (char.IsAsciiDigit(c))
                {
                    state.Digits.AsSpan((c - '0') * state.Width, state.Width).CopyTo(destination[pos..]);
                    pos += state.Width;
                }
                else
                    destination[pos++] = c;
            }
        });
    }

    /// <summary>The hours and minutes pattern for a choice of clock, including the position of the day period.</summary>
    public string TimePattern(bool use24HourClock) => use24HourClock ? _twentyFourHour : _twelveHour;

    private readonly struct DigitSubstitution(string text, string digits, int width)
    {
        public readonly string Text = text;
        public readonly string Digits = digits;
        public readonly int Width = width;
    }

    private static string[] Months(string data)
    {
        string[] names = data.Split('~');
        Array.Resize(ref names, 13);
        names[12] = ""; // DateTimeFormatInfo reserves the last slot for calendars with a thirteenth month.
        return names;
    }

    internal static string Get(string tag, Func<string, string?> read)
    {
        while (true)
        {
            if (read(tag) is { } found)
                return found;
            if (LocaleData.ScriptParent(tag) is { } script)
            {
                // CLDR stores regional Chinese forms under tags such as zh-Hant-HK.
                if (read(script + tag[tag.IndexOf('-')..]) is { } regional)
                    return regional;
                if (read(script) is { } alternate)
                    return alternate;
            }
            int dash = tag.LastIndexOf('-');
            if (dash < 0)
                return read("en")!;
            tag = tag[..dash];
        }
    }
}
