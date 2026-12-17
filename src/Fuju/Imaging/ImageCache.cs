using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju.Imaging;

/// <summary>
/// The process's cache of decoded images: every image node that shows a source at a size shares one decoded
/// rendition of it, and renditions no node shows are kept, most recently used first, until the decoded pixels of
/// all renditions and the kept encoded bytes of addresses and streams exceed <see cref="Capacity"/>.
/// </summary>
/// <remarks>
/// <para>
/// A rendition is a source decoded at one size (and, for <c>Monochrome</c>, as coverage only): a raster image at a
/// size rounded up to a quarter octave so that small changes of the displayed size share it, an SVG document at
/// exactly the size shown. Renditions in use are never evicted, whatever the capacity. Evicting one disposes its
/// <see cref="Bitmap"/>s, which releases their textures in every window.
/// </para>
/// <para>
/// Reads and decodes of the same source and size by several nodes at once are done once, once per decoder where
/// windows of two platforms decode with different ones. All members are used on the UI thread.
/// </para>
/// </remarks>
public static class ImageCache
{
    private static readonly Dictionary<EntryKey, ImageEntry> s_entries = [];
    private static ImageRendition? s_newest;
    private static ImageRendition? s_oldest;
    private static long s_bytes;
    private static long s_encodedBytes;
    private static long s_capacity = 128L * 1024 * 1024;

    /// <summary>
    /// How many bytes the cache keeps (decoded pixels, and the encoded bytes of sources that are expensive to read
    /// again: addresses and streams) before it evicts renditions no node shows, least recently used first, and then
    /// those encoded bytes. 128 MiB by default; zero keeps only what is shown.
    /// </summary>
    public static long Capacity
    {
        get => s_capacity;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            s_capacity = value;
            Trim();
        }
    }

    /// <summary>The bytes held now: decoded pixels, shown or not, and kept encoded bytes.</summary>
    public static long Size => s_bytes + s_encodedBytes;

    /// <summary>The number of sources the cache knows; for tests.</summary>
    internal static int EntryCount => s_entries.Count;

    /// <summary>The number of renditions held now.</summary>
    public static int Count { get; private set; }

    /// <summary>Evicts every rendition no node shows, and forgets every source none of them belongs to.</summary>
    public static void Clear()
    {
        for (ImageRendition? r = s_oldest; r is not null;)
        {
            ImageRendition? next = r.Newer;
            if (r.References == 0)
                Evict(r);
            r = next;
        }

        PruneEntries();
    }

    /// <summary>The entry of a source at a display scale (whole, 1 to 4; sources without variants ignore it).</summary>
    internal static ImageEntry Entry(ImageSource source, int scale)
    {
        var key = new EntryKey(source, source.Data.HasVariants ? scale : 0);
        if (!s_entries.TryGetValue(key, out ImageEntry? entry))
        {
            entry = new ImageEntry(source, key.Scale);
            s_entries.Add(key, entry);
            WatchMemory();
        }

        return entry;
    }

    /// <summary>Loads a source's header and, if <paramref name="needed"/> is known, a rendition covering it.</summary>
    /// <param name="source">The source.</param>
    /// <param name="scale">The display scale, rounded up to a whole number.</param>
    /// <param name="needed">The size in pixels the whole image is drawn at, or <c>default</c> for only the header.</param>
    /// <param name="monochrome">Whether to keep only coverage.</param>
    /// <param name="maxTextureSize">The largest texture the window can hold; the rendition is no larger.</param>
    /// <param name="platform">The platform, for its decoder.</param>
    /// <param name="token">Cancels this request; shared work stops when every request for it is cancelled.</param>
    internal static async Task<ImageLoad> LoadAsync(ImageSource source, int scale, PixelSize needed, bool monochrome, int maxTextureSize, IPlatform? platform, CancellationToken token)
    {
        ImageEntry entry = Entry(source, scale);
        if (!entry.HasInfo)
            await entry.LoadInfo(platform).Join(token);
        if (needed.Width <= 0 || needed.Height <= 0)
            return new ImageLoad(entry, null);
        PixelSize size = entry.RenditionSize(needed, maxTextureSize);
        ImageRendition? found = entry.Find(size, monochrome, maxTextureSize);
        if (found is not null)
        {
            Touch(found);
            return new ImageLoad(entry, found);
        }

        ImageRendition rendition = await entry.LoadRendition(size, monochrome, platform).Join(token);
        return new ImageLoad(entry, rendition);
    }

    /// <summary>
    /// Reads and decodes an image ahead of showing it, so that an image node that shows it later in the same window
    /// draws it at once: the next page of a gallery, the picture behind a button not yet pressed.
    /// </summary>
    /// <param name="source">The image.</param>
    /// <param name="within">A node in the window the image will be shown in: its platform decodes it, at its scale.</param>
    /// <param name="size">
    /// The size in logical pixels it will be drawn at; <c>default</c> for its natural size. A raster decoded at a size
    /// serves every smaller one, so preload the largest size it will be shown at.
    /// </param>
    /// <param name="cancellationToken">Cancels the read and the decode.</param>
    /// <returns>A task that completes when the image is in the cache, or faults if it cannot be read or decoded.</returns>
    /// <exception cref="InvalidOperationException"><paramref name="within"/> is not in a window.</exception>
    /// <remarks>
    /// The decoded image is kept as any image no node shows is: until <see cref="Capacity"/> is exceeded, least recently
    /// used first. Preloading what is already decoded at the size costs a lookup. An image node at opacity 0 loads by
    /// itself, since it is laid out; a node hidden with <c>.Visible(false)</c> takes no space and reads only the image's
    /// header until it is shown.
    /// </remarks>
    public static async Task PreloadAsync(ImageSource source, Node within, Size size = default, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(within);
        WindowHost host = within.Host ?? throw new InvalidOperationException("Preload an image with a node that is in a window.");
        // As with ImageHandle, the cache is the UI thread's even when the caller has no Fuju scope.
        Task load;
        Scope.Activation activation = host.RootScope.Enter();
        try
        {
            load = LoadAsync(source, host, size, cancellationToken);
        }
        finally
        {
            Scope.Exit(activation);
        }

        await load.ConfigureAwait(false);
    }

    /// <summary>
    /// Loads an image for a node to draw in its own paint (with <c>DrawImage</c> or an image brush): the
    /// handle holds the decoded image, which the cache does not evict while it is held, and repaints
    /// <paramref name="within"/> when it is ready or has failed.
    /// </summary>
    /// <param name="source">The image.</param>
    /// <param name="within">The node that draws it: its window's platform decodes it, at its scale, and it is repainted when the image is ready.</param>
    /// <param name="size">
    /// The size in logical pixels it will be drawn at; <c>default</c> for its natural size. The bitmap covers it: a
    /// raster is decoded at a size rounded up to a quarter octave, an SVG document at exactly this size.
    /// </param>
    /// <returns>The handle; dispose it when the node no longer draws the image, at the latest when it is unmounted.</returns>
    /// <exception cref="InvalidOperationException"><paramref name="within"/> is not in a window.</exception>
    /// <remarks>
    /// Images shared with image nodes and other handles are decoded once. An animated image's handle holds its first
    /// frame. A handle that is disposed before the image is ready cancels the read and the decode, unless another
    /// load shares them.
    /// </remarks>
    public static ImageHandle Load(ImageSource source, Node within, Size size = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(within);
        WindowHost host = within.Host ?? throw new InvalidOperationException("Load an image with a node that is in a window.");
        return new ImageHandle(source, within, host, size);
    }

    /// <summary>Reads and decodes a source for a window at a size in logical pixels (its natural size for <c>default</c>), from the cache when it is there.</summary>
    internal static async Task<ImageRendition> LoadAsync(ImageSource source, WindowHost host, Size size, CancellationToken cancellationToken)
    {
        float scale = host.Scale;
        IPlatform platform = host.Platform;
        int maxTextureSize = host.MaxImageSize;
        ImageEntry entry = Entry(source, Math.Clamp((int)MathF.Ceiling(scale - 0.01f), 1, 4));
        if (!entry.HasInfo)
            await entry.LoadInfo(platform).Join(cancellationToken);
        PixelSize needed = size.Width > 0 && size.Height > 0
            ? new PixelSize(Math.Max(1, (int)MathF.Ceiling(size.Width * scale - 0.01f)), Math.Max(1, (int)MathF.Ceiling(size.Height * scale - 0.01f)))
            : entry.IsVector
                ? new PixelSize(Math.Max(1, (int)MathF.Ceiling(entry.NaturalSize.Width * scale - 0.01f)), Math.Max(1, (int)MathF.Ceiling(entry.NaturalSize.Height * scale - 0.01f)))
                : entry.PixelSize;
        PixelSize rendition = entry.RenditionSize(needed, maxTextureSize);
        if (entry.Find(rendition, monochrome: false, maxTextureSize) is { } found)
        {
            Touch(found);
            return found;
        }

        return await entry.LoadRendition(rendition, monochrome: false, platform).Join(cancellationToken);
    }

    internal static void Acquire(ImageRendition rendition)
    {
        rendition.References++;
        Touch(rendition);
    }

    internal static void Release(ImageRendition rendition)
    {
        if (rendition.References <= 0)
            throw new InvalidOperationException("The rendition was released more often than it was acquired.");
        rendition.References--;
        if (rendition.References == 0)
            Trim();
    }

    /// <summary>
    /// How long a rendition just decoded is spared, so that the nodes that asked for it take it before it can be evicted
    /// (they do in their next frame; several decodes finishing together must not evict each other's results).
    /// </summary>
    internal const long FreshMilliseconds = 1000; // Ours: a cache policy (see the summary), not a design value.

    /// <summary>Adds a rendition just decoded; it is spared until the nodes that asked for it have had the chance to acquire it.</summary>
    internal static void Add(ImageRendition rendition)
    {
        s_bytes += rendition.ByteCount;
        Count++;
        rendition.DecodedAt = Environment.TickCount64;
        Link(rendition);
        Trim();
    }

    /// <summary>Counts encoded bytes an entry keeps (positive) or drops (negative).</summary>
    internal static void CountEncoded(long delta)
    {
        s_encodedBytes += delta;
        if (delta > 0)
            Trim();
    }

    /// <summary>Forgets an entry that holds nothing any more, so that its source (and the bytes it may hold) is not kept.</summary>
    internal static void Forget(ImageEntry entry)
    {
        var key = new EntryKey(entry.Source, entry.Scale);
        if (entry.IsIdle && s_entries.TryGetValue(key, out ImageEntry? current) && current == entry)
            s_entries.Remove(key);
    }

    private static bool s_watchingMemory;

    /// <summary>Starts giving back what is not shown when the system warns that memory is short; once.</summary>
    private static void WatchMemory()
    {
        if (s_watchingMemory)
            return;
        s_watchingMemory = true;
        LifecycleMonitor.CoreMemoryWarning += OnMemoryWarning;
        LifecycleMonitor.WatchMemory();
    }

    /// <summary>
    /// The system warned that memory is short (<see cref="AppLifecycle.MemoryWarning"/>): renditions no node shows are
    /// evicted down to half the capacity; when the shortage is critical, all of them, and the encoded bytes kept for
    /// sources no load is reading.
    /// Renditions just decoded are evicted too: the nodes that asked for them decode them again if they still need them.
    /// </summary>
    internal static void OnMemoryWarning(bool critical)
    {
        if (critical)
        {
            Clear();
            foreach (ImageEntry entry in s_entries.Values)
                entry.DropEncoded();
            PruneEntries();
            return;
        }

        long target = s_capacity / 2;
        for (ImageRendition? r = s_oldest; r is not null && Size > target;)
        {
            ImageRendition? next = r.Newer;
            if (r.References == 0)
                Evict(r);
            r = next;
        }
    }

    private static void Touch(ImageRendition rendition)
    {
        if (rendition.IsEvicted || s_newest == rendition)
            return;
        Unlink(rendition);
        Link(rendition);
    }

    private static void Trim()
    {
        long now = Environment.TickCount64;
        for (ImageRendition? r = s_oldest; r is not null && Size > s_capacity;)
        {
            ImageRendition? next = r.Newer;
            if (r.References == 0 && now - r.DecodedAt >= FreshMilliseconds)
                Evict(r);
            r = next;
        }

        if (Size <= s_capacity || s_encodedBytes == 0)
            return;
        List<ImageEntry>? idle = null;
        foreach (ImageEntry entry in s_entries.Values)
        {
            if (entry.DropEncoded() && entry.IsIdle)
                (idle ??= []).Add(entry);
            if (Size <= s_capacity)
                break;
        }

        if (idle is not null)
        {
            foreach (ImageEntry entry in idle)
                Forget(entry);
        }
    }

    private static void Evict(ImageRendition rendition)
    {
        Unlink(rendition);
        rendition.IsEvicted = true;
        s_bytes -= rendition.ByteCount;
        Count--;
        rendition.Entry.Remove(rendition);
        foreach (Bitmap frame in rendition.Frames)
            frame.Dispose();
        Forget(rendition.Entry);
    }

    private static void PruneEntries()
    {
        List<EntryKey>? unused = null;
        foreach (KeyValuePair<EntryKey, ImageEntry> pair in s_entries)
        {
            if (pair.Value.IsIdle)
                (unused ??= []).Add(pair.Key);
        }

        if (unused is null)
            return;
        foreach (EntryKey key in unused)
            s_entries.Remove(key);
    }

    private static void Link(ImageRendition r)
    {
        r.Older = s_newest;
        r.Newer = null;
        if (s_newest is not null)
            s_newest.Newer = r;
        s_newest = r;
        s_oldest ??= r;
    }

    private static void Unlink(ImageRendition r)
    {
        if (r.Older is not null)
            r.Older.Newer = r.Newer;
        else if (s_oldest == r)
            s_oldest = r.Newer;
        if (r.Newer is not null)
            r.Newer.Older = r.Older;
        else if (s_newest == r)
            s_newest = r.Older;
        r.Older = r.Newer = null;
    }

    /// <summary>For tests: what <see cref="Trim"/> does once the renditions just decoded are no longer spared.</summary>
    internal static void TrimForTest()
    {
        for (ImageRendition? r = s_oldest; r is not null; r = r.Newer)
            r.DecodedAt = long.MinValue / 2;
        Trim();
    }

    /// <summary>For tests: forgets everything, evicting renditions in use too.</summary>
    internal static void Reset()
    {
        for (ImageRendition? r = s_oldest; r is not null;)
        {
            ImageRendition? next = r.Newer;
            Evict(r);
            r = next;
        }

        s_entries.Clear();
        s_encodedBytes = 0;
        s_capacity = 128L * 1024 * 1024;
    }

    private readonly struct EntryKey(ImageSource source, int scale) : IEquatable<EntryKey>
    {
        public readonly ImageSource Source = source;
        public readonly int Scale = scale;

        public bool Equals(EntryKey other) => Scale == other.Scale && Source.Equals(other.Source);

        public override bool Equals(object? obj) => obj is EntryKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Source.GetHashCode(), Scale);
    }
}

/// <summary>What a load gives a node: the source's entry, and the rendition if one was asked for.</summary>
internal readonly struct ImageLoad(ImageEntry? entry, ImageRendition? rendition) : IEquatable<ImageLoad>
{
    public readonly ImageEntry? Entry = entry;
    public readonly ImageRendition? Rendition = rendition;

    public bool Equals(ImageLoad other) => ReferenceEquals(Entry, other.Entry) && ReferenceEquals(Rendition, other.Rendition);

    public override bool Equals(object? obj) => obj is ImageLoad other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Entry, Rendition);
}

/// <summary>One source at one display scale: its header, its encoded bytes while they are worth keeping, its renditions.</summary>
internal sealed class ImageEntry(ImageSource source, int scale)
{
    private readonly List<ImageRendition> _renditions = [];
    private SharedWork<ImageEntry>? _info;
    private readonly List<SharedWork<ImageRendition>> _pending = [];
    private ReadOnlyMemory<byte> _encoded;

    public ImageSource Source => source;

    /// <summary>The display scale the entry is for (0 for sources without variants).</summary>
    public int Scale => scale;

    public bool HasInfo { get; private set; }

    /// <summary>The upright size in pixels of the variant read (an SVG document's own size, rounded up).</summary>
    public PixelSize PixelSize { get; private set; }

    /// <summary>The variant's scale: logical size is <see cref="PixelSize"/> divided by it.</summary>
    public float VariantScale { get; private set; } = 1;

    public bool IsAnimated { get; private set; }

    public bool IsVector => source.IsVector;

    /// <summary>The size in logical pixels the image has on its own.</summary>
    public Size NaturalSize => new(PixelSize.Width / VariantScale, PixelSize.Height / VariantScale);

    /// <summary>For tests: how many requests wait for the decodes under way.</summary>
    internal int WaitersForTest
    {
        get
        {
            int waiters = 0;
            foreach (SharedWork<ImageRendition> work in _pending)
                waiters += work.Waiters;
            return waiters;
        }
    }

    /// <summary>Whether the entry holds nothing worth keeping: no rendition, no work under way, no encoded bytes.</summary>
    public bool IsIdle => _renditions.Count == 0 && _pending.Count == 0 && _info is null && _encoded.IsEmpty;

    /// <summary>Drops kept encoded bytes, unless work under way needs them; returns whether it dropped any.</summary>
    public bool DropEncoded()
    {
        if (_encoded.IsEmpty || _pending.Count > 0 || _info is not null)
            return false;
        SetEncoded(default);
        return true;
    }

    private void SetEncoded(ReadOnlyMemory<byte> data)
    {
        // Only bytes the entry owns are counted: a FromBytes source's memory belongs to the application.
        bool counted = source.Data.KeepEncoded;
        if (counted && !_encoded.IsEmpty)
            ImageCache.CountEncoded(-_encoded.Length);
        _encoded = data;
        if (counted && !data.IsEmpty)
            ImageCache.CountEncoded(data.Length);
    }

    public SharedWork<ImageEntry> LoadInfo(IPlatform? platform)
    {
        // Work whose every request has been cancelled finishes as cancelled: a new request starts afresh. So does one for
        // a platform with another decoder (a second platform's windows), which may succeed where the other fails.
        IImageDecoder? decoder = platform?.ImageDecoder;
        if (_info is not null && !_info.Token.IsCancellationRequested && _info.Decoder == decoder)
            return _info;
        var work = new SharedWork<ImageEntry> { Decoder = decoder };
        _info = work;
        CancellationToken token = work.Token;
        Task<(SourceInfo Info, EncodedImage Encoded)> task = source.UsesAsyncDecoder(platform)
            ? ReadInfoCoreAsync(source, scale, platform, token)
            : Task.Run(async () =>
            {
                EncodedImage encoded = await source.Data.ReadAsync(scale, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                return (source.ReadInfo(encoded.Data.Span, platform), encoded);
            }, token);
        work.Complete(task, t =>
        {
            if (_info == work)
                _info = null;
            (SourceInfo info, EncodedImage encoded) = t.Result;
            PixelSize = new PixelSize(info.Width, info.Height);
            VariantScale = encoded.Scale;
            IsAnimated = info.IsAnimated;
            HasInfo = true;
            SetEncoded(encoded.Data);
            return this;
        }, () =>
        {
            if (_info == work)
                _info = null;
            ImageCache.Forget(this);
        });
        return work;
    }

    /// <summary>The size of the rendition that serves a drawn size of <paramref name="needed"/> pixels.</summary>
    public PixelSize RenditionSize(PixelSize needed, int maxTextureSize)
    {
        int width = needed.Width, height = needed.Height;
        if (width > maxTextureSize || height > maxTextureSize)
        {
            float k = (float)maxTextureSize / Math.Max(width, height);
            width = Math.Max(1, (int)(width * k));
            height = Math.Max(1, (int)(height * k));
        }

        if (IsVector)
            return new PixelSize(width, height);

        // Raster: at least three quarters of the image in either dimension decodes it whole; less is rounded up to
        // the next quarter octave, so that a displayed size can grow by up to 19 % before it needs another decode.
        PixelSize full = PixelSize;
        double s = Math.Max((double)width / full.Width, (double)height / full.Height);
        double stepped = s >= 0.75 ? 1 : Math.Pow(2, Math.Ceiling(Math.Log2(s) * 4 - 1e-9) / 4);
        if (stepped >= 0.75)
            stepped = 1;

        // Never more than the window's largest texture: an image larger than that is decoded with its longer side at
        // the limit, asked for through that side alone so that rounding up the other cannot pass the limit either.
        double limit = (double)maxTextureSize / Math.Max(full.Width, full.Height);
        if (stepped > limit)
            return full.Width >= full.Height ? new PixelSize(maxTextureSize, 0) : new PixelSize(0, maxTextureSize);
        if (stepped >= 1)
            return full;
        return new PixelSize(
            Math.Clamp((int)Math.Ceiling(full.Width * stepped - 1e-9), 1, full.Width),
            Math.Clamp((int)Math.Ceiling(full.Height * stepped - 1e-9), 1, full.Height));
    }

    /// <summary>
    /// A rendition that serves <paramref name="size"/>: for SVG exactly that size, for raster the smallest at least as
    /// large; none larger than <paramref name="maxTextureSize"/>, which one decoded for a window with a larger limit may be.
    /// </summary>
    public ImageRendition? Find(PixelSize size, bool monochrome, int maxTextureSize)
    {
        ImageRendition? best = null;
        foreach (ImageRendition r in _renditions)
        {
            if (r.Monochrome != monochrome || r.Width > maxTextureSize || r.Height > maxTextureSize)
                continue;
            if (IsVector ? r.Requested == size : r.Requested.Width >= size.Width && r.Requested.Height >= size.Height)
            {
                if (best is null || (long)r.Requested.Width * r.Requested.Height < (long)best.Requested.Width * best.Requested.Height)
                    best = r;
            }
        }

        return best;
    }

    public SharedWork<ImageRendition> LoadRendition(PixelSize size, bool monochrome, IPlatform? platform)
    {
        IImageDecoder? decoder = platform?.ImageDecoder;
        foreach (SharedWork<ImageRendition> pending in _pending)
        {
            if (pending.Size == size && pending.Monochrome == monochrome && pending.Decoder == decoder && !pending.Token.IsCancellationRequested)
                return pending;
        }

        var work = new SharedWork<ImageRendition> { Size = size, Monochrome = monochrome, Decoder = decoder };
        _pending.Add(work);
        CancellationToken token = work.Token;
        ReadOnlyMemory<byte> encoded = _encoded;
        PixelSize desired = size == PixelSize && !IsVector ? default : size;
        Task<DecodedImage> task = source.UsesAsyncDecoder(platform)
            ? LoadRenditionCoreAsync(source, scale, encoded, desired, monochrome, platform, token)
            : Task.Run(async () =>
            {
                ReadOnlyMemory<byte> data = encoded;
                if (data.IsEmpty)
                    data = (await source.Data.ReadAsync(scale, token).ConfigureAwait(false)).Data;
                token.ThrowIfCancellationRequested();
                return source.Decode(data.Span, desired, monochrome, platform, token);
            }, token);
        work.Complete(task, t =>
        {
            _pending.Remove(work);
            DecodedImage image = t.Result;
            var frames = new Bitmap[image.Frames.Length];
            var durations = new int[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = Bitmap.Adopt(image.Width, image.Height, image.Frames[i].Pixels);
                durations[i] = image.Frames[i].DurationMilliseconds;
            }

            var rendition = new ImageRendition(this, size, monochrome, frames, durations, image.LoopCount, image.ByteCount);
            _renditions.Add(rendition);
            if (!source.Data.KeepEncoded)
                SetEncoded(default); // Read again for another size; files, resources and bytes are cheap to read.
            ImageCache.Add(rendition);
            return rendition;
        }, () =>
        {
            _pending.Remove(work);
            ImageCache.Forget(this);
        });
        return work;
    }

    public void Remove(ImageRendition rendition) => _renditions.Remove(rendition);

    private static async Task<(SourceInfo Info, EncodedImage Encoded)> ReadInfoCoreAsync(
        ImageSource source, int scale, IPlatform? platform, CancellationToken token)
    {
        EncodedImage encoded = await source.Data.ReadAsync(scale, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        SourceInfo info = await source.ReadInfoAsync(encoded.Data, platform, token).ConfigureAwait(false);
        return (info, encoded);
    }

    private static async Task<DecodedImage> LoadRenditionCoreAsync(
        ImageSource source, int scale, ReadOnlyMemory<byte> encoded, PixelSize desired, bool monochrome, IPlatform? platform, CancellationToken token)
    {
        ReadOnlyMemory<byte> data = encoded;
        if (data.IsEmpty)
            data = (await source.Data.ReadAsync(scale, token).ConfigureAwait(false)).Data;
        token.ThrowIfCancellationRequested();
        return await source.DecodeAsync(data, desired, monochrome, platform, token).ConfigureAwait(false);
    }
}

/// <summary>One decoded size of a source: a bitmap per frame.</summary>
internal sealed class ImageRendition(ImageEntry entry, PixelSize requested, bool monochrome, Bitmap[] frames, int[] durations, int loopCount, long byteCount)
{
    public ImageEntry Entry => entry;

    /// <summary>The size asked for (the rendition's frames cover it; for SVG they are exactly this size).</summary>
    public PixelSize Requested => requested;

    public bool Monochrome => monochrome;

    public Bitmap[] Frames => frames;

    /// <summary>How long each frame shows, in milliseconds; zero for a still image.</summary>
    public int[] Durations => durations;

    public int LoopCount => loopCount;

    public long ByteCount => byteCount;

    public bool IsAnimated => frames.Length > 1;

    /// <summary>The width of the frames, in pixels.</summary>
    public int Width => frames[0].Width;

    /// <summary>The height of the frames, in pixels.</summary>
    public int Height => frames[0].Height;

    public int References { get; set; }

    /// <summary>When it was added to the cache (<see cref="Environment.TickCount64"/>).</summary>
    public long DecodedAt { get; set; }

    public bool IsEvicted { get; set; }

    internal ImageRendition? Older { get; set; }

    internal ImageRendition? Newer { get; set; }
}

/// <summary>
/// Work several requests share: it runs off the UI thread under its own token, finishes on the UI thread whether or
/// not anyone still waits, and is cancelled only when every request that joined it has been cancelled.
/// </summary>
internal sealed class SharedWork<T>
{
    private readonly CancellationTokenSource _source;
    private readonly TaskCompletionSource<T> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _waiters;

    public SharedWork()
    {
        _source = new CancellationTokenSource();
        Token = _source.Token; // Kept: the source is disposed when the work finishes.
    }

    public CancellationToken Token { get; }

    /// <summary>How many requests wait for the result.</summary>
    public int Waiters => Volatile.Read(ref _waiters);

    public PixelSize Size { get; init; }

    public bool Monochrome { get; init; }

    /// <summary>The decoder the work uses; only requests for the same decoder join it.</summary>
    public IImageDecoder? Decoder { get; init; }

    /// <summary>Waits for the result, as one of the requests; cancelling <paramref name="token"/> leaves the work to the others.</summary>
    public async Task<T> Join(CancellationToken token)
    {
        if (_result.Task.IsCompleted || !token.CanBeCanceled)
        {
            Interlocked.Increment(ref _waiters); // A request that cannot be cancelled keeps the work alive.
            return await _result.Task;
        }

        Interlocked.Increment(ref _waiters);
        CancellationTokenRegistration registration = token.UnsafeRegister(static (state, _) => ((SharedWork<T>)state!).Leave(), this);
        try
        {
            return await _result.Task.WaitAsync(token);
        }
        finally
        {
            // If the callback has not run yet (normal completion, or WaitAsync inlined synchronously in the same
            // ScopeContext before LIFO cancellation reached registration), Unregister claims it so Leave runs once.
            if (registration.Unregister())
                Leave();
            registration.Dispose();
        }
    }

    /// <summary>Finishes the work on the UI thread: <paramref name="finish"/> with the result, <paramref name="failed"/> otherwise.</summary>
    public void Complete<TResult>(Task<TResult> task, Func<Task<TResult>, T> finish, Action failed)
    {
        UIDispatcher.WhenDone(task, null, static state =>
        {
            var (work, t, f, fail) = ((SharedWork<T>, Task<TResult>, Func<Task<TResult>, T>, Action))state!;
            if (t.IsCompletedSuccessfully)
            {
                try
                {
                    work._result.TrySetResult(f(t));
                }
                catch (Exception e)
                {
                    fail();
                    work._result.TrySetException(e);
                }
            }
            else
            {
                fail();
                if (t.IsCanceled)
                    work._result.TrySetCanceled();
                else
                    work._result.TrySetException(t.Exception!.InnerExceptions.Count == 1 ? t.Exception.InnerException! : t.Exception);
            }

            work._source.Dispose();
        }, (this, task, finish, failed));
    }

    /// <summary>On whatever thread cancels a request's token.</summary>
    private void Leave()
    {
        if (Interlocked.Decrement(ref _waiters) == 0 && !_result.Task.IsCompleted)
        {
            try
            {
                _source.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }
}
