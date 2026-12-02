using System.Buffers.Binary;
using System.IO.Compression;

namespace Fuju.Imaging.Png;

/// <summary>
/// Converts a PNG's colours to sRGB from what its colour chunks say, by the PNG specification's precedence: an
/// iCCP profile, else the sRGB chunk (nothing to do), else gAMA and cHRM. Images that say nothing are sRGB.
/// </summary>
/// <remarks>
/// <para>
/// ICC profiles of the matrix/TRC kind are converted: RGB profiles with <c>rXYZ</c>, <c>gXYZ</c>, <c>bXYZ</c> and
/// <c>rTRC</c>, <c>gTRC</c>, <c>bTRC</c> (curve and parametric types, ICC v2 and v4), and grey profiles with
/// <c>kTRC</c>. Profiles that are only lookup tables (<c>A2B0</c> without the matrix tags), and anything else that
/// cannot be read, are treated as sRGB. The profile connection space is D50; conversion to sRGB adapts to D65 with
/// the Bradford transform. Out-of-gamut colours are clipped, and a profile's rendering intent is ignored
/// (colorimetric). Conversion runs on straight-alpha values, before premultiplication.
/// </para>
/// <para>
/// gAMA within 0.45 to 0.46 with no cHRM, or with sRGB primaries and white, is taken as sRGB, as libpng does: the
/// 1/2.2 power and the sRGB curve differ by at most a few levels in the darkest shades.
/// </para>
/// </remarks>
internal sealed class PngColor
{
    private const int EncodeSteps = 16384;

    // Linear D50 XYZ to linear sRGB, Bradford-adapted (Lindbloom).
    private static ReadOnlySpan<float> D50ToSrgb => [3.1338561f, -1.6168667f, -0.4906146f, -0.9787684f, 1.9161415f, 0.0334540f, 0.0719453f, -0.2289914f, 1.4052427f];

    // Linear D65 XYZ to linear sRGB.
    private static ReadOnlySpan<double> D65ToSrgb => [3.2404542, -1.5371385, -0.4985314, -0.9692660, 1.8760108, 0.0415560, 0.0556434, -0.2040259, 1.0572252];

    private static byte[]? s_encode;

    private readonly float[] _r, _g, _b;
    private readonly float[]? _matrix;
    private readonly byte[] _lutR = new byte[256], _lutG = new byte[256], _lutB = new byte[256];

    private PngColor(float[] r, float[] g, float[] b, float[]? matrix)
    {
        _r = r;
        _g = g;
        _b = b;
        _matrix = matrix;
        byte[] encode = Encode;
        for (int v = 0; v < 256; v++)
        {
            _lutR[v] = encode[Index(r[v])];
            _lutG[v] = encode[Index(g[v])];
            _lutB[v] = encode[Index(b[v])];
        }
    }

    /// <summary>linear [0, 1] in <see cref="EncodeSteps"/> steps to sRGB-encoded bytes.</summary>
    private static byte[] Encode
    {
        get
        {
            if (s_encode is { } table)
                return table;
            table = new byte[EncodeSteps + 1];
            for (int i = 0; i <= EncodeSteps; i++)
                table[i] = (byte)Math.Clamp((int)(EncodeSrgb((double)i / EncodeSteps) * 255 + 0.5), 0, 255);
            return s_encode = table;
        }
    }

    /// <summary>The conversion for a file, or <see langword="null"/> when its colours are sRGB already (or unknown).</summary>
    public static PngColor? Create(PngFile file, ReadOnlySpan<byte> data)
    {
        if (file.IccLength > 0)
        {
            byte[]? profile = Inflate(data.Slice(file.IccOffset, file.IccLength));
            return profile is null ? null : FromProfile(profile);
        }

        if (file.HasSrgb || (file.Gamma <= 0 && file.Chromaticities is null))
            return null;

        double gamma = file.Gamma > 0 ? file.Gamma / 100000.0 : 0;
        double[]? matrix = file.Chromaticities is { } c ? FromChromaticities(c) : null;
        bool srgbPrimaries = matrix is null || IsIdentity(matrix, 0.003);
        bool srgbCurve = gamma == 0 || gamma is >= 0.45 and <= 0.46;
        if (srgbPrimaries && srgbCurve)
            return null;

        var curve = new float[256];
        for (int v = 0; v < 256; v++)
            curve[v] = (float)(gamma > 0 ? Math.Pow(v / 255.0, 1 / gamma) : DecodeSrgb(v / 255.0));
        return new PngColor(curve, curve, curve, srgbPrimaries ? null : ToFloats(matrix!));
    }

    /// <summary>Converts straight-alpha RGBA pixels in place.</summary>
    public void Apply(Span<byte> rgba)
    {
        if (_matrix is null)
        {
            for (int i = 0; i + 3 < rgba.Length; i += 4)
            {
                rgba[i] = _lutR[rgba[i]];
                rgba[i + 1] = _lutG[rgba[i + 1]];
                rgba[i + 2] = _lutB[rgba[i + 2]];
            }

            return;
        }

        float[] m = _matrix;
        byte[] encode = Encode;
        float m0 = m[0], m1 = m[1], m2 = m[2], m3 = m[3], m4 = m[4], m5 = m[5], m6 = m[6], m7 = m[7], m8 = m[8];
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            float r = _r[rgba[i]], g = _g[rgba[i + 1]], b = _b[rgba[i + 2]];
            rgba[i] = encode[Index(m0 * r + m1 * g + m2 * b)];
            rgba[i + 1] = encode[Index(m3 * r + m4 * g + m5 * b)];
            rgba[i + 2] = encode[Index(m6 * r + m7 * g + m8 * b)];
        }
    }

    private static int Index(float linear) =>
        linear <= 0 ? 0 : linear >= 1 ? EncodeSteps : (int)(linear * EncodeSteps + 0.5f);

    private static double EncodeSrgb(double v) => v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;

    private static double DecodeSrgb(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

    private static byte[]? Inflate(ReadOnlySpan<byte> compressed)
    {
        try
        {
            using var zlib = new ZLibStream(new MemoryStream(compressed.ToArray(), false), CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[16384];
            int read;
            while ((read = zlib.Read(buffer)) > 0)
            {
                output.Write(buffer, 0, read);
                if (output.Length > 4 << 20)
                    return null; // No real profile is this large.
            }

            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            return null;
        }
        catch (IOException)
        {
            return null; // zlib's own error for some damage (ZLibException).
        }
    }

    // ---- ICC ----

    private static PngColor? FromProfile(byte[] profile)
    {
        if (profile.Length < 132 || !profile.AsSpan(36, 4).SequenceEqual("acsp"u8))
            return null;
        ReadOnlySpan<byte> space = profile.AsSpan(16, 4);
        if (space.SequenceEqual("GRAY"u8))
        {
            float[]? k = Curve(profile, "kTRC"u8);
            if (k is null)
                return null;
            return IsSrgbCurve(k) ? null : new PngColor(k, k, k, null);
        }

        if (!space.SequenceEqual("RGB "u8))
            return null;
        float[]? r = Curve(profile, "rTRC"u8), g = Curve(profile, "gTRC"u8), b = Curve(profile, "bTRC"u8);
        if (r is null || g is null || b is null ||
            !Xyz(profile, "rXYZ"u8, out double rx, out double ry, out double rz) ||
            !Xyz(profile, "gXYZ"u8, out double gx, out double gy, out double gz) ||
            !Xyz(profile, "bXYZ"u8, out double bx, out double by, out double bz))
            return null;

        // Columns are the primaries in D50 XYZ; the result maps linear profile RGB to linear sRGB.
        ReadOnlySpan<float> t = D50ToSrgb;
        var m = new double[9];
        for (int row = 0; row < 3; row++)
        {
            m[row * 3] = t[row * 3] * rx + t[row * 3 + 1] * ry + t[row * 3 + 2] * rz;
            m[row * 3 + 1] = t[row * 3] * gx + t[row * 3 + 1] * gy + t[row * 3 + 2] * gz;
            m[row * 3 + 2] = t[row * 3] * bx + t[row * 3 + 1] * by + t[row * 3 + 2] * bz;
        }

        bool identity = IsIdentity(m, 0.003);
        if (identity && IsSrgbCurve(r) && IsSrgbCurve(g) && IsSrgbCurve(b))
            return null;
        return new PngColor(r, g, b, identity ? null : ToFloats(m));
    }

    private static bool IsSrgbCurve(float[] curve)
    {
        byte[] encode = Encode;
        for (int v = 0; v < 256; v++)
        {
            if (Math.Abs(encode[Index(curve[v])] - v) > 0)
                return false;
        }

        return true;
    }

    /// <summary>Finds a tag's data in a profile: its offset and size, checked against the profile's length.</summary>
    private static bool Tag(byte[] profile, ReadOnlySpan<byte> signature, out int offset, out int size)
    {
        offset = size = 0;
        uint count = BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(128));
        if (count > (uint)(profile.Length - 132) / 12)
            return false;
        for (int i = 0; i < (int)count; i++)
        {
            int entry = 132 + i * 12;
            if (!profile.AsSpan(entry, 4).SequenceEqual(signature))
                continue;
            uint o = BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(entry + 4));
            uint s = BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(entry + 8));
            if (o > (uint)profile.Length || s > (uint)profile.Length - o || s < 12)
                return false;
            offset = (int)o;
            size = (int)s;
            return true;
        }

        return false;
    }

    private static bool Xyz(byte[] profile, ReadOnlySpan<byte> signature, out double x, out double y, out double z)
    {
        x = y = z = 0;
        if (!Tag(profile, signature, out int offset, out int size) || size < 20 || !profile.AsSpan(offset, 4).SequenceEqual("XYZ "u8))
            return false;
        x = Fixed(profile, offset + 8);
        y = Fixed(profile, offset + 12);
        z = Fixed(profile, offset + 16);
        return true;
    }

    private static double Fixed(byte[] profile, int at) => BinaryPrimitives.ReadInt32BigEndian(profile.AsSpan(at)) / 65536.0;

    /// <summary>A tone curve tag evaluated at the 256 8-bit inputs: linear values, or null if unreadable.</summary>
    private static float[]? Curve(byte[] profile, ReadOnlySpan<byte> signature)
    {
        if (!Tag(profile, signature, out int offset, out int size))
            return null;
        ReadOnlySpan<byte> tag = profile.AsSpan(offset, size);
        var result = new float[256];
        if (tag.StartsWith("curv"u8))
        {
            uint count = BinaryPrimitives.ReadUInt32BigEndian(tag.Slice(8));
            if (count > (uint)(tag.Length - 12) / 2)
                return null;
            if (count == 0)
            {
                for (int v = 0; v < 256; v++)
                    result[v] = v / 255f;
                return result;
            }

            if (count == 1)
            {
                double gamma = BinaryPrimitives.ReadUInt16BigEndian(tag.Slice(12)) / 256.0;
                for (int v = 0; v < 256; v++)
                    result[v] = (float)Math.Pow(v / 255.0, gamma);
                return result;
            }

            int n = (int)count;
            for (int v = 0; v < 256; v++)
            {
                double position = v / 255.0 * (n - 1);
                int i = Math.Min((int)position, n - 2);
                double f = position - i;
                double a = BinaryPrimitives.ReadUInt16BigEndian(tag.Slice(12 + i * 2)) / 65535.0;
                double b = BinaryPrimitives.ReadUInt16BigEndian(tag.Slice(12 + i * 2 + 2)) / 65535.0;
                result[v] = (float)(a + (b - a) * f);
            }

            return result;
        }

        if (tag.StartsWith("para"u8))
        {
            int function = BinaryPrimitives.ReadUInt16BigEndian(tag.Slice(8));
            int parameters = function switch { 0 => 1, 1 => 3, 2 => 4, 3 => 5, 4 => 7, _ => -1 };
            if (parameters < 0 || tag.Length < 12 + parameters * 4)
                return null;
            Span<double> p = stackalloc double[7];
            for (int i = 0; i < parameters; i++)
                p[i] = BinaryPrimitives.ReadInt32BigEndian(tag.Slice(12 + i * 4)) / 65536.0;
            double g = p[0], a = p[1], b = p[2], c = p[3], d = p[4], e = p[5], f = p[6];
            for (int v = 0; v < 256; v++)
            {
                double x = v / 255.0;
                double y = function switch
                {
                    0 => Math.Pow(x, g),
                    1 => x >= -b / a ? Math.Pow(a * x + b, g) : 0,
                    2 => x >= -b / a ? Math.Pow(a * x + b, g) + c : c,
                    3 => x >= d ? Math.Pow(a * x + b, g) : c * x,
                    _ => x >= d ? Math.Pow(a * x + b, g) + e : c * x + f,
                };
                result[v] = (float)(double.IsFinite(y) ? Math.Clamp(y, 0, 1) : 0);
            }

            return result;
        }

        return null;
    }

    // ---- cHRM ----

    /// <summary>Linear RGB with the file's primaries and white to linear sRGB, or null if the values are unusable.</summary>
    private static double[]? FromChromaticities(int[] c)
    {
        double wx = c[0] / 1e5, wy = c[1] / 1e5, rx = c[2] / 1e5, ry = c[3] / 1e5;
        double gx = c[4] / 1e5, gy = c[5] / 1e5, bx = c[6] / 1e5, by = c[7] / 1e5;
        if (wy <= 0 || ry <= 0 || gy <= 0 || by <= 0)
            return null;

        // Primaries as XYZ columns with Y = 1, scaled so that RGB (1, 1, 1) is the white point.
        double[] p =
        [
            rx / ry, gx / gy, bx / by,
            1, 1, 1,
            (1 - rx - ry) / ry, (1 - gx - gy) / gy, (1 - bx - by) / by,
        ];
        double[]? inverse = Invert(p);
        if (inverse is null)
            return null;
        double xw = wx / wy, yw = 1, zw = (1 - wx - wy) / wy;
        double sr = inverse[0] * xw + inverse[1] * yw + inverse[2] * zw;
        double sg = inverse[3] * xw + inverse[4] * yw + inverse[5] * zw;
        double sb = inverse[6] * xw + inverse[7] * yw + inverse[8] * zw;
        double[] toXyz = [p[0] * sr, p[1] * sg, p[2] * sb, p[3] * sr, p[4] * sg, p[5] * sb, p[6] * sr, p[7] * sg, p[8] * sb];

        // Bradford adaptation from the file's white to D65.
        double[] bradford = [0.8951, 0.2664, -0.1614, -0.7502, 1.7135, 0.0367, 0.0389, -0.0685, 1.0296];
        double[] bradfordInverse = Invert(bradford)!;
        double d65x = 0.95047, d65y = 1, d65z = 1.08883;
        double cs0 = Dot(bradford, 0, xw, yw, zw), cs1 = Dot(bradford, 3, xw, yw, zw), cs2 = Dot(bradford, 6, xw, yw, zw);
        double cd0 = Dot(bradford, 0, d65x, d65y, d65z), cd1 = Dot(bradford, 3, d65x, d65y, d65z), cd2 = Dot(bradford, 6, d65x, d65y, d65z);
        double[] scale = [cd0 / cs0, 0, 0, 0, cd1 / cs1, 0, 0, 0, cd2 / cs2];
        double[] adapt = Multiply(bradfordInverse, Multiply(scale, bradford));
        return Multiply(D65ToSrgb.ToArray(), Multiply(adapt, toXyz));
    }

    private static double Dot(double[] m, int row, double x, double y, double z) => m[row] * x + m[row + 1] * y + m[row + 2] * z;

    private static double[] Multiply(double[] a, double[] b)
    {
        var r = new double[9];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
                r[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j];
        }

        return r;
    }

    private static double[]? Invert(double[] m)
    {
        double a = m[0], b = m[1], c = m[2], d = m[3], e = m[4], f = m[5], g = m[6], h = m[7], i = m[8];
        double det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
        if (Math.Abs(det) < 1e-12 || !double.IsFinite(det))
            return null;
        return
        [
            (e * i - f * h) / det, (c * h - b * i) / det, (b * f - c * e) / det,
            (f * g - d * i) / det, (a * i - c * g) / det, (c * d - a * f) / det,
            (d * h - e * g) / det, (b * g - a * h) / det, (a * e - b * d) / det,
        ];
    }

    private static bool IsIdentity(double[] m, double tolerance)
    {
        for (int i = 0; i < 9; i++)
        {
            if (Math.Abs(m[i] - (i % 4 == 0 ? 1 : 0)) > tolerance)
                return false;
        }

        return true;
    }

    private static float[] ToFloats(double[] m)
    {
        var r = new float[9];
        for (int i = 0; i < 9; i++)
            r[i] = (float)m[i];
        return r;
    }
}
