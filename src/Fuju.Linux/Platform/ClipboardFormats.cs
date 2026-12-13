using System.Text;

namespace Fuju.Linux.Platform;

/// <summary>How the clipboard's formats other than plain text are read on Linux, where Wayland and X11 name them by MIME type.</summary>
internal static class ClipboardFormats
{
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
