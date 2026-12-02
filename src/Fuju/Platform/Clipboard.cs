namespace Fuju.Platform;

/// <summary>The system clipboard, as a platform provides it through <see cref="IPlatform.Clipboard"/>.</summary>
/// <remarks>
/// <para>
/// Both operations are asynchronous because some systems only offer them that way: in a browser the
/// clipboard API returns promises, and on Wayland the clipboard's contents are read from a pipe that the
/// owning application writes to. Platforms whose clipboard is synchronous (macOS, Windows) complete the
/// returned tasks before returning them, which allocates nothing beyond the string read.
/// </para>
/// <para>
/// Call them on the UI thread. The returned tasks complete on the UI thread. Some systems only allow
/// clipboard access while the application is handling user input (a browser requires a user gesture;
/// Wayland and X11 need the serial of a recent input event): call them from an input handler, not from a
/// timer or a background continuation.
/// </para>
/// </remarks>
public interface IClipboard
{
    /// <summary>Reads the clipboard as plain text.</summary>
    /// <param name="cancellationToken">Cancels a read that has not completed (one waiting on another application, say).</param>
    /// <returns>The text, or <see langword="null"/> when the clipboard holds no text or access was refused.</returns>
    ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces the clipboard's contents with plain text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>Whether the clipboard now holds the text; <see langword="false"/> when access was refused.</returns>
    ValueTask<bool> SetTextAsync(string text);

    /// <summary>
    /// Replaces the clipboard's contents with plain text and the content's other formats (HTML, Markdown), each under
    /// the name the system's applications look for. The default writes only the plain text, through
    /// <see cref="SetTextAsync"/>, as does a content without other formats.
    /// </summary>
    /// <remarks>
    /// <para>
    /// On macOS the formats are one pasteboard item: <c>text/html</c> as <c>public.html</c>, another MIME type under
    /// the type identifier the system declares for it (<c>text/markdown</c> as <c>net.daringfireball.markdown</c>), or
    /// under the MIME type itself where it declares none. On Windows <c>text/html</c> is <c>HTML Format</c> (CF_HTML)
    /// and another MIME type a format registered under its name, holding UTF-8. On Linux, Wayland offers each format
    /// under its MIME type and X11 answers for it as a selection target named by it, as UTF-8. In a browser only
    /// <c>text/html</c> is written beside the text; browsers refuse most other types.
    /// </para>
    /// <para>
    /// A format named <c>text/plain</c> is not written: the content's <see cref="ClipboardContent.Text"/> is the plain text.
    /// </para>
    /// </remarks>
    /// <param name="content">The content.</param>
    /// <returns>Whether the clipboard now holds the content; <see langword="false"/> when access was refused.</returns>
    ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return SetTextAsync(content.Text);
    }
}

/// <summary>What is put on the clipboard: plain text, which every clipboard takes, and other formats by MIME type.</summary>
public sealed class ClipboardContent
{
    private string[] _types = [];
    private string[] _data = [];
    private int _count;

    /// <summary>Creates content of plain text.</summary>
    /// <param name="text">The plain text.</param>
    public ClipboardContent(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    /// <summary>The plain text.</summary>
    public string Text { get; }

    /// <summary>The number of formats besides the plain text.</summary>
    public int FormatCount => _count;

    /// <summary>Sets a format besides the plain text, replacing what it held.</summary>
    /// <param name="mimeType">Its MIME type, such as <c>text/html</c> or <c>text/markdown</c>.</param>
    /// <param name="data">Its data.</param>
    public void Set(string mimeType, string data)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        ArgumentNullException.ThrowIfNull(data);
        for (int i = 0; i < _count; i++)
        {
            if (string.Equals(_types[i], mimeType, StringComparison.OrdinalIgnoreCase))
            {
                _data[i] = data;
                return;
            }
        }

        if (_count == _types.Length)
        {
            Array.Resize(ref _types, Math.Max(2, _count * 2));
            Array.Resize(ref _data, _types.Length);
        }

        _types[_count] = mimeType;
        _data[_count++] = data;
    }

    /// <summary>The data of a format, or <see langword="null"/> if the content does not have it.</summary>
    /// <param name="mimeType">The MIME type, compared without regard to case.</param>
    public string? Get(string mimeType)
    {
        for (int i = 0; i < _count; i++)
        {
            if (string.Equals(_types[i], mimeType, StringComparison.OrdinalIgnoreCase))
                return _data[i];
        }

        return null;
    }

    /// <summary>The MIME type of a format, in the order they were first set.</summary>
    /// <param name="index">From 0 to <see cref="FormatCount"/> − 1.</param>
    public string GetMimeType(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_count, nameof(index));
        return _types[index];
    }

    /// <summary>The data of a format, in the order they were first set.</summary>
    /// <param name="index">From 0 to <see cref="FormatCount"/> − 1.</param>
    public string GetData(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_count, nameof(index));
        return _data[index];
    }
}
