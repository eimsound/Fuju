using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>How an image fills its node's content box. The names and meanings are WinUI's <c>Stretch</c>.</summary>
public enum Stretch : byte
{
    /// <summary>At its natural size, aligned in the box; what does not fit is cut off.</summary>
    None,

    /// <summary>Scaled to the box in each direction on its own, so the aspect ratio may change.</summary>
    Fill,

    /// <summary>Scaled, keeping its aspect ratio, to the largest size that fits; aligned in the space left.</summary>
    Uniform,

    /// <summary>Scaled, keeping its aspect ratio, to the smallest size that covers the box; aligned, and cut off where it overflows.</summary>
    UniformToFill,
}

/// <summary>Where an image node is in loading its source.</summary>
public enum ImageLoadState : byte
{
    /// <summary>The node has no source, or is not in a window.</summary>
    Empty,

    /// <summary>The source is being read and decoded.</summary>
    Loading,

    /// <summary>The image is shown.</summary>
    Loaded,

    /// <summary>The source could not be read or decoded; <see cref="ImageNode.LoadError"/> says why.</summary>
    Failed,
}

/// <summary>An image: a raster or SVG <see cref="ImageSource"/>, loaded off the UI thread and drawn at the size shown. Created with <c>UI.Image</c>.</summary>
/// <remarks>
/// <para>
/// <b>Size.</b> The image's natural size is its size in logical pixels (pixels divided by the scale of the high-DPI
/// variant read; an SVG document's own width and height). Laid out, the node takes its natural size, scaled down to
/// fit the largest size its constraints allow and up to the smallest they demand, keeping the aspect ratio unless
/// <see cref="StretchMode"/> is <see cref="Stretch.Fill"/> (which fills the constrained dimensions on their own) or
/// <see cref="Stretch.None"/> (natural size). A fixed width therefore gives the height of the aspect ratio, and a
/// stretched child of a column the column's width. Until the header is read the node has no size of its own (or its
/// placeholder's). Padding is inside the node, as for every node.
/// </para>
/// <para>
/// <b>Drawing.</b> The image is drawn into the content box according to <see cref="StretchMode"/> and the alignment
/// (start and end follow the layout direction; the image itself is not mirrored). The node's corner radius rounds
/// the image where it meets the box's corners and clips it there otherwise, and <c>Clip</c>, borders, backgrounds,
/// opacity and state styles apply as to any node.
/// </para>
/// <para>
/// <b>Loading.</b> The source is read and decoded off the UI thread through the image cache (<see cref="ImageCache"/>),
/// at the size it is drawn at in device pixels, never larger than the image; it is decoded again when the drawn size
/// grows by more than the decode's margin (or, for SVG, whenever it changes), the old rendition showing until the
/// new one is ready. The load belongs to the scope the node was created in, so removing its component cancels it.
/// While loading, the node shows its <see cref="Modifiers.Placeholder(ImageNode, Func{Node})"/> if it has one; if
/// the load fails, its error content; both fill the content box, and neither has a default look. The image appears at
/// once when it is ready, with no fade-in: the Fluent tokens the theme takes from WinUI (Theming/FluentTokens.md) have
/// none for images. A fade-in is an opacity that follows <see cref="LoadState"/>, with a transition, and may start at
/// zero: the decode is asked for when the node is laid out, whether or not it is painted. A node hidden with
/// <c>.Visible(false)</c> is not laid out and reads only the image's header until it is shown. To decode an image
/// before any node shows it, use <see cref="ImageCache.PreloadAsync"/>. An enter animation (<c>.Enter</c>) plays when
/// the node is inserted, which may be before its pixels arrive.
/// </para>
/// <para>
/// <b>Animation.</b> Animated images (GIF, APNG, animated WebP) play their frames at their own timing, on the window's frame clock, only
/// while the node is in a window, visible and not clipped away entirely; a clipped-away or hidden image asks for no
/// frames, and resumes where its timeline is when it shows again. With reduced motion the first frame is shown.
/// <see cref="IsPlaying"/> holds it and lets it go on.
/// </para>
/// </remarks>
public sealed partial class ImageNode : Node
{
    // Tracked, and read by the load's source function: a change of any starts a new load.
    private ImageSource? _source;
    private PixelSize _needed;
    private int _scale = 1;
    private bool _monochrome;
    private bool _mounted;

    private byte _state; // An ImageLoadState; an enum given to Set would box it and keep enum formatting.
    private Exception? _error;

    private Stretch _stretch = Stretch.Uniform;
    private Align _alignX = Align.Center;
    private Align _alignY = Align.Center;
    private bool _playing = true;
    private Func<Node>? _placeholder;
    private Func<Exception, Node>? _errorContent;

    private readonly Resource<ImageLoad> _load;
    private readonly Scope? _owner;
    private ImageEntry? _entry;
    private ImageRendition? _shown;
    private Scope? _branch;
    private int _branchKind; // 0 none, 1 placeholder, 2 error
    private ImageAnimation? _animation;

    /// <summary>Creates an image node without a source.</summary>
    public ImageNode()
    {
        _owner = Scope.Current;
        // The resource's constructor rather than Resource.Create, whose check of the debounce boxes a TimeSpan and so
        // keeps TimeSpan and date formatting in every application that shows an image (about 12 KB).
        _load = new Resource<ImageLoad>(new SourcedInput<LoadInput, ImageLoad>(
            () => new LoadInput(ImageSource, Get(ref _needed), Get(ref _scale), Get(ref _monochrome), Get(ref _mounted)),
            Load), TimeSpan.Zero, null);
        new LoadWatcher(this).Run();
    }

    /// <summary>The image to show, or <see langword="null"/> for none. Tracked.</summary>
    public ImageSource? ImageSource
    {
        get => Get(ref _source);
        set
        {
            if (value == _source)
                return;
            Set(ref _source, value);
        }
    }

    /// <summary>How the image fills the content box. <see cref="Stretch.Uniform"/> by default, as in WinUI.</summary>
    public Stretch StretchMode
    {
        get => _stretch;
        set
        {
            if (value == _stretch)
                return;
            _stretch = value;
            InvalidateLayout();
        }
    }

    /// <summary>Where the image sits horizontally in the content box when it does not fill it; start and end follow the layout direction. Centred by default.</summary>
    public Align HorizontalImageAlignment
    {
        get => _alignX;
        set
        {
            if (value == _alignX)
                return;
            _alignX = value;
            InvalidatePaint();
        }
    }

    /// <summary>Where the image sits vertically in the content box when it does not fill it. Centred by default.</summary>
    public Align VerticalImageAlignment
    {
        get => _alignY;
        set
        {
            if (value == _alignY)
                return;
            _alignY = value;
            InvalidatePaint();
        }
    }

    /// <summary>
    /// Whether only the image's coverage is drawn, in the inherited foreground colour (the nearest ancestor's
    /// <c>Foreground</c>, else the theme's primary text colour): for monochrome icons that follow the theme and the
    /// interaction states. Changing the colour repaints without decoding again.
    /// </summary>
    public bool IsMonochrome
    {
        get => Get(ref _monochrome);
        set
        {
            if (value == _monochrome)
                return;
            Set(ref _monochrome, value);
            InvalidatePaint();
        }
    }

    /// <summary>
    /// Whether an animated image plays; on by default. Off, it holds the frame it shows, the first if it has not played
    /// yet, and asks for no frames; on again, it goes on from there. With reduced motion the first frame is shown either way.
    /// Does nothing to a still image.
    /// </summary>
    public bool IsPlaying
    {
        get => _playing;
        set
        {
            if (value == _playing)
                return;
            _playing = value;
            InvalidatePaint();
        }
    }

    /// <summary>Where the node is in loading its source. Tracked.</summary>
    public ImageLoadState LoadState => (ImageLoadState)Get(ref _state);

    /// <summary>Why the last load failed, or <see langword="null"/>. Tracked.</summary>
    public Exception? LoadError => Get(ref _error);

    /// <summary>The image's natural size in logical pixels, once its header has been read; empty before.</summary>
    public Size NaturalSize => _entry is { HasInfo: true } entry ? entry.NaturalSize : default;

    /// <summary>Creates the subtree shown while the image loads, or <see langword="null"/> for none.</summary>
    internal Func<Node>? PlaceholderFactory
    {
        get => _placeholder;
        set
        {
            bool replaced = value != _placeholder;
            _placeholder = value;
            UpdateBranch(replaced && _branchKind == 1);
        }
    }

    /// <summary>Creates the subtree shown when the image failed to load, or <see langword="null"/> for none.</summary>
    internal Func<Exception, Node>? ErrorFactory
    {
        get => _errorContent;
        set
        {
            bool replaced = value != _errorContent;
            _errorContent = value;
            UpdateBranch(replaced && _branchKind == 2);
        }
    }

    /// <summary>The rendition drawn now; for tests.</summary>
    internal ImageRendition? ShownRendition => _shown;

    /// <summary>The pixel size the node asked for last; for tests.</summary>
    internal PixelSize NeededPixels => _needed;

    /// <summary>The bitmap an animated image draws its frames through; for tests.</summary>
    internal Bitmap? AnimationBitmap => _animation?.Bitmap;

    /// <summary>The frame the node draws now; for tests.</summary>
    internal int FrameIndex => _animation?.Frame ?? 0;

    /// <summary>Whether a frame timer is pending; for tests.</summary>
    internal bool IsAnimating => _animation?.IsScheduled ?? false;

    /// <inheritdoc/>
    protected override void OnMount()
    {
        Set(ref _mounted, true);
        if (Host is { } host)
            Set(ref _scale, ScaleBucket(host.Scale));
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        Set(ref _mounted, false);

        // Out of the window the node holds nothing: the cache may evict what it showed, and mounting again loads
        // (from the cache, usually) anew.
        _animation?.Stop();
        _animation = null;
        if (_shown is not null)
        {
            ImageCache.Release(_shown);
            _shown = null;
        }
    }

    // ---- Loading ----

    private Task<ImageLoad> Load(LoadInput input, CancellationToken token)
    {
        if (input.Source is null || !input.Mounted || Host is not { } host)
            return Task.FromResult(default(ImageLoad));
        return ImageCache.LoadAsync(input.Source, input.Scale, input.Needed, input.Monochrome, host.MaxImageSize, host.Platform, token);
    }

    /// <summary>Follows the load: what is shown, the state, the placeholder or error content.</summary>
    private void Update()
    {
        Resource<ImageLoad> load = _load;
        bool loading = load.IsLoading;
        Exception? error = load.Error;
        ImageLoad value = load.Value;
        ImageSource? source = _source;

        ImageEntry? entry = value.Entry is { } e && e.Source.Equals(source) ? e : null;
        if (!ReferenceEquals(entry, _entry))
        {
            Size before = _entry is { HasInfo: true } old ? old.NaturalSize : default;
            _entry = entry;
            if ((entry is { HasInfo: true } ? entry.NaturalSize : default) != before)
                InvalidateLayout();
        }

        ImageRendition? rendition = entry is null ? null : value.Rendition;
        if (rendition is { IsEvicted: true })
        {
            // Evicted before this node took it (ImageCache.Clear right after the decode): load it again.
            rendition = null;
            if (!loading && _mounted)
                load.Reload();
        }
        if (!ReferenceEquals(rendition, _shown) && (rendition is not null || entry is null || error is not null))
        {
            if (rendition is not null)
                ImageCache.Acquire(rendition);
            if (_shown is not null)
                ImageCache.Release(_shown);
            _shown = rendition;
            _animation?.Stop();
            _animation = rendition is { IsAnimated: true } ? new ImageAnimation(this, rendition) : null;
            InvalidatePaint();
        }

        ImageLoadState state = source is null || !_mounted ? ImageLoadState.Empty
            : _shown is not null ? ImageLoadState.Loaded
            : error is not null && !loading ? ImageLoadState.Failed
            : ImageLoadState.Loading;
        if (error is not null && loading)
            error = null;
        Set(ref _state, (byte)state);
        Set(ref _error, state == ImageLoadState.Failed ? error : null);
        UpdateBranch();
    }

    /// <param name="rebuild">Whether what creates the subtree shown now was replaced, so that a new one is created even in the same state.</param>
    private void UpdateBranch(bool rebuild = false)
    {
        var state = (ImageLoadState)_state;
        int kind = state == ImageLoadState.Failed && _errorContent is not null ? 2
            : state == ImageLoadState.Loading && _placeholder is not null ? 1
            : 0;
        if (!rebuild && kind == _branchKind && (kind == 0 || _branch is not null))
            return;
        _branch?.Dispose();
        _branch = null;
        if (Children.Length > 0)
            RemoveChildAt(0);
        _branchKind = kind;
        if (kind == 0)
            return;
        var branch = new Scope(_owner ?? Host?.RootScope, this);
        _branch = branch;
        Exception? error = _error;
        Func<Node> create = kind == 1 ? _placeholder! : () => _errorContent!(error!);
        AddChild(branch.Run(create));
    }

    // ---- Layout ----

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        if (_entry is not { HasInfo: true } entry)
            return base.MeasureContent(pass, constraints, padding);

        Size size = constraints.Constrain(Natural(entry.NaturalSize, constraints, _stretch));

        // The decode is asked for here, once the size it is drawn at is known, and not only when the node paints: a
        // node at opacity 0 (the start of a fade-in) is not painted, and must load all the same.
        if (Host is { } host && size.Width > 0 && size.Height > 0)
            Request(host.Scale, Place(new Rect(0, 0, size.Width, size.Height), entry.NaturalSize, _stretch, _alignX, _alignY, false).Size);

        // A placeholder still showing while the first rendition decodes fills the box.
        if (Children.Length > 0)
        {
            int start = pass.Gather(this, out int count);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    Node child = pass.ChildAt(start + i);
                    child.Measure(pass, Constraints.Tight(size));
                    child.SetPosition(new Point(padding.Left, padding.Top));
                }
            }
            finally
            {
                pass.Release(start);
            }
        }

        return size;
    }

    /// <summary>The size of the content for a natural size under constraints; see the remarks on the class.</summary>
    internal static Size Natural(Size natural, in Constraints c, Stretch stretch)
    {
        if (!(natural.Width > 0 && natural.Height > 0))
            return default;
        switch (stretch)
        {
            case Stretch.None:
                return natural;
            case Stretch.Fill:
                return new Size(Math.Clamp(natural.Width, c.MinWidth, c.MaxWidth), Math.Clamp(natural.Height, c.MinHeight, c.MaxHeight));
            default:
                float fit = MathF.Min(c.MaxWidth / natural.Width, c.MaxHeight / natural.Height); // Infinite when unbounded.
                float k = MathF.Min(1, fit);
                float demand = MathF.Max(c.MinWidth / natural.Width, c.MinHeight / natural.Height);
                if (demand > k)
                    k = MathF.Min(demand, fit);
                return new Size(natural.Width * k, natural.Height * k);
        }
    }

    // ---- Painting ----

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        ImageEntry? entry = _entry;
        if (entry is not { HasInfo: true })
            return;
        Edges padding = ResolvedPadding;
        var box = new Rect(padding.Left, padding.Top, Size.Width - padding.Horizontal, Size.Height - padding.Vertical);
        if (box.Width <= 0 || box.Height <= 0)
            return;
        Rect dest = Place(box, entry.NaturalSize, _stretch, _alignX, _alignY, IsRightToLeft);
        Request(context.Scale, dest.Size);

        ImageRendition? shown = _shown;
        if (shown is null || shown.IsEvicted)
            return;

        // What of the image is inside the box, in the bitmap's pixels.
        Rect visible = dest.Intersect(box);
        if (visible.IsEmpty)
            return;
        float kx = shown.Width / dest.Width, ky = shown.Height / dest.Height;
        var source = new Rect((visible.X - dest.X) * kx, (visible.Y - dest.Y) * ky, visible.Width * kx, visible.Height * ky);

        ImageAnimation? animation = _animation;
        bool clip = animation is not null;
        CornerRadii radii = StyleDataOrNull is { } style ? style.Current.RadiiFor(IsRightToLeft) : default;
        if (radii != default && visible != new Rect(0, 0, Size.Width, Size.Height))
        {
            // Rounded where the image does not reach the node's corners: clip to the node's rounded bounds.
            clip = true;
        }

        if (clip)
        {
            Rect bounds = radii == default ? box : new Rect(0, 0, Size.Width, Size.Height);
            if (!context.PushClip(bounds, radii))
            {
                animation?.Pause(); // Clipped away: no frames until a paint shows it again.
                return;
            }
        }

        Bitmap bitmap = shown.Frames[0];
        if (animation is not null)
        {
            animation.Current(Host!.Clock.ReducesMotion);
            bitmap = animation.Bitmap;
        }

        Color tint = _monochrome ? Foreground() : Color.White;
        context.DrawImage(bitmap, source, visible, clip ? default : radii, tint);
        if (clip)
            context.PopClip();
    }

    /// <summary>Asks for the rendition the drawn size needs, if the one shown does not serve it.</summary>
    private void Request(float scale, Size drawn)
    {
        var needed = new PixelSize(Math.Max(1, (int)MathF.Ceiling(drawn.Width * scale - 0.01f)), Math.Max(1, (int)MathF.Ceiling(drawn.Height * scale - 0.01f)));
        int bucket = ScaleBucket(scale);
        if (bucket != _scale)
            Set(ref _scale, bucket);
        if (needed == _needed)
            return;
        ImageRendition? shown = _shown;
        if (shown is not null && _entry is { } entry && !entry.IsVector)
        {
            // A raster rendition serves any size it covers, and the whole image any size at all.
            bool whole = shown.Requested == entry.PixelSize;
            if (whole || (shown.Requested.Width >= needed.Width && shown.Requested.Height >= needed.Height))
            {
                if (_needed.Width == 0)
                    Set(ref _needed, needed);
                return;
            }
        }

        Set(ref _needed, needed);
    }

    /// <summary>Where the whole image goes, relative to the node, for a content box.</summary>
    internal static Rect Place(Rect box, Size natural, Stretch stretch, Align alignX, Align alignY, bool rightToLeft)
    {
        float w, h;
        switch (stretch)
        {
            case Stretch.None:
                w = natural.Width;
                h = natural.Height;
                break;
            case Stretch.Fill:
                return box;
            default:
                float sx = box.Width / natural.Width, sy = box.Height / natural.Height;
                float k = stretch == Stretch.Uniform ? MathF.Min(sx, sy) : MathF.Max(sx, sy);
                w = natural.Width * k;
                h = natural.Height * k;
                break;
        }

        float fx = Fraction(alignX);
        if (rightToLeft)
            fx = 1 - fx;
        return new Rect(box.X + (box.Width - w) * fx, box.Y + (box.Height - h) * Fraction(alignY), w, h);

        static float Fraction(Align align) => align switch
        {
            Align.Start or Align.Baseline => 0,
            Align.End or Align.LastBaseline => 1,
            _ => 0.5f,
        };
    }

    private Color Foreground()
    {
        PaintEnvironment environment = Host!.PaintEnvironment;
        return environment.HasForeground ? environment.Foreground : environment.Theme.Get(ThemeColors.Foreground);
    }

    private static int ScaleBucket(float scale) => Math.Clamp((int)MathF.Ceiling(scale - 0.01f), 1, 4);

    /// <summary>Called on the UI thread when an animated image's next frame is due.</summary>
    internal void OnFrameDue()
    {
        if (IsMounted)
            InvalidatePaint();
    }

    private readonly struct LoadInput(ImageSource? source, PixelSize needed, int scale, bool monochrome, bool mounted) : IEquatable<LoadInput>
    {
        public readonly ImageSource? Source = source;
        public readonly PixelSize Needed = needed;
        public readonly int Scale = scale;
        public readonly bool Monochrome = monochrome;
        public readonly bool Mounted = mounted;

        public bool Equals(LoadInput other) =>
            Source == other.Source && Needed == other.Needed && Scale == other.Scale && Monochrome == other.Monochrome && Mounted == other.Mounted;

        public override bool Equals(object? obj) => obj is LoadInput other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Source, Needed, Scale, Monochrome, Mounted);
    }

    private sealed class LoadWatcher(ImageNode node) : Computation
    {
        private protected override void Execute() => node.Update();
    }
}
