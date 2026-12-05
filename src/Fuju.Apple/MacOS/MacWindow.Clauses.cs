using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// The clauses of an input method's marked text for <see cref="MacWindow"/>: an input method that converts by clause
/// (Japanese, Pinyin by phrase) sends the marked text as an attributed string, each clause a run of
/// <c>NSMarkedClauseSegment</c>, the clause being converted underlined thick (<c>NSUnderlineStyleThick</c>) and the
/// others single. The view names those attributes in <c>validAttributesForMarkedText</c>, which is what makes the input
/// methods send them.
/// </summary>
/// <remarks>
/// Reached only through <see cref="TextCommandMap"/>, which the first <see cref="InterpretKey"/> creates: before a text
/// box has had a key interpreted there is no marked text to read, and an application without a text box keeps none of
/// this code.
/// </remarks>
internal sealed unsafe partial class MacWindow
{
    private static nint s_noAttributes;

    /// <summary><c>validAttributesForMarkedText</c>: the clause attributes once a text box is in use, else none.</summary>
    internal nint MarkedTextAttributes()
    {
        if (_commands is { } commands)
            return commands.MarkedTextAttributes();
        if (s_noAttributes == 0)
            s_noAttributes = ObjC.Retain(Msg.Id(ObjC.Class("NSArray"u8), AppKit.Sel.Array));
        return s_noAttributes;
    }

    /// <summary>The clauses of marked text, if a text box is in use.</summary>
    private ReadOnlySpan<CompositionClause> ReadClauses(nint text, int length) => _commands is { } commands ? commands.ReadClauses(text, length) : default;

    /// <summary>The clause reader behind <see cref="SystemTextCommands"/>.</summary>
    private sealed class MarkedTextClauses
    {
        private const nint UnderlineThick = 2; // NSUnderlineStyleThick; Single is 1, Double 9.
        private static nint s_markedAttributes;
        private static nint s_clauseSegment;
        private static nint s_underline;
        private CompositionClause[] _clauses = new CompositionClause[4];

        /// <summary>The attributes the view accepts in marked text: <c>NSMarkedClauseSegment</c> and <c>NSUnderline</c>.</summary>
        public static nint Attributes()
        {
            if (s_markedAttributes != 0)
                return s_markedAttributes;
            EnsureAttributeNames();
            nint* names = stackalloc nint[2] { s_clauseSegment, s_underline };
            nint array = Msg.Id(ObjC.Class("NSArray"u8), ClauseSel.ArrayWithObjectsCount, (nint)names, 2);
            s_markedAttributes = ObjC.Retain(array);
            return s_markedAttributes;
        }

        private static void EnsureAttributeNames()
        {
            if (s_clauseSegment != 0)
                return;
            s_clauseSegment = Foundation.NewString("NSMarkedClauseSegment"); // The value of NSMarkedClauseSegmentAttributeName.
            s_underline = Foundation.NewString("NSUnderline");              // The value of NSUnderlineStyleAttributeName.
        }

        /// <summary>The clauses of marked text that is an attributed string; none for a plain string or one without clauses.</summary>
        public ReadOnlySpan<CompositionClause> Read(nint text, int length)
        {
            if (length == 0 || Msg.Bool(text, ClauseSel.IsKindOfClass, ObjC.Class("NSAttributedString"u8)) == 0)
                return default;
            EnsureAttributeNames();
            var attributeAt = (delegate* unmanaged<nint, nint, nint, nuint, NSRange*, nint>)LibSystem.Symbol("objc_msgSend"u8);
            bool bySegment = attributeAt(text, ClauseSel.AttributeAtIndexEffectiveRange, s_clauseSegment, 0, null) != 0;
            bool anyUnderline = false;
            int count = 0;
            int index = 0;
            while (index < length)
            {
                NSRange range;
                nint key = bySegment ? s_clauseSegment : s_underline;
                attributeAt(text, ClauseSel.AttributeAtIndexEffectiveRange, key, (nuint)index, &range);
                int start = (int)range.Location;
                int end = Math.Min(length, (int)(range.Location + range.Length));
                if (end <= index)
                    end = index + 1;
                nint underline = attributeAt(text, ClauseSel.AttributeAtIndexEffectiveRange, s_underline, (nuint)index, null);
                long style = underline == 0 ? 0 : Msg.Int(underline, ClauseSel.IntegerValue);
                anyUnderline |= underline != 0;
                if (count == _clauses.Length)
                    Array.Resize(ref _clauses, count * 2);
                _clauses[count++] = new CompositionClause(Math.Max(start, index), end - Math.Max(start, index), (style & 0xFF) >= UnderlineThick);
                index = end;
            }

            return bySegment || anyUnderline ? new ReadOnlySpan<CompositionClause>(_clauses, 0, count) : default;
        }
    }

    private static class ClauseSel
    {
        internal static readonly nint ArrayWithObjectsCount = ObjC.Sel("arrayWithObjects:count:"u8);
        internal static readonly nint IsKindOfClass = ObjC.Sel("isKindOfClass:"u8);
        internal static readonly nint AttributeAtIndexEffectiveRange = ObjC.Sel("attribute:atIndex:effectiveRange:"u8);
        internal static readonly nint IntegerValue = ObjC.Sel("integerValue"u8);
    }
}
