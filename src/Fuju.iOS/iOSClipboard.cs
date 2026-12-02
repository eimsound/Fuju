extern alias ios;

using ios::Foundation;
using Fuju.Platform;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// The iOS clipboard over <see cref="UIPasteboard.General"/>, supporting plain text and <c>text/html</c>.
/// </summary>
internal sealed class iOSClipboard : IClipboard
{
    private const string PlainTextType = "public.utf8-plain-text";
    private const string HtmlType = "public.html";

    /// <inheritdoc/>
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);

        string? text = UIPasteboard.General.String;
        return ValueTask.FromResult<string?>(string.IsNullOrEmpty(text) ? null : text);
    }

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
