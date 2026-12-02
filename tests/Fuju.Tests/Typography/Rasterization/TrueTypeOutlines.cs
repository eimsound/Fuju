using System.Buffers.Binary;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Typography.Rasterization;

/// <summary>
/// A minimal reader of TrueType ('glyf') outlines, for tests and the benchmark only: enough to take real
/// glyphs from a font file (simple and composite glyphs, cmap formats 4 and 12, the first face of a
/// collection). The default instance of a variable font is read; variations are ignored.
/// </summary>
internal sealed class TrueTypeOutlines
{
    private readonly byte[] _data;
    private readonly int _glyf, _loca, _cmap;
    private readonly bool _longLoca;

    private TrueTypeOutlines(byte[] data, int glyf, int loca, int cmap, bool longLoca, int unitsPerEm, int glyphCount)
    {
        _data = data;
        _glyf = glyf;
        _loca = loca;
        _cmap = cmap;
        _longLoca = longLoca;
        UnitsPerEm = unitsPerEm;
        GlyphCount = glyphCount;
    }

    public int UnitsPerEm { get; }

    public int GlyphCount { get; }

    /// <summary>Opens a font file, or returns null if it is missing or has no 'glyf' table.</summary>
    public static TrueTypeOutlines? TryOpen(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        byte[] data = File.ReadAllBytes(path);
        int font = 0;
        if (U32(data, 0) == 0x74746366) // 'ttcf'
        {
            font = (int)U32(data, 12);
        }

        int tables = U16(data, font + 4);
        int glyf = -1, loca = -1, cmap = -1, head = -1, maxp = -1;
        for (int i = 0; i < tables; i++)
        {
            int record = font + 12 + (i * 16);
            uint tag = U32(data, record);
            int offset = (int)U32(data, record + 8);
            switch (tag)
            {
                case 0x676C7966: glyf = offset; break;
                case 0x6C6F6361: loca = offset; break;
                case 0x636D6170: cmap = offset; break;
                case 0x68656164: head = offset; break;
                case 0x6D617870: maxp = offset; break;
            }
        }

        if (glyf < 0 || loca < 0 || cmap < 0 || head < 0 || maxp < 0)
        {
            return null;
        }

        return new TrueTypeOutlines(data, glyf, loca, cmap, I16(data, head + 50) != 0, U16(data, head + 18), U16(data, maxp + 4));
    }

    /// <summary>The glyph for a code point, or 0.</summary>
    public int GlyphFor(int codePoint)
    {
        int count = U16(_data, _cmap + 2);
        int format4 = -1, format12 = -1;
        for (int i = 0; i < count; i++)
        {
            int record = _cmap + 4 + (i * 8);
            int platform = U16(_data, record), encoding = U16(_data, record + 2);
            int offset = _cmap + (int)U32(_data, record + 4);
            int format = U16(_data, offset);
            if (format == 12 && (platform == 3 || platform == 0))
            {
                format12 = offset;
            }
            else if (format == 4 && ((platform == 3 && encoding == 1) || platform == 0))
            {
                format4 = offset;
            }
        }

        if (format12 >= 0)
        {
            int groups = (int)U32(_data, format12 + 12);
            for (int g = 0; g < groups; g++)
            {
                int group = format12 + 16 + (g * 12);
                uint start = U32(_data, group), end = U32(_data, group + 4);
                if (codePoint >= start && codePoint <= end)
                {
                    return (int)(U32(_data, group + 8) + (uint)(codePoint - start));
                }
            }

            return 0;
        }

        if (format4 < 0 || codePoint > 0xFFFF)
        {
            return 0;
        }

        int segments = U16(_data, format4 + 6) / 2;
        int ends = format4 + 14, starts = ends + (segments * 2) + 2, deltas = starts + (segments * 2), ranges = deltas + (segments * 2);
        for (int s = 0; s < segments; s++)
        {
            if (codePoint > U16(_data, ends + (s * 2)))
            {
                continue;
            }

            int start = U16(_data, starts + (s * 2));
            if (codePoint < start)
            {
                return 0;
            }

            int delta = I16(_data, deltas + (s * 2));
            int rangeOffset = U16(_data, ranges + (s * 2));
            if (rangeOffset == 0)
            {
                return (codePoint + delta) & 0xFFFF;
            }

            int glyph = U16(_data, ranges + (s * 2) + rangeOffset + ((codePoint - start) * 2));
            return glyph == 0 ? 0 : (glyph + delta) & 0xFFFF;
        }

        return 0;
    }

    /// <summary>The outline of a glyph in font units (y up) as commands, with composite glyphs flattened.</summary>
    public (OutlineVerb[] Verbs, float[] Coordinates) Outline(int glyph)
    {
        var verbs = new List<OutlineVerb>();
        var coordinates = new List<float>();
        AddGlyph(glyph, 1, 0, 0, 1, 0, 0, verbs, coordinates, 0);
        return (verbs.ToArray(), coordinates.ToArray());
    }

    private (int Start, int Length) Location(int glyph)
    {
        if (_longLoca)
        {
            int a = (int)U32(_data, _loca + (glyph * 4)), b = (int)U32(_data, _loca + (glyph * 4) + 4);
            return (_glyf + a, b - a);
        }

        int s = U16(_data, _loca + (glyph * 2)) * 2, e = U16(_data, _loca + (glyph * 2) + 2) * 2;
        return (_glyf + s, e - s);
    }

    private void AddGlyph(int glyph, float a, float b, float c, float d, float dx, float dy, List<OutlineVerb> verbs, List<float> coordinates, int depth)
    {
        (int start, int length) = Location(glyph);
        if (length <= 0 || depth > 8)
        {
            return;
        }

        int contours = I16(_data, start);
        if (contours < 0)
        {
            AddComposite(start + 10, a, b, c, d, dx, dy, verbs, coordinates, depth);
            return;
        }

        int p = start + 10;
        var ends = new int[contours];
        for (int i = 0; i < contours; i++)
        {
            ends[i] = U16(_data, p + (i * 2));
        }

        int points = contours == 0 ? 0 : ends[contours - 1] + 1;
        p += (contours * 2) + 2 + U16(_data, p + (contours * 2));
        var flags = new byte[points];
        for (int i = 0; i < points;)
        {
            byte flag = _data[p++];
            flags[i++] = flag;
            if ((flag & 8) != 0)
            {
                for (int r = _data[p++]; r > 0; r--)
                {
                    flags[i++] = flag;
                }
            }
        }

        var xs = new float[points];
        var ys = new float[points];
        int value = 0;
        for (int i = 0; i < points; i++)
        {
            byte f = flags[i];
            if ((f & 2) != 0)
            {
                int v = _data[p++];
                value += (f & 16) != 0 ? v : -v;
            }
            else if ((f & 16) == 0)
            {
                value += I16(_data, p);
                p += 2;
            }

            xs[i] = value;
        }

        value = 0;
        for (int i = 0; i < points; i++)
        {
            byte f = flags[i];
            if ((f & 4) != 0)
            {
                int v = _data[p++];
                value += (f & 32) != 0 ? v : -v;
            }
            else if ((f & 32) == 0)
            {
                value += I16(_data, p);
                p += 2;
            }

            ys[i] = value;
        }

        for (int i = 0; i < points; i++)
        {
            float x = xs[i], y = ys[i];
            xs[i] = (a * x) + (c * y) + dx;
            ys[i] = (b * x) + (d * y) + dy;
        }

        int first = 0;
        for (int k = 0; k < contours; k++)
        {
            AddContour(xs, ys, flags, first, ends[k], verbs, coordinates);
            first = ends[k] + 1;
        }
    }

    private static void AddContour(float[] xs, float[] ys, byte[] flags, int first, int last, List<OutlineVerb> verbs, List<float> coordinates)
    {
        int n = last - first + 1;
        if (n < 2)
        {
            return;
        }

        bool On(int i) => (flags[first + (((i % n) + n) % n)] & 1) != 0;
        float X(int i) => xs[first + (((i % n) + n) % n)];
        float Y(int i) => ys[first + (((i % n) + n) % n)];

        // Start at an on-curve point, or at the midpoint of the first two off-curve points.
        int begin = -1;
        for (int i = 0; i < n; i++)
        {
            if (On(i))
            {
                begin = i;
                break;
            }
        }

        float sx, sy;
        if (begin >= 0)
        {
            sx = X(begin);
            sy = Y(begin);
        }
        else
        {
            sx = (X(0) + X(1)) / 2;
            sy = (Y(0) + Y(1)) / 2;
            begin = 0;
        }

        verbs.Add(OutlineVerb.MoveTo);
        coordinates.Add(sx);
        coordinates.Add(sy);
        bool pending = false;
        float cx = 0, cy = 0;
        for (int k = 1; k <= n; k++)
        {
            int i = begin + k;
            float x = X(i), y = Y(i);
            if (On(i))
            {
                if (pending)
                {
                    verbs.Add(OutlineVerb.QuadTo);
                    coordinates.Add(cx);
                    coordinates.Add(cy);
                }
                else
                {
                    verbs.Add(OutlineVerb.LineTo);
                }

                coordinates.Add(x);
                coordinates.Add(y);
                pending = false;
            }
            else
            {
                if (pending)
                {
                    float mx = (cx + x) / 2, my = (cy + y) / 2;
                    verbs.Add(OutlineVerb.QuadTo);
                    coordinates.Add(cx);
                    coordinates.Add(cy);
                    coordinates.Add(mx);
                    coordinates.Add(my);
                }

                cx = x;
                cy = y;
                pending = true;
            }
        }

        if (pending)
        {
            // Every point was off the curve: the contour began at a synthesised midpoint.
            verbs.Add(OutlineVerb.QuadTo);
            coordinates.Add(cx);
            coordinates.Add(cy);
            coordinates.Add(sx);
            coordinates.Add(sy);
        }

        verbs.Add(OutlineVerb.Close);
    }

    private void AddComposite(int p, float a, float b, float c, float d, float dx, float dy, List<OutlineVerb> verbs, List<float> coordinates, int depth)
    {
        while (true)
        {
            int flags = U16(_data, p);
            int glyph = U16(_data, p + 2);
            p += 4;
            float ox, oy;
            if ((flags & 1) != 0)
            {
                ox = I16(_data, p);
                oy = I16(_data, p + 2);
                p += 4;
            }
            else
            {
                ox = (sbyte)_data[p];
                oy = (sbyte)_data[p + 1];
                p += 2;
            }

            float ta = 1, tb = 0, tc = 0, td = 1;
            if ((flags & 8) != 0)
            {
                ta = td = F2Dot14(p);
                p += 2;
            }
            else if ((flags & 0x40) != 0)
            {
                ta = F2Dot14(p);
                td = F2Dot14(p + 2);
                p += 4;
            }
            else if ((flags & 0x80) != 0)
            {
                ta = F2Dot14(p);
                tb = F2Dot14(p + 2);
                tc = F2Dot14(p + 4);
                td = F2Dot14(p + 6);
                p += 8;
            }

            if ((flags & 2) == 0)
            {
                ox = oy = 0; // point matching is not supported
            }

            // Child transform followed by the parent's.
            float na = (a * ta) + (c * tb), nb = (b * ta) + (d * tb);
            float nc = (a * tc) + (c * td), nd = (b * tc) + (d * td);
            float ndx = (a * ox) + (c * oy) + dx, ndy = (b * ox) + (d * oy) + dy;
            AddGlyph(glyph, na, nb, nc, nd, ndx, ndy, verbs, coordinates, depth + 1);
            if ((flags & 0x20) == 0)
            {
                return;
            }
        }
    }

    private float F2Dot14(int p) => I16(_data, p) / 16384f;

    private static uint U32(byte[] d, int p) => BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(p));

    private static int U16(byte[] d, int p) => BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p));

    private static int I16(byte[] d, int p) => BinaryPrimitives.ReadInt16BigEndian(d.AsSpan(p));
}
