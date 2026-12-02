using System.Buffers.Binary;

namespace Fuju.Imaging.Png;

/// <summary>An APNG frame's control chunk and where its image data is.</summary>
internal sealed class ApngFrame
{
    public int Width;
    public int Height;
    public int Left;
    public int Top;
    public int DelayMilliseconds;
    public FrameDisposal Disposal;
    public FrameBlend Blend;

    /// <summary>The image data: offsets and lengths of the zlib data in the file (fdAT data after its sequence number).</summary>
    public readonly List<(int Offset, int Length)> Data = [];
}

/// <summary>
/// A PNG file's structure, read from its chunks: the header, the colour information and where the image data is.
/// Reading checks the signature, every chunk's bounds, critical chunks' CRCs and the header's values; it never
/// inflates anything.
/// </summary>
internal sealed class PngFile
{
    /// <summary>The largest image the decoder accepts, in pixels: 2^28, 1 GiB of RGBA.</summary>
    public const long MaxPixels = 1L << 28;

    private static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    public int Width;
    public int Height;
    public int BitDepth;
    public int ColorType;
    public bool Interlaced;

    /// <summary>RGB triples, or null.</summary>
    public byte[]? Palette;

    /// <summary>Alpha per palette entry (tRNS for colour type 3); entries past its end are opaque.</summary>
    public byte[]? PaletteAlpha;

    /// <summary>tRNS for colour types 0 and 2: the transparent grey or RGB sample values, at the file's bit depth.</summary>
    public bool HasTransparentColor;
    public ushort TransparentR;
    public ushort TransparentG;
    public ushort TransparentB;

    /// <summary>gAMA times 100,000, or 0.</summary>
    public int Gamma;

    /// <summary>cHRM: white x, y, red x, y, green x, y, blue x, y, each times 100,000; null if absent.</summary>
    public int[]? Chromaticities;

    public bool HasSrgb;

    /// <summary>The iCCP profile, still zlib-compressed: offset and length in the file; length 0 if absent.</summary>
    public int IccOffset;
    public int IccLength;

    /// <summary>The EXIF orientation from eXIf, 1 if none.</summary>
    public int Orientation = 1;

    /// <summary>The IDAT data: offsets and lengths in the file.</summary>
    public readonly List<(int Offset, int Length)> ImageData = [];

    /// <summary>APNG: the frames, in order, or empty for a still image (or a damaged animation, which shows as still).</summary>
    public readonly List<ApngFrame> Frames = [];

    /// <summary>APNG: whether the IDAT image is the first frame (its fcTL came before IDAT) rather than a default image.</summary>
    public bool ImageDataIsFirstFrame;

    /// <summary>APNG: how many times the animation plays; 0 for forever.</summary>
    public int Plays = 1;

    public int Channels => ColorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };

    public int BitsPerPixel => Channels * BitDepth;

    public bool IsAnimated => Frames.Count > 1;

    public static bool HasSignature(ReadOnlySpan<byte> data) => data.StartsWith(Signature);

    /// <summary>Reads a file's chunks. <paramref name="headerOnly"/> stops after the header (and checks nothing else).</summary>
    public static PngFile Read(ReadOnlySpan<byte> data, bool headerOnly)
    {
        if (!HasSignature(data))
            throw new ImageDecodeException("The data is not a PNG file: the signature is wrong.");
        var file = new PngFile();
        int at = Signature.Length;
        bool sawHeader = false, sawEnd = false, sawImageData = false, imageDataEnded = false;
        int declaredFrames = 0;
        int expectedSequence = 0;
        bool animationBroken = false;
        ApngFrame? frame = null;

        while (at < data.Length)
        {
            if (data.Length - at < 12)
                throw new ImageDecodeException("The PNG file is truncated.");
            uint length = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(at));
            if (length > int.MaxValue || length > (uint)(data.Length - at - 12))
                throw new ImageDecodeException("The PNG file is truncated or a chunk length is invalid.");
            ReadOnlySpan<byte> type = data.Slice(at + 4, 4);
            int dataOffset = at + 8;
            ReadOnlySpan<byte> body = data.Slice(dataOffset, (int)length);
            uint storedCrc = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(dataOffset + (int)length));
            for (int i = 0; i < 4; i++)
            {
                byte c = type[i];
                if (c is not (>= (byte)'A' and <= (byte)'Z' or >= (byte)'a' and <= (byte)'z'))
                    throw new ImageDecodeException("The PNG file has a chunk with an invalid type.");
            }

            bool critical = (type[0] & 0x20) == 0;
            bool crcOk = PngCrc.Compute(data.Slice(at + 4, (int)length + 4)) == storedCrc;
            at = dataOffset + (int)length + 4;
            if (!crcOk)
            {
                if (critical)
                    throw new ImageDecodeException("The PNG file is damaged: a critical chunk's CRC is wrong.");
                continue; // A damaged ancillary chunk is ignored, as libpng does.
            }

            if (!sawHeader)
            {
                if (!type.SequenceEqual("IHDR"u8))
                    throw new ImageDecodeException("The PNG file does not start with IHDR.");
                file.ReadHeader(body);
                sawHeader = true;
                if (headerOnly)
                    return file;
                continue;
            }

            if (type.SequenceEqual("IDAT"u8))
            {
                if (imageDataEnded)
                    throw new ImageDecodeException("The PNG file's IDAT chunks are not consecutive.");
                if (file.ColorType == 3 && file.Palette is null)
                    throw new ImageDecodeException("The PNG file has no palette.");
                if (!sawImageData && frame is not null)
                    file.ImageDataIsFirstFrame = true;
                sawImageData = true;
                file.ImageData.Add((dataOffset, (int)length));
                continue;
            }

            if (sawImageData)
                imageDataEnded = true;

            if (type.SequenceEqual("IEND"u8))
            {
                sawEnd = true;
                break;
            }
            else if (type.SequenceEqual("PLTE"u8))
            {
                if (length % 3 != 0 || length == 0 || length / 3 > 256 || sawImageData)
                    throw new ImageDecodeException("The PNG file's palette is invalid.");
                if (file.ColorType is 2 or 3 or 6)
                    file.Palette = body.ToArray(); // For types 2 and 6 it is only a suggestion; kept, unused.
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                file.ReadTransparency(body);
            }
            else if (type.SequenceEqual("gAMA"u8))
            {
                if (length == 4)
                    file.Gamma = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(body), int.MaxValue);
            }
            else if (type.SequenceEqual("cHRM"u8))
            {
                if (length == 32)
                {
                    var values = new int[8];
                    for (int i = 0; i < 8; i++)
                        values[i] = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(body.Slice(i * 4)), int.MaxValue);
                    file.Chromaticities = values;
                }
            }
            else if (type.SequenceEqual("sRGB"u8))
            {
                file.HasSrgb = length == 1;
            }
            else if (type.SequenceEqual("iCCP"u8))
            {
                int name = body.IndexOf((byte)0);
                if (name is >= 1 and <= 79 && name + 2 <= body.Length && body[name + 1] == 0)
                {
                    file.IccOffset = dataOffset + name + 2;
                    file.IccLength = body.Length - name - 2;
                }
            }
            else if (type.SequenceEqual("eXIf"u8))
            {
                file.Orientation = Exif.TiffOrientation(body);
            }
            else if (type.SequenceEqual("acTL"u8))
            {
                if (length == 8 && !sawImageData)
                {
                    declaredFrames = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(body), int.MaxValue);
                    file.Plays = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(body.Slice(4)), int.MaxValue);
                }
            }
            else if (type.SequenceEqual("fcTL"u8))
            {
                if (declaredFrames == 0 || animationBroken)
                    continue;
                if (length != 26 || BinaryPrimitives.ReadUInt32BigEndian(body) != expectedSequence)
                {
                    animationBroken = true;
                    continue;
                }

                expectedSequence++;
                frame = file.ReadFrameControl(body);
                if (frame is null || (!sawImageData && (frame.Left != 0 || frame.Top != 0 || frame.Width != file.Width || frame.Height != file.Height)))
                {
                    animationBroken = true;
                    continue;
                }

                file.Frames.Add(frame);
            }
            else if (type.SequenceEqual("fdAT"u8))
            {
                if (declaredFrames == 0 || animationBroken)
                    continue;
                if (frame is null || !sawImageData || length < 4 || BinaryPrimitives.ReadUInt32BigEndian(body) != expectedSequence)
                {
                    animationBroken = true;
                    continue;
                }

                expectedSequence++;
                frame.Data.Add((dataOffset + 4, (int)length - 4));
            }
            else if (critical)
            {
                throw new ImageDecodeException("The PNG file has an unknown critical chunk.");
            }
        }

        if (!sawHeader)
            throw new ImageDecodeException("The PNG file is truncated.");
        if (!sawImageData)
            throw new ImageDecodeException("The PNG file has no image data.");
        _ = sawEnd; // A file whose image data is complete decodes without IEND, as browsers do.

        // A damaged or inconsistent animation shows as the still image, as browsers show it.
        bool valid = !animationBroken && declaredFrames > 0 && file.Frames.Count == declaredFrames;
        if (valid)
        {
            for (int i = file.ImageDataIsFirstFrame ? 1 : 0; i < file.Frames.Count; i++)
            {
                if (file.Frames[i].Data.Count == 0)
                    valid = false;
            }
        }

        if (!valid || file.Frames.Count == 0 || (file.Frames.Count == 1 && file.ImageDataIsFirstFrame))
        {
            file.Frames.Clear();
            file.ImageDataIsFirstFrame = false;
            file.Plays = 1;
        }

        return file;
    }

    private void ReadHeader(ReadOnlySpan<byte> body)
    {
        if (body.Length != 13)
            throw new ImageDecodeException("The PNG file's header is invalid.");
        uint width = BinaryPrimitives.ReadUInt32BigEndian(body);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(body.Slice(4));
        if (width == 0 || height == 0 || width > int.MaxValue || height > int.MaxValue)
            throw new ImageDecodeException("The PNG file's size is invalid.");
        if ((long)width * height > MaxPixels)
            throw new ImageDecodeException("The PNG image is too large to decode.");
        Width = (int)width;
        Height = (int)height;
        BitDepth = body[8];
        ColorType = body[9];
        bool valid = ColorType switch
        {
            0 => BitDepth is 1 or 2 or 4 or 8 or 16,
            3 => BitDepth is 1 or 2 or 4 or 8,
            2 or 4 or 6 => BitDepth is 8 or 16,
            _ => false,
        };
        if (!valid || body[10] != 0 || body[11] != 0 || body[12] > 1)
            throw new ImageDecodeException("The PNG file's header has an invalid colour type, bit depth or method.");
        Interlaced = body[12] == 1;
    }

    private void ReadTransparency(ReadOnlySpan<byte> body)
    {
        switch (ColorType)
        {
            case 3:
                if (body.Length <= 256)
                    PaletteAlpha = body.ToArray();
                break;
            case 0 when body.Length == 2:
                HasTransparentColor = true;
                TransparentR = TransparentG = TransparentB = BinaryPrimitives.ReadUInt16BigEndian(body);
                break;
            case 2 when body.Length == 6:
                HasTransparentColor = true;
                TransparentR = BinaryPrimitives.ReadUInt16BigEndian(body);
                TransparentG = BinaryPrimitives.ReadUInt16BigEndian(body.Slice(2));
                TransparentB = BinaryPrimitives.ReadUInt16BigEndian(body.Slice(4));
                break;
        }
    }

    private ApngFrame? ReadFrameControl(ReadOnlySpan<byte> body)
    {
        uint width = BinaryPrimitives.ReadUInt32BigEndian(body.Slice(4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(body.Slice(8));
        uint left = BinaryPrimitives.ReadUInt32BigEndian(body.Slice(12));
        uint top = BinaryPrimitives.ReadUInt32BigEndian(body.Slice(16));
        int numerator = BinaryPrimitives.ReadUInt16BigEndian(body.Slice(20));
        int denominator = BinaryPrimitives.ReadUInt16BigEndian(body.Slice(22));
        byte dispose = body[24], blend = body[25];
        if (width == 0 || height == 0 || left > (uint)Width || top > (uint)Height ||
            width > (uint)Width - left || height > (uint)Height - top || dispose > 2 || blend > 1)
            return null;
        if (denominator == 0)
            denominator = 100;
        return new ApngFrame
        {
            Width = (int)width,
            Height = (int)height,
            Left = (int)left,
            Top = (int)top,
            DelayMilliseconds = ImagePixels.FrameDuration((int)Math.Min(1000L * numerator / denominator, int.MaxValue)),
            Disposal = dispose switch { 1 => FrameDisposal.Background, 2 => FrameDisposal.Previous, _ => FrameDisposal.Keep },
            Blend = blend == 1 ? FrameBlend.Over : FrameBlend.Source,
        };
    }
}
