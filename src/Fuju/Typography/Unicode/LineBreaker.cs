using System.Runtime.CompilerServices;

namespace Fuju.Typography.Unicode;

/// <summary>What the line breaking algorithm allows at a position; <see cref="LineBreaker"/> writes these values as bytes.</summary>
internal enum LineBreakOpportunity : byte
{
    /// <summary>No break is allowed.</summary>
    None = 0,

    /// <summary>A line may break here.</summary>
    Allowed = 1,

    /// <summary>A line must break here (after a hard line break, and at the end of the text).</summary>
    Mandatory = 2,
}

/// <summary>Line break opportunities (UAX #14) with the default rules.</summary>
/// <remarks>
/// <para>
/// Implements rules LB1 to LB31 of Unicode <see cref="UnicodeProperties.Version"/> without tailoring, verified
/// against <c>LineBreakTest.txt</c>. Rule LB1 resolves classes with the defaults the annex gives: AI, SG and XX
/// become AL; CJ becomes NS (strict Japanese line breaking); SA becomes CM for marks (General_Category Mn or Mc)
/// and AL otherwise.
/// </para>
/// <para>
/// No dictionary is used for Thai, Lao, Khmer, Myanmar and the other scripts of class SA. Under the default
/// resolution their letters are AL, so a run of them is one unbreakable word that breaks only at spaces,
/// punctuation and other opportunities around it. A layout engine has to fall back to breaking at grapheme
/// cluster boundaries (emergency breaking) when such a run is wider than the line.
/// </para>
/// <para>The algorithm is one forward pass with constant state; it reads at most two characters ahead and does not allocate.</para>
/// <para>
/// Results are bytes holding <see cref="LineBreakOpportunity"/> values, not a span of the enumeration: under Native
/// AOT an array of an enumeration type, or a span of one over stack memory, makes the compiler keep the base
/// library's enumeration formatting. Keep the buffer as a <c>byte[]</c> and cast each entry.
/// </para>
/// </remarks>
internal static class LineBreaker
{
    // Classes after rule LB1, as stored in LineBreakTable (LineBreakClass values plus the QU split).
    private const byte BK = (byte)LineBreakClass.MandatoryBreak, CR = (byte)LineBreakClass.CarriageReturn, LF = (byte)LineBreakClass.LineFeed;
    private const byte CM = (byte)LineBreakClass.CombiningMark, NL = (byte)LineBreakClass.NextLine, WJ = (byte)LineBreakClass.WordJoiner;
    private const byte ZW = (byte)LineBreakClass.ZeroWidthSpace, GL = (byte)LineBreakClass.Glue, SP = (byte)LineBreakClass.Space;
    private const byte ZWJ = (byte)LineBreakClass.ZeroWidthJoiner, B2 = (byte)LineBreakClass.BreakBoth, BA = (byte)LineBreakClass.BreakAfter;
    private const byte BB = (byte)LineBreakClass.BreakBefore, HY = (byte)LineBreakClass.Hyphen, HH = (byte)LineBreakClass.UnambiguousHyphen;
    private const byte CB = (byte)LineBreakClass.ContingentBreak, CL = (byte)LineBreakClass.ClosePunctuation, CP = (byte)LineBreakClass.CloseParenthesis;
    private const byte EX = (byte)LineBreakClass.Exclamation, IN = (byte)LineBreakClass.Inseparable, NS = (byte)LineBreakClass.Nonstarter;
    private const byte OP = (byte)LineBreakClass.OpenPunctuation, QU = (byte)LineBreakClass.Quotation, IS = (byte)LineBreakClass.InfixSeparator;
    private const byte NU = (byte)LineBreakClass.Numeric, PO = (byte)LineBreakClass.PostfixNumeric, PR = (byte)LineBreakClass.PrefixNumeric;
    private const byte SY = (byte)LineBreakClass.BreakSymbols, AL = (byte)LineBreakClass.Alphabetic, EB = (byte)LineBreakClass.EmojiBase;
    private const byte EM = (byte)LineBreakClass.EmojiModifier, H2 = (byte)LineBreakClass.HangulLvSyllable, H3 = (byte)LineBreakClass.HangulLvtSyllable;
    private const byte HL = (byte)LineBreakClass.HebrewLetter, ID = (byte)LineBreakClass.Ideographic, JL = (byte)LineBreakClass.HangulLJamo;
    private const byte JV = (byte)LineBreakClass.HangulVJamo, JT = (byte)LineBreakClass.HangulTJamo, RI = (byte)LineBreakClass.RegionalIndicator;
    private const byte AK = (byte)LineBreakClass.Aksara, AP = (byte)LineBreakClass.AksaraPrebase, AS = (byte)LineBreakClass.AksaraStart;
    private const byte VF = (byte)LineBreakClass.ViramaFinal, VI = (byte)LineBreakClass.Virama;
    private const byte QUPi = LineBreakTableValues.QuotationInitial, QUPf = LineBreakTableValues.QuotationFinal;

    /// <summary>A class value for the start and the end of the text.</summary>
    private const byte Edge = 0xFF;

    private const int DottedCircle = 0x25CC;

    /// <summary>
    /// Writes the break opportunity after each UTF-16 code unit: entry <c>i</c> says whether a line may break
    /// between code units <c>i</c> and <c>i + 1</c>. The last entry is always <see cref="LineBreakOpportunity.Mandatory"/>
    /// (rule LB3). The entry for the first half of a surrogate pair is <see cref="LineBreakOpportunity.None"/>.
    /// </summary>
    /// <param name="text">A paragraph, or any text; hard line breaks inside it give mandatory breaks.</param>
    /// <param name="opportunities">Receives one <see cref="LineBreakOpportunity"/> value per code unit; at least <c>text.Length</c> long.</param>
    internal static void GetOpportunities(ReadOnlySpan<char> text, Span<byte> opportunities)
    {
        if (opportunities.Length < text.Length)
        {
            throw new ArgumentException("The buffer must have an entry for every code unit of the text.", nameof(opportunities));
        }

        opportunities = opportunities[..text.Length];
        opportunities.Clear();
        if (text.IsEmpty)
        {
            return;
        }

        Unit a = ReadUnit(text, 0);
        Unit before = Unit.Outside;              // the unit before a (for LB15a, LB19a, LB20a, LB21a, LB28a)
        Unit lastNonSpace = a;                 // a, or the last unit before a run of spaces that ends with a
        bool quoteArmed = a.Class == QUPi;     // LB15a: lastNonSpace is an initial quotation in the right context
        int numeric = a.Class == NU ? 1 : 0;   // LB25: 1 after NU (SY|IS)*, 2 after NU (SY|IS)* (CL|CP)
        bool oddRegional = a.Class == RI;      // LB30a
        Unit b = a.End < text.Length ? ReadUnit(text, a.End) : Unit.Outside;
        while (b.Class != Edge)
        {
            Unit after = b.End < text.Length ? ReadUnit(text, b.End) : Unit.Outside;
            LineBreakOpportunity result = Decide(text, in before, in a, in b, in after, in lastNonSpace, quoteArmed, numeric, oddRegional);
            opportunities[a.End - 1] = (byte)result;

            // Move past b.
            if (b.Class != SP)
            {
                quoteArmed = b.Class == QUPi && IsQuoteContext(in a);
                lastNonSpace = b;
            }

            numeric = b.Class == NU ? 1
                : numeric == 1 && b.Class is SY or IS ? 1
                : numeric == 1 && b.Class is CL or CP ? 2
                : 0;
            oddRegional = b.Class == RI && !oddRegional;
            before = a;
            a = b;
            b = after;
        }

        opportunities[text.Length - 1] = (byte)LineBreakOpportunity.Mandatory;   // LB3
    }

    /// <summary>LB15a: the contexts in which an initial quotation mark opens.</summary>
    private static bool IsQuoteContext(in Unit u) =>
        u.Class is Edge or BK or CR or LF or NL or OP or QU or QUPi or QUPf or GL or SP or ZW;

    /// <summary>Rules LB4 to LB31 for the position between units <paramref name="a"/> and <paramref name="b"/>.</summary>
    private static LineBreakOpportunity Decide(
        ReadOnlySpan<char> text, in Unit before, in Unit a, in Unit b, in Unit after, in Unit lastNonSpace, bool quoteArmed, int numeric, bool oddRegional)
    {
        byte ca = a.Class, cb = b.Class;

        // LB4, LB5: hard line breaks.
        if (ca == BK)
        {
            return LineBreakOpportunity.Mandatory;
        }

        if (ca == CR)
        {
            return cb == LF ? LineBreakOpportunity.None : LineBreakOpportunity.Mandatory;
        }

        if (ca is LF or NL)
        {
            return LineBreakOpportunity.Mandatory;
        }

        // LB6, LB7.
        if (cb is BK or CR or LF or NL or SP or ZW)
        {
            return LineBreakOpportunity.None;
        }

        // LB8: ZW SP* ÷.
        if (lastNonSpace.Class == ZW)
        {
            return LineBreakOpportunity.Allowed;
        }

        // LB8a: ZWJ ×.
        if (a.EndsWithZwj)
        {
            return LineBreakOpportunity.None;
        }

        // LB11, LB12, LB12a.
        if (ca is WJ or GL || cb == WJ)
        {
            return LineBreakOpportunity.None;
        }

        if (cb == GL && ca is not (SP or HY or HH))
        {
            return LineBreakOpportunity.None;
        }

        // LB13.
        if (cb is CL or CP or EX or SY)
        {
            return LineBreakOpportunity.None;
        }

        // LB14: OP SP* ×.
        if (lastNonSpace.Class == OP)
        {
            return LineBreakOpportunity.None;
        }

        // LB15a: (sot | BK | CR | LF | NL | OP | QU | GL | SP | ZW) [Pi&QU] SP* ×.
        if (quoteArmed && lastNonSpace.Class == QUPi)
        {
            return LineBreakOpportunity.None;
        }

        // LB15b: × [Pf&QU] (SP | GL | WJ | CL | QU | CP | EX | IS | SY | BK | CR | LF | NL | ZW | eot).
        if (cb == QUPf && after.Class is SP or GL or WJ or CL or QU or QUPi or QUPf or CP or EX or IS or SY or BK or CR or LF or NL or ZW or Edge)
        {
            return LineBreakOpportunity.None;
        }

        // LB15c: SP ÷ IS NU.
        if (ca == SP && cb == IS && after.Class == NU)
        {
            return LineBreakOpportunity.Allowed;
        }

        // LB15d: × IS.
        if (cb == IS)
        {
            return LineBreakOpportunity.None;
        }

        // LB16: (CL | CP) SP* × NS.
        if (cb == NS && lastNonSpace.Class is CL or CP)
        {
            return LineBreakOpportunity.None;
        }

        // LB17: B2 SP* × B2.
        if (cb == B2 && lastNonSpace.Class == B2)
        {
            return LineBreakOpportunity.None;
        }

        // LB18: SP ÷.
        if (ca == SP)
        {
            return LineBreakOpportunity.Allowed;
        }

        bool aIsQuote = ca is QU or QUPi or QUPf, bIsQuote = cb is QU or QUPi or QUPf;

        // LB19: × [QU - Pi], [QU - Pf] ×.
        if ((bIsQuote && cb != QUPi) || (aIsQuote && ca != QUPf))
        {
            return LineBreakOpportunity.None;
        }

        // LB19a: unless surrounded by East Asian characters, do not break either side of a quotation mark.
        if (bIsQuote && (!a.EastAsian || after.Class == Edge || !after.EastAsian))
        {
            return LineBreakOpportunity.None;
        }

        if (aIsQuote && (!b.EastAsian || before.Class == Edge || !before.EastAsian))
        {
            return LineBreakOpportunity.None;
        }

        // LB20: ÷ CB, CB ÷.
        if (ca == CB || cb == CB)
        {
            return LineBreakOpportunity.Allowed;
        }

        // LB20a: (sot | BK | CR | LF | NL | SP | ZW | CB | GL) (HY | HH) × (AL | HL).
        if (ca is HY or HH && cb is AL or HL && before.Class is Edge or BK or CR or LF or NL or SP or ZW or CB or GL)
        {
            return LineBreakOpportunity.None;
        }

        // LB21: × BA, × HH, × HY, × NS, BB ×.
        if (cb is BA or HH or HY or NS || ca == BB)
        {
            return LineBreakOpportunity.None;
        }

        // LB21a: HL (HY | HH) × [^HL].
        if (ca is HY or HH && before.Class == HL && cb != HL)
        {
            return LineBreakOpportunity.None;
        }

        // LB21b: SY × HL.
        if (ca == SY && cb == HL)
        {
            return LineBreakOpportunity.None;
        }

        // LB22: × IN.
        if (cb == IN)
        {
            return LineBreakOpportunity.None;
        }

        // LB23: (AL | HL) × NU, NU × (AL | HL).
        if ((ca is AL or HL && cb == NU) || (ca == NU && cb is AL or HL))
        {
            return LineBreakOpportunity.None;
        }

        // LB23a: PR × (ID | EB | EM), (ID | EB | EM) × PO.
        if ((ca == PR && cb is ID or EB or EM) || (ca is ID or EB or EM && cb == PO))
        {
            return LineBreakOpportunity.None;
        }

        // LB24: (PR | PO) × (AL | HL), (AL | HL) × (PR | PO).
        if ((ca is PR or PO && cb is AL or HL) || (ca is AL or HL && cb is PR or PO))
        {
            return LineBreakOpportunity.None;
        }

        // LB25: numbers.
        if (numeric == 2 && cb is PO or PR)
        {
            return LineBreakOpportunity.None;   // NU (SY | IS)* (CL | CP) × (PO | PR)
        }

        if (numeric == 1 && cb is PO or PR or NU)
        {
            return LineBreakOpportunity.None;   // NU (SY | IS)* × (PO | PR | NU)
        }

        if (ca is PO or PR)
        {
            if (cb == NU)
            {
                return LineBreakOpportunity.None;   // (PO | PR) × NU
            }

            if (cb == OP && (after.Class == NU || (after.Class == IS && After(text, in after).Class == NU)))
            {
                return LineBreakOpportunity.None;   // (PO | PR) × OP IS? NU
            }
        }

        if (ca is HY or IS && cb == NU)
        {
            return LineBreakOpportunity.None;   // HY × NU, IS × NU
        }

        // LB26, LB27: Korean syllable blocks.
        if ((ca == JL && cb is JL or JV or H2 or H3) || (ca is JV or H2 && cb is JV or JT) || (ca is JT or H3 && cb == JT))
        {
            return LineBreakOpportunity.None;
        }

        if ((ca is JL or JV or JT or H2 or H3 && cb == PO) || (ca == PR && cb is JL or JV or JT or H2 or H3))
        {
            return LineBreakOpportunity.None;
        }

        // LB28: (AL | HL) × (AL | HL).
        if (ca is AL or HL && cb is AL or HL)
        {
            return LineBreakOpportunity.None;
        }

        // LB28a: Brahmic orthographic syllables.
        if (ca == AP && IsAksaraLike(in b, includeStart: true))
        {
            return LineBreakOpportunity.None;   // AP × (AK | ◌ | AS)
        }

        if (IsAksaraLike(in a, includeStart: true))
        {
            if (cb is VF or VI)
            {
                return LineBreakOpportunity.None;   // (AK | ◌ | AS) × (VF | VI)
            }

            if (IsAksaraLike(in b, includeStart: true) && after.Class == VF)
            {
                return LineBreakOpportunity.None;   // (AK | ◌ | AS) × (AK | ◌ | AS) VF
            }
        }

        if (ca == VI && IsAksaraLike(in before, includeStart: true) && IsAksaraLike(in b, includeStart: false))
        {
            return LineBreakOpportunity.None;   // (AK | ◌ | AS) VI × (AK | ◌)
        }

        // LB29: IS × (AL | HL).
        if (ca == IS && cb is AL or HL)
        {
            return LineBreakOpportunity.None;
        }

        // LB30: (AL | HL | NU) × [OP - EastAsian], [CP - EastAsian] × (AL | HL | NU).
        if ((ca is AL or HL or NU && cb == OP && !b.EastAsian) || (ca == CP && !a.EastAsian && cb is AL or HL or NU))
        {
            return LineBreakOpportunity.None;
        }

        // LB30a: regional indicator pairs.
        if (ca == RI && cb == RI && oddRegional)
        {
            return LineBreakOpportunity.None;
        }

        // LB30b: EB × EM, [ExtPict & Cn] × EM.
        if (cb == EM && (ca == EB || a.UnassignedPictographic))
        {
            return LineBreakOpportunity.None;
        }

        return LineBreakOpportunity.Allowed;   // LB31
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsAksaraLike(in Unit u, bool includeStart) =>
        u.Class == AK || u.IsDottedCircle || (includeStart && u.Class == AS);

    private static Unit After(ReadOnlySpan<char> text, in Unit u) => u.End < text.Length ? ReadUnit(text, u.End) : Unit.Outside;

    /// <summary>
    /// Reads one unit of rule LB9: a character and the combining marks and joiners that attach to it, with its
    /// class resolved by rules LB1 and LB10.
    /// </summary>
    private static Unit ReadUnit(ReadOnlySpan<char> text, int start)
    {
        int codePoint = CodePoints.DecodeAt(text, start, out int length);
        byte value = LineBreakTable.Get((uint)codePoint);
        byte cls = Resolve((byte)(value & LineBreakTableValues.ClassMask));
        var unit = new Unit
        {
            Class = cls,
            EastAsian = (value & LineBreakTableValues.EastAsianFlag) != 0,
            UnassignedPictographic = (value & LineBreakTableValues.UnassignedPictographicFlag) != 0,
            IsDottedCircle = codePoint == DottedCircle,
            EndsWithZwj = cls == ZWJ,
        };

        int end = start + length;
        if (cls is not (BK or CR or LF or NL or SP or ZW))
        {
            // LB9: X (CM | ZWJ)* is X.
            while (end < text.Length)
            {
                byte next = Resolve((byte)(LineBreakTable.Get((uint)CodePoints.DecodeAt(text, end, out int nextLength)) & LineBreakTableValues.ClassMask));
                if (next is not (CM or ZWJ))
                {
                    break;
                }

                unit.EndsWithZwj = next == ZWJ;
                end += nextLength;
            }
        }

        if (unit.Class is CM or ZWJ)
        {
            // LB10: a combining mark or joiner that attaches to nothing is AL (with East_Asian_Width Na and no Extended_Pictographic).
            unit.Class = AL;
            unit.EastAsian = false;
            unit.UnassignedPictographic = false;
        }

        unit.End = end;
        return unit;
    }

    /// <summary>Rule LB1 with the default resolution.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Resolve(byte value) => value switch
    {
        (byte)LineBreakClass.Ambiguous or (byte)LineBreakClass.Surrogate or (byte)LineBreakClass.Unknown or (byte)LineBreakClass.ComplexContext => AL,
        LineBreakTableValues.ComplexContextMark => CM,
        (byte)LineBreakClass.ConditionalJapaneseStarter => NS,
        _ => value,
    };

    /// <summary>A character with its attached combining marks (rule LB9).</summary>
    private struct Unit
    {
        /// <summary>The start or the end of the text.</summary>
        public static Unit Outside => new() { Class = Edge };

        public int End;
        public byte Class;
        public bool EastAsian;
        public bool UnassignedPictographic;
        public bool IsDottedCircle;
        public bool EndsWithZwj;
    }
}
