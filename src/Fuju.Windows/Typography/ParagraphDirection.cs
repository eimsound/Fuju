using System.Buffers;
using System.Globalization;
using System.Text;

namespace Fuju.Windows.Typography;

/// <summary>
/// Chooses a line's paragraph direction from its first strong character, as Core Text does (rules P2 and P3 of
/// the Unicode Bidirectional Algorithm). DirectWrite has no automatic reading direction, so the text system
/// decides it here.
/// </summary>
/// <remarks>
/// The BCL does not expose bidirectional classes, so they are approximated: a character is strong right-to-left if
/// it is RLM or ALM, or if it lies in a block of a right-to-left script (Hebrew, Arabic, Syriac, Thaana, NKo,
/// Samaritan, Mandaic, their supplements and presentation forms, and the right-to-left ranges of the
/// supplementary planes) and is a letter, punctuation or symbol there (not a number, mark or format character).
/// It is strong left-to-right if it is LRM, a letter, or a spacing mark elsewhere. Text between an isolate
/// initiator and its matching PDI is skipped, as P2 requires. Characters this misclassifies are rare and
/// matter only when they are the first candidate on the line.
/// </remarks>
internal static class ParagraphDirection
{
    /// <summary>Whether the paragraph direction of the text is right to left.</summary>
    public static bool IsRightToLeft(ReadOnlySpan<char> text)
    {
        int isolates = 0;
        int i = 0;
        while (i < text.Length)
        {
            if (Rune.DecodeFromUtf16(text[i..], out Rune rune, out int consumed) != OperationStatus.Done)
            {
                i++;
                continue;
            }

            i += consumed;
            int c = rune.Value;
            switch (c)
            {
                case 0x2066 or 0x2067 or 0x2068:
                    isolates++;
                    continue;
                case 0x2069:
                    if (isolates > 0)
                    {
                        isolates--;
                    }

                    continue;
            }

            if (isolates > 0)
            {
                continue;
            }

            switch (c)
            {
                case 0x200E:
                    return false;
                case 0x200F or 0x061C:
                    return true;
            }

            UnicodeCategory category = Rune.GetUnicodeCategory(rune);
            if (IsRightToLeftBlock(c))
            {
                if (IsLetter(category) || IsPunctuationOrSymbol(category))
                {
                    return true;
                }

                continue;
            }

            if (IsLetter(category) || category == UnicodeCategory.SpacingCombiningMark)
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsRightToLeftBlock(int c) =>
        c is (>= 0x0590 and <= 0x08FF) or (>= 0xFB1D and <= 0xFDFF) or (>= 0xFE70 and <= 0xFEFF)
            or (>= 0x10800 and <= 0x10FFF) or (>= 0x1E800 and <= 0x1EFFF);

    private static bool IsLetter(UnicodeCategory category) => category <= UnicodeCategory.OtherLetter;

    private static bool IsPunctuationOrSymbol(UnicodeCategory category) =>
        category is >= UnicodeCategory.ConnectorPunctuation and <= UnicodeCategory.OtherSymbol;
}
