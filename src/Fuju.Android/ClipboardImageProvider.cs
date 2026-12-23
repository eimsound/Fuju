using Android.Content;
using Android.Database;
using Android.OS;
using Android.Provider;

namespace Fuju.Android;

/// <summary>
/// Serves the PNG image last put on the clipboard as a <c>content://</c> URI, which Android's clipboard returns for
/// an image clip. Every application's manifest declares it under the authority <c>${applicationId}.fuju.clipboard</c>.
/// </summary>
[ContentProvider(["${applicationId}.fuju.clipboard"], Exported = false, GrantUriPermissions = true)]
public sealed class ClipboardImageProvider : ContentProvider
{
    /// <summary>The provider's authority for an application package.</summary>
    internal static string Authority(string packageName) => packageName + ".fuju.clipboard";

    /// <summary>The URI of the clipboard image for an application package.</summary>
    internal static global::Android.Net.Uri UriFor(string packageName) =>
        global::Android.Net.Uri.Parse("content://" + Authority(packageName) + "/clipboard.png")!;

    /// <summary>The cache file the clipboard image is written to.</summary>
    internal static Java.IO.File FileFor(Context context) =>
        new(Path.Combine(context.CacheDir!.AbsolutePath, "fuju-clipboard", "clipboard.png"));

    /// <inheritdoc/>
    public override bool OnCreate() => true;

    /// <inheritdoc/>
    public override string? GetType(global::Android.Net.Uri? uri) => "image/png";

    /// <inheritdoc/>
    public override ParcelFileDescriptor? OpenFile(global::Android.Net.Uri uri, string mode)
    {
        if (uri.LastPathSegment != "clipboard.png" || Context is not { } context)
            throw new Java.IO.FileNotFoundException("No clipboard image at " + uri);
        Java.IO.File file = FileFor(context);
        if (!file.Exists())
            throw new Java.IO.FileNotFoundException("No clipboard image at " + uri);
        return ParcelFileDescriptor.Open(file, ParcelFileMode.ReadOnly);
    }

    /// <inheritdoc/>
    public override ICursor? Query(global::Android.Net.Uri? uri, string[]? projection, string? selection, string[]? selectionArgs, string? sortOrder)
    {
        if (uri is null || uri.LastPathSegment != "clipboard.png" || Context is not { } context)
            return null;
        Java.IO.File file = FileFor(context);
        if (!file.Exists())
            return null;
        string[] columns = projection ?? [IOpenableColumns.DisplayName, IOpenableColumns.Size];
        var cursor = new MatrixCursor(columns, 1);
        var row = new Java.Lang.Object[columns.Length];
        for (int i = 0; i < columns.Length; i++)
        {
            row[i] = columns[i] switch
            {
                IOpenableColumns.DisplayName => new Java.Lang.String("clipboard.png"),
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
