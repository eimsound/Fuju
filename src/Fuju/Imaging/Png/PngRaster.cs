using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Fuju.Imaging.Png;

/// <summary>
/// Inflates, unfilters and converts PNG image data to straight-alpha RGBA, 8 bits per channel, streaming row by
/// row so that only two rows of filtered data are held at a time.
/// </summary>
internal static class PngRaster
{
    // Adam7: x start, y start, x step, y step of each pass.
    private static ReadOnlySpan<byte> Adam7 => [0, 0, 8, 8, 4, 0, 8, 8, 0, 4, 4, 8, 2, 0, 4, 4, 0, 2, 2, 4, 1, 0, 2, 2, 0, 1, 1, 2];

    /// <summary>Decodes one image (the IDAT image or an APNG frame) of the given size into straight RGBA.</summary>
    /// <param name="file">The file's structure.</param>
    /// <param name="data">The whole file.</param>
    /// <param name="segments">Where the image's zlib data is in the file.</param>
    /// <param name="width">The image's width.</param>
    /// <param name="height">The image's height.</param>
    /// <param name="palette">For colour type 3: 256 RGBA entries (colour already converted); else null.</param>
    /// <param name="cancellationToken">Checked every 64 rows.</param>
    public static byte[] Decode(PngFile file, ReadOnlySpan<byte> data, List<(int Offset, int Length)> segments, int width, int height,
        byte[]? palette, CancellationToken cancellationToken)
    {
        int total = 0;
        foreach ((int _, int length) in segments)
            total = checked(total + length);
        var compressed = new byte[total];
        int at = 0;
        foreach ((int offset, int length) in segments)
        {
            data.Slice(offset, length).CopyTo(compressed.AsSpan(at));
            at += length;
        }

        var output = new byte[checked(width * height * 4)];
        int bpp = Math.Max(1, file.BitsPerPixel / 8);
        long maxStride = ((long)width * file.BitsPerPixel + 7) / 8;
        var previous = new byte[maxStride + 1];
        var current = new byte[maxStride + 1];
        try
        {
            using var zlib = new ZLibStream(new MemoryStream(compressed, false), CompressionMode.Decompress);
            if (!file.Interlaced)
            {
                int stride = (int)maxStride;
                for (int y = 0; y < height; y++)
                {
                    if ((y & 63) == 0)
                        cancellationToken.ThrowIfCancellationRequested();
                    ReadRow(zlib, current.AsSpan(0, stride + 1));
                    Unfilter(current.AsSpan(0, stride + 1), previous.AsSpan(1, stride), bpp, y == 0);
                    ConvertRow(file, current.AsSpan(1, stride), output.AsSpan(y * width * 4, width * 4), width, palette);
                    (previous, current) = (current, previous);
                }
            }
            else
            {
                var row = new byte[(width + 1) * 4];
                for (int pass = 0; pass < 7; pass++)
                {
                    int x0 = Adam7[pass * 4], y0 = Adam7[pass * 4 + 1], dx = Adam7[pass * 4 + 2], dy = Adam7[pass * 4 + 3];
                    int passWidth = (width - x0 + dx - 1) / dx;
                    int passHeight = (height - y0 + dy - 1) / dy;
                    if (passWidth <= 0 || passHeight <= 0)
                        continue;
                    int stride = (int)(((long)passWidth * file.BitsPerPixel + 7) / 8);
                    for (int py = 0; py < passHeight; py++)
                    {
                        if ((py & 63) == 0)
                            cancellationToken.ThrowIfCancellationRequested();
                        ReadRow(zlib, current.AsSpan(0, stride + 1));
                        Unfilter(current.AsSpan(0, stride + 1), previous.AsSpan(1, stride), bpp, py == 0);
                        ConvertRow(file, current.AsSpan(1, stride), row.AsSpan(0, passWidth * 4), passWidth, palette);
                        Span<uint> source = MemoryMarshal.Cast<byte, uint>(row.AsSpan(0, passWidth * 4));
                        Span<uint> target = MemoryMarshal.Cast<byte, uint>(output.AsSpan((y0 + py * dy) * width * 4, width * 4));
                        for (int px = 0, x = x0; px < passWidth; px++, x += dx)
                            target[x] = source[px];
                        (previous, current) = (current, previous);
                    }
                }
            }
        }
        catch (InvalidDataException e)
        {
            throw new ImageDecodeException("The PNG file's image data is damaged.", e);
        }
        catch (IOException e)
        {
            // zlib reports some damage as an error of its own (ZLibException, an IOException).
            throw new ImageDecodeException("The PNG file's image data is damaged.", e);
        }

        return output;
    }

    private static void ReadRow(Stream zlib, Span<byte> row)
    {
        if (zlib.ReadAtLeast(row, row.Length, throwOnEndOfStream: false) < row.Length)
            throw new ImageDecodeException("The PNG file's image data is truncated.");
    }

    /// <summary>Undoes a row's filter in place. <paramref name="row"/> starts with the filter type byte.</summary>
    private static void Unfilter(Span<byte> row, ReadOnlySpan<byte> previous, int bpp, bool first)
    {
        byte filter = row[0];
        Span<byte> r = row.Slice(1);
        int n = r.Length;
        if (filter > 4)
            throw new ImageDecodeException("The PNG file's image data has an invalid filter type.");
        if (filter == 0 || n == 0 || (filter == 2 && first))
            return;
        if (filter == 2)
        {
            AddUp(r, previous);
            return;
        }

        // With no previous row, Paeth predicts from the left neighbour (Sub), and Average from half of it.
        if (first && filter == 4)
            filter = 1;
        if ((bpp is 3 or 4 or 8) && Vector128.IsHardwareAccelerated)
        {
            if (bpp == 4)
                UnfilterVector4(r, previous, filter, first);
            else if (bpp == 8)
                UnfilterVector8(r, previous, filter, first);
            else
                UnfilterVector3(r, previous, filter, first);
            return;
        }

        ref byte x = ref MemoryMarshal.GetReference(r);
        ref byte p = ref MemoryMarshal.GetReference(previous);
        switch (filter)
        {
            case 1:
                for (int i = bpp; i < n; i++)
                    Unsafe.Add(ref x, i) += Unsafe.Add(ref x, i - bpp);
                return;
            case 3:
                if (first)
                {
                    for (int i = bpp; i < n; i++)
                        Unsafe.Add(ref x, i) += (byte)(Unsafe.Add(ref x, i - bpp) >> 1);
                    return;
                }

                for (int i = 0; i < bpp && i < n; i++)
                    Unsafe.Add(ref x, i) += (byte)(Unsafe.Add(ref p, i) >> 1);
                for (int i = bpp; i < n; i++)
                    Unsafe.Add(ref x, i) += (byte)((Unsafe.Add(ref x, i - bpp) + Unsafe.Add(ref p, i)) >> 1);
                return;
            default:
                for (int i = 0; i < bpp && i < n; i++)
                    Unsafe.Add(ref x, i) += Unsafe.Add(ref p, i);
                for (int i = bpp; i < n; i++)
                {
                    int a = Unsafe.Add(ref x, i - bpp), b = Unsafe.Add(ref p, i), c = Unsafe.Add(ref p, i - bpp);
                    int pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - c - c);
                    Unsafe.Add(ref x, i) += (byte)(pa <= pb && pa <= pc ? a : pb <= pc ? b : c);
                }

                return;
        }
    }

    /// <summary>Sub, Average and Paeth for four bytes per pixel, the four channels of a pixel at once.</summary>
    private static void UnfilterVector4(Span<byte> r, ReadOnlySpan<byte> previous, byte filter, bool first)
    {
        ref byte x = ref MemoryMarshal.GetReference(r);
        ref byte p = ref MemoryMarshal.GetReference(previous);
        int pixels = r.Length / 4;
        Vector128<short> a = Vector128<short>.Zero, c = Vector128<short>.Zero;
        for (int i = 0; i < pixels; i++)
        {
            ref byte at = ref Unsafe.Add(ref x, i * 4);
            Vector128<short> v = Widen(Unsafe.ReadUnaligned<uint>(ref at));
            Vector128<short> b = first ? Vector128<short>.Zero : Widen(Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, i * 4)));
            v += Predict(a, b, c, filter);
            uint packed = Narrow(v);
            Unsafe.WriteUnaligned(ref at, packed);
            a = v & Vector128.Create((short)0xFF);
            c = b;
        }
    }

    /// <summary>
    /// The same for three bytes per pixel (8-bit RGB): each pixel is read as four bytes and written as three, so the
    /// last pixel, whose fourth byte is past the row, is read byte by byte.
    /// </summary>
    private static void UnfilterVector3(Span<byte> r, ReadOnlySpan<byte> previous, byte filter, bool first)
    {
        ref byte x = ref MemoryMarshal.GetReference(r);
        ref byte p = ref MemoryMarshal.GetReference(previous);
        int pixels = r.Length / 3;
        Vector128<short> a = Vector128<short>.Zero, c = Vector128<short>.Zero;
        for (int i = 0; i < pixels; i++)
        {
            ref byte at = ref Unsafe.Add(ref x, i * 3);
            ref byte up = ref Unsafe.Add(ref p, i * 3);
            bool last = i == pixels - 1;
            uint own = last ? (uint)(at | Unsafe.Add(ref at, 1) << 8 | Unsafe.Add(ref at, 2) << 16) : Unsafe.ReadUnaligned<uint>(ref at) & 0xFFFFFF;
            uint above = first ? 0 : last ? (uint)(up | Unsafe.Add(ref up, 1) << 8 | Unsafe.Add(ref up, 2) << 16) : Unsafe.ReadUnaligned<uint>(ref up) & 0xFFFFFF;
            Vector128<short> v = Widen(own);
            Vector128<short> b = Widen(above);
            v += Predict(a, b, c, filter);
            uint packed = Narrow(v);
            at = (byte)packed;
            Unsafe.Add(ref at, 1) = (byte)(packed >> 8);
            Unsafe.Add(ref at, 2) = (byte)(packed >> 16);
            a = v & Vector128.Create((short)0xFF);
            c = b;
        }
    }

    /// <summary>The same for eight bytes per pixel (16-bit RGBA).</summary>
    private static void UnfilterVector8(Span<byte> r, ReadOnlySpan<byte> previous, byte filter, bool first)
    {
        ref byte x = ref MemoryMarshal.GetReference(r);
        ref byte p = ref MemoryMarshal.GetReference(previous);
        int pixels = r.Length / 8;
        Vector128<short> a = Vector128<short>.Zero, c = Vector128<short>.Zero;
        for (int i = 0; i < pixels; i++)
        {
            ref byte at = ref Unsafe.Add(ref x, i * 8);
            Vector128<short> v = Widen(Unsafe.ReadUnaligned<ulong>(ref at));
            Vector128<short> b = first ? Vector128<short>.Zero : Widen(Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref p, i * 8)));
            v += Predict(a, b, c, filter);
            v &= Vector128.Create((short)0xFF);
            Unsafe.WriteUnaligned(ref at, Vector128.Narrow(v.AsUInt16(), v.AsUInt16()).AsUInt64().ToScalar());
            a = v;
            c = b;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<short> Predict(Vector128<short> a, Vector128<short> b, Vector128<short> c, byte filter)
    {
        if (filter == 1)
            return a;
        if (filter == 3)
            return Vector128.ShiftRightLogical(a + b, 1);
        Vector128<short> pa = Vector128.Abs(b - c), pb = Vector128.Abs(a - c), pc = Vector128.Abs(a + b - c - c);
        Vector128<short> takeA = Vector128.LessThanOrEqual(pa, pb) & Vector128.LessThanOrEqual(pa, pc);
        Vector128<short> takeB = Vector128.LessThanOrEqual(pb, pc);
        return Vector128.ConditionalSelect(takeA, a, Vector128.ConditionalSelect(takeB, b, c));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<short> Widen(uint bytes) => Vector128.WidenLower(Vector128.CreateScalar(bytes).AsByte()).AsInt16();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<short> Widen(ulong bytes) => Vector128.WidenLower(Vector128.CreateScalar(bytes).AsByte()).AsInt16();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Narrow(Vector128<short> v)
    {
        Vector128<ushort> masked = (v & Vector128.Create((short)0xFF)).AsUInt16();
        return Vector128.Narrow(masked, masked).AsUInt32().ToScalar();
    }

    private static void AddUp(Span<byte> row, ReadOnlySpan<byte> previous)
    {
        int i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int size = Vector<byte>.Count;
            for (; i + size <= row.Length; i += size)
                (new Vector<byte>(row.Slice(i)) + new Vector<byte>(previous.Slice(i))).CopyTo(row.Slice(i));
        }

        for (; i < row.Length; i++)
            row[i] += previous[i];
    }

    /// <summary>Converts one unfiltered row to straight RGBA, 8 bits per channel.</summary>
    private static void ConvertRow(PngFile file, ReadOnlySpan<byte> s, Span<byte> d, int width, byte[]? palette)
    {
        int depth = file.BitDepth;
        bool key = file.HasTransparentColor;
        switch (file.ColorType)
        {
            case 6:
                if (depth == 8)
                {
                    s.Slice(0, width * 4).CopyTo(d);
                }
                else
                {
                    for (int i = 0, j = 0; i < width * 4; i++, j += 2)
                        d[i] = To8(s[j], s[j + 1]);
                }

                return;
            case 2:
                if (depth == 8)
                {
                    byte tr = (byte)file.TransparentR, tg = (byte)file.TransparentG, tb = (byte)file.TransparentB;
                    bool keyed = key && file.TransparentR < 256 && file.TransparentG < 256 && file.TransparentB < 256;
                    for (int x = 0, j = 0, k = 0; x < width; x++, j += 3, k += 4)
                    {
                        byte r = s[j], g = s[j + 1], b = s[j + 2];
                        d[k] = r;
                        d[k + 1] = g;
                        d[k + 2] = b;
                        d[k + 3] = keyed && r == tr && g == tg && b == tb ? (byte)0 : (byte)255;
                    }
                }
                else
                {
                    for (int x = 0, j = 0, k = 0; x < width; x++, j += 6, k += 4)
                    {
                        int r = s[j] << 8 | s[j + 1], g = s[j + 2] << 8 | s[j + 3], b = s[j + 4] << 8 | s[j + 5];
                        d[k] = To8(r);
                        d[k + 1] = To8(g);
                        d[k + 2] = To8(b);
                        d[k + 3] = key && r == file.TransparentR && g == file.TransparentG && b == file.TransparentB ? (byte)0 : (byte)255;
                    }
                }

                return;
            case 4:
                if (depth == 8)
                {
                    for (int x = 0, j = 0, k = 0; x < width; x++, j += 2, k += 4)
                    {
                        d[k] = d[k + 1] = d[k + 2] = s[j];
                        d[k + 3] = s[j + 1];
                    }
                }
                else
                {
                    for (int x = 0, j = 0, k = 0; x < width; x++, j += 4, k += 4)
                    {
                        d[k] = d[k + 1] = d[k + 2] = To8(s[j], s[j + 1]);
                        d[k + 3] = To8(s[j + 2], s[j + 3]);
                    }
                }

                return;
            case 0:
                if (depth == 16)
                {
                    for (int x = 0, j = 0, k = 0; x < width; x++, j += 2, k += 4)
                    {
                        int v = s[j] << 8 | s[j + 1];
                        d[k] = d[k + 1] = d[k + 2] = To8(v);
                        d[k + 3] = key && v == file.TransparentR ? (byte)0 : (byte)255;
                    }
                }
                else
                {
                    int mask = (1 << depth) - 1;
                    int scale = 255 / mask;
                    int transparent = key ? file.TransparentR & mask : -1;
                    for (int x = 0, k = 0; x < width; x++, k += 4)
                    {
                        int v = Sample(s, x, depth, mask);
                        d[k] = d[k + 1] = d[k + 2] = (byte)(v * scale);
                        d[k + 3] = v == transparent ? (byte)0 : (byte)255;
                    }
                }

                return;
            default: // 3: palette, already expanded to RGBA with tRNS applied.
                {
                    Span<uint> target = MemoryMarshal.Cast<byte, uint>(d);
                    ReadOnlySpan<uint> entries = MemoryMarshal.Cast<byte, uint>(palette.AsSpan());
                    if (depth == 8)
                    {
                        for (int x = 0; x < width; x++)
                            target[x] = entries[s[x]];
                    }
                    else
                    {
                        int mask = (1 << depth) - 1;
                        for (int x = 0; x < width; x++)
                            target[x] = entries[Sample(s, x, depth, mask)];
                    }

                    return;
                }
        }
    }

    private static int Sample(ReadOnlySpan<byte> s, int x, int depth, int mask)
    {
        int bit = x * depth;
        return (s[bit >> 3] >> (8 - depth - (bit & 7))) & mask;
    }

    /// <summary>A 16-bit sample rounded to 8 bits: round(v / 257).</summary>
    private static byte To8(int v) => (byte)((v * 255 + 32767) / 65535);

    private static byte To8(byte high, byte low) => To8(high << 8 | low);

    /// <summary>
    /// The palette as 256 RGBA entries (straight alpha): the PLTE colours with the tRNS alphas; entries the palette
    /// does not have are opaque black, as browsers show out-of-range indices.
    /// </summary>
    public static byte[] ExpandPalette(PngFile file)
    {
        var entries = new byte[256 * 4];
        byte[] palette = file.Palette!;
        int count = palette.Length / 3;
        for (int i = 0; i < 256; i++)
        {
            if (i < count)
            {
                entries[i * 4] = palette[i * 3];
                entries[i * 4 + 1] = palette[i * 3 + 1];
                entries[i * 4 + 2] = palette[i * 3 + 2];
            }

            entries[i * 4 + 3] = file.PaletteAlpha is { } alpha && i < alpha.Length ? alpha[i] : (byte)255;
        }

        return entries;
    }
}
