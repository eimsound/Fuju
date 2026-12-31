using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Testing;

/// <summary>
/// A platform without an operating system: windows are <see cref="TestWindow"/>s that a test drives, posted work
/// waits in a queue until the test runs it, and the clipboard and the system appearance are values the test sets.
/// </summary>
/// <remarks>
/// <see cref="UITest"/> builds on it and is what most tests use. Use the platform directly to drive the core's
/// contracts by hand. Everything happens on the thread the test runs on, except <see cref="Post"/>, which may be
/// called from any thread, as the contract requires.
/// </remarks>
public sealed partial class TestPlatform : IPlatform, IPlatformUriLauncher, IPlatformLocale, IDisposable
{
    private readonly Queue<Action> _posted = new();
    private readonly TestOptions _options;
    private readonly ITextSystem _text;
    private SystemAppearance _appearance;
    private Action? _appearanceObserver;

    /// <summary>Creates a platform set up as <paramref name="options"/> says, or with the defaults if it is <see langword="null"/>.</summary>
    public TestPlatform(TestOptions? options = null)
    {
        _options = options ?? new TestOptions();
        _text = _options.TextSystem ?? new TestTextSystem();
        _appearance = _options.Appearance;
        Scale = _options.Scale;
        PrimaryModifier = _options.PrimaryModifier;
        InterpretsKeys = _options.InterpretsKeys;
        SupportsMultipleWindows = _options.SupportsMultipleWindows;
        ImageDecoder = _options.ImageDecoder;
        _materialSupport = _options.MaterialSupport;
    }

    /// <inheritdoc/>
    public ITextSystem TextSystem => _text;

    /// <summary>The windows opened so far, in order, including closed ones.</summary>
    public List<TestWindow> Windows { get; } = [];

    /// <summary>The scale of windows opened from now on.</summary>
    public float Scale { get; set; }

    /// <summary>Whether <see cref="Quit"/> has been called.</summary>
    public bool QuitRequested { get; private set; }

    /// <summary>The in-memory clipboard.</summary>
    public TestClipboard TestClipboard { get; } = new();

    /// <inheritdoc/>
    public IClipboard? Clipboard => TestClipboard;

    /// <summary>
    /// The URIs the application opened with <see cref="UriLauncher"/>, in order: nothing is started, they are recorded.
    /// A URI that <see cref="UriLauncher"/> refused (a relative one, a scheme not allowed) is not among them.
    /// </summary>
    public List<Uri> OpenedUris { get; } = [];

    /// <inheritdoc/>
    /// <remarks>
    /// <see langword="true"/> by default. Set it to <see langword="false"/> to act as a system that cannot open URIs:
    /// <see cref="UriLauncher.IsSupported"/> is then <see langword="false"/> and opening returns <see langword="false"/>
    /// and records nothing.
    /// </remarks>
    public bool CanOpenUris { get; set; } = true;

    /// <inheritdoc/>
    public Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!CanOpenUris)
            return Task.FromResult(false);
        OpenedUris.Add(uri);
        return Task.FromResult(true);
    }

    /// <inheritdoc/>
    public KeyModifiers PrimaryModifier { get; set; }

    /// <summary>Whether the windows interpret key presses as macOS's do (<see cref="TestOptions.InterpretsKeys"/>); a test may change it.</summary>
    public bool InterpretsKeys { get; set; }

    /// <inheritdoc/>
    public bool HasWindowButtons => _options.HasWindowButtons;

    /// <summary>Whether the windows' drags start with the system's gesture (<see cref="TestOptions.DragGesture"/>).</summary>
    internal bool DragGesture => _options.DragGesture;

    /// <inheritdoc/>
    /// <remarks>From <see cref="TestOptions.SupportsMultipleWindows"/>; a test may change it, to test as on an iPhone or an Android phone.</remarks>
    public bool SupportsMultipleWindows { get; set; }

    /// <inheritdoc/>
    /// <remarks>Settable, so that a test can act as Windows (<see langword="true"/>) or as the other systems.</remarks>
    public bool OpensContextMenuOnRelease { get; set; }

    /// <inheritdoc/>
    /// <remarks>Settable, so that a test can exercise the Windows, macOS or Linux mouse-wheel curve.</remarks>
    public ScrollProfile WheelScrollProfile { get; set; } = ScrollProfile.Default;

    /// <inheritdoc/>
    /// <remarks>Settable, so that a test can act as iOS (<see cref="Fuju.Platform.TouchOverscroll.Bounce"/>) or Android (<see cref="Fuju.Platform.TouchOverscroll.Stretch"/>).</remarks>
    public TouchOverscroll TouchOverscroll { get; set; }

    /// <inheritdoc/>
    /// <remarks>Settable, so that a test can act as a system that sends no momentum after a trackpad's scroll (Linux, an iPad).</remarks>
    public bool FlingsScrollGestures { get; set; }

    /// <inheritdoc/>
    /// <remarks>None by default (<see cref="TestOptions.ImageDecoder"/>); set one for code that loads encoded images.</remarks>
    public Fuju.Imaging.IImageDecoder? ImageDecoder { get; set; }

    /// <summary>
    /// The user's accessibility timeout, as Android reports one: <see cref="RecommendedTimeout"/> gives it where it is
    /// longer than the application's time. None by default, as on a system without the setting.
    /// </summary>
    public TimeSpan? AccessibilityTimeout { get; set; }

    /// <inheritdoc/>
    public TimeSpan RecommendedTimeout(TimeSpan original, Fuju.Accessibility.TimeoutContent content) =>
        AccessibilityTimeout is { } timeout && timeout > original ? timeout : original;

    /// <summary>The user's preferred languages and formats. Changing them notifies all open windows.</summary>
    public UiLocale Locale
    {
        get => field;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
            foreach (TestWindow window in Windows)
                window.Events.OnLocaleChanged();
        }
    } = UiLocale.System;

    /// <summary>The appearance reported to the core; setting it notifies the core, as a change of the system setting does.</summary>
    public SystemAppearance Appearance
    {
        get => _appearance;
        set
        {
            _appearance = value;
            _appearanceObserver?.Invoke();
        }
    }

    /// <summary>The largest texture size of the windows' default renderers.</summary>
    public int MaxTextureSize => _options.MaxTextureSize;

    /// <summary>Whether windows open on a <see cref="RecordingPaintSink"/> instead of a <see cref="TestRenderer"/>.</summary>
    internal bool PaintsIntoSink => _options.PaintsIntoSink;

    /// <summary>Whether sink-backed windows and popups provide native text fields through <see cref="IPlatformNativeTextFields"/>.</summary>
    internal bool NativeTextFields => _options.NativeTextFields;

    /// <summary>Whether windows can open popups (true by default); a platform without them returns none.</summary>
    public bool SupportsPopups { get; set; } = true;

    /// <summary>The screens, in screen units (device pixels); one 1920 by 1080 screen at <see cref="Scale"/> unless set.</summary>
    public List<TestScreen> Screens { get; } = [];

    /// <summary>The screen containing a point in screen units, else the nearest.</summary>
    public TestScreen ScreenAt(Point point)
    {
        if (Screens.Count == 0)
            return new TestScreen(new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), Scale);
        TestScreen best = Screens[0];
        float bestDistance = float.MaxValue;
        foreach (TestScreen screen in Screens)
        {
            Rect b = screen.Bounds;
            float dx = Math.Max(0, Math.Max(b.X - point.X, point.X - (b.X + b.Width)));
            float dy = Math.Max(0, Math.Max(b.Y - point.Y, point.Y - (b.Y + b.Height)));
            float distance = dx * dx + dy * dy;
            if (distance < bestDistance)
            {
                best = screen;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>Runs inside <see cref="Run"/> after the ready callback, standing in for the event loop.</summary>
    public Action<TestPlatform>? Script { get; set; }

    /// <summary>How many times <see cref="Post"/> has been called, from any thread.</summary>
    public int PostCount { get; private set; }

    /// <summary>The number of posted actions not yet run.</summary>
    public int PendingPosts
    {
        get
        {
            lock (_posted)
                return _posted.Count;
        }
    }

    /// <inheritdoc/>
    public void ObserveAppearance(Action? changed) => _appearanceObserver = changed;

    /// <inheritdoc/>
    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        TestWindow window;
        if (_options.PaintsIntoSink)
        {
            var sink = new RecordingPaintSink { MaxImageSize = _options.MaxTextureSize };
            window = NativeTextFields
                ? new NativeTextFieldTestWindow(options, events, Scale, _options.FrameInterval, sink) { Platform = this }
                : new TestWindow(options, events, Scale, _options.FrameInterval, sink) { Platform = this };
        }
        else
        {
            TestRenderer renderer = _options.CreateRenderer is { } create ? new TestRenderer(create()) : new TestRenderer(_options.MaxTextureSize);
            window = new TestWindow(options, events, Scale, _options.FrameInterval, renderer) { Platform = this };
        }

        Windows.Add(window);
        return window;
    }

    /// <inheritdoc/>
    /// <remarks>Calls <paramref name="onReady"/>, runs what it posted, then <see cref="Script"/>, then what that posted.</remarks>
    public void Run(Action onReady)
    {
        ArgumentNullException.ThrowIfNull(onReady);
        onReady();
        DrainPosted();
        Script?.Invoke(this);
        DrainPosted();
    }

    /// <inheritdoc/>
    public void Quit() => QuitRequested = true;

    /// <inheritdoc/>
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_posted)
        {
            _posted.Enqueue(action);
            PostCount++;
            Monitor.PulseAll(_posted);
        }
    }

    /// <summary>Runs the oldest posted action, if any, as the event loop would. Returns whether one ran.</summary>
    public bool RunOnePosted()
    {
        Action? action;
        lock (_posted)
        {
            if (!_posted.TryDequeue(out action))
                return false;
        }

        action();
        return true;
    }

    /// <summary>Runs posted actions, including ones they post, until none is left; returns how many ran.</summary>
    public int DrainPosted()
    {
        int count = 0;
        while (RunOnePosted())
            count++;
        return count;
    }

    /// <summary>Blocks until something is posted or the timeout passes; returns whether anything is waiting.</summary>
    public bool WaitForPost(TimeSpan timeout)
    {
        long deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        lock (_posted)
        {
            while (_posted.Count == 0)
            {
                long left = deadline - Environment.TickCount64;
                if (left <= 0 || !Monitor.Wait(_posted, (int)Math.Min(left, int.MaxValue)))
                    return _posted.Count > 0;
            }

            return true;
        }
    }

    /// <summary>Disposes the windows' renderers.</summary>
    public void Dispose()
    {
        foreach (TestWindow window in Windows)
            window.Dispose();
    }
}

/// <summary>A clipboard that holds a string, a PNG image, files, or the other formats of the content last put on it, in memory.</summary>
public sealed class TestClipboard : IClipboard
{
    private string? _text;
    private byte[]? _image;
    private StorageItem[]? _files;
    private bool _cut;

    /// <summary>The text on the clipboard, or <see langword="null"/>. Setting it drops the other formats, any image and any files.</summary>
    public string? Text
    {
        get => _text;
        set
        {
            _text = value;
            Content = null;
            _image = null;
            SetFiles(null, false);
        }
    }

    /// <summary>
    /// The PNG image on the clipboard, or <see langword="null"/>. Setting it drops the text and the other formats;
    /// as another application's copy puts it on the clipboard in a test.
    /// </summary>
    public byte[]? Image
    {
        get => _image;
        set
        {
            _image = value;
            _text = null;
            Content = null;
            SetFiles(null, false);
        }
    }

    /// <summary>
    /// The files on the clipboard, or <see langword="null"/>. Setting it drops the text, the other formats and the image
    /// and marks the files as copied; as a file manager's copy puts them on the clipboard in a test.
    /// </summary>
    public StorageItem[]? Files
    {
        get => _files;
        set
        {
            Text = null;
            SetFiles(value, false);
        }
    }

    /// <summary>Whether <see cref="Files"/> were cut rather than copied (<see cref="SetFilesAsync"/>). Settable, for a file manager's cut in a test.</summary>
    public bool FilesAreCut
    {
        get => _cut;
        set => _cut = value;
    }

    private void SetFiles(StorageItem[]? files, bool cut)
    {
        _files = files;
        _cut = cut;
    }

    /// <summary>The content last put on the clipboard with <see cref="SetContentAsync"/>, or <see langword="null"/> after text, an image or files alone were.</summary>
    public ClipboardContent? Content { get; private set; }

    /// <summary>The clipboard's data in a format other than plain text, or <see langword="null"/> if it has none in it.</summary>
    /// <param name="mimeType">The MIME type, such as <c>text/html</c>.</param>
    public string? GetFormat(string mimeType) => Content?.Get(mimeType);

    /// <inheritdoc/>
    public bool SupportsCustomFormats => true;

    /// <inheritdoc/>
    public bool SupportsImages => true;

    /// <inheritdoc/>
    public bool SupportsFiles => true;

    /// <inheritdoc/>
    public bool SupportsCutFiles => true;

    /// <inheritdoc/>
    public bool? HasText => !string.IsNullOrEmpty(Text);

    /// <inheritdoc/>
    public bool? HasImage => Image is { Length: > 0 };

    /// <inheritdoc/>
    public bool? HasFiles => Files is { Length: > 0 };

    /// <inheritdoc/>
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => new(Text);

    /// <inheritdoc/>
    public ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        return new(Image is { } image ? image.ToArray() : null);
    }

    /// <inheritdoc/>
    public ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)
    {
        Image = png.ToArray();
        return new ValueTask<bool>(true);
    }

    /// <inheritdoc/>
    public ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<StorageItem[]?>(cancellationToken);
        return new(Files is { Length: > 0 } files ? [.. files] : null);
    }

    /// <inheritdoc/>
    public ValueTask<bool> HasCutFilesAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        return new(FilesAreCut && Files is { Length: > 0 });
    }

    /// <inheritdoc/>
    public ValueTask<bool> SetFilesAsync(IReadOnlyList<StorageItem> files, bool cut = false)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
            return new ValueTask<bool>(false);
        Files = [.. files];
        FilesAreCut = cut;
        return new ValueTask<bool>(true);
    }

    /// <summary>
    /// The clipboard's data in a format: the text for <c>text/plain</c>, else the format of the content last put on it
    /// (<see cref="SetContentAsync"/>, as another application's copy puts it in a test).
    /// </summary>
    /// <inheritdoc/>
    public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        return new(IsPlainText(mimeType) ? Text : GetFormat(mimeType));
    }

    /// <inheritdoc/>
    public ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (string.Equals(mimeType, "image/png", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mimeType, "image/x-png", StringComparison.OrdinalIgnoreCase))
            return new(Image is { Length: > 0 });
        return new((IsPlainText(mimeType) ? Text : GetFormat(mimeType)) is not null);
    }

    private static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase) && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

    /// <inheritdoc/>
    public ValueTask<bool> SetTextAsync(string text)
    {
        Text = text;
        return new ValueTask<bool>(true);
    }

    /// <inheritdoc/>
    public ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Text = content.Text;
        Content = content;
        return new ValueTask<bool>(true);
    }
}
