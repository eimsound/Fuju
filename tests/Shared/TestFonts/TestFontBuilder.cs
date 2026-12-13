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

    /// <summary>
    /// A regular face (advance 500) with OpenType layout and variations whose effects show in a run's width:
    /// <list type="bullet">
    /// <item><c>ss01</c> (off by default) draws <c>1</c> as a glyph of advance <see cref="AlternateOneAdvance"/>;</item>
    /// <item><c>liga</c> (on by default) draws <c>fi</c> as one glyph of advance <see cref="LigatureAdvance"/>;</item>
    /// <item><c>kern</c> (on by default) moves <c>V</c> after <c>A</c> by <see cref="KernAV"/>;</item>
    /// <item>
    /// the axis <c>TEST</c> (0 to 100, default 0) adds up to <see cref="TestAxisAdvance"/> to every advance, and
    /// <c>opsz</c> (<see cref="MinOpticalSize"/> to <see cref="MaxOpticalSize"/>, default the least) up to
    /// <see cref="OpticalSizeAdvance"/>, both linearly;
    /// </item>
    /// <item>named instances <c>Regular</c>, at the axes' defaults, and <see cref="WideInstanceName"/>, with <c>TEST</c> at 100.</item>
    /// </list>
    /// </summary>
    public static byte[] TypographyFace(string family) => BuildFace(new FaceSpec(family, 400, false, 500), typography: true);

    /// <summary>The advance of <c>1</c> under <c>ss01</c>.</summary>
    public const int AlternateOneAdvance = 900;

    /// <summary>The advance of the <c>fi</c> ligature.</summary>
    public const int LigatureAdvance = 300;

    /// <summary>The kerning of <c>A</c> before <c>V</c>.</summary>
    public const int KernAV = -200;

    /// <summary>What the <c>TEST</c> axis at 100 adds to every advance.</summary>
    public const int TestAxisAdvance = 500;

    /// <summary>The style name of the typography face's named instance that sets <c>TEST</c> to 100.</summary>
    public const string WideInstanceName = "Wide";

    /// <summary>What <c>opsz</c> at its most adds to every advance.</summary>
    public const int OpticalSizeAdvance = 640;

    /// <summary>The <c>opsz</c> axis's least value, its default.</summary>
    public const float MinOpticalSize = 8;

    /// <summary>The <c>opsz</c> axis's greatest value.</summary>
    public const float MaxOpticalSize = 72;

    /// <summary>One face of a test font.</summary>
    public readonly record struct FaceSpec(string Family, int Weight, bool Italic, int Advance);

    private static byte[] Collection(FaceSpec[] faces, bool single)
    {
        var fonts = new List<byte[]>();
        foreach (FaceSpec face in faces)
            fonts.Add(BuildFace(face, typography: false));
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

    private const string Characters = " 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    private static ushort GlyphOf(char c) => (ushort)(Characters.IndexOf(c, StringComparison.Ordinal) + 1);

    private static byte[] BuildFace(FaceSpec face, bool typography)
    {
        // Glyph 0 is .notdef (empty); glyphs 1.. are the characters below, in order; a typography face adds the
        // alternate one and the fi ligature after them.
        const string characters = Characters;
        int glyphCount = characters.Length + 1 + (typography ? 2 : 0);
        int[] advances = new int[glyphCount];
        Array.Fill(advances, face.Advance);
        if (typography)
        {
            advances[glyphCount - 2] = AlternateOneAdvance;
            advances[glyphCount - 1] = LigatureAdvance;
        }

        // glyf: one rectangle per glyph except .notdef and the space.
        var glyf = new MemoryStream();
        var offsets = new int[glyphCount + 1];
        for (int g = 0; g < glyphCount; g++)
        {
            offsets[g] = (int)glyf.Length;
            if (g <= 1)
                continue;
            int adv = advances[g];
            int x0 = Math.Min(50, adv / 4), x1 = adv - x0, y0 = 0, y1 = 700;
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
            ["OS/2"] = Os2(face, face.Advance),
            ["cmap"] = Cmap(characters),
            ["glyf"] = glyf.ToArray(),
            ["head"] = Head(face.Italic),
            ["hhea"] = Hhea(glyphCount, advances.Max()),
            ["hmtx"] = Hmtx(advances),
            ["loca"] = Loca(offsets),
            ["maxp"] = Maxp(glyphCount),
            ["name"] = Name(face, typography),
            ["post"] = Post(),
        };
        if (typography)
        {
            tables["GSUB"] = Gsub(glyphCount);
            tables["GPOS"] = Gpos();
            tables["fvar"] = Fvar();
            tables["gvar"] = Gvar(glyphCount);
            tables["HVAR"] = Hvar(glyphCount);
            tables["STAT"] = Stat();
        }

        return Assemble(tables);
    }

    // ---- Layout: GSUB and GPOS ----

    private static readonly string[] s_scripts = ["DFLT", "latn"];

    /// <summary>A layout table: its script list (every script's default language takes every feature), features and lookups.</summary>
    private static byte[] Layout((string Tag, int Lookup)[] features, byte[][] lookups)
    {
        // Script list: each script's table is its default LangSys right after it.
        var scripts = new MemoryStream();
        var sw = new BigEndianWriter(scripts);
        int scriptTable = 4 + 6 + (2 * features.Length);
        sw.U16((ushort)s_scripts.Length);
        for (int i = 0; i < s_scripts.Length; i++)
        {
            Tag(sw, s_scripts[i]);
            sw.U16((ushort)(2 + (6 * s_scripts.Length) + (i * scriptTable)));
        }

        foreach (string _ in s_scripts)
        {
            sw.U16(4); sw.U16(0); // default LangSys right after; no other languages
            sw.U16(0); sw.U16(0xFFFF); sw.U16((ushort)features.Length);
            for (int f = 0; f < features.Length; f++)
                sw.U16((ushort)f);
        }

        // Feature list, in tag order (the callers give them so).
        var list = new MemoryStream();
        var fw = new BigEndianWriter(list);
        fw.U16((ushort)features.Length);
        for (int f = 0; f < features.Length; f++)
        {
            Tag(fw, features[f].Tag);
            fw.U16((ushort)(2 + (6 * features.Length) + (f * 6)));
        }

        foreach ((_, int lookup) in features)
        {
            fw.U16(0); fw.U16(1); fw.U16((ushort)lookup);
        }

        // Lookup list: each lookup's table is followed by its one subtable.
        var lookupList = new MemoryStream();
        var lw = new BigEndianWriter(lookupList);
        lw.U16((ushort)lookups.Length);
        int at = 2 + (2 * lookups.Length);
        foreach (byte[] lookup in lookups)
        {
            lw.U16((ushort)at);
            at += lookup.Length;
        }

        foreach (byte[] lookup in lookups)
            lookupList.Write(lookup);

        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        int scriptsAt = 10, featuresAt = scriptsAt + (int)scripts.Length, lookupsAt = featuresAt + (int)list.Length;
        w.U16(1); w.U16(0); w.U16((ushort)scriptsAt); w.U16((ushort)featuresAt); w.U16((ushort)lookupsAt);
        s.Write(scripts.ToArray());
        s.Write(list.ToArray());
        s.Write(lookupList.ToArray());
        return s.ToArray();
    }

    /// <summary>A lookup of one subtable, which follows it.</summary>
    private static byte[] Lookup(int type, byte[] subtable)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U16((ushort)type); w.U16(0); w.U16(1); w.U16(8);
        s.Write(subtable);
        return s.ToArray();
    }

    private static void Coverage(BigEndianWriter w, ushort glyph)
    {
        w.U16(1); w.U16(1); w.U16(glyph);
    }

    private static byte[] Gsub(int glyphCount)
    {
        ushort alternate = (ushort)(glyphCount - 2), ligature = (ushort)(glyphCount - 1);

        // Single substitution, format 2: 1 -> the alternate one.
        var single = new MemoryStream();
        var sw = new BigEndianWriter(single);
        sw.U16(2); sw.U16(8); sw.U16(1); sw.U16(alternate);
        Coverage(sw, GlyphOf('1'));

        // Ligature substitution, format 1: f i -> the ligature.
        var liga = new MemoryStream();
        var lw = new BigEndianWriter(liga);
        lw.U16(1); lw.U16(8); lw.U16(1); lw.U16(14); // format, coverage at 8, one set at 14
        Coverage(lw, GlyphOf('f')); // 8..13
        lw.U16(1); lw.U16(4); // the set: one ligature, at 4 from the set
        lw.U16(ligature); lw.U16(2); lw.U16(GlyphOf('i'));

        return Layout([("liga", 1), ("ss01", 0)], [Lookup(1, single.ToArray()), Lookup(4, liga.ToArray())]);
    }

    private static byte[] Gpos()
    {
        // Pair adjustment, format 1: A then V, the first's advance changed.
        var pair = new MemoryStream();
        var w = new BigEndianWriter(pair);
        w.U16(1); w.U16(12); w.U16(0x0004); w.U16(0); w.U16(1); w.U16(18); // format, coverage, XAdvance only, one set
        Coverage(w, GlyphOf('A')); // 12..17
        w.U16(1); w.U16(GlyphOf('V')); w.I16(KernAV);
        return Layout([("kern", 0)], [Lookup(2, pair.ToArray())]);
    }

    // ---- Variations: fvar, gvar, HVAR and STAT ----

    private static readonly (string Tag, float Min, float Default, float Max, int Delta, ushort Name)[] s_axes =
    [
        ("TEST", 0, 0, 100, TestAxisAdvance, 256),
        ("opsz", MinOpticalSize, MinOpticalSize, MaxOpticalSize, OpticalSizeAdvance, 257),
    ];

    private static void Tag(BigEndianWriter w, string tag)
    {
        foreach (char c in tag)
            w.U8((byte)c);
    }

    private static void Fixed(BigEndianWriter w, float value) => w.U32((uint)(int)Math.Round(value * 65536));

    private static byte[] Fvar()
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U16(1); w.U16(0); w.U16(16); w.U16(2); w.U16((ushort)s_axes.Length); w.U16(20); w.U16(2); w.U16((ushort)(4 + (4 * s_axes.Length)));
        foreach ((string tag, float min, float def, float max, _, ushort name) in s_axes)
        {
            Tag(w, tag); Fixed(w, min); Fixed(w, def); Fixed(w, max); w.U16(0); w.U16(name);
        }

        // Named instances: "Regular" at the axes' defaults, and "Wide" (WideInstanceName) with TEST at 100.
        foreach ((ushort name, float test) in new (ushort, float)[] { (17, 0), (258, 100) })
        {
            w.U16(name); w.U16(0);
            Fixed(w, test); Fixed(w, MinOpticalSize);
        }

        return s.ToArray();
    }

    /// <summary>
    /// Every glyph's advance (its second phantom point) moves by each axis's delta at the axis's peak, through one tuple
    /// per axis; the outlines stay.
    /// </summary>
    private static byte[] Gvar(int glyphCount)
    {
        var data = new MemoryStream();
        var offsets = new int[glyphCount + 1];
        for (int g = 0; g < glyphCount; g++)
        {
            offsets[g] = (int)data.Length;
            int points = (g <= 1 ? 0 : 4) + 4; // the outline's, then the four phantom points
            byte[][] tuples = new byte[s_axes.Length][];
            for (int a = 0; a < s_axes.Length; a++)
            {
                var deltas = new MemoryStream();
                var dw = new BigEndianWriter(deltas);
                int advancePoint = points - 3;
                dw.U8((byte)(0x80 | (advancePoint - 1))); // zeros before it
                dw.U8(0x40); dw.I16((short)s_axes[a].Delta); // the advance point's x
                dw.U8((byte)(0x80 | (points - advancePoint - 2))); // zeros after it
                dw.U8((byte)(0x80 | (points - 1))); // no y deltas
                tuples[a] = deltas.ToArray();
            }

            var w = new BigEndianWriter(data);
            int headers = s_axes.Length * (4 + (2 * s_axes.Length));
            w.U16((ushort)(0x8000 | s_axes.Length)); // shared point numbers
            w.U16((ushort)(4 + headers));
            for (int a = 0; a < s_axes.Length; a++)
            {
                w.U16((ushort)tuples[a].Length); w.U16(0x8000); // an embedded peak
                for (int b = 0; b < s_axes.Length; b++)
                    w.I16((short)(a == b ? 0x4000 : 0));
            }

            w.U8(0); // shared points: all of them
            foreach (byte[] tuple in tuples)
                data.Write(tuple);
            if (data.Length % 2 != 0)
                data.WriteByte(0);
        }

        offsets[glyphCount] = (int)data.Length;
        var s = new MemoryStream();
        var h = new BigEndianWriter(s);
        int arrayAt = 20 + (4 * (glyphCount + 1));
        h.U16(1); h.U16(0); h.U16((ushort)s_axes.Length); h.U16(0); h.U32((uint)arrayAt); h.U16((ushort)glyphCount); h.U16(1); h.U32((uint)arrayAt);
        foreach (int o in offsets)
            h.U32((uint)o);
        s.Write(data.ToArray());
        return s.ToArray();
    }

    /// <summary>The same advance deltas as <see cref="Gvar"/>, for the systems that read them from here.</summary>
    private static byte[] Hvar(int glyphCount)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U16(1); w.U16(0); w.U32(20); w.U32(0); w.U32(0); w.U32(0);

        // The item variation store: format, region list at 12, one item data at 12 + regions.
        int regionList = 4 + (s_axes.Length * s_axes.Length * 6);
        w.U16(1); w.U32(12); w.U16(1); w.U32((uint)(12 + regionList));
        w.U16((ushort)s_axes.Length); w.U16((ushort)s_axes.Length);
        for (int r = 0; r < s_axes.Length; r++)
        {
            for (int a = 0; a < s_axes.Length; a++)
            {
                short peak = (short)(a == r ? 0x4000 : 0);
                w.I16(0); w.I16(peak); w.I16(peak);
            }
        }

        // Glyph IDs map to rows directly: one row per glyph, a word per region.
        w.U16((ushort)glyphCount); w.U16((ushort)s_axes.Length); w.U16((ushort)s_axes.Length);
        for (int r = 0; r < s_axes.Length; r++)
            w.U16((ushort)r);
        for (int g = 0; g < glyphCount; g++)
        {
            foreach ((_, _, _, _, int delta, _) in s_axes)
                w.I16((short)delta);
        }

        return s.ToArray();
    }

    private static byte[] Stat()
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        w.U16(1); w.U16(1); w.U16(8); w.U16((ushort)s_axes.Length); w.U32(20); w.U16(0); w.U32(0); w.U16(2);
        for (int a = 0; a < s_axes.Length; a++)
        {
            Tag(w, s_axes[a].Tag); w.U16(s_axes[a].Name); w.U16((ushort)a);
        }

        return s.ToArray();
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

    private static byte[] Hmtx(int[] advances)
    {
        var s = new MemoryStream();
        var w = new BigEndianWriter(s);
        for (int i = 0; i < advances.Length; i++) { w.U16((ushort)advances[i]); w.I16(i <= 1 ? (short)0 : (short)Math.Min(50, advances[i] / 4)); }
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

    private static byte[] Name(FaceSpec face, bool typography)
    {
        string style = face.Weight >= 700 ? (face.Italic ? "Bold Italic" : "Bold") : face.Italic ? "Italic" : face.Weight == 400 ? "Regular" : "W" + face.Weight;
        string postScript = face.Family.Replace(" ", "", StringComparison.Ordinal) + "-" + style.Replace(" ", "", StringComparison.Ordinal);
        (int Id, string Text)[] names =
        [
            (1, face.Family), (2, style), (4, face.Family + " " + style), (6, postScript), (16, face.Family), (17, style),
        ];
        if (typography)
            names = [.. names, (256, "Test"), (257, "Optical size"), (258, WideInstanceName)];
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
