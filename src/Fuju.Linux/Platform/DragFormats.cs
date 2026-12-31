using System.Text;
using Fuju.Linux.Portal;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>
/// How the core's <see cref="DataFormat"/>s travel on Linux, where both Wayland data offers and X11's XDND name
/// their types by MIME type (X11 by atoms of the same names): which types a drag's formats become, which formats a
/// list of types offers, and how the bytes of each are read and written.
/// </summary>
/// <remarks>
/// <para>
/// <b>Text</b> is <c>text/plain;charset=utf-8</c>, also offered and read as <c>UTF8_STRING</c> and <c>text/plain</c>
/// (X11 clients that predate MIME names), with <c>STRING</c> read as Latin-1. <b>Files</b> are <c>text/uri-list</c>
/// with <c>file://</c> URIs, one per line, percent-encoded (RFC 2483, as every file manager writes them); a URI of
/// another scheme or host is skipped. <b>URLs</b> are <c>text/x-moz-url</c> (UTF-16, the URL then a title on the next
/// line, what browsers drag) or <c>_NETSCAPE_URL</c>, read from <c>text/uri-list</c>'s first entry when neither is
/// there; a drag this process starts writes a URL as <c>text/x-moz-url</c>, and as <c>text/uri-list</c> when it carries
/// no files. Because <c>text/uri-list</c> carries both, a drag offering it shows <see cref="DataFormat.Files"/>
/// whether or not its URIs are files, and a read of files from a list of web links gives none. Files also travel as a
/// key of the document portal (<see cref="FileTransfer"/>), offered before the URIs and read in their place, since a
/// path may be out of a sandbox's reach.
/// </para>
/// <para>
/// <b>Custom formats</b> are <c>application/x-&lt;name&gt;</c> for a reverse-DNS name (<c>com.example.card</c> is
/// <c>application/x-com.example.card</c>); a name that is itself a MIME type (it contains a slash, <c>image/png</c>) is
/// used as is. Going the other way, every offered type that is not one of the above or a protocol's own
/// (<c>TARGETS</c>, <c>MULTIPLE</c>, ...) becomes a custom format: <c>application/x-&lt;name&gt;</c> as
/// <c>&lt;name&gt;</c>, any other type under its MIME name.
/// </para>
/// <para>
/// <b>Drags of this process</b> also offer <see cref="LocalToken"/>, a type named after the process, by which a window
/// of the same process recognises them where the protocol does not say who the source is (Wayland). It carries no
/// data and is never shown as a format.
/// </para>
/// </remarks>
internal static class DragFormats
{
    public const string TextUtf8 = "text/plain;charset=utf-8";
    public const string Utf8String = "UTF8_STRING";
    public const string TextPlain = "text/plain";
    public const string Latin1String = "STRING";
    public const string UriList = "text/uri-list";
    public const string MozUrl = "text/x-moz-url";
    public const string NetscapeUrl = "_NETSCAPE_URL";

    /// <summary>
    /// The type of a source that writes its file where the target says (the X Direct Save Protocol): only X11 has the
    /// window properties it needs.
    /// </summary>
    public const string DirectSave = "XdndDirectSave0";
    public const string CustomPrefix = "application/x-";

    /// <summary>Text types in the order they are read.</summary>
    private static readonly string[] s_textTypes = [TextUtf8, Utf8String, TextPlain, "text/plain;charset=UTF-8", "TEXT", Latin1String];

    private static string? s_localToken;

    /// <summary>The type every drag of this process offers (see the remarks).</summary>
    public static string LocalToken => s_localToken ??= "application/x-dev.fuju.drag-" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The formats a list of offered types carries, in the order <see cref="IPlatformDragData.Formats"/> gives them.</summary>
    /// <param name="types">The offered types.</param>
    /// <param name="directSave">Whether a file can be read through <see cref="DirectSave"/>.</param>
    public static DataFormat[] FormatsOf(string[] types, bool directSave = false)
    {
        bool text = false, url = false, files = false;
        int custom = 0;
        foreach (string type in types)
        {
            if (IsText(type))
                text = true;
            else if (type is MozUrl or NetscapeUrl)
                url = true;
            else if (type == UriList || FileTransfer.IsType(type) || (directSave && type == DirectSave))
                files = true;
            else if (!IsProtocolType(type))
                custom++;
        }

        var formats = new List<DataFormat>((text ? 1 : 0) + (url ? 1 : 0) + (files ? 1 : 0) + custom);
        if (text)
            formats.Add(DataFormat.Text);
        if (url)
            formats.Add(DataFormat.Url);
        if (files)
            formats.Add(DataFormat.Files);
        foreach (string type in types)
        {
            if (IsText(type) || type is MozUrl or NetscapeUrl or UriList || FileTransfer.IsType(type) || (directSave && type == DirectSave) || IsProtocolType(type))
                continue;
            DataFormat format = DataFormat.Custom(CustomName(type));
            if (!formats.Contains(format))
                formats.Add(format);
        }
        return [.. formats];
    }

    /// <summary>The offered type a read of <paramref name="format"/> asks for, or null when none carries it.</summary>
    public static string? TypeToRead(DataFormat format, string[] types)
    {
        switch (format.Kind)
        {
            case DataFormatKind.Text:
                foreach (string candidate in s_textTypes)
                {
                    if (Array.IndexOf(types, candidate) >= 0)
                        return candidate;
                }
                return null;
            case DataFormatKind.Url:
                return Array.IndexOf(types, MozUrl) >= 0 ? MozUrl
                    : Array.IndexOf(types, NetscapeUrl) >= 0 ? NetscapeUrl
                    : Array.IndexOf(types, UriList) >= 0 ? UriList : null;
            case DataFormatKind.Files:
                return Array.IndexOf(types, UriList) >= 0 ? UriList : null;
            default:
                string type = TypeOf(format.Name!);
                if (Array.IndexOf(types, type) >= 0)
                    return type;
                return Array.IndexOf(types, format.Name!) >= 0 ? format.Name : null;
        }
    }

    /// <summary>The MIME type of a custom format: <c>application/x-&lt;name&gt;</c>, or the name if it is one.</summary>
    public static string TypeOf(string customName) => customName.Contains('/') ? customName : CustomPrefix + customName;

    /// <summary>The custom format name of an offered type.</summary>
    public static string CustomName(string type) =>
        type.StartsWith(CustomPrefix, StringComparison.Ordinal) && type.Length > CustomPrefix.Length ? type[CustomPrefix.Length..] : type;

    /// <summary>Whether a type is text that <see cref="DataFormat.Text"/> reads.</summary>
    public static bool IsText(string type) => Array.IndexOf(s_textTypes, type) >= 0;

    /// <summary>Types that belong to the protocols, not to the data, and the process tokens of Fuju drags.</summary>
    private static bool IsProtocolType(string type) =>
        type is "TARGETS" or "MULTIPLE" or "TIMESTAMP" or "SAVE_TARGETS" or "DELETE" or "COMPOUND_TEXT" ||
        type.StartsWith("application/x-dev.fuju.drag-", StringComparison.Ordinal) ||
        type.StartsWith("text/plain;charset=", StringComparison.OrdinalIgnoreCase);

    /// <summary>Turns the bytes read for <paramref name="type"/> into what <see cref="IPlatformDragData.ReadAsync"/> returns.</summary>
    public static object? Decode(DataFormat format, string type, byte[] bytes)
    {
        switch (format.Kind)
        {
            case DataFormatKind.Text:
                return type == Latin1String ? Encoding.Latin1.GetString(bytes) : Encoding.UTF8.GetString(bytes);
            case DataFormatKind.Url:
            {
                string text = type == MozUrl ? Utf16(bytes) : Encoding.UTF8.GetString(bytes);
                foreach (string line in Lines(text))
                {
                    if (type == UriList && line.StartsWith('#'))
                        continue;
                    return line;
                }
                return null;
            }
            case DataFormatKind.Files:
            {
                var items = new List<StorageItem>();
                foreach (string line in Lines(Encoding.UTF8.GetString(bytes)))
                {
                    if (!line.StartsWith('#') && FilePath(line) is { } path)
                        items.Add(StorageItem.FromPath(path));
                }
                return items.Count == 0 ? null : items.ToArray();
            }
            default:
                return bytes;
        }
    }

    /// <summary>
    /// The bytes a drag of this process sends for <paramref name="type"/> from what its source provided for
    /// <paramref name="format"/> (a string, an array of paths, bytes); null when there is nothing.
    /// </summary>
    public static byte[]? Encode(DataFormat format, string type, object? provided)
    {
        switch (format.Kind)
        {
            case DataFormatKind.Text when provided is string text:
                return type == Latin1String ? Encoding.Latin1.GetBytes(text) : Encoding.UTF8.GetBytes(text);
            case DataFormatKind.Url when provided is string url:
                return type == MozUrl ? Encoding.Unicode.GetBytes(url + "\n" + url) : Encoding.UTF8.GetBytes(url + "\r\n");
            case DataFormatKind.Files when provided is string[] paths:
            {
                var list = new StringBuilder();
                foreach (string path in paths)
                    list.Append(FileUri(path)).Append("\r\n");
                return Encoding.UTF8.GetBytes(list.ToString());
            }
            case DataFormatKind.Custom when provided is byte[] bytes:
                return bytes;
            default:
                return null;
        }
    }

    /// <summary>
    /// The types a drag of this process offers, each with the format it carries: <see cref="LocalToken"/> first, then
    /// per format of the source, in its order; a custom format only if it can leave the process.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="fileTransfer">Whether its files are offered through the document portal too (<see cref="FileTransfer"/>).</param>
    public static (string Type, DataFormat Format)[] TypesOf(IPlatformDragSource source, bool fileTransfer = false)
    {
        DataFormat[] formats = source.Formats;
        bool hasFiles = Array.IndexOf(formats, DataFormat.Files) >= 0;
        var types = new List<(string, DataFormat)>(formats.Length + 4) { (LocalToken, default) };
        foreach (DataFormat format in formats)
        {
            switch (format.Kind)
            {
                case DataFormatKind.Text:
                    types.Add((TextUtf8, format));
                    types.Add((Utf8String, format));
                    types.Add((TextPlain, format));
                    break;
                case DataFormatKind.Url:
                    types.Add((MozUrl, format));
                    if (!hasFiles)
                        types.Add((UriList, format));
                    break;
                case DataFormatKind.Files:
                    if (fileTransfer)
                        types.Add((FileTransfer.Type, format));
                    types.Add((UriList, format));
                    break;
                default:
                    if (source.IsExportable(format))
                        types.Add((TypeOf(format.Name!), format));
                    break;
            }
        }
        return [.. types];
    }

    /// <summary>The effects the user asks for with the modifier keys, by the convention of GTK and Qt (<c>Ctrl</c> copies, <c>Shift</c> moves, both link), within those allowed.</summary>
    /// <remarks>A key asking for an effect that is not allowed gives none; no key gives everything allowed.</remarks>
    public static DragEffects Narrow(DragEffects allowed, KeyModifiers modifiers)
    {
        bool control = (modifiers & KeyModifiers.Control) != 0;
        bool shift = (modifiers & KeyModifiers.Shift) != 0;
        DragEffects asked = control && shift ? DragEffects.Link : control ? DragEffects.Copy : shift ? DragEffects.Move : allowed;
        return asked & allowed;
    }

    /// <summary>The one effect a source proposes when it must name one (an XDND position): what the keys ask for, else copy, move, link.</summary>
    public static DragEffects Proposed(DragEffects allowed, KeyModifiers modifiers)
    {
        DragEffects narrowed = Narrow(allowed, modifiers);
        return (narrowed & DragEffects.Copy) != 0 ? DragEffects.Copy
            : (narrowed & DragEffects.Move) != 0 ? DragEffects.Move
            : narrowed & DragEffects.Link;
    }

    // ---- URIs ----

    /// <summary>The <c>file://</c> URI of an absolute path, percent-encoding everything but unreserved characters and slashes.</summary>
    public static string FileUri(string path)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(path);
        var uri = new StringBuilder("file://", 7 + utf8.Length * 3);
        foreach (byte b in utf8)
        {
            if (b is (>= (byte)'a' and <= (byte)'z') or (>= (byte)'A' and <= (byte)'Z') or (>= (byte)'0' and <= (byte)'9') or
                (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~' or (byte)'/')
            {
                uri.Append((char)b);
            }
            else
            {
                uri.Append('%').Append("0123456789ABCDEF"[b >> 4]).Append("0123456789ABCDEF"[b & 15]);
            }
        }
        return uri.ToString();
    }

    /// <summary>The local path of a <c>file:</c> URI (empty host or <c>localhost</c>), or null.</summary>
    public static string? FilePath(string uri)
    {
        ReadOnlySpan<char> rest;
        if (uri.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            rest = uri.AsSpan(7);
        else if (uri.StartsWith("file://localhost/", StringComparison.OrdinalIgnoreCase))
            rest = uri.AsSpan(16);
        else if (uri.StartsWith("file:/", StringComparison.OrdinalIgnoreCase) && !uri.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            rest = uri.AsSpan(5);
        else
            return null;

        var bytes = new List<byte>(rest.Length);
        Span<byte> encoded = stackalloc byte[4];
        for (int i = 0; i < rest.Length; i++)
        {
            char c = rest[i];
            if (c == '%' && i + 2 < rest.Length && Hex(rest[i + 1]) >= 0 && Hex(rest[i + 2]) >= 0)
            {
                bytes.Add((byte)(Hex(rest[i + 1]) << 4 | Hex(rest[i + 2])));
                i += 2;
            }
            else if (c < 0x80)
            {
                bytes.Add((byte)c);
            }
            else
            {
                int n = new Rune(char.IsSurrogate(c) && i + 1 < rest.Length ? char.ConvertToUtf32(c, rest[++i]) : c).EncodeToUtf8(encoded);
                for (int k = 0; k < n; k++)
                    bytes.Add(encoded[k]);
            }
        }
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static int Hex(char c) => c is >= '0' and <= '9' ? c - '0' : c is >= 'a' and <= 'f' ? c - 'a' + 10 : c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;

    private static string Utf16(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes;
        if (span.Length >= 2 && span[0] == 0xFF && span[1] == 0xFE)
            span = span[2..];
        string text = Encoding.Unicode.GetString(span[..(span.Length & ~1)]);
        return text.TrimEnd('\0');
    }

    private static IEnumerable<string> Lines(string text)
    {
        foreach (string line in text.Split('\n'))
        {
            string trimmed = line.TrimEnd('\r', '\0');
            if (trimmed.Length > 0)
                yield return trimmed;
        }
    }
}
