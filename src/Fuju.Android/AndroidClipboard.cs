using Android.Content;
using Fuju.Platform;

namespace Fuju.Android;

/// <summary>
/// The Android clipboard through <see cref="ClipboardManager"/>, supporting plain text and <c>text/html</c>.
/// </summary>
internal sealed class AndroidClipboard : IClipboard
{
    private readonly Context _context;
    private readonly ClipboardManager? _manager;

    public AndroidClipboard(Context context)
    {
        _context = context.ApplicationContext ?? context;
        _manager = _context.GetSystemService(Context.ClipboardService) as ClipboardManager;
    }

    /// <inheritdoc/>
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        if (_manager is null)
            return ValueTask.FromResult<string?>(null);

        try
        {
            ClipData? clip = _manager.PrimaryClip;
            if (clip is null || clip.ItemCount == 0)
                return ValueTask.FromResult<string?>(null);
            ClipData.Item? item = clip.GetItemAt(0);
            if (item is null)
                return ValueTask.FromResult<string?>(null);
            string? text = item.CoerceToText(_context);
            return ValueTask.FromResult<string?>(string.IsNullOrEmpty(text) ? null : text);
        }
        catch (Java.Lang.SecurityException)
        {
            return ValueTask.FromResult<string?>(null);
        }
        catch (Java.Lang.RuntimeException)
        {
            return ValueTask.FromResult<string?>(null);
        }
    }

    /// <inheritdoc/>
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_manager is null)
            return ValueTask.FromResult(false);

        try
        {
            using ClipData? clip = ClipData.NewPlainText("text", text);
            if (clip is null)
                return ValueTask.FromResult(false);
            _manager.PrimaryClip = clip;
            return ValueTask.FromResult(true);
        }
        catch (Java.Lang.SecurityException)
        {
            return ValueTask.FromResult(false);
        }
        catch (Java.Lang.RuntimeException)
        {
            return ValueTask.FromResult(false);
        }
    }

    /// <inheritdoc/>
    public ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        string? html = content.Get("text/html");
        if (html is null)
            return SetTextAsync(content.Text);
        if (_manager is null)
            return ValueTask.FromResult(false);

        try
        {
            using ClipData? clip = ClipData.NewHtmlText("text", content.Text, html);
            if (clip is null)
                return ValueTask.FromResult(false);
            _manager.PrimaryClip = clip;
            return ValueTask.FromResult(true);
        }
        catch (Java.Lang.SecurityException)
        {
            return ValueTask.FromResult(false);
        }
        catch (Java.Lang.RuntimeException)
        {
            return ValueTask.FromResult(false);
        }
    }
}
