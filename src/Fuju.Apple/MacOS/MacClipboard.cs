using Fuju.Apple.Imaging;
using Fuju.Apple.Interop;
using Fuju.Imaging;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>Plain text and other formats on an <c>NSPasteboard</c>, by default the general (system) pasteboard.</summary>
/// <remarks>
/// <para>
/// <c>NSPasteboard</c> is synchronous, so every operation completes before it returns. Reading another
/// application's promised data can block while that application produces it; AppKit offers no
/// asynchronous form for plain text, so a read is not cancellable once started.
/// </para>
/// <para>
/// Content is written as one pasteboard item: the plain text as <c>public.utf8-plain-text</c>, <c>text/html</c> as
/// <c>public.html</c>, and any other MIME type under the type identifier the system declares for it
/// (<c>text/markdown</c> is <c>net.daringfireball.markdown</c>). A MIME type the system does not know is written
/// under the MIME type itself, as WebKit and Chromium write custom types. Each format is a string, which the
/// pasteboard stores as UTF-8.
/// </para>
/// <para>
/// A format is read under the same type as a string (<c>stringForType:</c>, as Chromium reads <c>public.html</c>), and
/// whether it is there is whether the pasteboard's <c>types</c> name it, which reads no data (<c>availableTypeFromArray:</c>
/// also counts types the pasteboard would convert to, as plain text from HTML, that <c>stringForType:</c> then does not give).
/// </para>
/// <para>
/// Files are one item each with its <c>public.file-url</c>, written as <c>NSURL</c> objects as the Finder does.
/// </para>
/// </remarks>
internal sealed unsafe class MacClipboard : IClipboard, IDisposable
{
    private static nint s_typeString;
    private static nint s_contentTypeClass = -1;
    private readonly nint _pasteboard;

    /// <summary>A clipboard on a pasteboard, which it retains for its lifetime.</summary>
    internal MacClipboard(nint pasteboard)
    {
        _pasteboard = ObjC.Retain(pasteboard);
    }

    /// <summary>The general pasteboard, the one Copy and Paste use.</summary>
    internal static MacClipboard General()
    {
        AppKit.EnsureLoaded();
        return new MacClipboard(Msg.Id(ObjC.Class("NSPasteboard"u8), AppKit.Sel.GeneralPasteboard));
    }

    /// <summary><c>NSPasteboardTypeString</c>, the UTI <c>public.utf8-plain-text</c>.</summary>
    private static nint TypeString
    {
        get
        {
            if (s_typeString == 0)
            {
                AppKit.EnsureLoaded();
                s_typeString = LibSystem.PointerSymbol("NSPasteboardTypeString"u8);
            }

            return s_typeString;
        }
    }

    /// <summary>Releases the pasteboard. The general pasteboard's clipboard lives as long as the platform and is never disposed.</summary>
    public void Dispose() => ObjC.Release(_pasteboard);

    /// <summary>The underlying <c>NSPasteboard</c>, for tests.</summary>
    internal nint Pasteboard => _pasteboard;

    /// <inheritdoc/>
    public bool SupportsCustomFormats => true;

    /// <inheritdoc/>
    public bool SupportsImages => true;

    /// <inheritdoc/>
    public bool SupportsFiles => true;

    /// <inheritdoc/>
    public bool? HasText => HasFormat("text/plain");

    /// <inheritdoc/>
    public bool? HasImage
    {
        get
        {
            foreach (string mime in ImageMimeTypes)
            {
                if (HasFormat(mime))
                    return true;
            }

            return false;
        }
    }

    /// <inheritdoc/>
    public bool? HasFiles
    {
        get
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            nint type = Foundation.NewString(MacDesktop.TypeFileUrl);
            nint types = Msg.Id(_pasteboard, ReadSel.Types);
            bool available = types != 0 && Msg.Bool(types, ReadSel.ContainsObject, type) != 0;
            ObjC.Release(type);
            return available;
        }
    }

    /// <inheritdoc />
    public ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default) =>
        cancellationToken.IsCancellationRequested
            ? ValueTask.FromCanceled<StorageItem[]?>(cancellationToken)
            : new ValueTask<StorageItem[]?>((StorageItem[]?)MacDragData.Read(_pasteboard, DataFormat.Files));

    /// <inheritdoc />
    public ValueTask<bool> SetFilesAsync(IReadOnlyList<StorageItem> files, bool cut = false)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
            return new ValueTask<bool>(false);
        foreach (StorageItem file in files)
        {
            if (file.LocalPath is not { Length: > 0 })
                return new ValueTask<bool>(false);
        }

        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint urls = Msg.Id(Msg.Id(ObjC.Class("NSMutableArray"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        foreach (StorageItem file in files)
            Msg.Void(urls, MacDesktop.Sel.AddObject, MacDesktop.FileUrl(file.LocalPath!));
        Msg.Int(_pasteboard, AppKit.Sel.ClearContents);
        bool written = Msg.Bool(_pasteboard, MacDesktop.Sel.WriteObjects, urls) != 0;
        ObjC.Release(urls);
        return new ValueTask<bool>(written);
    }

    private static readonly string[] ImageMimeTypes =
        ["image/png", "image/tiff", "image/jpeg", "image/heic", "image/heif", "image/webp", "image/gif", "image/bmp", "image/avif"];

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint text = Msg.Id(_pasteboard, AppKit.Sel.StringForType, TypeString);
        return new ValueTask<string?>(text == 0 ? null : ToManaged(text));
    }

    /// <inheritdoc />
    public ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint pngType = PasteboardType("image/png");
        byte[]? png = ReadData(pngType);
        ObjC.Release(pngType);
        if (png is not null)
            return new ValueTask<byte[]?>(png);
        foreach (string mime in ImageMimeTypes)
        {
            if (string.Equals(mime, "image/png", StringComparison.OrdinalIgnoreCase))
                continue;
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<byte[]?>(cancellationToken);
            nint type = PasteboardType(mime);
            byte[]? data = ReadData(type);
            ObjC.Release(type);
            if (data is null)
                continue;
            try
            {
                DecodedImage image = new ImageIODecoder().Decode(data, default, cancellationToken);
                return new ValueTask<byte[]?>(ClipboardImage.EncodePng(image));
            }
            catch (ImageDecodeException)
            {
                // Not an image this system reads under that type; try the next one.
            }
        }

        return new ValueTask<byte[]?>((byte[]?)null);
    }

    /// <inheritdoc />
    public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (IsPlainText(mimeType))
            return GetTextAsync(cancellationToken);
        if (IsImageMime(mimeType))
            return ValueTask.FromResult<string?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint type = PasteboardType(mimeType);
        nint text = Msg.Id(_pasteboard, AppKit.Sel.StringForType, type);
        string? result = text == 0 ? null : ToManaged(text);
        ObjC.Release(type);
        return new ValueTask<string?>(result);
    }

    /// <inheritdoc />
    public ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        return ValueTask.FromResult(HasFormat(mimeType));
    }

    private bool HasFormat(string mimeType)
    {
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint type = IsPlainText(mimeType) ? ObjC.Retain(TypeString) : PasteboardType(mimeType);
        nint types = Msg.Id(_pasteboard, ReadSel.Types);
        bool available = types != 0 && Msg.Bool(types, ReadSel.ContainsObject, type) != 0;
        ObjC.Release(type);
        return available;
    }

    /// <summary>The selectors that check for a type, registered when one is first checked for.</summary>
    private static class ReadSel
    {
        internal static readonly nint Types = ObjC.Sel("types"u8);
        internal static readonly nint ContainsObject = ObjC.Sel("containsObject:"u8);
        internal static readonly nint Bytes = ObjC.Sel("bytes"u8);
    }

    private static readonly nint DataWithBytesLength = ObjC.Sel("dataWithBytes:length:"u8);

    /// <inheritdoc />
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        Msg.Int(_pasteboard, AppKit.Sel.ClearContents);
        nint value = Foundation.NewString(text);
        bool written = Msg.Bool(_pasteboard, AppKit.Sel.SetStringForType, value, TypeString) != 0;
        ObjC.Release(value);
        return new ValueTask<bool>(written);
    }

    /// <inheritdoc />
    public ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)
    {
        if (!ClipboardImage.IsPng(png.Span))
            return new ValueTask<bool>(false);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        Msg.Int(_pasteboard, AppKit.Sel.ClearContents);
        nint type = PasteboardType("image/png");
        bool written;
        fixed (byte* bytes = png.Span)
        {
            nint data = Msg.Id(ObjC.Class("NSData"u8), DataWithBytesLength, bytes, (nuint)png.Length);
            written = data != 0 && Msg.Bool(_pasteboard, AppKit.Sel.SetDataForType, data, type) != 0;
        }

        ObjC.Release(type);
        return new ValueTask<bool>(written);
    }

    private byte[]? ReadData(nint type)
    {
        nint data = Msg.Id(_pasteboard, AppKit.Sel.DataForType, type);
        if (data == 0)
            return null;
        int length = (int)Msg.UInt(data, Foundation.Sel.Length);
        if (length <= 0)
            return [];
        var bytes = new byte[length];
        fixed (byte* destination = bytes)
            Buffer.MemoryCopy((byte*)Msg.Id(data, ReadSel.Bytes), destination, length, length);
        return bytes;
    }

    private static bool IsImageMime(string mimeType) =>
        mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.FormatCount == 0)
            return SetTextAsync(content.Text);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        Msg.Int(_pasteboard, AppKit.Sel.ClearContents);
        bool written = SetString(content.Text, TypeString);
        for (int i = 0; i < content.FormatCount; i++)
        {
            string mimeType = content.GetMimeType(i);
            if (IsPlainText(mimeType))
                continue; // The content's text is the plain text.
            nint type = PasteboardType(mimeType);
            written &= SetString(content.GetData(i), type);
            ObjC.Release(type);
        }

        return new ValueTask<bool>(written);
    }

    /// <summary>The pasteboard type a MIME type is written under, as an <c>NSString</c> with a +1 reference the caller releases.</summary>
    internal static nint PasteboardType(string mimeType)
    {
        if (string.Equals(mimeType, "text/html", StringComparison.OrdinalIgnoreCase))
            return Foundation.NewString("public.html");
        nint mime = Foundation.NewString(mimeType.ToLowerInvariant()); // MIME types are case-insensitive, pasteboard types are not.
        nint contentTypes = ContentTypeClass;
        if (contentTypes == 0)
            return mime;
        nint type = Msg.Id(contentTypes, ContentTypeSel.TypeWithMimeType, mime);
        if (type == 0 || Msg.Bool(type, ContentTypeSel.IsDynamic) != 0)
            return mime; // A dynamic identifier means the system declares no type for it, and no other application asks for one.
        ObjC.Release(mime);
        return ObjC.Retain(Msg.Id(type, ContentTypeSel.Identifier));
    }

    /// <summary>The <c>UTType</c> class, its framework loaded the first time; 0 on a system without it.</summary>
    private static nint ContentTypeClass
    {
        get
        {
            if (s_contentTypeClass == -1)
            {
                try
                {
                    LibSystem.LoadFramework(MacDesktop.UniformTypeIdentifiers);
                    s_contentTypeClass = ObjC.Class("UTType"u8);
                }
                catch (DllNotFoundException)
                {
                    s_contentTypeClass = 0;
                }
            }

            return s_contentTypeClass;
        }
    }

    private bool SetString(string text, nint type)
    {
        nint value = Foundation.NewString(text);
        bool written = Msg.Bool(_pasteboard, AppKit.Sel.SetStringForType, value, type) != 0;
        ObjC.Release(value);
        return written;
    }

    /// <summary>Whether a MIME type is <c>text/plain</c>, with or without parameters.</summary>
    private static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase)
        && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

    /// <summary>The <c>UTType</c> selectors, registered when content with other formats is first written.</summary>
    private static class ContentTypeSel
    {
        internal static readonly nint TypeWithMimeType = ObjC.Sel("typeWithMIMEType:"u8);
        internal static readonly nint Identifier = ObjC.Sel("identifier"u8);
        internal static readonly nint IsDynamic = ObjC.Sel("isDynamic"u8);
    }

    private static string ToManaged(nint nsString)
    {
        int length = (int)Msg.UInt(nsString, Foundation.Sel.Length);
        if (length == 0)
            return string.Empty;
        return string.Create(length, nsString, static (span, source) =>
        {
            fixed (char* chars = span)
                Msg.Void(source, Foundation.Sel.GetCharactersRange, chars, new NSRange(0, (nuint)span.Length));
        });
    }
}
