using Fuju.Platform;
using Fuju.Web.Interop;

namespace Fuju.Web;

/// <summary>
/// The page's clipboard for text, HTML beside it, and PNG images, and for files pasted into it.
/// </summary>
/// <remarks>
/// <para>
/// In a secure context the asynchronous Clipboard API does the work (<c>navigator.clipboard.readText</c> and
/// <c>writeText</c>); browsers allow it while the page handles user input, and some ask the user first (Firefox
/// shows a paste prompt, Chrome a permission prompt for reading).
/// </para>
/// <para>
/// Pages served over plain HTTP have no asynchronous Clipboard API. There, writing goes through
/// <c>document.execCommand('copy')</c>, whose <c>copy</c> event this platform answers with the text, and reading
/// works only from the handler of a key press: the key keeps its default action, the browser's own paste follows
/// in the same task, and its <c>paste</c> event carries the clipboard's text. <see cref="GetTextAsync"/> called
/// at any other time returns <see langword="null"/> there.
/// </para>
/// <para>
/// Content with <c>text/html</c> is written as one clipboard item of <c>text/plain</c> and <c>text/html</c>
/// (<c>navigator.clipboard.write</c>); over plain HTTP the copy event carries both. Browsers refuse most other types,
/// so content's other formats are not written.
/// </para>
/// <para>
/// A format is read from the first clipboard item that has it (<c>navigator.clipboard.read</c>): browsers read
/// <c>text/plain</c> and <c>text/html</c>, Chromium the HTML without its scripts. Whether it is there is read the same
/// way, as the browser tells a page the types only with the items, so it may ask the user too. Over plain HTTP both work
/// only from the handler of a key press, from its <c>paste</c> event.
/// </para>
/// <para>
/// An image is written as one <c>image/png</c> clipboard item and read from the first item with an <c>image/*</c>
/// type, converted to PNG through a canvas when it is not PNG; both need the asynchronous Clipboard API (a secure
/// context) and user input. Bytes travel base64-encoded through the page's scratch buffer.
/// </para>
/// <para>
/// Files come only with a <c>paste</c> event (<c>clipboardData.files</c>), on every page alike: the asynchronous
/// Clipboard API gives none, and no API of a browser writes files. They are read from the handler of a key press, as
/// text is over plain HTTP. A copied image arrives there as a file too, which browsers name <c>image.png</c>.
/// </para>
/// <para>
/// What a <c>paste</c> event carried answers every read until the next key press, click or write: a handler that finds
/// no files in a paste can still read its text. A paste from the browser's own menu is a paste command
/// (<see cref="TextCommand.Paste"/>) whose reads are answered so.
/// </para>
/// </remarks>
internal sealed unsafe class WebClipboard : IClipboard
{
    private readonly Dictionary<int, TaskCompletionSource<string?>> _reads = [];
    private readonly Dictionary<int, TaskCompletionSource<bool>> _writes = [];
    private readonly Dictionary<int, TaskCompletionSource<string?>> _formats = [];
    private readonly Dictionary<int, TaskCompletionSource<bool>> _checks = [];
    private readonly Dictionary<int, TaskCompletionSource<byte[]?>> _images = [];
    private readonly Dictionary<int, TaskCompletionSource<StorageItem[]?>> _files = [];
    private readonly WebPlatform _platform;
    private int _nextRequest;

    /// <inheritdoc/>
    public bool SupportsImages => _platform.IsSecureContext;

    /// <inheritdoc/>
    public bool SupportsFiles => true;

    public WebClipboard(WebPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(platform);
        _platform = platform;
    }

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        int request = ++_nextRequest;
        if (Browser.fuju_web_clipboard_read(request) < 0)
            return ValueTask.FromResult<string?>(null);
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _reads.Add(request, completion);
        if (cancellationToken.CanBeCanceled)
        {
            cancellationToken.Register(static state =>
            {
                var (clipboard, id) = ((WebClipboard, int))state!;
                if (clipboard._reads.Remove(id, out TaskCompletionSource<string?>? pending))
                    pending.TrySetCanceled();
            }, (this, request));
        }
        return new ValueTask<string?>(completion.Task);
    }

    /// <inheritdoc />
    public ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        int request = ++_nextRequest;
        if (Browser.fuju_web_clipboard_read_image(request) < 0)
            return ValueTask.FromResult<byte[]?>(null);
        var completion = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _images.Add(request, completion);
        CancelWith(cancellationToken, _images, request);
        return new ValueTask<byte[]?>(completion.Task);
    }

    /// <inheritdoc />
    public ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<StorageItem[]?>(cancellationToken);
        int request = ++_nextRequest;
        if (Browser.fuju_web_clipboard_read_files(request) < 0)
            return ValueTask.FromResult<StorageItem[]?>(null);
        var completion = new TaskCompletionSource<StorageItem[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _files.Add(request, completion);
        CancelWith(cancellationToken, _files, request);
        return new ValueTask<StorageItem[]?>(completion.Task);
    }

    /// <inheritdoc />
    public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (IsPlainText(mimeType))
            return GetTextAsync(cancellationToken);
        if (mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return ValueTask.FromResult<string?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        int request = ++_nextRequest;
        if (ReadFormat(request, mimeType, check: false) < 0)
            return ValueTask.FromResult<string?>(null);
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _formats.Add(request, completion);
        CancelWith(cancellationToken, _formats, request);
        return new ValueTask<string?>(completion.Task);
    }

    /// <inheritdoc />
    public ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        int request = ++_nextRequest;
        if (ReadFormat(request, IsPlainText(mimeType) ? "text/plain" : mimeType, check: true) < 0)
            return ValueTask.FromResult(false);
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _checks.Add(request, completion);
        CancelWith(cancellationToken, _checks, request);
        return new ValueTask<bool>(completion.Task);
    }

    private static int ReadFormat(int request, string mimeType, bool check)
    {
        fixed (char* type = mimeType)
            return Browser.fuju_web_clipboard_read_format(request, type, mimeType.Length, check ? 1 : 0);
    }

    private static void CancelWith<T>(CancellationToken cancellationToken, Dictionary<int, TaskCompletionSource<T>> pending, int request)
    {
        if (!cancellationToken.CanBeCanceled)
            return;
        cancellationToken.Register(static state =>
        {
            var (requests, id) = ((Dictionary<int, TaskCompletionSource<T>>, int))state!;
            if (requests.Remove(id, out TaskCompletionSource<T>? waiting))
                waiting.TrySetCanceled();
        }, (pending, request));
    }

    private static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase) && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

    /// <inheritdoc />
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int request = ++_nextRequest;
        int result;
        fixed (char* chars = text)
            result = Browser.fuju_web_clipboard_write(request, chars, text.Length);
        if (result != 0)
            return ValueTask.FromResult(result > 0);
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _writes.Add(request, completion);
        return new ValueTask<bool>(completion.Task);
    }

    /// <inheritdoc />
    public ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        string? html = content.Get("text/html");
        if (html is null)
            return SetTextAsync(content.Text); // Browsers write no other type but text/plain and text/html.
        string text = content.Text;
        int request = ++_nextRequest;
        int result;
        fixed (char* chars = text)
        fixed (char* markup = html)
            result = Browser.fuju_web_clipboard_write_html(request, chars, text.Length, markup, html.Length);
        if (result != 0)
            return ValueTask.FromResult(result > 0);
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _writes.Add(request, completion);
        return new ValueTask<bool>(completion.Task);
    }

    /// <inheritdoc />
    public ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)
    {
        if (!IsPng(png.Span))
            return ValueTask.FromResult(false);
        string data = Convert.ToBase64String(png.Span);
        int request = ++_nextRequest;
        int result;
        fixed (char* chars = data)
            result = Browser.fuju_web_clipboard_write_image(request, chars, data.Length);
        if (result != 0)
            return ValueTask.FromResult(result > 0);
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _writes.Add(request, completion);
        return new ValueTask<bool>(completion.Task);
    }

    private static bool IsPng(ReadOnlySpan<byte> data) =>
        data.Length >= 8 && data[0] == 0x89 && data[1] == (byte)'P' && data[2] == (byte)'N' && data[3] == (byte)'G' &&
        data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A;

    /// <summary>A clipboard request finished. Status 0: refused or empty; 1: text or image read; 2: text or image written.</summary>
    internal void Complete(int request, int status, ReadOnlySpan<char> text)
    {
        if (_reads.Remove(request, out TaskCompletionSource<string?>? read))
            read.TrySetResult(status == 1 ? new string(text) : null);
        else if (_formats.Remove(request, out TaskCompletionSource<string?>? format))
            format.TrySetResult(status == 1 && !text.IsEmpty ? new string(text) : null);
        else if (_checks.Remove(request, out TaskCompletionSource<bool>? check))
            check.TrySetResult(status == 1 && text.SequenceEqual("1"));
        else if (_writes.Remove(request, out TaskCompletionSource<bool>? write))
            write.TrySetResult(status == 2);
        else if (_files.Remove(request, out TaskCompletionSource<StorageItem[]?>? files))
            files.TrySetResult(status == 1 && !text.IsEmpty && _platform.Files.Items(new string(text)) is { Length: > 0 } items ? items : null);
        else if (_images.Remove(request, out TaskCompletionSource<byte[]?>? image))
        {
            byte[]? bytes = null;
            if (status == 1 && !text.IsEmpty)
            {
                try
                {
                    bytes = Convert.FromBase64String(new string(text));
                }
                catch (FormatException)
                {
                    bytes = null;
                }
            }

            image.TrySetResult(bytes);
        }
    }
}
