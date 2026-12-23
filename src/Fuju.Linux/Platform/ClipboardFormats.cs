using System.Text;
using Fuju.Imaging;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>How the clipboard's formats other than plain text are read on Linux, where Wayland and X11 name them by MIME type.</summary>
internal static class ClipboardFormats
{
    /// <summary>
    /// The image types searched for on another application's clipboard, in preference order: PNG as it is, then
    /// the formats the platform decoder turns into PNG.
    /// </summary>
    public static readonly string[] ImageTypes =
        ["image/png", "image/x-png", "image/webp", "image/jpeg", "image/jpg", "image/gif"];

    /// <summary>The MIME types with which Linux file managers copy files: URI lists, GNOME's copy/cut list, or a path.</summary>
    public static readonly string[] FileListTypes = ["text/uri-list", "x-special/gnome-copied-files", "text/plain", "text/plain;charset=utf-8"];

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

    /// <summary>Whether a MIME type is one with which Linux file managers copy files.</summary>
    public static bool IsFileList(string mimeType)
    {
        if (IsPlainText(mimeType))
            return true;
        foreach (string type in FileListTypes)
        {
            if (string.Equals(type, mimeType, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Reads clipboard data of an image type or a file list and returns the first image as PNG; null for none.</summary>
    public static byte[]? ContentToPng(byte[] data, string mimeType, CancellationToken cancellationToken)
    {
        if (IsImage(mimeType))
            return ImageToPng(data, mimeType, cancellationToken);
        return IsFileList(mimeType) ? FileListToPng(Decode(data), cancellationToken) : null;
    }

    /// <summary>
    /// The first image file in a copied file list (a <c>file://</c> URI list, GNOME's copy/cut list or a path) as
    /// PNG; null when the list holds no readable image file.
    /// </summary>
    public static byte[]? FileListToPng(string list, CancellationToken cancellationToken)
    {
        foreach (string raw in list.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#' || line == "copy" || line == "cut")
                continue;
            string? path = LocalPath(line);
            if (path is null || ClipboardImage.MimeTypeOfFile(path) is not { } mime)
                continue;
            try
            {
                byte[] data = File.ReadAllBytes(path);
                byte[]? png = ImageToPng(data, mime, cancellationToken);
                if (png is not null)
                    return png;
            }
            catch (IOException)
            {
                // The file went away or cannot be read; try the next entry.
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (ArgumentException)
            {
            }
        }

        return null;
    }

    private static string? LocalPath(string line)
    {
        if (line.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(line, UriKind.Absolute, out Uri? uri) && uri.IsFile ? uri.LocalPath : null;
        return Path.IsPathRooted(line) ? line : null;
    }

    /// <summary>Decodes a format's bytes as text, when the read completes; null when it gave none.</summary>
    public static async Task<string?> ReadText(Task<byte[]?> bytes)
    {
        byte[]? data = await bytes.ConfigureAwait(true);
        return data is null ? null : Decode(data);
    }

    /// <summary>Decodes a format's bytes as text, waiting with a cancellation token; null when it gave none.</summary>
    public static async Task<string?> ReadText(Task<byte[]?> bytes, CancellationToken cancellationToken)
    {
        byte[]? data = await (cancellationToken.CanBeCanceled ? bytes.WaitAsync(cancellationToken) : bytes).ConfigureAwait(true);
        return data is null ? null : Decode(data);
    }

    /// <summary>Reads the first offered image type or file list (Wayland): null when none is offered or its read gave nothing.</summary>
    public static async Task<byte[]?> ReadImage(Task<byte[]?> bytes, string mimeType, CancellationToken cancellationToken)
    {
        byte[]? data = await bytes.ConfigureAwait(true);
        return data is null ? null : ContentToPng(data, mimeType, cancellationToken);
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
