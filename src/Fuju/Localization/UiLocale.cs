using System.Globalization;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// Language and formatting preferences for a window or a subtree. Provide a choice with
/// <c>node.Provide(UiLocale.Key, choice)</c>. A signal lets the user change it while the window is open.
/// </summary>
/// <remarks>
/// Language selects translations and the words in a date. Region selects the numeric date order, separator
/// and default clock. Each choice left open follows the platform, independently for each window.
/// </remarks>
public sealed class UiLocale
{
    private readonly string[] _languages;
    private readonly string[] _candidates;
    private readonly string? _region;
    private readonly bool? _clock;
    private readonly string? _shortDate;
    private readonly bool _resolved;
    private UiLocale? _automatic;
    private volatile Resolution? _lastResolution;
    private UiDateFormats? _formats;
    private NumberFormatInfo? _numbers;
    private ControlStrings? _controls;

    internal ControlStrings Controls => _controls ??= new ControlStrings(this);

    /// <summary>Follows the user's language preferences, region and choice of clock.</summary>
    public static UiLocale System { get; } = new([], null, null, null, false);

    /// <summary>The key to provide for a subtree. Read <see cref="Current"/> for the resolved choice.</summary>
    public static ContextKey<UiLocale> Key { get; } = new(System)
    {
        OnProvide = static node => Binding<UiLocale>.Start(node, static () => Current,
            static (target, locale) => ((Node)target).ApplyLocale(locale)),
    };

    /// <summary>Chooses an interface language, optionally also the locale for numeric dates and the hour cycle.</summary>
    /// <param name="language">A language tag, for example <c>zh-Hans</c>.</param>
    /// <param name="region">A formatting locale such as <c>en-GB</c>. Omit to follow the user's region.</param>
    /// <param name="use24HourClock">True for 24 hours, false for 12, null to follow the user.</param>
    public UiLocale(string language, string? region = null, bool? use24HourClock = null)
        : this([Tag(language)], TextLanguage.Normalize(region), use24HourClock, null, false)
    {
    }

    private UiLocale(string[] languages, string? region, bool? clock, string? shortDate, bool resolved)
    {
        _languages = languages;
        _region = region;
        _clock = clock;
        _shortDate = shortDate;
        _resolved = resolved;
        _candidates = Candidates(languages);
        IsRightToLeft = LocaleData.IsRightToLeft(Language);
    }

    /// <summary>
    /// Captures the preferences reported by a platform, in order. The first language supplies the region
    /// when the platform cannot report one separately. The optional short date is a Gregorian numeric pattern
    /// in .NET custom date format notation.
    /// </summary>
    public static UiLocale FromPreferences(string[] languages, string? region = null, bool? use24HourClock = null,
        string? shortDatePattern = null)
    {
        ArgumentNullException.ThrowIfNull(languages);
        List<string> tags = [];
        foreach (string raw in languages)
        {
            if (PlatformTag(raw) is { } tag && !tags.Contains(tag))
                tags.Add(tag);
        }
        string? format = PlatformTag(region);
        if (tags.Count == 0)
            tags.Add(format ?? "en-US");
        return new UiLocale(tags.ToArray(), format ?? tags[0], use24HourClock, NumericPattern(shortDatePattern), false);
    }

    // POSIX adds an encoding and Apple may append calendar keywords. Unicode extensions such as -u-ca-buddhist
    // do not select a different calendar for DateOnly. Ignore malformed preferences from outside the application.
    private static string? PlatformTag(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        int end = raw.AsSpan().IndexOfAny('.', '@');
        if (end >= 0)
            raw = raw[..end];
        if (raw is "C" or "POSIX")
            return "en-US";
        end = raw.IndexOf("-u-", StringComparison.OrdinalIgnoreCase);
        if (end >= 0)
            raw = raw[..end];
        if (raw.Length is < 2 or > 35 || raw[^1] is '-' or '_')
            return null;
        int length = 0;
        bool primary = true;
        foreach (char c in raw)
        {
            if (c is '-' or '_')
            {
                if (length == 0 || (primary && length == 1))
                    return null;
                length = 0;
                primary = false;
            }
            else if (!(char.IsAsciiLetter(c) || (!primary && char.IsAsciiDigit(c))) || ++length > 8)
                return null;
        }
        return TextLanguage.Normalize(raw) switch
        {
            "iw" => "he",
            "in" => "id",
            "ji" => "yi",
            var tag => tag,
        };
    }

    private static string? NumericPattern(string? pattern)
    {
        if (pattern is not { Length: > 0 and <= 64 })
            return null;
        int day = 0, month = 0, year = 0;
        foreach (char c in pattern)
        {
            switch (c)
            {
                case 'd': day++; break;
                case 'M': month++; break;
                case 'y': year++; break;
                case '.' or '/' or '-' or ' ' or '\u200e' or '\u200f' or '年' or '月' or '日': break;
                default: return null;
            }
        }
        return day is 1 or 2 && month is 1 or 2 && year is 2 or 4 ? pattern : null;
    }

    /// <summary>Changes only the requested language. Null restores the platform's language list.</summary>
    public UiLocale WithLanguage(string? language) =>
        new(language is null ? [] : [Tag(language)], _region, _clock, _shortDate, false);

    /// <summary>Changes the formatting locale. Null restores the platform's region and numeric date pattern.</summary>
    public UiLocale WithRegion(string? region) =>
        new(_languages, TextLanguage.Normalize(region), _clock, null, false);

    /// <summary>Changes only the clock. Null restores the user's choice.</summary>
    public UiLocale With24HourClock(bool? use24HourClock) =>
        new(_languages, _region, use24HourClock, _shortDate, false);

    /// <summary>The effective interface language tag.</summary>
    public string Language => _languages.Length == 0 ? "en-US" : _languages[0];

    /// <summary>The locale whose numeric formats are used.</summary>
    public string Region => _region ?? Language;

    /// <summary>Whether to show a 24-hour clock.</summary>
    public bool Use24HourClock => _clock ?? Dates.Default24HourClock;

    /// <summary>The Gregorian date and time formats. These work in invariant-globalization builds too.</summary>
    public UiDateFormats Dates => _formats ??= new UiDateFormats(Language, Region, _shortDate, _clock);

    /// <summary>
    /// The region's decimal and group separators, read only, for use with <see cref="double.ToString(IFormatProvider)"/>
    /// and <see cref="double.TryParse(string, IFormatProvider, out double)"/>. These work in invariant-globalization builds
    /// too. Digits are written as ASCII; <see cref="UiDateFormats.LocalizeDigits"/> replaces them with the region's.
    /// </summary>
    public NumberFormatInfo Numbers => _numbers ??= CreateNumbers(Region);

    private static NumberFormatInfo CreateNumbers(string region)
    {
        // Two strings: the decimal separator, then the group separator.
        string[] separators = UiDateFormats.Get(region, LocaleData.Separators).Split('|');
        var numbers = new NumberFormatInfo
        {
            NumberDecimalSeparator = separators[0],
            NumberGroupSeparator = separators[1],
            CurrencyDecimalSeparator = separators[0],
            CurrencyGroupSeparator = separators[1],
            PercentDecimalSeparator = separators[0],
            PercentGroupSeparator = separators[1],
        };
        return NumberFormatInfo.ReadOnly(numbers);
    }

    /// <summary>Whether the language's script runs from right to left.</summary>
    public bool IsRightToLeft { get; }

    /// <summary>
    /// The layout direction a resolved choice sets, or <see langword="null"/> where it sets none: the language is the
    /// user's, and the application neither chose it nor has a string table that says it is translated into it. An
    /// interface that stays in its own language is not mirrored for the user's, as WinUI's FlowDirection "is not set
    /// automatically based on the user's selected display language" and Android's supportsRtl is off until declared.
    /// </summary>
    internal LayoutDirection? Direction { get; private init; }

    /// <summary>
    /// The resolved choice where this code runs, tracked in a binding or semantic description. Capture it on
    /// the UI thread to format a message later. In a synchronous event use <see cref="At"/> with its node.
    /// </summary>
    public static UiLocale Current
    {
        get
        {
            if (Computation.Current?.TargetNode is { } node)
            {
                if (node.IsMounted)
                    return At(node);
                // A binding can run before a parent has even been constructed. Read its scope for now and
                // resolve from the target when the tree connects, before the first layout.
                node.TrackMount();
            }
            Scope? scope = Scope.Current;
            UiLocale choice = scope is null ? System : Key.Get();
            return choice.Resolve((scope?.Host ?? WindowHost.Current)?.LocalePreferences ?? System);
        }
    }

    /// <summary>The resolved choice at a mounted node, including a popup's declaring subtree.</summary>
    public static UiLocale At(Node node)
    {
        UiLocale choice = Key.Get(node);
        return choice.Resolve(node.Host?.LocalePreferences ?? System);
    }

    /// <summary>
    /// Selects the first supported translation in the user's order of preference, trying the more specific
    /// tags first for each preference. Returns <paramref name="fallback"/> if none matches.
    /// </summary>
    public string MatchLanguage(string[] supported, string fallback)
    {
        ArgumentNullException.ThrowIfNull(supported);
        foreach (string candidate in _candidates)
        {
            foreach (string language in supported)
            {
                if (string.Equals(candidate, language, StringComparison.OrdinalIgnoreCase))
                    return language;
            }
        }
        return fallback;
    }

    /// <summary>The CLDR cardinal plural category of an integer in a translation's language.</summary>
    public static string PluralCategory(string language, int count)
    {
        ArgumentNullException.ThrowIfNull(language);
        string tag = language is "pt-PT" or "kok-Latn" ? language : LocaleData.Primary(language);
        return LocaleData.Cardinal(tag, Math.Abs((long)count));
    }

    internal bool SamePreferences(UiLocale other)
    {
        if (_region != other._region || _clock != other._clock || _shortDate != other._shortDate ||
            _languages.Length != other._languages.Length)
            return false;
        for (int i = 0; i < _languages.Length; i++)
        {
            if (_languages[i] != other._languages[i])
                return false;
        }
        return true;
    }

    // The cache belongs to the preference snapshot, not to the process. A shared choice can be resolved on
    // two displays with different defaults. Resolved instances contain no mutable window or signal reference.
    internal UiLocale Resolve(UiLocale preferences)
    {
        if (_resolved)
            return this;
        if (ReferenceEquals(this, System))
            return preferences._automatic ??= Combine(preferences);
        Resolution? cached = _lastResolution;
        if (cached is not null && ReferenceEquals(preferences, cached.Preferences))
            return cached.Value;
        UiLocale value = Combine(preferences);
        _lastResolution = new Resolution(preferences, value);
        return value;
    }

    // Publish both together. Two independent UI threads may be using the same application choice.
    private sealed class Resolution(UiLocale preferences, UiLocale value)
    {
        internal readonly UiLocale Preferences = preferences;
        internal readonly UiLocale Value = value;
    }

    private UiLocale Combine(UiLocale preferences)
    {
        UiLocale requested = _languages.Length == 0 ? preferences : this;
        string[] languages = requested._languages;
        if (Generation.ApplicationLanguages.Supported is { } supported)
            languages = [requested.MatchLanguage(supported, supported[0])];
        if (languages.Length == 0)
            languages = ["en-US"];

        return new UiLocale(languages, _region ?? preferences.Region, _clock ?? preferences._clock,
            _region is null ? preferences._shortDate : _shortDate, true)
        {
            Direction = _languages.Length == 0 && Generation.ApplicationLanguages.Supported is null ? null
                : LocaleData.IsRightToLeft(languages[0]) ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight,
        };
    }

    private static string Tag(string language) =>
        TextLanguage.Normalize(language) ?? throw new ArgumentException("A language tag is required.", nameof(language));

    private static string[] Candidates(string[] languages)
    {
        List<string> result = [];
        foreach (string language in languages)
        {
            string tag = language;
            while (true)
            {
                if (!result.Contains(tag))
                    result.Add(tag);
                int dash = tag.LastIndexOf('-');
                if (dash < 0)
                {
                    if (tag == language && LocaleData.Script(tag) is { } script && !result.Contains(script))
                        result.Add(script);
                    break;
                }
                if (LocaleData.ScriptParent(tag) is { } parent && !result.Contains(parent))
                    result.Add(parent);
                tag = tag[..dash];
            }
        }
        return result.ToArray();
    }
}
