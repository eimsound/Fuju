using Android.Content;
using Android.Provider;

namespace Fuju.Android;

/// <summary>
/// A document another application handed this one (<c>ACTION_VIEW</c>'s data, <c>ACTION_SEND</c>'s stream): a
/// <c>content://</c> URI read and written through the content resolver, with no local path.
/// </summary>
internal sealed class AndroidOpenedFile : FileItem
{
    private readonly ContentResolver _resolver;
    private readonly global::Android.Net.Uri _uri;
    private readonly bool _canWrite;

    private AndroidOpenedFile(ContentResolver resolver, global::Android.Net.Uri uri, string name, bool canWrite)
        : base(name, null)
    {
        _resolver = resolver;
        _uri = uri;
        _canWrite = canWrite;
    }

    /// <summary>The item for a URI another application granted, or null when it is not a content URI.</summary>
    public static AndroidOpenedFile? From(Context context, global::Android.Net.Uri? uri, bool canWrite)
    {
        if (uri is null || uri.Scheme != ContentResolver.SchemeContent || context.ContentResolver is not { } resolver)
            return null;
        return new AndroidOpenedFile(resolver, uri, DisplayName(resolver, uri), canWrite);
    }

    /// <summary>The name the provider gives (<c>OpenableColumns.DISPLAY_NAME</c>), else the URI's last segment.</summary>
    private static string DisplayName(ContentResolver resolver, global::Android.Net.Uri uri)
    {
        try
        {
            using global::Android.Database.ICursor? cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
            if (cursor is not null && cursor.MoveToFirst() && cursor.GetString(0) is { Length: > 0 } name)
                return name;
        }
        catch (Java.Lang.Exception)
        {
            // A provider that answers no query still serves the stream.
        }

        return uri.LastPathSegment is { Length: > 0 } segment ? segment : "Document";
    }

    /// <summary>Whether the sender granted write access (<c>FLAG_GRANT_WRITE_URI_PERMISSION</c>).</summary>
    public override bool CanWrite => _canWrite;

    public override Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default) =>
        Open(write: false, cancellationToken);

    public override Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default)
    {
        if (!_canWrite)
            return Task.FromException<Stream>(new UnauthorizedAccessException("The application was given " + Name + " to read."));
        return Open(write: true, cancellationToken);
    }

    private Task<Stream> Open(bool write, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<Stream>(cancellationToken);
        try
        {
            Stream? stream = write ? _resolver.OpenOutputStream(_uri, "wt") : _resolver.OpenInputStream(_uri);
            return stream is null
                ? Task.FromException<Stream>(new FileNotFoundException("The provider gave no stream for " + Name + "."))
                : Task.FromResult(stream);
        }
        catch (Exception e)
        {
            return Task.FromException<Stream>(e);
        }
    }
}
