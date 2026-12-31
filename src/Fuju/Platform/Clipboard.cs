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
    /// <summary>
    /// Whether <see cref="SetContentAsync"/> and <see cref="GetFormatAsync"/> can carry an application-defined
    /// MIME type independently of plain text and HTML. The default is false. A caller can then avoid a second
    /// clipboard read on systems that cannot return the format or would ask the user for it.
    /// </summary>
    bool SupportsCustomFormats => false;

    /// <summary>
    /// Whether <see cref="SetImageAsync"/> and <see cref="GetImageAsync"/> copy and paste images. The default is
    /// false: on a platform that does not implement them, setting an image returns false and reading one returns
    /// <see langword="null"/>.
    /// </summary>
    bool SupportsImages => false;

    /// <summary>
    /// Whether <see cref="GetFilesAsync"/> pastes files and folders. The default is false: on a platform that does not
    /// implement it, reading files returns <see langword="null"/> and copying them returns false. In a browser files
    /// can be pasted but not copied, which <see cref="SetFilesAsync"/> answers with false.
    /// </summary>
    bool SupportsFiles => false;

    /// <summary>
    /// Whether the system's clipboard says that files were cut rather than copied, as Windows and Linux do. The default
    /// is false: macOS, iOS, Android and browsers have no such mark, so files are always copied there.
    /// </summary>
    bool SupportsCutFiles => false;

    /// <summary>
    /// Whether the clipboard offers text for pasting, or <see langword="null"/> if finding out would need a read,
    /// a permission prompt or a wait for another application. An edit menu hides Paste only on a definite negative.
    /// This checks available formats where possible. A text format can still yield an empty string.
    /// </summary>
    bool? HasText => null;

    /// <summary>
    /// Whether the clipboard offers an image for pasting, or <see langword="null"/> if finding out would need a read,
    /// a permission prompt or a wait for another application. This checks available formats where possible on
    /// Windows, macOS, iOS, Android and Wayland; X11 answers <see langword="null"/> while another application owns
    /// the selection, and a browser answers <see langword="null"/> because it knows its clipboard's types only by
    /// reading them.
    /// </summary>
    bool? HasImage => null;

    /// <summary>
    /// Whether the clipboard offers files or folders for pasting, or <see langword="null"/> if finding out would need a
    /// read, a permission prompt or a wait for another application: on X11 while another application owns the
    /// selection, and in a browser. This checks the offered formats only, on Android the clip's description.
    /// </summary>
    bool? HasFiles => null;

    /// <summary>Reads the clipboard as plain text.</summary>
    /// <param name="cancellationToken">Cancels a read that has not completed (one waiting on another application, say).</param>
    /// <returns>The text, or <see langword="null"/> when the clipboard holds no text or access was refused.</returns>
    ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the clipboard in a format by MIME type: <c>text/html</c> to paste another application's rich text with its
    /// formatting, <c>text/markdown</c>, or another format an application wrote under its MIME type. The default reads
    /// <c>text/plain</c> through <see cref="GetTextAsync"/> and nothing else, as on a platform that reads no other format.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The names are those <see cref="SetContentAsync"/> writes, so that content copied in one application is pasted in
    /// another with its formats. On Windows <c>text/html</c> is read from <c>HTML Format</c> (CF_HTML): the fragment
    /// between its header's <c>StartFragment</c> and <c>EndFragment</c> byte offsets, which is what was copied, without
    /// the document around it. On macOS and iOS it is <c>public.html</c>; on Android the clip's HTML text
    /// (<c>ClipData.Item.getHtmlText</c>); on Linux the selection's <c>text/html</c> as UTF-8, or as UTF-16 where a byte
    /// order mark says so (as Firefox writes it); in a browser the clipboard item's <c>text/html</c>, which Chromium
    /// strips of scripts. Except on Windows the markup is what the application wrote: a fragment or a whole document,
    /// often with a <c>&lt;meta charset&gt;</c> before it, for an HTML parser to read. Another MIME type is read under
    /// the name <see cref="SetContentAsync"/> writes it, as UTF-8 (on iOS <c>text/markdown</c> is
    /// <c>net.daringfireball.markdown</c>, as on macOS). Browsers read only <c>text/plain</c> and <c>text/html</c>;
    /// Android reads another type as the text of a clip whose description names it.
    /// </para>
    /// <para>
    /// Reading may tell the user: iOS shows that the application pasted from another, Android 12 and later too, and a
    /// browser may ask. Read when the user pastes, not to look; <see cref="HasFormatAsync"/> asks whether a format is
    /// there without reading it where the system allows.
    /// </para>
    /// </remarks>
    /// <param name="mimeType">The MIME type, such as <c>text/html</c>, compared without regard to case.</param>
    /// <param name="cancellationToken">Cancels a read that has not completed (one waiting on another application, say).</param>
    /// <returns>The data, or <see langword="null"/> when the clipboard holds none in that format or access was refused.</returns>
    ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        return ClipboardContent.IsPlainText(mimeType) ? GetTextAsync(cancellationToken) : ValueTask.FromResult<string?>(null);
    }

    /// <summary>
    /// Whether the clipboard holds a format (<see cref="GetFormatAsync"/>), without reading it where the system allows:
    /// to enable a "Paste with formatting" command, or to choose what to read. The default answers for
    /// <c>text/plain</c> by reading the text.
    /// </summary>
    /// <remarks>
    /// Windows, macOS, iOS (<c>UIPasteboard.contains</c>, which shows the user nothing), Android (the clip's
    /// description) and Wayland know the formats without reading; X11 asks the selection's owner for its
    /// <c>TARGETS</c>; a browser reads the clipboard to see its types, which it may ask the user to allow.
    /// </remarks>
    /// <param name="mimeType">The MIME type, compared without regard to case.</param>
    /// <param name="cancellationToken">Cancels a check that has not completed.</param>
    /// <returns>Whether the format is there; <see langword="false"/> when access was refused.</returns>
    async ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        return ClipboardContent.IsPlainText(mimeType) && await GetTextAsync(cancellationToken).ConfigureAwait(true) is not null;
    }

    /// <summary>
    /// Reads the clipboard's image as PNG-encoded bytes: a PNG that another application copied as it is, or another
    /// image format (a DIB on Windows, TIFF or JPEG on macOS, for example) converted to PNG. The result can be shown
    /// with <see cref="Imaging.ImageSource.FromBytes"/>.
    /// </summary>
    /// <remarks>
    /// Reading another application's image may tell the user, as reading a format does: read when the user pastes,
    /// not to look. <see cref="HasImage"/> asks whether there is one where the system allows it without reading.
    /// </remarks>
    /// <param name="cancellationToken">Cancels a read that has not completed (one waiting on another application, say).</param>
    /// <returns>The PNG file's bytes, or <see langword="null"/> when the clipboard holds no image or access was refused.</returns>
    ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default) =>
        cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<byte[]?>(cancellationToken) : ValueTask.FromResult<byte[]?>(null);

    /// <summary>Replaces the clipboard's contents with a PNG image.</summary>
    /// <remarks>
    /// The image is given to the system in the formats its applications read: on Windows as CF_DIBV5 and CF_DIB
    /// beside the registered <c>PNG</c> format, on macOS as <c>public.png</c>, on Linux as <c>image/png</c>, on iOS
    /// and Android as an image clip, and in a browser as an <c>image/png</c> clipboard item (which needs the
    /// asynchronous Clipboard API and user input).
    /// </remarks>
    /// <param name="png">The encoded PNG file.</param>
    /// <returns>
    /// Whether the clipboard now holds the image; <see langword="false"/> when access was refused or the data is not
    /// a PNG image.
    /// </returns>
    ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png) => ValueTask.FromResult(false);

    /// <summary>
    /// Reads the files and folders on the clipboard, as a file manager puts them there: the same items a drop of them
    /// gives.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Windows reads <c>CF_HDROP</c>, or files offered as contents (a mail client's attachments), which are written to a
    /// temporary folder first; macOS each pasteboard item's <c>public.file-url</c>; Linux <c>text/uri-list</c> or the
    /// file managers' <c>x-special/gnome-copied-files</c>; iOS a copy of each item's file; Android the clip's
    /// <c>content://</c> items. A browser gives files only with the paste event of the key being handled: call this from
    /// the handler of <c>Ctrl</c>+<c>V</c> (<c>⌘V</c> on a Mac), and not beside another read of the clipboard.
    /// </para>
    /// <para>
    /// A copied image file is a file and not an image: <see cref="GetImageAsync"/> does not read it. Reading may tell
    /// the user, as reading a format does. <see cref="HasCutFilesAsync"/> says whether the files are to be moved.
    /// </para>
    /// </remarks>
    /// <param name="cancellationToken">Cancels a read that has not completed (one waiting on another application, say).</param>
    /// <returns>The items, or <see langword="null"/> when the clipboard holds none or access was refused.</returns>
    ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default) =>
        cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<StorageItem[]?>(cancellationToken) : ValueTask.FromResult<StorageItem[]?>(null);

    /// <summary>
    /// Whether the files on the clipboard were cut: whoever pastes them moves them instead of copying them. The default
    /// is false, as on systems without the mark (<see cref="SupportsCutFiles"/>).
    /// </summary>
    /// <remarks>
    /// Windows says it with <c>Preferred DropEffect</c>, Linux with the first line of
    /// <c>x-special/gnome-copied-files</c> or KDE's <c>application/x-kde-cutselection</c>. The Finder has no Cut for
    /// files; it moves copied ones when they are pasted with <c>⌥⌘V</c>, which is the pasting application's command.
    /// </remarks>
    /// <param name="cancellationToken">Cancels a check that has not completed.</param>
    ValueTask<bool> HasCutFilesAsync(CancellationToken cancellationToken = default) =>
        cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<bool>(cancellationToken) : ValueTask.FromResult(false);

    /// <summary>Replaces the clipboard's contents with files and folders, for a file manager or another application to paste.</summary>
    /// <remarks>
    /// The clipboard names the files and does not hold their contents: a file changed or deleted before it is pasted is
    /// pasted as it then is, or not at all.
    /// </remarks>
    /// <param name="files">The files and folders. On a desktop each needs a <see cref="StorageItem.LocalPath"/>.</param>
    /// <param name="cut">
    /// Whether whoever pastes them should move them. It is the pasting application that moves the files; nothing happens
    /// to them here. Ignored where the system has no such mark (<see cref="SupportsCutFiles"/>).
    /// </param>
    /// <returns>
    /// Whether the clipboard now holds the files; <see langword="false"/>, with its contents unchanged, when there are
    /// none, one of them cannot be given to another application, access was refused, or the platform cannot copy files.
    /// </returns>
    ValueTask<bool> SetFilesAsync(IReadOnlyList<StorageItem> files, bool cut = false)
    {
        ArgumentNullException.ThrowIfNull(files);
        return ValueTask.FromResult(false);
    }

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

/// <summary>
/// What is put on the clipboard as text: plain text, which every clipboard takes, and other text formats by MIME
/// type. Images are copied with <see cref="IClipboard.SetImageAsync"/>, files with <see cref="IClipboard.SetFilesAsync"/>.
/// </summary>
public sealed class ClipboardContent
{
    // Only a control that supports local copies installs this hook. A pending write can
    // expire the copy it replaced without disturbing one started while it waited.
    internal static Func<IClipboard, ILocalCopy?>? CaptureLocalCopy { get; set; }

    internal interface ILocalCopy
    {
        void Forget(IClipboard clipboard);
    }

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

    /// <summary>Whether a MIME type is <c>text/plain</c>, with or without parameters (<c>text/plain;charset=utf-8</c>).</summary>
    internal static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase)
        && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

    /// <summary>The data of a format, in the order they were first set.</summary>
    /// <param name="index">From 0 to <see cref="FormatCount"/> − 1.</param>
    public string GetData(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_count, nameof(index));
        return _data[index];
    }
}
