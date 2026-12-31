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
    private readonly string _twelveHourSeconds;
    private readonly string _twentyFourHourSeconds;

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
        // The last four are empty where they follow from the patterns before them.
        string monthDay = patterns[6];
        AbbreviatedMonthDayPattern = patterns[7].Length > 0 ? patterns[7] : Abbreviate(monthDay);
        AbbreviatedYearMonthPattern = patterns[8].Length > 0 ? patterns[8] : Abbreviate(patterns[2]);
        _twelveHourSeconds = patterns[9].Length > 0 ? patterns[9] : WithSeconds(_twelveHour);
        _twentyFourHourSeconds = patterns[10].Length > 0 ? patterns[10] : WithSeconds(_twentyFourHour);
        bool full = clock ?? Default24HourClock;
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
            MonthDayPattern = monthDay,
            ShortTimePattern = TimePattern(full),
            LongTimePattern = full ? _twentyFourHourSeconds : _twelveHourSeconds,
        };
        Format = DateTimeFormatInfo.ReadOnly(format);
    }

    /// <summary>
    /// Read-only Gregorian format data for use with DateOnly, TimeOnly and DateTime. Every standard format that depends on
    /// a culture is the locale's: dates (<c>d</c>, <c>D</c>), a month and day (<c>M</c>), a year and month (<c>Y</c>),
    /// times without and with seconds (<c>t</c>, <c>T</c>), on the 12 or 24-hour clock in use, and both together
    /// (<c>f</c>, <c>F</c>, <c>g</c>, <c>G</c>). Digits are written as ASCII (<see cref="LocalizeDigits"/>).
    /// </summary>
    public DateTimeFormatInfo Format { get; }

    /// <summary>A short, written date with the year, abbreviated month and day.</summary>
    public string AbbreviatedDatePattern { get; }

    /// <summary>A day of a year that is known from around it: the abbreviated month and the day, as on a chart's axis.</summary>
    public string AbbreviatedMonthDayPattern { get; }

    /// <summary>A month with its year, the month abbreviated.</summary>
    public string AbbreviatedYearMonthPattern { get; }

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

    private static string Abbreviate(string pattern) => pattern.Replace("MMMM", "MMM", StringComparison.Ordinal);

    // Seconds follow the minutes after what separates those from the hours.
    private static string WithSeconds(string time)
    {
        int minutes = time.IndexOf("mm", StringComparison.Ordinal);
        return time.Insert(minutes + 2, $"{time[minutes - 1]}ss");
    }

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
