using System.Text;
using Fuju.Imaging;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>What a read of the first offered one of several types gave: the type as it was asked for, and the bytes.</summary>
internal sealed class ClipboardData(string type, byte[] bytes)
{
    public string Type => type;

    public byte[] Bytes => bytes;
}

/// <summary>How the clipboard's formats other than plain text are read on Linux, where Wayland and X11 name them by MIME type.</summary>
internal static class ClipboardFormats
{
    /// <summary>
    /// The image types searched for on another application's clipboard, in preference order: PNG as it is, then
    /// the formats the platform decoder turns into PNG.
    /// </summary>
    public static readonly string[] ImageTypes =
        ["image/png", "image/x-png", "image/webp", "image/jpeg", "image/jpg", "image/gif"];

    /// <summary>Whether a MIME type names an image that <see cref="ImageTypes"/> reads.</summary>
    public static bool IsImage(string mimeType)
    {
        foreach (string type in ImageTypes)
        {
            if (string.Equals(type, mimeType, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Whether a MIME type is PNG.</summary>
    public static bool IsPng(string mimeType) =>
        string.Equals(mimeType, "image/png", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(mimeType, "image/x-png", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The image data as PNG: PNG data is returned as it is, and another image type is decoded by the platform
    /// decoder and encoded as PNG. The offered MIME type decides how the data is read.
    /// </summary>
    public static byte[]? ImageToPng(byte[] data, string mimeType, CancellationToken cancellationToken)
    {
        if (IsPng(mimeType))
            return data;
        if (!IsImage(mimeType))
            return null;
        try
        {
            DecodedImage image = new NativeImageDecoder().Decode(data, default, cancellationToken);
            return ClipboardImage.EncodePng(image);
        }
        catch (ImageDecodeException)
        {
            return null;
        }
    }

    /// <summary>Decodes a format's bytes as text, when the read completes; null when it gave none.</summary>
    public static async Task<string?> ReadText(Task<byte[]?> bytes)
    {
        byte[]? data = await bytes.ConfigureAwait(true);
        return data is null ? null : Decode(data);
    }

    /// <inheritdoc cref="ReadText(Task{byte[]})"/>
    public static async Task<string?> ReadText(Task<ClipboardData?> read) =>
        await read.ConfigureAwait(true) is { } data ? Decode(data.Bytes) : null;

    /// <summary>The image a read of the first of <see cref="ImageTypes"/> gave, as PNG; null when it gave none.</summary>
    public static async Task<byte[]?> ReadImage(Task<ClipboardData?> read, CancellationToken cancellationToken) =>
        await read.ConfigureAwait(true) is { } data ? ImageToPng(data.Bytes, data.Type, cancellationToken) : null;

    /// <summary>The bytes read for a type, with the type; null when the read gave none.</summary>
    public static async Task<ClipboardData?> OfType(string type, Task<byte[]?> bytes) =>
        await bytes.ConfigureAwait(true) is { } data ? new ClipboardData(type, data) : null;

    /// <summary>Reads the first offered image type (Wayland): null when none is offered or its read gave nothing.</summary>
    public static async Task<byte[]?> ReadImage(Task<byte[]?> bytes, string mimeType, CancellationToken cancellationToken)
    {
        byte[]? data = await bytes.ConfigureAwait(true);
        return data is null ? null : ImageToPng(data, mimeType, cancellationToken);
    }

    /// <summary>
    /// The text of a format as another client wrote it: UTF-16 where a byte order mark begins it (Firefox writes
    /// <c>text/html</c> so, and Chromium reads it so), else UTF-8 without its own mark; a terminating null is dropped.
    /// </summary>
    public static string Decode(ReadOnlySpan<byte> data)
    {
        string text;
        if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
            text = Encoding.Unicode.GetString(data[2..][..((data.Length - 2) & ~1)]);
        else if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
            text = Encoding.BigEndianUnicode.GetString(data[2..][..((data.Length - 2) & ~1)]);
        else
            text = Encoding.UTF8.GetString(data.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? data[3..] : data);
        return text.EndsWith('\0') ? text.TrimEnd('\0') : text;
    }

    /// <summary>Whether an X11 selection's targets, once read, hold any of the atoms wanted (0 matching none).</summary>
    public static async Task<bool> ContainsAny(Task<uint[]?> targets, uint[] wanted)
    {
        uint[]? offered = await targets.ConfigureAwait(true);
        if (offered is null)
            return false;
        foreach (uint atom in wanted)
        {
            if (atom != 0 && Array.IndexOf(offered, atom) >= 0)
                return true;
        }

        return false;
    }

    /// <summary>Whether a MIME type is <c>text/plain</c>, with or without parameters.</summary>
    public static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase)
        && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');
}
