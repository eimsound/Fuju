extern alias ios;

using ios::Foundation;
using Fuju.Platform;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// The iOS clipboard over <see cref="UIPasteboard.General"/>: plain text and <c>text/html</c> written, those and other
/// formats read.
/// </summary>
internal sealed class iOSClipboard : IClipboard
{
    private const string PlainTextType = "public.utf8-plain-text";
    private const string HtmlType = "public.html";

    /// <inheritdoc/>
    public bool? HasText => UIPasteboard.General.HasStrings;

    /// <inheritdoc/>
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);

        string? text = UIPasteboard.General.String;
        return ValueTask.FromResult<string?>(string.IsNullOrEmpty(text) ? null : text);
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
        : mimeType.ToLowerInvariant(); // MIME types are case-insensitive, pasteboard types are not.

    private static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase) && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

    /// <inheritdoc/>
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        UIPasteboard.General.String = text;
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
