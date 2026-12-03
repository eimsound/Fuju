using Android.Content;
using Android.Content.PM;
using Android.Database;
using Android.Provider;
using Android.Webkit;
using Fuju.Platform;
using AndroidUri = Android.Net.Uri;

namespace Fuju.Android;

/// <summary>
/// Files and folders the system handed out as <c>content://</c> URIs (from the document pickers or a drop), and the
/// persisted URI permissions that keep them across runs.
/// </summary>
/// <remarks>
/// <para>
/// Every access goes through the <see cref="ContentResolver"/>, off the UI thread, since a provider may fetch the file
/// from the network first. A file is written in <c>"wt"</c> mode, which truncates it; a folder is a document tree,
/// listed and added to through <see cref="DocumentsContract"/>. <see cref="StorageItem.LocalPath"/> is always null.
/// </para>
/// <para>
/// <see cref="StorageItem.Remember"/> takes the persistable permission the picker granted (for an item inside a picked
/// folder, the folder's) and the token is the URI; restoring checks that the permission is still held and that the
/// document still exists. A file given without a persistable grant (a drop, most often) cannot be remembered.
/// </para>
/// </remarks>
internal static class AndroidStorage
{
    /// <summary>The prefix of the tokens <see cref="StorageItem.Remember"/> gives on Android: a <c>content://</c> URI follows.</summary>
    internal const string TokenPrefix = "android-uri:";

    private static readonly string[] s_documentColumns =
        [DocumentsContract.Document.ColumnDisplayName, DocumentsContract.Document.ColumnMimeType, DocumentsContract.Document.ColumnFlags, DocumentsContract.Document.ColumnSize];

    private static readonly string[] s_openableColumns = [IOpenableColumns.DisplayName, IOpenableColumns.Size];

    private static readonly string[] s_childColumns =
        [DocumentsContract.Document.ColumnDocumentId, DocumentsContract.Document.ColumnDisplayName, DocumentsContract.Document.ColumnMimeType, DocumentsContract.Document.ColumnFlags];

    internal static Context Context => global::Android.App.Application.Context;

    internal static ContentResolver Resolver => Context.ContentResolver ?? throw new InvalidOperationException("The application has no content resolver.");

    /// <summary>What a provider says of a document: null fields where it says nothing.</summary>
    internal readonly struct DocumentInfo(string? name, string? mimeType, int flags, long? size)
    {
        public string? Name { get; } = name;

        public string? MimeType { get; } = mimeType;

        /// <summary>The document's <c>FLAG_</c> bits; 0 for a URI that is not a document's.</summary>
        public int Flags { get; } = flags;

        public long? Size { get; } = size;

        public bool IsFolder => MimeType == DocumentsContract.Document.MimeTypeDir;
    }

    /// <summary>The document's name, type, flags and size; null when it no longer exists or cannot be asked about.</summary>
    internal static DocumentInfo? Query(AndroidUri uri)
    {
        bool document = DocumentsContract.IsDocumentUri(Context, uri);
        try
        {
            using ICursor? cursor = Resolver.Query(uri, document ? s_documentColumns : s_openableColumns, null, null, null);
            if (cursor is null || !cursor.MoveToFirst())
                return null;
            string? name = String(cursor, document ? DocumentsContract.Document.ColumnDisplayName : IOpenableColumns.DisplayName);
            int sizeColumn = cursor.GetColumnIndex(document ? DocumentsContract.Document.ColumnSize : IOpenableColumns.Size);
            long? size = sizeColumn >= 0 && !cursor.IsNull(sizeColumn) ? cursor.GetLong(sizeColumn) : null;
            if (!document)
                return new DocumentInfo(name, Resolver.GetType(uri), 0, size);
            int flagsColumn = cursor.GetColumnIndex(DocumentsContract.Document.ColumnFlags);
            return new DocumentInfo(name, String(cursor, DocumentsContract.Document.ColumnMimeType), flagsColumn >= 0 ? cursor.GetInt(flagsColumn) : 0, size);
        }
        catch (Exception e) when (IsAccessFailure(e))
        {
            return null;
        }
    }

    private static string? String(ICursor cursor, string column)
    {
        int index = cursor.GetColumnIndex(column);
        return index >= 0 && !cursor.IsNull(index) ? cursor.GetString(index) : null;
    }

    /// <summary>Whether an exception from a provider means the document is gone or out of reach, not a fault of the caller.</summary>
    internal static bool IsAccessFailure(Exception e) =>
        e is Java.Lang.SecurityException or Java.Lang.IllegalArgumentException or Java.Lang.IllegalStateException or
            Java.Lang.UnsupportedOperationException or Java.IO.FileNotFoundException;

    /// <summary>The exception the application sees for a provider's failure to open a document.</summary>
    internal static Exception Translate(Exception e, string action, string name) => e switch
    {
        Java.Lang.SecurityException => new UnauthorizedAccessException($"Could not {action} '{name}': {e.Message}", e),
        Java.IO.FileNotFoundException => new FileNotFoundException($"Could not {action} '{name}': {e.Message}", name, e),
        _ when IsAccessFailure(e) || e is Java.IO.IOException => new IOException($"Could not {action} '{name}': {e.Message}", e),
        _ => e,
    };

    /// <summary>An item for a URI the system granted: a folder for a document tree or a directory, otherwise a file.</summary>
    internal static StorageItem ItemFor(AndroidUri uri)
    {
        if (DocumentsContract.IsTreeUri(uri) && !DocumentsContract.IsDocumentUri(Context, uri))
            uri = FolderUri(uri); // A tree from the folder picker: its top folder.
        DocumentInfo? info = Query(uri);
        return info is { IsFolder: true } && DocumentsContract.IsTreeUri(uri)
            ? new AndroidFolderItem(uri, info.Value.Name)
            : new AndroidFileItem(uri, info?.Name, info);
    }

    /// <summary>The document URI of a tree's top folder, which the folder's documents are listed and created under.</summary>
    internal static AndroidUri FolderUri(AndroidUri tree) =>
        DocumentsContract.BuildDocumentUriUsingTree(tree, DocumentsContract.GetTreeDocumentId(tree)!)!;

    /// <summary>The name a URI shows when its provider gives none: its last segment.</summary>
    internal static string FallbackName(AndroidUri uri) =>
        uri.LastPathSegment is { Length: > 0 } segment ? segment[(segment.LastIndexOfAny(['/', ':']) + 1)..] is { Length: > 0 } last ? last : segment : "file";

    /// <summary>The media type of a file name's extension; null when Android does not know it.</summary>
    internal static string? MimeTypeOf(string name)
    {
        string extension = Path.GetExtension(name).TrimStart('.');
        return extension.Length > 0 ? MimeTypeMap.Singleton?.GetMimeTypeFromExtension(extension.ToLowerInvariant()) : null;
    }

    /// <summary>The URI whose permission covers <paramref name="uri"/>: its tree for a document inside a granted tree, else itself.</summary>
    private static AndroidUri GrantOf(AndroidUri uri) =>
        DocumentsContract.IsTreeUri(uri) && uri.Authority is { } authority
            ? DocumentsContract.BuildTreeDocumentUri(authority, DocumentsContract.GetTreeDocumentId(uri)!)!
            : uri;

    /// <summary>Keeps the item's permission across runs and gives its token; null when the grant is not persistable.</summary>
    internal static string? Remember(AndroidUri uri)
    {
        AndroidUri grant = GrantOf(uri);
        foreach (ActivityFlags mode in (ReadOnlySpan<ActivityFlags>)[ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission, ActivityFlags.GrantReadUriPermission])
        {
            try
            {
                Resolver.TakePersistableUriPermission(grant, mode);
                return TokenPrefix + uri;
            }
            catch (Java.Lang.SecurityException)
            {
                // Not granted with this mode, or not persistable at all.
            }
        }

        return null;
    }

    /// <summary>The item a token names, or null when it is not a URI token, its permission is no longer held, or the document has gone.</summary>
    internal static StorageItem? Restore(string token)
    {
        if (!token.StartsWith(TokenPrefix, StringComparison.Ordinal) || AndroidUri.Parse(token[TokenPrefix.Length..]) is not { } uri)
            return null;
        AndroidUri grant = GrantOf(uri);
        bool held = false;
        foreach (UriPermission permission in Resolver.PersistedUriPermissions)
        {
            if (permission.IsReadPermission && grant.Equals(permission.Uri))
            {
                held = true;
                break;
            }
        }

        if (!held || Query(uri) is not { } info)
            return null;
        return info.IsFolder && DocumentsContract.IsTreeUri(uri) ? new AndroidFolderItem(uri, info.Name) : new AndroidFileItem(uri, info.Name, info);
    }

    /// <summary>Whether the application holds a write grant for the document and its provider can write it.</summary>
    internal static bool ProbeWritable(AndroidUri uri, DocumentInfo? info)
    {
        if (Context.CheckCallingOrSelfUriPermission(uri, ActivityFlags.GrantWriteUriPermission) != Permission.Granted)
            return false;
        if (!DocumentsContract.IsDocumentUri(Context, uri))
            return true;
        return info is { } known && (known.Flags & (int)DocumentContractFlags.SupportsWrite) != 0;
    }

    /// <summary>The documents directly in a tree's folder: their document IDs, names and whether each is a folder.</summary>
    internal static List<(string Id, string? Name, string? MimeType, int Flags)> Children(AndroidUri folder)
    {
        var children = new List<(string, string?, string?, int)>();
        AndroidUri list = DocumentsContract.BuildChildDocumentsUriUsingTree(folder, DocumentsContract.GetDocumentId(folder)!)!;
        using ICursor? cursor = Resolver.Query(list, s_childColumns, null, null, null);
        if (cursor is null)
            return children;
        while (cursor.MoveToNext())
        {
            if (String(cursor, DocumentsContract.Document.ColumnDocumentId) is not { } id)
                continue;
            int flagsColumn = cursor.GetColumnIndex(DocumentsContract.Document.ColumnFlags);
            children.Add((id, String(cursor, DocumentsContract.Document.ColumnDisplayName), String(cursor, DocumentsContract.Document.ColumnMimeType),
                flagsColumn >= 0 ? cursor.GetInt(flagsColumn) : 0));
        }

        return children;
    }
}

/// <summary>A file behind a <c>content://</c> URI; see <see cref="AndroidStorage"/>.</summary>
internal sealed class AndroidFileItem : FileItem
{
    private readonly AndroidUri _uri;
    private AndroidStorage.DocumentInfo? _info;
    private bool? _canWrite;

    public AndroidFileItem(AndroidUri uri, string? name, AndroidStorage.DocumentInfo? info)
        : base(name is { Length: > 0 } ? name : AndroidStorage.FallbackName(uri), null)
    {
        _uri = uri;
        _info = info;
    }

    internal AndroidUri Uri => _uri;

    /// <summary>Whether the application holds a write grant and the provider can write the document, asked once.</summary>
    public override bool CanWrite => _canWrite ??= AndroidStorage.ProbeWritable(_uri, _info ??= AndroidStorage.Query(_uri));

    public override string? Remember() => AndroidStorage.Remember(_uri);

    public override Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<Stream>(cancellationToken);
        return Task.Run(() => Open(null), cancellationToken);
    }

    public override Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<Stream>(cancellationToken);
        if (!CanWrite)
            return Task.FromException<Stream>(new UnauthorizedAccessException($"'{Name}' was given for reading only."));
        return Task.Run(() => Open("wt"), cancellationToken);
    }

    private Stream Open(string? writeMode)
    {
        try
        {
            Stream? stream = writeMode is null ? AndroidStorage.Resolver.OpenInputStream(_uri) : AndroidStorage.Resolver.OpenOutputStream(_uri, writeMode);
            return stream ?? throw new IOException($"The provider of '{Name}' gave no stream.");
        }
        catch (Exception e) when (AndroidStorage.IsAccessFailure(e) || e is Java.IO.IOException)
        {
            throw AndroidStorage.Translate(e, writeMode is null ? "read" : "write", Name);
        }
    }

    /// <summary>The file's size now, asked of its provider; null when it says none.</summary>
    internal long? QuerySize() => AndroidStorage.Query(_uri)?.Size;

    /// <summary>Deletes the document, if its provider allows; false when it does not or could not.</summary>
    internal bool TryDelete()
    {
        try
        {
            return DocumentsContract.IsDocumentUri(AndroidStorage.Context, _uri) && DocumentsContract.DeleteDocument(AndroidStorage.Resolver, _uri);
        }
        catch (Exception e) when (AndroidStorage.IsAccessFailure(e))
        {
            return false;
        }
    }
}

/// <summary>A folder in a document tree the user granted; see <see cref="AndroidStorage"/>.</summary>
internal sealed class AndroidFolderItem : FolderItem
{
    private const string AnyType = "application/octet-stream";
    private readonly AndroidUri _uri;

    /// <param name="uri">The folder's document URI within its tree.</param>
    /// <param name="name">Its name, if known.</param>
    public AndroidFolderItem(AndroidUri uri, string? name)
        : base(name is { Length: > 0 } ? name : AndroidStorage.Query(uri)?.Name is { Length: > 0 } asked ? asked : AndroidStorage.FallbackName(uri), null)
    {
        _uri = uri;
    }

    internal AndroidUri Uri => _uri;

    public override string? Remember() => AndroidStorage.Remember(_uri);

    public override async IAsyncEnumerable<StorageItem> GetItemsAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var children = await Task.Run(() => List("list"), cancellationToken).ConfigureAwait(true);
        foreach ((string id, string? name, string? mimeType, int flags) in children)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AndroidUri child = DocumentsContract.BuildDocumentUriUsingTree(_uri, id)!;
            if (mimeType == DocumentsContract.Document.MimeTypeDir)
                yield return new AndroidFolderItem(child, name);
            else
                yield return new AndroidFileItem(child, name, new AndroidStorage.DocumentInfo(name, mimeType, flags, null));
        }
    }

    private List<(string Id, string? Name, string? MimeType, int Flags)> List(string action)
    {
        try
        {
            return AndroidStorage.Children(_uri);
        }
        catch (Exception e) when (AndroidStorage.IsAccessFailure(e))
        {
            throw AndroidStorage.Translate(e, action, Name);
        }
    }

    public override Task<FileItem> CreateFileAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<FileItem>(cancellationToken);
        return Task.Run(() => Create(name), cancellationToken);
    }

    private FileItem Create(string name)
    {
        foreach ((string id, string? childName, string? mimeType, int flags) in List("create a file in"))
        {
            if (childName == name && mimeType != DocumentsContract.Document.MimeTypeDir)
                return new AndroidFileItem(DocumentsContract.BuildDocumentUriUsingTree(_uri, id)!, childName, new AndroidStorage.DocumentInfo(childName, mimeType, flags, null));
        }

        try
        {
            // A known type keeps the name as it is; a provider adds the type's extension to a name without it.
            AndroidUri created = DocumentsContract.CreateDocument(AndroidStorage.Resolver, _uri, AndroidStorage.MimeTypeOf(name) ?? AnyType, name)
                ?? throw new IOException($"Could not create '{name}' in '{Name}'.");
            return new AndroidFileItem(created, null, null);
        }
        catch (Exception e) when (AndroidStorage.IsAccessFailure(e))
        {
            throw AndroidStorage.Translate(e, "create a file in", Name);
        }
    }
}
