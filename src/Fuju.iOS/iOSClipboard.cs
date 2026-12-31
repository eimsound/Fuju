extern alias ios;

using ios::Foundation;
using Fuju.Apple.Imaging;
using Fuju.Imaging;
using Fuju.Platform;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// The iOS clipboard over <see cref="UIPasteboard.General"/>: plain text, <c>text/html</c> and PNG images written,
/// those and other formats read; files as item providers, one for each.
/// </summary>
internal sealed class iOSClipboard : IClipboard
{
    private const string PlainTextType = "public.utf8-plain-text";
    private const string HtmlType = "public.html";
    private const string PngType = "public.png";

    private static readonly string[] ImageTypes =
        [PngType, "public.tiff", "public.jpeg", "public.heic", "public.heif", "public.webp", "public.gif", "public.bmp", "public.avif"];

    /// <inheritdoc/>
    public bool SupportsImages => true;

    /// <inheritdoc/>
    public bool SupportsFiles => true;

    /// <inheritdoc/>
    public bool? HasText => UIPasteboard.General.HasStrings;

    /// <inheritdoc/>
    public bool? HasImage => UIPasteboard.General.Contains(ImageTypes);

    /// <summary>Whether an item is a file, by the types and names its providers list, which loads none of their data.</summary>
    /// <inheritdoc/>
    public bool? HasFiles => Array.Exists(UIPasteboard.General.ItemProviders, IsFile);

    /// <summary>
    /// Whether an item is a file, as in a drag. An image copied as an image also has content that is neither text nor a
    /// URL, but no name and nothing to open in place; that is not a file.
    /// </summary>
    private static bool IsFile(NSItemProvider provider) =>
        iOSDragData.IsFile(provider) &&
        (provider.SuggestedName is { Length: > 0 } || provider.RegisteredContentTypesForOpenInPlace is { Length: > 0 } ||
         !Array.Exists(ImageTypes, provider.HasItemConformingTo));

    /// <inheritdoc/>
    public ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<StorageItem[]?>(cancellationToken);
        NSItemProvider[] providers = Array.FindAll(UIPasteboard.General.ItemProviders, IsFile);
        return providers.Length == 0
            ? ValueTask.FromResult<StorageItem[]?>(null)
            : new ValueTask<StorageItem[]?>(iOSDragData.LoadFiles(providers).WaitAsync(cancellationToken));
    }

    /// <summary>
    /// Copies files as item providers of their URLs. The system reads a file from its URL when it is pasted, so one
    /// outside the application's container, readable only through its security scope, is copied into the temporary
    /// folder first.
    /// </summary>
    /// <inheritdoc/>
    public ValueTask<bool> SetFilesAsync(IReadOnlyList<StorageItem> files, bool cut = false)
    {
        ArgumentNullException.ThrowIfNull(files);
        return files.Count == 0 ? ValueTask.FromResult(false) : new ValueTask<bool>(WriteFiles([.. files]));
    }

    private static async Task<bool> WriteFiles(StorageItem[] files)
    {
        var providers = new NSItemProvider[files.Length];
        for (int i = 0; i < files.Length; i++)
        {
            string? path = files[i].LocalPath ?? files[i] switch
            {
                iOSFileItem file => await Task.Run(() => iOSStorage.Access(file.Scope, () => iOSDragData.Copy(file.Url))?.LocalPath).ConfigureAwait(true),
                iOSFolderItem folder => await Task.Run(() => iOSStorage.Access(folder.Scope, () => iOSDragData.Copy(folder.Url))?.LocalPath).ConfigureAwait(true),
                _ => null,
            };
            if (path is null || !(File.Exists(path) || Directory.Exists(path)))
                return false;
            providers[i] = new NSItemProvider(NSUrl.CreateFileUrl(path)) { SuggestedName = Path.GetFileName(path) };
        }

        UIPasteboard.General.ItemProviders = providers;
        return true;
    }

    /// <inheritdoc/>
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);

        string? text = UIPasteboard.General.String;
        return ValueTask.FromResult<string?>(string.IsNullOrEmpty(text) ? null : text);
    }

    /// <inheritdoc/>
    public ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        using (NSData? png = UIPasteboard.General.DataForPasteboardType(PngType))
        {
            if (png is not null)
                return ValueTask.FromResult<byte[]?>(png.ToArray());
        }

        foreach (string type in ImageTypes)
        {
            if (type == PngType)
                continue;
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<byte[]?>(cancellationToken);
            using NSData? data = UIPasteboard.General.DataForPasteboardType(type);
            if (data is null)
                continue;
            try
            {
                DecodedImage image = new ImageIODecoder().Decode(data.ToArray(), default, cancellationToken);
                return ValueTask.FromResult<byte[]?>(ClipboardImage.EncodePng(image));
            }
            catch (ImageDecodeException)
            {
                // Not an image this system reads under that type; try the next one.
            }
        }

        return ValueTask.FromResult<byte[]?>(null);
    }

    /// <summary>
    /// Reads a format from the first pasteboard item as UTF-8: <c>text/html</c> as <c>public.html</c>,
    /// <c>text/markdown</c> as <c>net.daringfireball.markdown</c>, another type under its MIME type. Reading another
    /// application's data shows the system's paste notice unless the user pasted.
    /// </summary>
    /// <inheritdoc/>
    public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (IsPlainText(mimeType))
            return GetTextAsync(cancellationToken);
        if (IsImageMime(mimeType))
            return ValueTask.FromResult<string?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        using NSData? data = UIPasteboard.General.DataForPasteboardType(PasteboardType(mimeType));
        return ValueTask.FromResult<string?>(data is null ? null : System.Text.Encoding.UTF8.GetString(data.ToArray()));
    }

    /// <summary>Whether the first pasteboard item has a format, by <c>contains(pasteboardTypes:)</c>, which shows the user nothing.</summary>
    /// <inheritdoc/>
    public ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        string type = IsPlainText(mimeType) ? PlainTextType : PasteboardType(mimeType);
        return ValueTask.FromResult(UIPasteboard.General.Contains([type]));
    }

    /// <summary>The pasteboard type a MIME type is read under.</summary>
    private static string PasteboardType(string mimeType) =>
        string.Equals(mimeType, "text/html", StringComparison.OrdinalIgnoreCase) ? HtmlType
        : string.Equals(mimeType, "text/markdown", StringComparison.OrdinalIgnoreCase) ? "net.daringfireball.markdown"
        : string.Equals(mimeType, "image/png", StringComparison.OrdinalIgnoreCase) ? PngType
        : string.Equals(mimeType, "image/tiff", StringComparison.OrdinalIgnoreCase) ? "public.tiff"
        : string.Equals(mimeType, "image/jpeg", StringComparison.OrdinalIgnoreCase) ? "public.jpeg"
        : string.Equals(mimeType, "image/heic", StringComparison.OrdinalIgnoreCase) ? "public.heic"
        : string.Equals(mimeType, "image/heif", StringComparison.OrdinalIgnoreCase) ? "public.heif"
        : string.Equals(mimeType, "image/webp", StringComparison.OrdinalIgnoreCase) ? "public.webp"
        : string.Equals(mimeType, "image/gif", StringComparison.OrdinalIgnoreCase) ? "public.gif"
        : string.Equals(mimeType, "image/bmp", StringComparison.OrdinalIgnoreCase) ? "public.bmp"
        : string.Equals(mimeType, "image/avif", StringComparison.OrdinalIgnoreCase) ? "public.avif"
        : mimeType.ToLowerInvariant(); // MIME types are case-insensitive, pasteboard types are not.

    private static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase) && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

    private static bool IsImageMime(string mimeType) =>
        mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        UIPasteboard.General.String = text;
        return ValueTask.FromResult(true);
    }

    /// <inheritdoc/>
    public ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)
    {
        if (!ClipboardImage.IsPng(png.Span))
            return ValueTask.FromResult(false);
        using NSData? data = NSData.FromArray(png.ToArray());
        if (data is null)
            return ValueTask.FromResult(false);
        using var item = NSDictionary<NSString, NSObject>.FromObjectsAndKeys([data], [new NSString(PngType)]);
        UIPasteboard.General.SetItems([item], new UIPasteboardOptions());
        return ValueTask.FromResult(true);
    }

    /// <inheritdoc/>
    public ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        string? html = content.Get("text/html");
        if (html is null)
            return SetTextAsync(content.Text);

        using var item = NSDictionary<NSString, NSObject>.FromObjectsAndKeys(
            [new NSString(content.Text), new NSString(html)],
            [new NSString(PlainTextType), new NSString(HtmlType)]);
        UIPasteboard.General.SetItems([item], new UIPasteboardOptions());
        return ValueTask.FromResult(true);
    }
}
