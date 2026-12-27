using Fuju.Linux.Interop;

namespace Fuju.Linux.Typography.Interop;

/// <summary>
/// fontconfig (<c>libfontconfig.so.1</c>), opened at run time like the window-system libraries: it is the system's
/// interface to its installed fonts, configured by the distribution and the user, and every desktop has it. Only the
/// functions the text system needs; all of them exist since fontconfig 2.12.
/// </summary>
internal static unsafe class Fontconfig
{
    public const string Library = "libfontconfig.so.1";

    public const int FcMatchPattern = 0;
    public const int FcResultMatch = 0;
    public const int FcSlantRoman = 0;
    public const int FcSlantItalic = 100;
    public const int FcSlantOblique = 110;

    // Property names, NUL-terminated.
    public static ReadOnlySpan<byte> Family => "family\0"u8;
    public static ReadOnlySpan<byte> Weight => "weight\0"u8;
    public static ReadOnlySpan<byte> Slant => "slant\0"u8;
    public static ReadOnlySpan<byte> Style => "style\0"u8;
    public static ReadOnlySpan<byte> File => "file\0"u8;
    public static ReadOnlySpan<byte> Index => "index\0"u8;
    public static ReadOnlySpan<byte> CharSet => "charset\0"u8;
    public static ReadOnlySpan<byte> Lang => "lang\0"u8;
    public static ReadOnlySpan<byte> Color => "color\0"u8;
    public static ReadOnlySpan<byte> Scalable => "scalable\0"u8;
    public static ReadOnlySpan<byte> Embolden => "embolden\0"u8;
    public static ReadOnlySpan<byte> Matrix => "matrix\0"u8;

    public static readonly delegate* unmanaged<nint> InitLoadConfigAndFonts;
    public static readonly delegate* unmanaged<nint, void> ConfigDestroy;
    public static readonly delegate* unmanaged<nint> PatternCreate;
    public static readonly delegate* unmanaged<nint, void> PatternDestroy;
    public static readonly delegate* unmanaged<nint, byte*, byte*, int> PatternAddString;
    public static readonly delegate* unmanaged<nint, byte*, int, int> PatternAddInteger;
    public static readonly delegate* unmanaged<nint, byte*, double, int> PatternAddDouble;
    public static readonly delegate* unmanaged<nint, byte*, int, int> PatternAddBool;
    public static readonly delegate* unmanaged<nint, byte*, int, byte**, int> PatternGetString;
    public static readonly delegate* unmanaged<nint, byte*, int, int*, int> PatternGetInteger;
    public static readonly delegate* unmanaged<nint, byte*, int, double*, int> PatternGetDouble;
    public static readonly delegate* unmanaged<nint, byte*, int, int*, int> PatternGetBool;
    public static readonly delegate* unmanaged<nint, byte*, int, nint*, int> PatternGetCharSet;
    public static readonly delegate* unmanaged<nint, byte*, int, double**, int> PatternGetMatrix;
    public static readonly delegate* unmanaged<nint, nint, int, int> ConfigSubstitute;
    public static readonly delegate* unmanaged<nint, void> DefaultSubstitute;
    public static readonly delegate* unmanaged<nint, nint, int*, nint> FontMatch;
    public static readonly delegate* unmanaged<nint, nint, int, nint*, int*, FcFontSet*> FontSort;
    public static readonly delegate* unmanaged<FcFontSet*, void> FontSetDestroy;
    public static readonly delegate* unmanaged<nint, uint, int> CharSetHasChar;
    public static readonly delegate* unmanaged<double, double> WeightFromOpenTypeDouble;
    public static readonly delegate* unmanaged<double, double> WeightToOpenTypeDouble;

    private static readonly string? s_error;

    /// <summary>Loads the library once; returns why it could not be, or null.</summary>
    public static string? Load() => s_error;

    // Type initialization publishes all function pointers and the first lookup error together.
    static Fontconfig()
    {
        var lib = SharedLibrary.Open(Library);
        InitLoadConfigAndFonts = (delegate* unmanaged<nint>)lib.Symbol("FcInitLoadConfigAndFonts\0"u8);
        ConfigDestroy = (delegate* unmanaged<nint, void>)lib.Symbol("FcConfigDestroy\0"u8);
        PatternCreate = (delegate* unmanaged<nint>)lib.Symbol("FcPatternCreate\0"u8);
        PatternDestroy = (delegate* unmanaged<nint, void>)lib.Symbol("FcPatternDestroy\0"u8);
        PatternAddString = (delegate* unmanaged<nint, byte*, byte*, int>)lib.Symbol("FcPatternAddString\0"u8);
        PatternAddInteger = (delegate* unmanaged<nint, byte*, int, int>)lib.Symbol("FcPatternAddInteger\0"u8);
        PatternAddDouble = (delegate* unmanaged<nint, byte*, double, int>)lib.Symbol("FcPatternAddDouble\0"u8);
        PatternAddBool = (delegate* unmanaged<nint, byte*, int, int>)lib.Symbol("FcPatternAddBool\0"u8);
        PatternGetString = (delegate* unmanaged<nint, byte*, int, byte**, int>)lib.Symbol("FcPatternGetString\0"u8);
        PatternGetInteger = (delegate* unmanaged<nint, byte*, int, int*, int>)lib.Symbol("FcPatternGetInteger\0"u8);
        PatternGetDouble = (delegate* unmanaged<nint, byte*, int, double*, int>)lib.Symbol("FcPatternGetDouble\0"u8);
        PatternGetBool = (delegate* unmanaged<nint, byte*, int, int*, int>)lib.Symbol("FcPatternGetBool\0"u8);
        PatternGetCharSet = (delegate* unmanaged<nint, byte*, int, nint*, int>)lib.Symbol("FcPatternGetCharSet\0"u8);
        PatternGetMatrix = (delegate* unmanaged<nint, byte*, int, double**, int>)lib.Symbol("FcPatternGetMatrix\0"u8);
        ConfigSubstitute = (delegate* unmanaged<nint, nint, int, int>)lib.Symbol("FcConfigSubstitute\0"u8);
        DefaultSubstitute = (delegate* unmanaged<nint, void>)lib.Symbol("FcDefaultSubstitute\0"u8);
        FontMatch = (delegate* unmanaged<nint, nint, int*, nint>)lib.Symbol("FcFontMatch\0"u8);
        FontSort = (delegate* unmanaged<nint, nint, int, nint*, int*, FcFontSet*>)lib.Symbol("FcFontSort\0"u8);
        FontSetDestroy = (delegate* unmanaged<FcFontSet*, void>)lib.Symbol("FcFontSetDestroy\0"u8);
        CharSetHasChar = (delegate* unmanaged<nint, uint, int>)lib.Symbol("FcCharSetHasChar\0"u8);
        WeightFromOpenTypeDouble = (delegate* unmanaged<double, double>)lib.Symbol("FcWeightFromOpenTypeDouble\0"u8);
        WeightToOpenTypeDouble = (delegate* unmanaged<double, double>)lib.Symbol("FcWeightToOpenTypeDouble\0"u8);
        s_error = lib.Error;
    }
}

/// <summary><c>FcFontSet</c>.</summary>
internal unsafe struct FcFontSet
{
    public int Count;
    public int Capacity;
    public nint* Fonts;
}
