using System.Buffers.Binary;
using System.IO.Compression;
using Fuju.Imaging.Png;

namespace Fuju.Tests.Imaging;

/// <summary>Finds the test data and writes PNG files for the decoder tests.</summary>
internal static class PngTestSupport
{
    private static string? s_data;

    /// <summary>
    /// The test data: the part of tests/data that the test project copies into data/ next to the test assembly (JIT)
    /// or the Native AOT test executable.
    /// </summary>
    public static string DataDirectory => s_data ??= Find();

    private static string Find()
    {
        string directory = System.IO.Path.Combine(AppContext.BaseDirectory, "data");
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"The test data was not found at {directory}; the test project copies it there when it builds.");
        return directory;
    }

    /// <summary>Writes PNG files: IHDR, optional chunks, image data filtered with one filter type, IEND.</summary>
    public sealed class Writer
    {
        private readonly MemoryStream _out = new();

        public Writer() => _out.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);

        public Writer Header(int width, int height, int bitDepth, int colorType, bool interlaced = false)
        {
            var body = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(body, width);
            BinaryPrimitives.WriteInt32BigEndian(body.AsSpan(4), height);
            body[8] = (byte)bitDepth;
            body[9] = (byte)colorType;
            body[12] = interlaced ? (byte)1 : (byte)0;
            return Chunk("IHDR", body);
        }

        public Writer Chunk(string type, ReadOnlySpan<byte> body)
        {
            Span<byte> head = stackalloc byte[8];
            BinaryPrimitives.WriteInt32BigEndian(head, body.Length);
            System.Text.Encoding.ASCII.GetBytes(type, head.Slice(4));
            _out.Write(head);
            _out.Write(body);
            var crcInput = new byte[4 + body.Length];
            head.Slice(4).CopyTo(crcInput);
            body.CopyTo(crcInput.AsSpan(4));
            Span<byte> crc = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(crc, PngCrc.Compute(crcInput));
            _out.Write(crc);
            return this;
        }

        /// <summary>zlib data of non-interlaced 8-bit rows of <paramref name="bytesPerPixel"/> bytes, each row with the given filter.</summary>
        public static byte[] Compress(ReadOnlySpan<byte> pixels, int width, int height, int bytesPerPixel, int filter, CompressionLevel level = CompressionLevel.Optimal)
        {
            int stride = width * bytesPerPixel;
            var filtered = new byte[(stride + 1) * height];
            for (int y = 0; y < height; y++)
            {
                ReadOnlySpan<byte> row = pixels.Slice(y * stride, stride);
                ReadOnlySpan<byte> up = y > 0 ? pixels.Slice((y - 1) * stride, stride) : default;
                Span<byte> target = filtered.AsSpan(y * (stride + 1), stride + 1);
                target[0] = (byte)filter;
                for (int i = 0; i < stride; i++)
                {
                    int a = i >= bytesPerPixel ? row[i - bytesPerPixel] : 0;
                    int b = y > 0 ? up[i] : 0;
                    int c = y > 0 && i >= bytesPerPixel ? up[i - bytesPerPixel] : 0;
                    int predicted = filter switch
                    {
                        1 => a,
                        2 => b,
                        3 => (a + b) >> 1,
                        4 => Paeth(a, b, c),
                        _ => 0,
                    };
                    target[i + 1] = (byte)(row[i] - predicted);
                }
            }

            using var output = new MemoryStream();
            using (var zlib = new ZLibStream(output, level, leaveOpen: true))
                zlib.Write(filtered);
            return output.ToArray();
        }

        private static int Paeth(int a, int b, int c)
        {
            int pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - 2 * c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        public Writer Data(byte[] zlib) => Chunk("IDAT", zlib);

        public byte[] End()
        {
            Chunk("IEND", []);
            return _out.ToArray();
        }

        /// <summary>An 8-bit RGBA PNG of the pixels.</summary>
        public static byte[] Rgba(byte[] pixels, int width, int height, int filter = 4, CompressionLevel level = CompressionLevel.Optimal) =>
            new Writer().Header(width, height, 8, 6).Data(Compress(pixels, width, height, 4, filter, level)).End();

        /// <summary>An 8-bit RGB PNG of the pixels.</summary>
        public static byte[] Rgb(byte[] pixels, int width, int height, int filter = 4, CompressionLevel level = CompressionLevel.Optimal) =>
            new Writer().Header(width, height, 8, 2).Data(Compress(pixels, width, height, 3, filter, level)).End();
    }
}
