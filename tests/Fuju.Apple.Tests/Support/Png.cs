using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Fuju.Apple.Tests.Support;

/// <summary>
/// Writes and reads 8-bit RGBA PNG files with the BCL's <see cref="ZLibStream"/>: one IHDR, one IDAT
/// and an IEND chunk, every row with filter type 0. Enough for images that tests write and read back.
/// </summary>
internal static class Png
{
    private static readonly byte[] Signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>Encodes straight-alpha RGBA rows, top to bottom.</summary>
    public static byte[] Encode(int width, int height, ReadOnlySpan<byte> rgba)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(rgba.Length, width * height * 4, nameof(rgba));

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
        WriteChunk(output, "IHDR", header);

        using (var compressed = new MemoryStream())
        {
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                {
                    zlib.WriteByte(0);
                    zlib.Write(rgba.Slice(y * stride, stride));
                }
            }

            WriteChunk(output, "IDAT", compressed.ToArray());
        }

        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>Converts the premultiplied pixels a renderer reads back to the straight alpha PNG stores.</summary>
    public static byte[] Unpremultiply(ReadOnlySpan<byte> premultiplied)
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

    /// <summary>Decodes a file written by <see cref="Encode"/>, checking every chunk's CRC.</summary>
    public static (int Width, int Height, byte[] Rgba) Decode(ReadOnlySpan<byte> file)
    {
        if (!file.StartsWith(Signature))
            throw new InvalidDataException("Not a PNG file.");
        int width = 0, height = 0;
        using var idat = new MemoryStream();
        int at = Signature.Length;
        while (at < file.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file[at..]);
            ReadOnlySpan<byte> typeAndData = file.Slice(at + 4, 4 + length);
            uint crc = BinaryPrimitives.ReadUInt32BigEndian(file[(at + 8 + length)..]);
            if (Crc(typeAndData) != crc)
                throw new InvalidDataException("Bad chunk CRC.");
            string type = Encoding.ASCII.GetString(typeAndData[..4]);
            ReadOnlySpan<byte> data = typeAndData[4..];
            if (type == "IHDR")
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                if (data[8] != 8 || data[9] != 6 || data[12] != 0)
                    throw new InvalidDataException("Only 8-bit RGBA without interlacing is supported.");
            }
            else if (type == "IDAT")
            {
                idat.Write(data);
            }

            at += 12 + length;
        }

        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        byte[] rgba = new byte[width * height * 4];
        int stride = width * 4;
        byte[] row = new byte[stride + 1];
        for (int y = 0; y < height; y++)
        {
            zlib.ReadExactly(row);
            if (row[0] != 0)
                throw new InvalidDataException("Only filter type 0 is supported.");
            row.AsSpan(1).CopyTo(rgba.AsSpan(y * stride));
        }

        return (width, height, rgba);
    }

    private static void WriteChunk(Stream output, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);

        byte[] typeAndData = new byte[4 + data.Length];
        Encoding.ASCII.GetBytes(type, typeAndData);
        data.CopyTo(typeAndData.AsSpan(4));
        output.Write(typeAndData);

        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc(typeAndData));
        output.Write(crc);
    }

    /// <summary>The CRC-32 of ISO 3309 that PNG uses (reflected polynomial 0xEDB88320).</summary>
    internal static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in bytes)
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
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
