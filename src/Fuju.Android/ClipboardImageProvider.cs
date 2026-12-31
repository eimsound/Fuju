using Android.Content;
using Android.Database;
using Android.OS;
using Android.Provider;

namespace Fuju.Android;

/// <summary>
/// Serves the PNG image or the files last put on the clipboard as <c>content://</c> URIs, which Android's clipboard
/// returns for an image clip or a clip of files. Every application's manifest declares it under the authority <c>${applicationId}.clipboard</c>.
/// </summary>
[ContentProvider(["${applicationId}.clipboard"], Exported = false, GrantUriPermissions = true)]
public sealed class ClipboardImageProvider : ContentProvider
{
    /// <summary>The provider's authority for an application package.</summary>
    internal static string Authority(string packageName) => packageName + ".clipboard";

    /// <summary>The URI of the clipboard image for an application package.</summary>
    internal static global::Android.Net.Uri UriFor(string packageName) =>
        global::Android.Net.Uri.Parse("content://" + Authority(packageName) + "/clipboard.png")!;

    /// <summary>The cache file the clipboard image is written to.</summary>
    internal static Java.IO.File FileFor(Context context) =>
        new(Path.Combine(context.CacheDir!.AbsolutePath, "clipboard", "clipboard.png"));

    /// <summary>The URI of a file in a copy's folder.</summary>
    internal static global::Android.Net.Uri UriFor(string packageName, string copy, string number, string name) =>
        new global::Android.Net.Uri.Builder().Scheme(ContentResolver.SchemeContent)!.Authority(Authority(packageName))!
            .AppendPath(FilesFolder)!.AppendPath(copy)!.AppendPath(number)!.AppendPath(name)!.Build()!;

    private const string FilesFolder = "files";

    /// <summary>A new cache folder for the files of a copy.</summary>
    internal static string NewFilesFolder(Context context)
    {
        string folder = Path.Combine(context.CacheDir!.AbsolutePath, "clipboard", FilesFolder, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>Deletes the folders of other copies than <paramref name="folder"/>. A file someone still reads stays open.</summary>
    internal static void DeleteOtherCopies(string folder)
    {
        foreach (string other in Directory.EnumerateDirectories(Path.GetDirectoryName(folder)!))
        {
            if (other != folder)
                Directory.Delete(other, recursive: true);
        }
    }

    /// <summary>The cache file a URI of this provider names, or null when there is none.</summary>
    private static Java.IO.File? FileOf(Context context, global::Android.Net.Uri? uri)
    {
        Java.IO.File file;
        if (uri?.PathSegments is ["clipboard.png"])
        {
            file = FileFor(context);
        }
        else if (uri?.PathSegments is [FilesFolder, var copy, var number, var name] && IsName(copy) && IsName(number) && IsName(name))
        {
            file = new Java.IO.File(Path.Combine(context.CacheDir!.AbsolutePath, "clipboard", FilesFolder, copy, number, name));
        }
        else
        {
            return null;
        }

        return file.Exists() ? file : null;
    }

    /// <summary>Whether a segment names an entry of a folder, not a path out of it.</summary>
    private static bool IsName(string segment) => segment is not ("" or "." or "..") && !segment.Contains('/');

    /// <inheritdoc/>
    public override bool OnCreate() => true;

    /// <inheritdoc/>
    public override string? GetType(global::Android.Net.Uri? uri) =>
        uri?.LastPathSegment is { } name ? AndroidStorage.MimeTypeOf(name) ?? "application/octet-stream" : null;

    /// <inheritdoc/>
    public override ParcelFileDescriptor? OpenFile(global::Android.Net.Uri uri, string mode)
    {
        if (Context is not { } context || FileOf(context, uri) is not { } file)
            throw new Java.IO.FileNotFoundException("Nothing on the clipboard at " + uri);
        return ParcelFileDescriptor.Open(file, ParcelFileMode.ReadOnly);
    }

    /// <inheritdoc/>
    public override ICursor? Query(global::Android.Net.Uri? uri, string[]? projection, string? selection, string[]? selectionArgs, string? sortOrder)
    {
        if (Context is not { } context || FileOf(context, uri) is not { } file)
            return null;
        string[] columns = projection ?? [IOpenableColumns.DisplayName, IOpenableColumns.Size];
        var cursor = new MatrixCursor(columns, 1);
        var row = new Java.Lang.Object[columns.Length];
        for (int i = 0; i < columns.Length; i++)
        {
            row[i] = columns[i] switch
            {
                IOpenableColumns.DisplayName => new Java.Lang.String(file.Name!),
                IOpenableColumns.Size => Java.Lang.Long.ValueOf(file.Length()),
                _ => null!,
            };
        }

        cursor.AddRow(row);
        return cursor;
    }

    /// <inheritdoc/>
    public override global::Android.Net.Uri? Insert(global::Android.Net.Uri? uri, ContentValues? values) => null;

    /// <inheritdoc/>
    public override int Delete(global::Android.Net.Uri? uri, string? selection, string[]? selectionArgs) => 0;

    /// <inheritdoc/>
    public override int Update(global::Android.Net.Uri? uri, ContentValues? values, string? selection, string[]? selectionArgs) => 0;
}
