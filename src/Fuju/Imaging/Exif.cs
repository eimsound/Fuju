using System.Buffers.Binary;

namespace Fuju.Imaging;

/// <summary>Reads the orientation tag from EXIF data, for decoders that do not apply it themselves.</summary>
internal static class Exif
{
    private const ushort OrientationTag = 0x0112;

    /// <summary>The EXIF orientation (1 to 8) of a JPEG file, from its first APP1 "Exif" segment; 1 if none.</summary>
    public static int JpegOrientation(ReadOnlySpan<byte> jpeg)
    {
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8)
            return 1;
        int i = 2;
        while (i + 4 <= jpeg.Length)
        {
            if (jpeg[i] != 0xFF)
                return 1;
            byte marker = jpeg[i + 1];
            if (marker == 0xFF)
            {
                i++; // Fill byte.
                continue;
            }

            if (marker is 0xD9 or 0xDA)
                return 1; // End of image or start of scan: no more metadata.
            if (marker is >= 0xD0 and <= 0xD7 or 0x01)
            {
                i += 2;
                continue;
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(jpeg.Slice(i + 2));
            if (length < 2 || i + 2 + length > jpeg.Length)
                return 1;
            ReadOnlySpan<byte> segment = jpeg.Slice(i + 4, length - 2);
            if (marker == 0xE1 && segment.Length > 6 && segment.StartsWith("Exif\0\0"u8))
                return TiffOrientation(segment.Slice(6));
            i += 2 + length;
        }

        return 1;
    }

    /// <summary>The orientation in a TIFF-structured EXIF block (from "II*\0" or "MM\0*"); 1 if none or damaged.</summary>
    public static int TiffOrientation(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8)
            return 1;
        bool little;
        if (tiff[0] == 'I' && tiff[1] == 'I')
            little = true;
        else if (tiff[0] == 'M' && tiff[1] == 'M')
            little = false;
        else
            return 1;
        if (U16(tiff, 2, little) != 42)
            return 1;
        uint ifd = U32(tiff, 4, little);
        if (ifd > (uint)tiff.Length - 2)
            return 1;
        int count = U16(tiff, (int)ifd, little);
        int entry = (int)ifd + 2;
        for (int n = 0; n < count && entry + 12 <= tiff.Length; n++, entry += 12)
        {
            if (U16(tiff, entry, little) != OrientationTag)
                continue;
            int type = U16(tiff, entry + 2, little);
            int value = type == 3 ? U16(tiff, entry + 8, little) : type == 4 ? (int)U32(tiff, entry + 8, little) : 1;
            return value is >= 1 and <= 8 ? value : 1;
        }

        return 1;
    }

    private static int U16(ReadOnlySpan<byte> data, int at, bool little) =>
        little ? BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(at)) : BinaryPrimitives.ReadUInt16BigEndian(data.Slice(at));

    private static uint U32(ReadOnlySpan<byte> data, int at, bool little) =>
        little ? BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(at)) : BinaryPrimitives.ReadUInt32BigEndian(data.Slice(at));
}
