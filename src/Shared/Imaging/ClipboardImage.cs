using System.Buffers.Binary;
using System.IO.Compression;
using Fuju.Imaging;

namespace Fuju.Platform;

/// <summary>
/// Turns the images a clipboard holds into PNG, and checks the PNG an application copies, for the platform
/// implementations. Compiled into each platform assembly that copies images.
/// </summary>
internal static class ClipboardImage
{
    private static readonly uint[] s_crcTable = BuildCrcTable();

    /// <summary>The image MIME type a path's extension names (PNG, JPEG, WebP or GIF), or null for another file.</summary>
    public static string? MimeTypeOfFile(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        _ => null,
    };

    /// <summary>Whether a path names an image file the platform decoders read (PNG, JPEG, WebP or GIF).</summary>
    public static bool IsImageFile(string path) => MimeTypeOfFile(path) is not null;

    /// <summary>Whether the bytes are a complete PNG whose chunks and header a decoder accepts.</summary>
    public static bool IsPng(ReadOnlySpan<byte> data)
    {
        if (!PngDecoder.IsPng(data))
            return false;
        try
        {
            _ = new PngDecoder().ReadInfo(data);
            return true;
        }
        catch (ImageDecodeException)
        {
            return false;
        }
    }

    /// <summary>Encodes straight-alpha RGBA pixels, rows top to bottom, as an 8-bit RGBA PNG.</summary>
    public static byte[] EncodePng(int width, int height, ReadOnlySpan<byte> straightRgba)
    {
        if (width <= 0 || height <= 0 || straightRgba.Length != width * height * 4)
            throw new ArgumentException("The pixels must be width * height * 4 bytes.", nameof(straightRgba));
        byte[] signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];
        using var output = new MemoryStream();
        output.Write(signature);

        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;
        header[9] = 6;
        header[10] = 0;
        header[11] = 0;
        header[12] = 0;
        WriteChunk(output, "IHDR"u8, header);

        using (var compressed = new MemoryStream())
        {
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                {
                    zlib.WriteByte(0);
                    zlib.Write(straightRgba.Slice(y * stride, stride));
                }
            }

            WriteChunk(output, "IDAT"u8, compressed.ToArray());
        }

        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    /// <summary>Converts premultiplied RGBA pixels to straight alpha, as PNG stores them.</summary>
    public static byte[] Unpremultiply(ReadOnlySpan<byte> premultiplied)
    {
        var straight = new byte[premultiplied.Length];
        for (int i = 0; i + 3 < premultiplied.Length; i += 4)
        {
            byte a = premultiplied[i + 3];
            straight[i + 3] = a;
            if (a == 255)
            {
                straight[i] = premultiplied[i];
                straight[i + 1] = premultiplied[i + 1];
                straight[i + 2] = premultiplied[i + 2];
            }
            else if (a != 0)
            {
                straight[i] = (byte)Math.Min(255, (premultiplied[i] * 255 + a / 2) / a);
                straight[i + 1] = (byte)Math.Min(255, (premultiplied[i + 1] * 255 + a / 2) / a);
                straight[i + 2] = (byte)Math.Min(255, (premultiplied[i + 2] * 255 + a / 2) / a);
            }
        }

        return straight;
    }

    /// <summary>A decoded image's first frame as a straight-alpha PNG.</summary>
    public static byte[] EncodePng(DecodedImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        byte[] pixels = Unpremultiply(image.Frames[0].Pixels);
        return EncodePng(image.Width, image.Height, pixels);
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
        BinaryPrimitives.WriteUInt32BigEndian(crc, ComputeCrc(typeAndData));
        output.Write(crc);
    }

    private static uint ComputeCrc(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in bytes)
            crc = s_crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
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
