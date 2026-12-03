using System.Text;
using Fuju.Linux.DBus;
using Fuju.Platform;

namespace Fuju.Linux.InputMethods;

/// <summary>
/// Reads IBus's serialised <c>IBusText</c> (<c>src/ibustext.c</c>, <c>src/ibusserializable.c</c>,
/// <c>src/ibusattrlist.c</c>, <c>src/ibusattribute.c</c>) into a reusable buffer, and writes a plain one.
/// </summary>
/// <remarks>
/// <para>
/// On the wire an <c>IBusText</c> is a variant holding <c>(sa{sv}sv)</c>: the type name <c>"IBusText"</c>, the
/// serialisable's attachments, the UTF-8 text, and a variant holding the <c>IBusAttrList</c>, <c>(sa{sv}av)</c>, whose
/// array holds one variant per <c>IBusAttribute</c>, <c>(sa{sv}uuuu)</c>: type, value, start and end. Attribute ranges
/// and preedit cursor positions count characters (Unicode scalar values), not bytes; Fcitx 5's IBus frontend counts
/// them the same way (<c>utf8::length</c>).
/// </para>
/// <para>
/// The selection is the attribute that marks the input method's active segment: a background colour (type 3; Fcitx's
/// highlight, what SDL reads) or a hint of <c>IBUS_ATTR_PREEDIT_SELECTION</c> (type 4, value 2). The clauses
/// (<see cref="Clauses"/>) come from where the attributes begin and end: engines mark each segment with an attribute of
/// its own (Fcitx 5's IBus frontend and Mozc underline each segment; Anthy and newer engines send hints, a
/// <c>WHOLE</c> hint over the text and a <c>SELECTION</c> hint over the segment being converted), so the boundaries of
/// all attributes cut the text into its clauses, and the clause inside the selection is the target. The styles
/// themselves (colours, the kind of underline) are left to the core's own composition styling, as on the other systems.
/// </para>
/// </remarks>
internal sealed class IBusText
{
    private const uint AttrBackground = 3;
    private const uint AttrHint = 4;
    private const uint HintSelection = 2;
    private const uint HintNone = 256; // IBUS_ATTR_PREEDIT_NONE

    private char[] _chars = new char[64];
    private int[] _bounds = new int[16];      // Where attributes begin and end, in characters (unsorted, may repeat).
    private int _boundCount;
    private CompositionClause[] _clauses = new CompositionClause[8];

    /// <summary>The text last read, as UTF-16.</summary>
    public ReadOnlySpan<char> Text => _chars.AsSpan(0, Length);

    /// <summary>The length of <see cref="Text"/>.</summary>
    public int Length { get; private set; }

    /// <summary>The highlighted (selected) segment's start in characters, or -1 when the text has none.</summary>
    public int SelectionStart { get; private set; }

    /// <summary>The highlighted segment's end in characters.</summary>
    public int SelectionEnd { get; private set; }

    /// <summary>Copies the text and selection of another instance (the preedit kept for <c>ShowPreeditText</c>).</summary>
    public void CopyFrom(IBusText other)
    {
        Ensure(other.Length);
        other.Text.CopyTo(_chars);
        Length = other.Length;
        SelectionStart = other.SelectionStart;
        SelectionEnd = other.SelectionEnd;
        if (_bounds.Length < other._boundCount)
            _bounds = new int[other._bounds.Length];
        other._bounds.AsSpan(0, other._boundCount).CopyTo(_bounds);
        _boundCount = other._boundCount;
    }

    /// <summary>Empties the text.</summary>
    public void Clear()
    {
        Length = 0;
        SelectionStart = -1;
        SelectionEnd = -1;
        _boundCount = 0;
    }

    /// <summary>
    /// Reads a variant holding an <c>IBusText</c> at the reader's position; returns false (and leaves the text empty)
    /// when the variant holds something else.
    /// </summary>
    public bool Read(ref DBusReader reader)
    {
        Clear();
        ReadOnlySpan<byte> signature = reader.SignatureBytes();
        if (!signature.SequenceEqual("(sa{sv}sv)"u8))
        {
            Skip(ref reader, signature);
            return false;
        }
        reader.BeginStruct();
        reader.StringBytes(); // "IBusText"
        reader.Skip("a{sv}");
        ReadOnlySpan<byte> utf8 = reader.StringBytes();
        Ensure(Encoding.UTF8.GetMaxCharCount(utf8.Length));
        Length = Encoding.UTF8.GetChars(utf8, _chars);

        ReadOnlySpan<byte> attributes = reader.SignatureBytes();
        if (!attributes.SequenceEqual("(sa{sv}av)"u8))
        {
            Skip(ref reader, attributes);
            return true;
        }
        reader.BeginStruct();
        reader.StringBytes(); // "IBusAttrList"
        reader.Skip("a{sv}");
        int end = reader.BeginArray(1);
        while (reader.Position < end)
        {
            ReadOnlySpan<byte> attribute = reader.SignatureBytes();
            if (!attribute.SequenceEqual("(sa{sv}uuuu)"u8))
            {
                Skip(ref reader, attribute);
                continue;
            }
            reader.BeginStruct();
            reader.StringBytes(); // "IBusAttribute"
            reader.Skip("a{sv}");
            uint type = reader.UInt32();
            uint value = reader.UInt32();
            uint start = reader.UInt32();
            uint stop = reader.UInt32();
            if (stop <= start)
                continue;
            if (SelectionStart < 0 && (type == AttrBackground || (type == AttrHint && value == HintSelection)))
            {
                SelectionStart = (int)Math.Min(start, int.MaxValue);
                SelectionEnd = (int)Math.Min(stop, int.MaxValue);
            }
            if (type == AttrHint && value == HintNone)
                continue; // Styled as text that is not being composed: no clause of its own.
            AddBound((int)Math.Min(start, int.MaxValue));
            AddBound((int)Math.Min(stop, int.MaxValue));
        }
        return true;
    }

    /// <summary>Writes <paramref name="text"/> as a variant holding an <c>IBusText</c> without attributes, as <c>SetSurroundingText</c> takes it.</summary>
    public static void Write(DBusWriter body, string text)
    {
        body.Variant("(sa{sv}sv)");
        body.BeginStruct();
        body.String("IBusText");
        body.EndArray(body.BeginArray(8));
        body.String(text);
        body.Variant("(sa{sv}av)");
        body.BeginStruct();
        body.String("IBusAttrList");
        body.EndArray(body.BeginArray(8));
        body.EndArray(body.BeginArray(1));
    }

    /// <summary>
    /// The clauses of the text last read, in UTF-16 code units of <see cref="Text"/>, in order: the text cut at every
    /// attribute's start and end, the clause inside the selection marked as the target. Empty when the text has no
    /// attributes (the core then derives the underline from the selection). Valid until the next read.
    /// </summary>
    public ReadOnlySpan<CompositionClause> Clauses()
    {
        if (_boundCount == 0 || Length == 0)
            return default;
        Span<int> bounds = _bounds.AsSpan(0, _boundCount);
        for (int i = 1; i < bounds.Length; i++)
        {
            // A handful of attributes: an insertion sort, which keeps no sorting code of the runtime.
            int value = bounds[i], j = i - 1;
            for (; j >= 0 && bounds[j] > value; j--)
                bounds[j + 1] = bounds[j];
            bounds[j + 1] = value;
        }
        ReadOnlySpan<char> text = Text;
        int targetStart = SelectionStart >= 0 ? Utf16Offset(text, SelectionStart) : -1;
        int targetEnd = SelectionStart >= 0 ? Utf16Offset(text, SelectionEnd) : -1;
        int n = 0;
        int previous = 0; // Every clause starts where the last ended, and the first at the text's start.
        for (int i = 0; i <= bounds.Length; i++)
        {
            int end = i < bounds.Length ? Utf16Offset(text, bounds[i]) : text.Length;
            if (end <= previous)
                continue;
            if (n == _clauses.Length)
                Array.Resize(ref _clauses, n * 2);
            _clauses[n++] = new CompositionClause(previous, end - previous, previous >= targetStart && end <= targetEnd && targetEnd > targetStart);
            previous = end;
        }
        return _clauses.AsSpan(0, n);
    }

    private void AddBound(int characters)
    {
        if (_boundCount == _bounds.Length)
            Array.Resize(ref _bounds, _bounds.Length * 2);
        _bounds[_boundCount++] = characters;
    }

    /// <summary>The UTF-16 offset of the character (scalar value) offset <paramref name="characters"/> into <paramref name="text"/>, clamped to its length.</summary>
    public static int Utf16Offset(ReadOnlySpan<char> text, int characters)
    {
        int i = 0;
        for (int n = 0; n < characters && i < text.Length; n++)
            i += char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1;
        return i;
    }

    private void Ensure(int length)
    {
        if (_chars.Length < length)
            _chars = new char[Math.Max(length, _chars.Length * 2)];
    }

    /// <summary>Skips a value of an unexpected type (allocates its signature's string; not a path taken in normal use).</summary>
    private static void Skip(ref DBusReader reader, ReadOnlySpan<byte> signature)
    {
        if (signature.Length > 0)
            reader.Skip(Encoding.ASCII.GetString(signature));
    }
}
