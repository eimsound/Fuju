extern alias ios;

using Fuju.Platform;
using ios::Foundation;
using ios::UIKit;
using ios::UniformTypeIdentifiers;

namespace Fuju.iOS;

/// <summary><c>UIDocumentPickerViewController</c> presented over the window's view controller.</summary>
internal sealed partial class iOSWindow : IPlatformFilePicker
{
    /// <inheritdoc/>
    public bool SupportsFilePicker(FilePickerKind kind) => true;

    /// <inheritdoc/>
    /// <remarks>
    /// The document picker opens the files themselves (not copies): each comes as a security-scoped URL, read and written
    /// through an <see cref="iOSFileItem"/>. File types become the picker's content types, the union of every type's
    /// extensions and media types (a family such as <c>image/*</c> is <c>public.image</c>); a type that allows every
    /// file shows every item. A folder picker shows folders only. The picker has no title. For a save, the picker
    /// exports a file that must exist first: see <see cref="SaveAsync"/>.
    /// </remarks>
    public Task<StorageItem[]?> PickAsync(FilePickerRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Kind == FilePickerKind.Save)
            return Task.FromException<StorageItem[]?>(new NotSupportedException("iOS saves through SaveAsync, which exports a file written first."));
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<StorageItem[]?>(cancellationToken);
        if (_closed)
            return Task.FromCanceled<StorageItem[]?>(new CancellationToken(canceled: true));
        UIDocumentPickerViewController controller = request.Kind == FilePickerKind.Folder
            ? new UIDocumentPickerViewController([UTTypes.Folder])
            : new UIDocumentPickerViewController(ContentTypes(request.Types));
        controller.AllowsMultipleSelection = request.AllowsMultiple;
        if (StartDirectory(request.StartIn) is { } start)
            controller.DirectoryUrl = start;
        var picker = new DocumentPicker(controller, request.Kind, cancellationToken);
        return picker.Present(_viewController);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// iOS exports a file that exists: <paramref name="write"/> writes a temporary file named after the suggested name
    /// (or the first type's extension), and the document picker then asks where to put a copy of it, asking before it
    /// replaces a file. The file returned is the copy where the user put it; <see cref="FileItem.CanWrite"/> says
    /// whether it can be written again there, which depends on the place (a file provider may keep only what it was
    /// given). The temporary file is deleted afterwards.
    /// </remarks>
    public async Task<FileItem?> SaveAsync(FilePickerRequest request, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(write);
        cancellationToken.ThrowIfCancellationRequested();
        if (_closed)
            throw new TaskCanceledException();
        string folder = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string staged = Path.Join(folder, SuggestedName(request));
            var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous);
            await using (stream.ConfigureAwait(true))
            {
                await write(stream, cancellationToken).ConfigureAwait(true);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (_closed)
                throw new TaskCanceledException();
            var controller = new UIDocumentPickerViewController([NSUrl.CreateFileUrl(staged)], asCopy: true);
            if (StartDirectory(request.StartIn) is { } start)
                controller.DirectoryUrl = start;
            var picker = new DocumentPicker(controller, FilePickerKind.Save, cancellationToken);
            StorageItem[]? saved = await picker.Present(_viewController).ConfigureAwait(true);
            return saved is [FileItem file, ..] ? file : null;
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>The name the exported file starts with: the suggested one, else "Untitled" with the first type's extension.</summary>
    private static string SuggestedName(FilePickerRequest request)
    {
        if (request.SuggestedName is { Length: > 0 } name && name.AsSpan().IndexOfAny(['/', '\0']) < 0 && name is not ("." or ".."))
            return name;
        foreach (FileType type in request.Types)
        {
            if (type.Extensions.Length > 0)
                return "Untitled." + type.Extensions[0];
        }

        return "Untitled";
    }

    /// <summary>The content types of every file type's extensions and media types; every item when any type allows every file.</summary>
    internal static UTType[] ContentTypes(FileType[] types)
    {
        var contentTypes = new List<UTType>();
        foreach (FileType type in types)
        {
            if (type.IsAnyFile)
                return [UTTypes.Item];
            foreach (string extension in type.Extensions)
            {
                if (UTType.CreateFromExtension(extension) is { } content)
                    contentTypes.Add(content);
            }

            foreach (string mediaType in type.MediaTypes)
            {
                if (ContentTypeOfMediaType(mediaType) is { } content)
                    contentTypes.Add(content);
            }
        }

        return contentTypes.Count == 0 ? [UTTypes.Item] : [.. contentTypes];
    }

    /// <summary>A media type's content type; a family (<c>image/*</c>) is the family's type (<c>public.image</c>).</summary>
    private static UTType? ContentTypeOfMediaType(string mediaType)
    {
        if (!mediaType.EndsWith("/*", StringComparison.Ordinal))
            return UTType.CreateFromMimeType(mediaType);
        return mediaType[..^2] switch
        {
            "image" => UTTypes.Image,
            "audio" => UTTypes.Audio,
            "video" => UTTypes.Movie,
            "text" => UTTypes.Text,
            _ => null,
        };
    }

    /// <summary>The folder the picker starts in: the item's own for a folder, its parent for a file.</summary>
    private static NSUrl? StartDirectory(StorageItem? item) => item switch
    {
        iOSFolderItem folder => folder.Url,
        iOSFileItem file => file.Url.RemoveLastPathComponent(),
        FolderItem { LocalPath: { } path } => NSUrl.CreateFileUrl(path, isDir: true),
        FileItem { LocalPath: { } path } when Path.GetDirectoryName(path) is { } parent => NSUrl.CreateFileUrl(parent, isDir: true),
        _ => null,
    };
}

/// <summary>One document picker, from its presentation to the user's answer or its cancellation.</summary>
internal sealed class DocumentPicker : UIDocumentPickerDelegate, IUIAdaptivePresentationControllerDelegate
{
    private readonly UIDocumentPickerViewController _controller;
    private readonly FilePickerKind _kind;
    private readonly CancellationToken _token;
    private readonly TaskCompletionSource<StorageItem[]?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenRegistration _registration;
    private DocumentPicker? _self; // Kept alive while the picker is up: UIKit holds its delegate weakly.

    public DocumentPicker(UIDocumentPickerViewController controller, FilePickerKind kind, CancellationToken token)
    {
        _controller = controller;
        _kind = kind;
        _token = token;
    }

    /// <summary>Presents the picker over the topmost controller that <paramref name="root"/> presents.</summary>
    public Task<StorageItem[]?> Present(UIViewController root)
    {
        _self = this;
        _controller.Delegate = this;
        UIViewController presenter = root;
        while (presenter.PresentedViewController is { IsBeingDismissed: false } presented)
            presenter = presented;
        presenter.PresentViewController(_controller, true, null);
        if (_controller.PresentationController is { } presentation)
            presentation.Delegate = this;
        // The token may be cancelled on any thread; the picker is dismissed on the main thread.
        _registration = _token.Register(static state => Apple.Interop.MainThreadQueue.Post(((DocumentPicker)state!).Cancel), this);
        return _result.Task;
    }

    public override void DidPickDocument(UIDocumentPickerViewController controller, NSUrl[] urls)
    {
        var items = new List<StorageItem>(urls.Length);
        foreach (NSUrl url in urls)
        {
            if (!url.IsFileUrl)
                continue;
            StorageItem item = _kind switch
            {
                FilePickerKind.Folder => new iOSFolderItem(url, url),
                _ => new iOSFileItem(url, url),
            };
            items.Add(item);
        }

        Finish(items.Count == 0 ? null : [.. items]);
    }

    public override void WasCancelled(UIDocumentPickerViewController controller) => Finish(null);

    /// <summary>The user swiped the sheet away, which the picker does not report as a cancel.</summary>
    [Export("presentationControllerDidDismiss:")]
    public void DidDismiss(UIPresentationController presentationController) => Finish(null);

    private void Cancel()
    {
        if (_result.Task.IsCompleted)
            return;
        _controller.DismissViewController(true, null);
        Finish(null);
    }

    private void Finish(StorageItem[]? items)
    {
        if (_result.Task.IsCompleted)
            return;
        _registration.Dispose();
        _controller.Delegate = null!;
        if (_controller.PresentationController is { } presentation)
            presentation.Delegate = null!;
        _self = null;
        if (_token.IsCancellationRequested)
            _result.TrySetCanceled(_token);
        else
            _result.TrySetResult(items);
    }
}
