using System.Buffers.Binary;
using System.IO.Compression;

namespace Fuju.Testing;

/// <summary>
/// Reads and writes PNG files with the base class library's <see cref="ZLibStream"/>, for reference images.
/// </summary>
/// <remarks>
/// Writes 8-bit RGBA with straight alpha, one IDAT chunk, filter type 0. Reads 8-bit greyscale, grey with
/// alpha, RGB and RGBA files, non-interlaced, with any of the five row filters, so that reference images
/// re-saved by an image editor still load. A pixel stored with straight alpha <c>a</c> other than 0 or 255
/// can come back one step away after premultiplication; comparisons use a tolerance for that reason too.
/// </remarks>
public static class Png
{
    private static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly uint[] s_crcTable = BuildCrcTable();

    /// <summary>Encodes an image as a PNG file with straight alpha.</summary>
    public static byte[] Encode(Image image)
    {
        ArgumentNullException.ThrowIfNull(image);
        int width = image.Width, height = image.Height;
        byte[] rgba = Unpremultiply(image.Bytes);

        using var output = new MemoryStream();
        output.Write(Signature);

        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;  // bit depth
        header[9] = 6;  // colour type: truecolour with alpha
        header[10] = 0; // deflate
        header[11] = 0; // adaptive filtering
        header[12] = 0; // no interlace
        WriteChunk(output, "IHDR"u8, header);

        using (var compressed = new MemoryStream())
        {
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                {
                    zlib.WriteByte(0);
                    zlib.Write(rgba, y * stride, stride);
                }
            }

            WriteChunk(output, "IDAT"u8, compressed.ToArray());
        }

        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    /// <summary>Decodes a PNG file into a premultiplied image, checking every chunk's CRC.</summary>
    /// <exception cref="InvalidDataException">The file is not a PNG file of a supported kind.</exception>
    public static Image Decode(ReadOnlySpan<byte> file)
    {
        if (file.Length < Signature.Length || !file.StartsWith(Signature))
            throw new InvalidDataException("Not a PNG file.");

        int width = 0, height = 0, channels = 0;
        bool sawHeader = false;
        using var idat = new MemoryStream();
        int at = Signature.Length;
        while (at + 12 <= file.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file[at..]);
            if (length < 0 || at + 12 + length > file.Length)
                throw new InvalidDataException("A chunk runs past the end of the file.");
            ReadOnlySpan<byte> typeAndData = file.Slice(at + 4, 4 + length);
            uint crc = BinaryPrimitives.ReadUInt32BigEndian(file[(at + 8 + length)..]);
            if (Crc(typeAndData) != crc)
                throw new InvalidDataException("A chunk's CRC does not match.");
            ReadOnlySpan<byte> type = typeAndData[..4];
            ReadOnlySpan<byte> data = typeAndData[4..];
            if (type.SequenceEqual("IHDR"u8))
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                channels = data[9] switch
                {
                    0 => 1,
                    2 => 3,
                    4 => 2,
                    6 => 4,
                    _ => 0,
                };
                if (data[8] != 8 || channels == 0 || data[12] != 0)
                    throw new InvalidDataException("Only 8-bit greyscale, RGB and RGBA files without interlacing are supported.");
                sawHeader = true;
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                idat.Write(data);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                break;
            }

            at += 12 + length;
        }

        if (!sawHeader)
            throw new InvalidDataException("The file has no header chunk.");

        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        int stride = width * channels;
        byte[] previous = new byte[stride];
        byte[] row = new byte[stride + 1];
        byte[] rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            zlib.ReadExactly(row);
            Unfilter(row[0], row.AsSpan(1), previous, channels);
            Span<byte> current = row.AsSpan(1);
            for (int x = 0; x < width; x++)
            {
                int s = x * channels, d = (y * width + x) * 4;
                (byte r, byte g, byte b, byte a) = channels switch
                {
                    1 => (current[s], current[s], current[s], (byte)255),
                    2 => (current[s], current[s], current[s], current[s + 1]),
                    3 => (current[s], current[s + 1], current[s + 2], (byte)255),
                    _ => (current[s], current[s + 1], current[s + 2], current[s + 3]),
                };
                rgba[d] = Premultiply(r, a);
                rgba[d + 1] = Premultiply(g, a);
                rgba[d + 2] = Premultiply(b, a);
                rgba[d + 3] = a;
            }

            current.CopyTo(previous);
        }

        return new Image(width, height, rgba);
    }

    /// <summary>The CRC-32 of ISO 3309 that PNG uses (reflected polynomial 0xEDB88320).</summary>
    public static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in bytes)
            crc = s_crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static void Unfilter(byte filter, Span<byte> row, ReadOnlySpan<byte> previous, int bpp)
    {
        switch (filter)
        {
            case 0:
                return;
            case 1:
                for (int i = bpp; i < row.Length; i++)
                    row[i] += row[i - bpp];
                return;
            case 2:
                for (int i = 0; i < row.Length; i++)
                    row[i] += previous[i];
                return;
            case 3:
                for (int i = 0; i < row.Length; i++)
                    row[i] += (byte)(((i >= bpp ? row[i - bpp] : 0) + previous[i]) >> 1);
                return;
            case 4:
                for (int i = 0; i < row.Length; i++)
                {
                    int a = i >= bpp ? row[i - bpp] : 0, b = previous[i], c = i >= bpp ? previous[i - bpp] : 0;
                    int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                    row[i] += (byte)(pa <= pb && pa <= pc ? a : pb <= pc ? b : c);
                }

                return;
            default:
                throw new InvalidDataException("Unknown row filter.");
        }
    }

    private static byte Premultiply(byte value, byte alpha) => alpha == 255 ? value : (byte)((value * alpha + 127) / 255);

    private static byte[] Unpremultiply(ReadOnlySpan<byte> premultiplied)
    {
        byte[] straight = new byte[premultiplied.Length];
        for (int i = 0; i < premultiplied.Length; i += 4)
        {
            byte a = premultiplied[i + 3];
            straight[i + 3] = a;
            for (int c = 0; c < 3; c++)
                straight[i + c] = a is 0 or 255 ? premultiplied[i + c] : (byte)Math.Min(255, (premultiplied[i + c] * 255 + a / 2) / a);
        }

        return straight;
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);

        byte[] typeAndData = new byte[4 + data.Length];
        type.CopyTo(typeAndData);
        data.CopyTo(typeAndData.AsSpan(4));
        output.Write(typeAndData);

        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc(typeAndData));
        output.Write(crc);
    }

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }

        return table;
    }
}
