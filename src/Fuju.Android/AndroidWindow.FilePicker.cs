using Android.App;
using Android.Content;
using Android.Provider;
using Fuju.Platform;
using AndroidUri = Android.Net.Uri;

namespace Fuju.Android;

/// <summary>The Storage Access Framework's document pickers, started from the window's activity; a window not yet in one picks nothing.</summary>
internal sealed partial class AndroidWindow : IPlatformFilePicker
{
    private const string AnyType = "*/*";
    private const string UnknownType = "application/octet-stream";

    /// <inheritdoc/>
    /// <remarks>Whether an activity handles the picker's intent: a device without the system's document picker has none.</remarks>
    public bool SupportsFilePicker(FilePickerKind kind) =>
        global::Android.App.Application.Context.PackageManager is { } packages && PickerIntent(kind).ResolveActivity(packages) is not null;

    private static Intent PickerIntent(FilePickerKind kind)
    {
        if (kind == FilePickerKind.Folder)
            return new Intent(Intent.ActionOpenDocumentTree);
        var intent = new Intent(kind == FilePickerKind.Save ? Intent.ActionCreateDocument : Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType(AnyType);
        return intent;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <c>ACTION_OPEN_DOCUMENT</c> for files, <c>ACTION_CREATE_DOCUMENT</c> for a save and <c>ACTION_OPEN_DOCUMENT_TREE</c>
    /// for a folder. The files are the documents themselves, read and written through their <c>content://</c> URIs
    /// (see <see cref="AndroidStorage"/>). File types become media types, an extension's from Android's own table; when
    /// a type allows every file, or names an extension Android has no type for and no media type, every file is shown.
    /// A save creates the document, empty, with the suggested name, and its type from the name's extension (else the
    /// first type's). The pickers have no title.
    /// </remarks>
    public async Task<StorageItem[]?> PickAsync(FilePickerRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (_closed || _activity is not { } activity)
            throw new TaskCanceledException();
        Intent intent = request.Kind switch
        {
            FilePickerKind.Folder => new Intent(Intent.ActionOpenDocumentTree),
            FilePickerKind.Save => SaveIntent(request),
            _ => OpenIntent(request),
        };
        if (StartUri(request.StartIn) is { } start)
            intent.PutExtra(DocumentsContract.ExtraInitialUri, start);

        ActivityAnswer answer;
        try
        {
            answer = await activity.StartForResult(intent, cancellationToken).ConfigureAwait(true);
        }
        catch (ActivityNotFoundException)
        {
            return null; // No document picker on this device: as if cancelled.
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (answer.Code != Result.Ok || answer.Data is not { } data)
            return null;
        var uris = new List<AndroidUri>();
        if (data.ClipData is { ItemCount: > 0 } clip)
        {
            for (int i = 0; i < clip.ItemCount; i++)
            {
                if (clip.GetItemAt(i)?.Uri is { } uri)
                    uris.Add(uri);
            }
        }
        else if (data.Data is { } single)
        {
            uris.Add(single);
        }

        if (uris.Count == 0)
            return null;
        // Each item asks its provider for its name, which may take a moment.
        StorageItem[] items = await Task.Run(() => uris.ConvertAll(AndroidStorage.ItemFor).ToArray(), CancellationToken.None).ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        return items;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The picker creates the document; <paramref name="write"/> then writes into it. When the write fails, a document
    /// that was empty before it and still is is deleted, so a failed save leaves no empty file behind.
    /// </remarks>
    public async Task<FileItem?> SaveAsync(FilePickerRequest request, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(write);
        StorageItem[]? chosen = await PickAsync(request, cancellationToken).ConfigureAwait(true);
        if (chosen is not [FileItem file, ..])
            return null;
        var document = file as AndroidFileItem;
        long? sizeBefore = document is null ? null : await Task.Run(document.QuerySize, CancellationToken.None).ConfigureAwait(true);
        try
        {
            Stream stream = await file.OpenWriteAsync(cancellationToken).ConfigureAwait(true);
            await using (stream.ConfigureAwait(true))
            {
                await write(stream, cancellationToken).ConfigureAwait(true);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(true);
            }
        }
        catch when (document is not null && sizeBefore == 0)
        {
            await Task.Run(() =>
            {
                if (document.QuerySize() == 0)
                    document.TryDelete();
            }, CancellationToken.None).ConfigureAwait(true);
            throw;
        }

        return file;
    }

    private static Intent OpenIntent(FilePickerRequest request)
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        string[]? types = MediaTypes(request.Types);
        intent.SetType(types is [string only] ? only : AnyType);
        if (types is { Length: > 1 })
            intent.PutExtra(Intent.ExtraMimeTypes, types);
        if (request.AllowsMultiple)
            intent.PutExtra(Intent.ExtraAllowMultiple, true);
        return intent;
    }

    private static Intent SaveIntent(FilePickerRequest request)
    {
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        string name = SuggestedName(request);
        intent.SetType(AndroidStorage.MimeTypeOf(name) ?? FirstMediaType(request.Types) ?? UnknownType);
        intent.PutExtra(Intent.ExtraTitle, name);
        return intent;
    }

    /// <summary>
    /// The media types the file types allow, each extension's from Android's table; null for every file: when a type
    /// allows every file, or has an extension Android has no type for and no media type that could cover it.
    /// </summary>
    internal static string[]? MediaTypes(FileType[] types)
    {
        var mediaTypes = new List<string>();
        foreach (FileType type in types)
        {
            if (type.IsAnyFile)
                return null;
            foreach (string extension in type.Extensions)
            {
                if (AndroidStorage.MimeTypeOf("." + extension) is { } known)
                {
                    if (!mediaTypes.Contains(known))
                        mediaTypes.Add(known);
                }
                else if (type.MediaTypes.Length == 0)
                {
                    return null;
                }
            }

            foreach (string mediaType in type.MediaTypes)
            {
                if (!mediaTypes.Contains(mediaType))
                    mediaTypes.Add(mediaType);
            }
        }

        return mediaTypes.Count == 0 ? null : [.. mediaTypes];
    }

    /// <summary>The first type's first media type that names one type (not a family), or its first extension's.</summary>
    private static string? FirstMediaType(FileType[] types)
    {
        if (types is not [FileType first, ..])
            return null;
        foreach (string mediaType in first.MediaTypes)
        {
            if (!mediaType.EndsWith("/*", StringComparison.Ordinal))
                return mediaType;
        }

        return first.Extensions is [string extension, ..] ? AndroidStorage.MimeTypeOf("." + extension) : null;
    }

    /// <summary>The name the created document is given: the suggested one, else "Untitled" with the first type's extension.</summary>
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

    /// <summary>Where the picker starts: the document of a folder or file the system gave earlier.</summary>
    private static AndroidUri? StartUri(StorageItem? item) => item switch
    {
        AndroidFolderItem folder => folder.Uri,
        AndroidFileItem file => file.Uri,
        _ => null,
    };
}
