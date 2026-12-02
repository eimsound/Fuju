using System.Reflection;

namespace Fuju.Imaging;

/// <summary>Encoded image bytes and the display scale of the variant they were read from.</summary>
internal readonly struct EncodedImage(ReadOnlyMemory<byte> data, float scale)
{
    public readonly ReadOnlyMemory<byte> Data = data;

    /// <summary>The variant's scale: 2 for <c>logo@2x.png</c>, else 1.</summary>
    public readonly float Scale = scale;
}

/// <summary>Where a source's bytes come from. Read off the UI thread.</summary>
internal abstract class ImageData : IEquatable<ImageData>
{
    private static long s_unique;

    /// <summary>Identifies the content, with the kind of data.</summary>
    public abstract string Key { get; }

    /// <summary>Whether reading depends on the display scale (high-DPI variants).</summary>
    public virtual bool HasVariants => false;

    /// <summary>Whether reading again is expensive or impossible, so that the cache keeps the encoded bytes.</summary>
    public virtual bool KeepEncoded => false;

    /// <summary>Reads the bytes, for a display scale rounded up to a whole number (1 to 4). Called on a thread-pool thread.</summary>
    public abstract ValueTask<EncodedImage> ReadAsync(int scale, CancellationToken token);

    public bool Equals(ImageData? other) => other is not null && other.GetType() == GetType() && string.Equals(Key, other.Key, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as ImageData);

    public override int GetHashCode() => string.GetHashCode(Key, StringComparison.Ordinal);

    /// <summary>A key no other source has.</summary>
    protected static string UniqueKey(string kind) => kind + "#" + Interlocked.Increment(ref s_unique).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The variant names of a file or resource name for a display scale, best first: <c>name@Nx.ext</c> for the
    /// smallest N of at least <paramref name="scale"/>, larger ones, then the smaller ones down to the plain name.
    /// Returns the scale a name stands for through <paramref name="scales"/>.
    /// </summary>
    protected static int Variants(string name, int scale, Span<string> names, Span<float> scales)
    {
        int dot = name.LastIndexOf('.');
        int slash = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
        if (dot <= slash)
            dot = name.Length;
        string stem = name.Substring(0, dot);
        string extension = name.Substring(dot);

        // A name that already says its scale is read as it is.
        int at = stem.LastIndexOf('@');
        if (at > 0 && at == stem.Length - 3 && stem[^1] == 'x' && stem[^2] is >= '1' and <= '9')
        {
            names[0] = name;
            scales[0] = stem[^2] - '0';
            return 1;
        }

        int count = 0;
        for (int n = Math.Clamp(scale, 1, 4); n <= 4; n++)
            Add(n, ref count, names, scales);
        for (int n = Math.Clamp(scale, 1, 4) - 1; n >= 1; n--)
            Add(n, ref count, names, scales);
        return count;

        void Add(int n, ref int count, Span<string> names, Span<float> scales)
        {
            names[count] = n == 1 ? name : stem + "@" + (char)('0' + n) + "x" + extension;
            scales[count] = n;
            count++;
        }
    }
}

/// <summary>A file, with high-DPI variants beside it.</summary>
internal sealed class FileData : ImageData
{
    private readonly string _path;
    private readonly bool _variants;

    public FileData(string path, bool variants = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path);
        _variants = variants;
        Key = "file:" + _path;
    }

    public override string Key { get; }

    public override bool HasVariants => _variants;

    public override ValueTask<EncodedImage> ReadAsync(int scale, CancellationToken token)
    {
        if (!_variants)
            return ValueTask.FromResult(new EncodedImage(System.IO.File.ReadAllBytes(_path), 1));
        Span<string> names = new string[4];
        Span<float> scales = stackalloc float[4];
        int count = Variants(_path, scale, names, scales);
        for (int i = 0; i < count; i++)
        {
            if (System.IO.File.Exists(names[i]))
                return ValueTask.FromResult(new EncodedImage(System.IO.File.ReadAllBytes(names[i]), scales[i]));
        }

        throw new FileNotFoundException("The image file was not found.", _path);
    }
}

/// <summary>Bytes in memory.</summary>
internal sealed class BytesData(ReadOnlyMemory<byte> data, string? key) : ImageData
{
    public override string Key { get; } = key is null ? UniqueKey("bytes") : "bytes:" + key;

    public override ValueTask<EncodedImage> ReadAsync(int scale, CancellationToken token) => ValueTask.FromResult(new EncodedImage(data, 1));
}

/// <summary>A stream, read to the end.</summary>
internal sealed class StreamData : ImageData
{
    private readonly Func<Stream> _open;

    public StreamData(Func<Stream> open, string key)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(key);
        _open = open;
        Key = "stream:" + key;
    }

    public override string Key { get; }

    public override bool KeepEncoded => true;

    public override ValueTask<EncodedImage> ReadAsync(int scale, CancellationToken token)
    {
        using Stream stream = _open() ?? throw new InvalidOperationException("The stream factory returned null.");
        return ValueTask.FromResult(new EncodedImage(ReadAll(stream, token), 1));
    }

    internal static byte[] ReadAll(Stream stream, CancellationToken token)
    {
        if (stream.CanSeek)
        {
            long length = stream.Length - stream.Position;
            if (length > int.MaxValue)
                throw new ImageDecodeException("The image is too large.");
            var data = new byte[length];
            stream.ReadExactly(data);
            return data;
        }

        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            copy.Write(buffer, 0, read);
        }

        return copy.ToArray();
    }
}

/// <summary>An embedded resource, with high-DPI variants named like files.</summary>
internal sealed class ResourceData : ImageData
{
    private readonly Assembly _assembly;
    private readonly string _name;
    private readonly bool _variants;

    public ResourceData(Assembly assembly, string name, bool variants = true)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrEmpty(name);
        _assembly = assembly;
        _name = name;
        _variants = variants;
        Key = "resource:" + assembly.FullName + "/" + name;
    }

    public override string Key { get; }

    public override bool HasVariants => _variants;

    public override ValueTask<EncodedImage> ReadAsync(int scale, CancellationToken token)
    {
        Span<string> names = new string[4];
        Span<float> scales = stackalloc float[4];
        int count = _variants ? Variants(_name, scale, names, scales) : 1;
        if (!_variants)
        {
            names[0] = _name;
            scales[0] = 1;
        }

        for (int i = 0; i < count; i++)
        {
            using Stream? stream = _assembly.GetManifestResourceStream(names[i]);
            if (stream is not null)
                return ValueTask.FromResult(new EncodedImage(StreamData.ReadAll(stream, token), scales[i]));
        }

        throw new FileNotFoundException("The assembly has no resource named " + _name + ".");
    }
}

/// <summary>An http or https address, downloaded with the base library's HTTP client.</summary>
internal sealed class UriData : ImageData
{
    private static HttpClient? s_client;

    private readonly Uri _uri;

    public UriData(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("The address must be an absolute http or https address.", nameof(uri));
        _uri = uri;
        Key = "uri:" + uri.AbsoluteUri;
    }

    public override string Key { get; }

    public override bool KeepEncoded => true;

    public override async ValueTask<EncodedImage> ReadAsync(int scale, CancellationToken token)
    {
        HttpClient client = Volatile.Read(ref s_client) ?? Client();
        byte[] data = await client.GetByteArrayAsync(_uri, token).ConfigureAwait(false);
        return new EncodedImage(data, 1);
    }

    private static HttpClient Client()
    {
        var client = new HttpClient();
        return Interlocked.CompareExchange(ref s_client, client, null) ?? client;
    }
}
