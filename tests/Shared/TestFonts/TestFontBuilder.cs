using System.Buffers.Binary;
using System.Text;

namespace Fuju.Tests.TestFonts;

/// <summary>
/// Writes small TrueType fonts for tests of application-loaded fonts: every ASCII letter, digit and the space are one box
/// glyph with the same advance, so that a shaped run's width tells which face the text system chose. Made here rather
/// than committed, so the tests carry no font file and no licence of one.
/// </summary>
internal static class TestFontBuilder
{
    public const int UnitsPerEm = 1000;

    /// <summary>A font file of one face.</summary>
    /// <param name="family">The family name (name IDs 1 and 16).</param>
    /// <param name="weight">The weight class.</param>
    /// <param name="italic">Whether the face is italic.</param>
    /// <param name="advance">The advance of every glyph, in units of the 1000-unit em.</param>
    public static byte[] Face(string family, int weight = 400, bool italic = false, int advance = 500) =>
        Collection([new FaceSpec(family, weight, italic, advance)], single: true);

    /// <summary>A collection (<c>.ttc</c>) of several faces.</summary>
    public static byte[] Collection(params FaceSpec[] faces) => Collection(faces, single: false);

    /// <summary>One face of a test font.</summary>
    public readonly record struct FaceSpec(string Family, int Weight, bool Italic, int Advance);

    private static byte[] Collection(FaceSpec[] faces, bool single)
    {
        var fonts = new List<byte[]>();
        foreach (FaceSpec face in faces)
            fonts.Add(BuildFace(face));
        if (single)
            return fonts[0];

        // A collection header, then each face's own font with its table offsets moved by where it lands.
        int header = 12 + (4 * fonts.Count);
        var output = new MemoryStream();
        var head = new byte[header];
        "ttcf"u8.CopyTo(head);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(4), 1);
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(8), (uint)fonts.Count);
        int at = header;
        var placed = new List<byte[]>();
        for (int i = 0; i < fonts.Count; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(12 + (4 * i)), (uint)at);
            byte[] font = (byte[])fonts[i].Clone();
            int tables = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
            for (int t = 0; t < tables; t++)
            {
                Span<byte> record = font.AsSpan(12 + (16 * t) + 8, 4);
                BinaryPrimitives.WriteUInt32BigEndian(record, BinaryPrimitives.ReadUInt32BigEndian(record) + (uint)at);
            }

            placed.Add(font);
            at += font.Length;
        }

        output.Write(head);
        foreach (byte[] font in placed)
            output.Write(font);
        return output.ToArray();
    }

    private static byte[] BuildFace(FaceSpec face)
    {
        // Glyph 0 is .notdef (empty); glyphs 1.. are the characters below, in order.
        const string characters = " 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        int glyphCount = characters.Length + 1;
        int adv = face.Advance;

        // glyf: one rectangle per glyph except .notdef and the space.
        var glyf = new MemoryStream();
        var offsets = new int[glyphCount + 1];
        for (int g = 0; g < glyphCount; g++)
        {
            offsets[g] = (int)glyf.Length;
            if (g <= 1)
                continue;
            int x0 = 50, x1 = adv - 50, y0 = 0, y1 = 700;
            var w = new BigEndianWriter(glyf);
            w.I16(1); w.I16((short)x0); w.I16((short)y0); w.I16((short)x1); w.I16((short)y1);
            w.U16(3); // end point of the contour
            w.U16(0); // no instructions
            for (int p = 0; p < 4; p++)
                w.U8(1); // on curve, both coordinates as 16-bit deltas
            int[] xs = [x0, x1, x1, x0];
            int[] ys = [y0, y0, y1, y1];
            int last = 0;
            foreach (int x in xs) { w.I16((short)(x - last)); last = x; }
            last = 0;
            foreach (int y in ys) { w.I16((short)(y - last)); last = y; }
            while (glyf.Length % 4 != 0)
                glyf.WriteByte(0);
        }

        offsets[glyphCount] = (int)glyf.Length;

        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["OS/2"] = Os2(face, adv),
            ["cmap"] = Cmap(characters),
            ["glyf"] = glyf.ToArray(),
            ["head"] = Head(face.Italic),
            ["hhea"] = Hhea(glyphCount, adv),
            ["hmtx"] = Hmtx(glyphCount, adv),
            ["loca"] = Loca(offsets),
            ["maxp"] = Maxp(glyphCount),
            ["name"] = Name(face),
            ["post"] = Post(),
        };
        return Assemble(tables);
    }

    private static byte[] Assemble(SortedDictionary<string, byte[]> tables)
    {
        int count = tables.Count;
        int entrySelector = (int)Math.Floor(Math.Log2(count));
        int searchRange = (1 << entrySelector) * 16;
        var output = new MemoryStream();
        var w = new BigEndianWriter(output);
        w.U32(0x00010000); w.U16((ushort)count); w.U16((ushort)searchRange); w.U16((ushort)entrySelector); w.U16((ushort)((count * 16) - searchRange));
        int offset = 12 + (16 * count);
        var directory = new List<(string Tag, int Offset, byte[] Data)>();
        foreach ((string tag, byte[] data) in tables)
        {
            directory.Add((tag, offset, data));
            offset += (data.Length + 3) & ~3;
        }

        foreach ((string tag, int at, byte[] data) in directory)
        {
            output.Write(Encoding.ASCII.GetBytes(tag));
            w.U32(Checksum(data)); w.U32((uint)at); w.U32((uint)data.Length);
        }

        foreach ((_, _, byte[] data) in directory)
        {
            output.Write(data);
            while (output.Length % 4 != 0)
                output.WriteByte(0);
        }

        byte[] font = output.ToArray();
        // head.checkSumAdjustment
        int headAt = directory.Find(static d => d.Tag == "head").Offset;
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(headAt + 8), 0xB1B0AFBA - Checksum(font));
        return font;
    }

    private static uint Checksum(byte[] data)
    {
        uint sum = 0;
        for (int i = 0; i < data.Length; i += 4)
        {
            uint word = 0;
            for (int j = 0; j < 4; j++)
                word = (word << 8) | (i + j < data.Length ? data[i + j] : 0u);
            sum += word;
        }

        return sum;
    }

    private static byte[] Head(bool italic)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U32(0x00010000); w.U32(0x00010000); w.U32(0); w.U32(0x5F0F3CF5);
        w.U16(0x000B); w.U16(UnitsPerEm);
        w.U64(0); w.U64(0); // created, modified
        w.I16(0); w.I16(-200); w.I16(1000); w.I16(800);
        w.U16((ushort)(italic ? 2 : 0)); // macStyle
        w.U16(8); w.I16(2); w.I16(0); w.I16(0); // lowestRecPPEM, direction hint, loca format short, glyph data format
        return s.ToArray();
    }

    private static byte[] Hhea(int glyphs, int advance)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U32(0x00010000); w.I16(800); w.I16(-200); w.I16(0); w.U16((ushort)advance);
        w.I16(0); w.I16(0); w.I16((short)advance); w.I16(1); w.I16(0); w.I16(0);
        for (int i = 0; i < 4; i++) w.I16(0);
        w.I16(0); w.U16((ushort)glyphs);
        return s.ToArray();
    }

    private static byte[] Hmtx(int glyphs, int advance)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        for (int i = 0; i < glyphs; i++) { w.U16((ushort)advance); w.I16(i <= 1 ? (short)0 : (short)50); }
        return s.ToArray();
    }

    private static byte[] Loca(int[] offsets)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        foreach (int o in offsets) w.U16((ushort)(o / 2));
        return s.ToArray();
    }

    private static byte[] Maxp(int glyphs)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U32(0x00010000); w.U16((ushort)glyphs); w.U16(4); w.U16(1); w.U16(0); w.U16(0); w.U16(2);
        for (int i = 0; i < 8; i++) w.U16(0);
        return s.ToArray();
    }

    private static byte[] Os2(FaceSpec face, int advance)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U16(4); w.I16((short)advance); w.U16((ushort)face.Weight); w.U16(5); w.U16(0);
        for (int i = 0; i < 8; i++) w.I16(0); // subscript and superscript
        w.I16(50); w.I16(250); w.I16(0); // strikeout size and position, family class
        for (int i = 0; i < 10; i++) w.U8(0); // PANOSE
        w.U32(1); w.U32(0); w.U32(0); w.U32(0); // Basic Latin
        output4(w, "FUJU");
        ushort selection = (ushort)(face.Italic ? 0x0001 : face.Weight >= 700 ? 0x0020 : 0x0040);
        w.U16(selection); w.U16(0x20); w.U16(0x7A);
        w.I16(800); w.I16(-200); w.I16(0); w.U16(800); w.U16(200);
        w.U32(1); w.U32(0); // code page ranges
        w.I16(500); w.I16(700); w.U16(0); w.U16(0x20); w.U16(0);
        return s.ToArray();

        static void output4(BigEndianWriter writer, string vendor)
        {
            foreach (char c in vendor) writer.U8((byte)c);
        }
    }

    private static byte[] Cmap(string characters)
    {
        // Format 4 with one segment per character, then the end segment.
        var chars = characters.ToCharArray();
        Array.Sort(chars);
        int segments = chars.Length + 1;
        var sub = new MemoryStream();
        var w = new BigEndianWriter(sub);
        int length = 16 + (segments * 8);
        int entrySelector = (int)Math.Floor(Math.Log2(segments));
        int searchRange = 2 * (1 << entrySelector);
        w.U16(4); w.U16((ushort)length); w.U16(0); w.U16((ushort)(segments * 2)); w.U16((ushort)searchRange); w.U16((ushort)entrySelector); w.U16((ushort)((segments * 2) - searchRange));
        foreach (char c in chars) w.U16(c);
        w.U16(0xFFFF);
        w.U16(0);
        foreach (char c in chars) w.U16(c);
        w.U16(0xFFFF);
        foreach (char c in chars) w.I16((short)(characters.IndexOf(c) + 1 - c));
        w.I16(1);
        for (int i = 0; i < segments; i++) w.U16(0);

        var s = new MemoryStream();
        var h = new BigEndianWriter(s);
        h.U16(0); h.U16(1); h.U16(3); h.U16(1); h.U32(12);
        s.Write(sub.ToArray());
        return s.ToArray();
    }

    private static byte[] Name(FaceSpec face)
    {
        string style = face.Weight >= 700 ? (face.Italic ? "Bold Italic" : "Bold") : face.Italic ? "Italic" : face.Weight == 400 ? "Regular" : "W" + face.Weight;
        string postScript = face.Family.Replace(" ", "", StringComparison.Ordinal) + "-" + style.Replace(" ", "", StringComparison.Ordinal);
        (int Id, string Text)[] names =
        [
            (1, face.Family), (2, style), (4, face.Family + " " + style), (6, postScript), (16, face.Family), (17, style),
        ];
        var storage = new MemoryStream();
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U16(0); w.U16((ushort)names.Length); w.U16((ushort)(6 + (12 * names.Length)));
        foreach ((int id, string text) in names)
        {
            byte[] bytes = Encoding.BigEndianUnicode.GetBytes(text);
            w.U16(3); w.U16(1); w.U16(0x409); w.U16((ushort)id); w.U16((ushort)bytes.Length); w.U16((ushort)storage.Length);
            storage.Write(bytes);
        }

        s.Write(storage.ToArray());
        return s.ToArray();
    }

    private static byte[] Post()
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U32(0x00030000); w.U32(0); w.I16(-100); w.I16(50); w.U32(0); w.U32(0); w.U32(0); w.U32(0); w.U32(0);
        return s.ToArray();
    }

    private readonly struct BigEndianWriter(Stream stream)
    {
        public void U8(byte v) => stream.WriteByte(v);

        public void U16(ushort v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16BigEndian(b, v); stream.Write(b); }

        public void I16(short v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteInt16BigEndian(b, v); stream.Write(b); }

        public void U32(uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(b, v); stream.Write(b); }

        public void U64(ulong v) { Span<byte> b = stackalloc byte[8]; BinaryPrimitives.WriteUInt64BigEndian(b, v); stream.Write(b); }
    }
}
