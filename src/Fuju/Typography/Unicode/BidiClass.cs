namespace Fuju.Typography.Unicode;

/// <summary>A value of the Unicode Bidi_Class property (UAX #9, table 4).</summary>
public enum BidiClass : byte
{
    /// <summary>L: strong left-to-right.</summary>
    LeftToRight = 0,

    /// <summary>R: strong right-to-left.</summary>
    RightToLeft = 1,

    /// <summary>AL: strong right-to-left, Arabic letter.</summary>
    ArabicLetter = 2,

    /// <summary>EN: European number.</summary>
    EuropeanNumber = 3,

    /// <summary>ES: European separator (plus and minus signs).</summary>
    EuropeanSeparator = 4,

    /// <summary>ET: European terminator (currency and percent signs).</summary>
    EuropeanTerminator = 5,

    /// <summary>AN: Arabic number.</summary>
    ArabicNumber = 6,

    /// <summary>CS: common number separator.</summary>
    CommonSeparator = 7,

    /// <summary>NSM: nonspacing mark.</summary>
    NonspacingMark = 8,

    /// <summary>BN: boundary neutral (default ignorables, controls).</summary>
    BoundaryNeutral = 9,

    /// <summary>B: paragraph separator.</summary>
    ParagraphSeparator = 10,

    /// <summary>S: segment separator (tab).</summary>
    SegmentSeparator = 11,

    /// <summary>WS: white space.</summary>
    WhiteSpace = 12,

    /// <summary>ON: other neutral.</summary>
    OtherNeutral = 13,

    /// <summary>LRE: left-to-right embedding, U+202A.</summary>
    LeftToRightEmbedding = 14,

    /// <summary>LRO: left-to-right override, U+202D.</summary>
    LeftToRightOverride = 15,

    /// <summary>RLE: right-to-left embedding, U+202B.</summary>
    RightToLeftEmbedding = 16,

    /// <summary>RLO: right-to-left override, U+202E.</summary>
    RightToLeftOverride = 17,

    /// <summary>PDF: pop directional format, U+202C.</summary>
    PopDirectionalFormat = 18,

    /// <summary>LRI: left-to-right isolate, U+2066.</summary>
    LeftToRightIsolate = 19,

    /// <summary>RLI: right-to-left isolate, U+2067.</summary>
    RightToLeftIsolate = 20,

    /// <summary>FSI: first strong isolate, U+2068.</summary>
    FirstStrongIsolate = 21,

    /// <summary>PDI: pop directional isolate, U+2069.</summary>
    PopDirectionalIsolate = 22,
}

/// <summary>The Bidi_Paired_Bracket_Type property.</summary>
public enum BidiPairedBracketType : byte
{
    /// <summary>Not a paired bracket.</summary>
    None = 0,

    /// <summary>An opening paired bracket.</summary>
    Open = 1,

    /// <summary>A closing paired bracket.</summary>
    Close = 2,
}
