using Android.Content;
using Android.Graphics;
using Fuju.Platform;

namespace Fuju.Android;

/// <summary>
/// The Android clipboard through <see cref="ClipboardManager"/>: plain text, <c>text/html</c> and PNG images written,
/// those and the types a clip's description names read.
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
    public bool SupportsImages => true;

    /// <inheritdoc/>
    public bool? HasText => HasFormat("text/plain");

    /// <inheritdoc/>
    public bool? HasImage
    {
        get
        {
            if (_manager is null)
                return false;
            try
            {
                ClipDescription? description = _manager.PrimaryClipDescription;
                if (description is null)
                    return false;
                if (description.HasMimeType("image/*"))
                    return true;
                for (int i = 0; i < description.MimeTypeCount; i++)
                {
                    if (description.GetMimeType(i) is { } type && type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                return false;
            }
            catch (Java.Lang.SecurityException)
            {
                return false;
            }
            catch (Java.Lang.RuntimeException)
            {
                return false;
            }
        }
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
    public ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        if (_manager is null)
            return ValueTask.FromResult<byte[]?>(null);
        try
        {
            ClipData? clip = _manager.PrimaryClip;
            if (clip is null || clip.ItemCount == 0)
                return ValueTask.FromResult<byte[]?>(null);
            for (int i = 0; i < clip.ItemCount; i++)
            {
                if (clip.GetItemAt(i)?.Uri is not { } uri)
                    continue;
                byte[]? bytes = ReadImageUri(uri, cancellationToken);
                if (bytes is not null)
                    return ValueTask.FromResult<byte[]?>(bytes);
            }

            return ValueTask.FromResult<byte[]?>(null);
        }
        catch (Java.Lang.SecurityException)
        {
            return ValueTask.FromResult<byte[]?>(null);
        }
        catch (Java.Lang.RuntimeException)
        {
            return ValueTask.FromResult<byte[]?>(null);
        }
    }

    private byte[]? ReadImageUri(global::Android.Net.Uri uri, CancellationToken cancellationToken)
    {
        using Stream? stream = _context.ContentResolver?.OpenInputStream(uri);
        if (stream is null)
            return null;
        using var memory = new MemoryStream();
        byte[] buffer = new byte[81920];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            memory.Write(buffer, 0, read);
        }

        byte[] data = memory.ToArray();
        if (ClipboardImage.IsPng(data))
            return data;
        using Bitmap? bitmap = BitmapFactory.DecodeByteArray(data, 0, data.Length);
        if (bitmap is null)
            return null;
        using var png = new MemoryStream();
        return bitmap.Compress(Bitmap.CompressFormat.Png!, 100, png) ? png.ToArray() : null;
    }

    /// <summary>
    /// Reads a format from the primary clip's first item: <c>text/html</c> is its HTML text
    /// (<c>ClipData.Item.getHtmlText</c>); another MIME type the clip's description names is the item's text.
    /// </summary>
    /// <inheritdoc/>
    public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (IsPlainText(mimeType))
            return GetTextAsync(cancellationToken);
        if (mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return ValueTask.FromResult<string?>(null);
        mimeType = mimeType.ToLowerInvariant(); // ClipDescription compares MIME types case-sensitively.
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        if (_manager is null)
            return ValueTask.FromResult<string?>(null);

        try
        {
            ClipData? clip = _manager.PrimaryClip;
            if (clip is null || clip.ItemCount == 0 || clip.GetItemAt(0) is not { } item)
                return ValueTask.FromResult<string?>(null);
            string? data = string.Equals(mimeType, ClipDescription.MimetypeTextHtml, StringComparison.OrdinalIgnoreCase)
                ? item.HtmlText
                : clip.Description?.HasMimeType(mimeType) == true ? item.Text?.ToString() : null;
            return ValueTask.FromResult<string?>(string.IsNullOrEmpty(data) ? null : data);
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

    /// <summary>
    /// Whether the primary clip's description names a format (plain text: any text the clip holds, HTML included), read
    /// without the clip's data.
    /// </summary>
    /// <inheritdoc/>
    public ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        return ValueTask.FromResult(HasFormat(mimeType));
    }

    private bool HasFormat(string mimeType)
    {
        if (_manager is null)
            return false;

        try
        {
            ClipDescription? description = _manager.PrimaryClipDescription;
            bool has = description is not null && (IsPlainText(mimeType)
                ? description.HasMimeType(ClipDescription.MimetypeTextPlain) || description.HasMimeType(ClipDescription.MimetypeTextHtml)
                : description.HasMimeType(mimeType.ToLowerInvariant()));
            return has;
        }
        catch (Java.Lang.SecurityException)
        {
            return false;
        }
        catch (Java.Lang.RuntimeException)
        {
            return false;
        }
    }

    private static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase) && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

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

    /// <inheritdoc/>
    public ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)
    {
        if (!ClipboardImage.IsPng(png.Span))
            return ValueTask.FromResult(false);
        if (_manager is null)
            return ValueTask.FromResult(false);
        try
        {
            global::Android.Net.Uri uri = ClipboardImageProvider.UriFor(_context.PackageName!);
            Java.IO.File file = ClipboardImageProvider.FileFor(_context);
            Java.IO.File? directory = file.ParentFile;
            if (directory is not null && !directory.Exists())
                directory.Mkdirs();
            File.WriteAllBytes(file.AbsolutePath!, png.ToArray());
            using ClipData? clip = ClipData.NewUri(_context.ContentResolver, "image", uri);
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
        catch (IOException)
        {
            return ValueTask.FromResult(false);
        }
    }
}
