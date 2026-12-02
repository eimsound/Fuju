namespace Fuju.Typography.Unicode;

/// <summary>A value of the Line_Break property (UAX #14), before the resolution of rule LB1.</summary>
/// <remarks>The order matches the generator (tools/unicode/GenerateUnicodeData.cs); do not reorder.</remarks>
internal enum LineBreakClass : byte
{
    /// <summary>BK: mandatory break.</summary>
    MandatoryBreak,

    /// <summary>CR: carriage return.</summary>
    CarriageReturn,

    /// <summary>LF: line feed.</summary>
    LineFeed,

    /// <summary>CM: combining mark.</summary>
    CombiningMark,

    /// <summary>NL: next line.</summary>
    NextLine,

    /// <summary>SG: surrogate.</summary>
    Surrogate,

    /// <summary>WJ: word joiner.</summary>
    WordJoiner,

    /// <summary>ZW: zero width space.</summary>
    ZeroWidthSpace,

    /// <summary>GL: non-breaking glue.</summary>
    Glue,

    /// <summary>SP: space.</summary>
    Space,

    /// <summary>ZWJ: zero width joiner.</summary>
    ZeroWidthJoiner,

    /// <summary>B2: break opportunity before and after.</summary>
    BreakBoth,

    /// <summary>BA: break after.</summary>
    BreakAfter,

    /// <summary>BB: break before.</summary>
    BreakBefore,

    /// <summary>HY: hyphen.</summary>
    Hyphen,

    /// <summary>HH: unambiguous hyphen.</summary>
    UnambiguousHyphen,

    /// <summary>CB: contingent break opportunity.</summary>
    ContingentBreak,

    /// <summary>CL: close punctuation.</summary>
    ClosePunctuation,

    /// <summary>CP: close parenthesis.</summary>
    CloseParenthesis,

    /// <summary>EX: exclamation or interrogation.</summary>
    Exclamation,

    /// <summary>IN: inseparable.</summary>
    Inseparable,

    /// <summary>NS: nonstarter.</summary>
    Nonstarter,

    /// <summary>OP: open punctuation.</summary>
    OpenPunctuation,

    /// <summary>QU: quotation.</summary>
    Quotation,

    /// <summary>IS: infix numeric separator.</summary>
    InfixSeparator,

    /// <summary>NU: numeric.</summary>
    Numeric,

    /// <summary>PO: postfix numeric.</summary>
    PostfixNumeric,

    /// <summary>PR: prefix numeric.</summary>
    PrefixNumeric,

    /// <summary>SY: symbols allowing a break after.</summary>
    BreakSymbols,

    /// <summary>AI: ambiguous (alphabetic or ideographic).</summary>
    Ambiguous,

    /// <summary>AL: alphabetic.</summary>
    Alphabetic,

    /// <summary>CJ: conditional Japanese starter.</summary>
    ConditionalJapaneseStarter,

    /// <summary>EB: emoji base.</summary>
    EmojiBase,

    /// <summary>EM: emoji modifier.</summary>
    EmojiModifier,

    /// <summary>H2: Hangul LV syllable.</summary>
    HangulLvSyllable,

    /// <summary>H3: Hangul LVT syllable.</summary>
    HangulLvtSyllable,

    /// <summary>HL: Hebrew letter.</summary>
    HebrewLetter,

    /// <summary>ID: ideographic.</summary>
    Ideographic,

    /// <summary>JL: Hangul L jamo.</summary>
    HangulLJamo,

    /// <summary>JV: Hangul V jamo.</summary>
    HangulVJamo,

    /// <summary>JT: Hangul T jamo.</summary>
    HangulTJamo,

    /// <summary>RI: regional indicator.</summary>
    RegionalIndicator,

    /// <summary>SA: complex context dependent (South East Asian).</summary>
    ComplexContext,

    /// <summary>XX: unknown.</summary>
    Unknown,

    /// <summary>AK: aksara.</summary>
    Aksara,

    /// <summary>AP: aksara pre-base.</summary>
    AksaraPrebase,

    /// <summary>AS: aksara start.</summary>
    AksaraStart,

    /// <summary>VF: virama final.</summary>
    ViramaFinal,

    /// <summary>VI: virama.</summary>
    Virama,
}

/// <summary>The values <see cref="LineBreakTable"/> stores beyond <see cref="LineBreakClass"/>, and its flag bits.</summary>
internal static class LineBreakTableValues
{
    /// <summary>SA with General_Category Mn or Mc (rule LB1 resolves it to CM).</summary>
    internal const int ComplexContextMark = 49;

    /// <summary>QU with General_Category Pi.</summary>
    internal const int QuotationInitial = 50;

    /// <summary>QU with General_Category Pf.</summary>
    internal const int QuotationFinal = 51;

    /// <summary>Mask of the class in a table value.</summary>
    internal const int ClassMask = 0x3F;

    /// <summary>East_Asian_Width is F, W or H.</summary>
    internal const int EastAsianFlag = 0x40;

    /// <summary>Extended_Pictographic and General_Category Cn.</summary>
    internal const int UnassignedPictographicFlag = 0x80;
}

/// <summary>A value of the Grapheme_Cluster_Break property (UAX #29).</summary>
/// <remarks>The order matches the generator; do not reorder.</remarks>
internal enum GraphemeClusterBreak : byte
{
    /// <summary>Any other code point.</summary>
    Other,

    /// <summary>Carriage return.</summary>
    CR,

    /// <summary>Line feed.</summary>
    LF,

    /// <summary>Control.</summary>
    Control,

    /// <summary>Extend.</summary>
    Extend,

    /// <summary>Zero width joiner.</summary>
    ZWJ,

    /// <summary>Regional indicator.</summary>
    RegionalIndicator,

    /// <summary>Prepend.</summary>
    Prepend,

    /// <summary>Spacing mark.</summary>
    SpacingMark,

    /// <summary>Hangul L.</summary>
    L,

    /// <summary>Hangul V.</summary>
    V,

    /// <summary>Hangul T.</summary>
    T,

    /// <summary>Hangul LV.</summary>
    LV,

    /// <summary>Hangul LVT.</summary>
    LVT,
}

/// <summary>A value of the Indic_Conjunct_Break property (UAX #44, used by rule GB9c).</summary>
/// <remarks>The order matches the generator; do not reorder.</remarks>
internal enum IndicConjunctBreak : byte
{
    /// <summary>None.</summary>
    None,

    /// <summary>Linker.</summary>
    Linker,

    /// <summary>Consonant.</summary>
    Consonant,

    /// <summary>Extend.</summary>
    Extend,
}

/// <summary>A value of the East_Asian_Width property (UAX #11).</summary>
/// <remarks>The order matches the generator; do not reorder.</remarks>
internal enum EastAsianWidth : byte
{
    /// <summary>N: neutral.</summary>
    Neutral,

    /// <summary>A: ambiguous.</summary>
    Ambiguous,

    /// <summary>H: halfwidth.</summary>
    Halfwidth,

    /// <summary>W: wide.</summary>
    Wide,

    /// <summary>F: fullwidth.</summary>
    Fullwidth,

    /// <summary>Na: narrow.</summary>
    Narrow,
}
