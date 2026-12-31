using Android.Content;
using Android.Content.Res;
using Android.OS;
using System.Diagnostics.CodeAnalysis;
using Android.Views;
using Fuju.Android.Imaging;
using Fuju.Android.Typography;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Typography;
using Fuju.Wgpu;
using Fuju.Wgpu.Interop;

namespace Fuju.Android;

/// <summary>
/// The <see cref="IPlatform"/> for Android: one for the application's process, whose windows are shown each in an
/// activity of its own (<see cref="FujuActivity"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Activities and windows.</b> The first activity starts the application and shows its main window. Where the system
/// shows activities side by side (<see cref="SupportsMultipleWindows"/>: in multi-window mode, or on a large screen,
/// where the system enters split screen for it), another window starts an activity of its own in a new task, beside
/// the one in front (<c>FLAG_ACTIVITY_LAUNCH_ADJACENT</c>, <c>FLAG_ACTIVITY_NEW_DOCUMENT</c>,
/// <c>FLAG_ACTIVITY_MULTIPLE_TASK</c>), with an extra that names the window, and appears once that activity's surface
/// exists; until then it is open but not on the screen, its size the one it was described with. An activity the system
/// starts of its own accord shows another window from the main window's description
/// (<see cref="AppSession.OpenNewWindow"/>). An activity the user closes closes its window; a window the application
/// closes finishes its activity, and the task the window had of its own goes from the recent tasks with it. All the
/// windows draw with one device.
/// </para>
/// <para>
/// <b>The application's lifetime.</b> The application ends when its last window closes (<see cref="Quit"/>); an
/// activity that starts later starts it again.
/// </para>
/// </remarks>
public sealed partial class AndroidPlatform : IPlatform, IPlatformLocale, IPlatformUriLauncher, IPlatformSettingsStore, IPlatformNotifications, IPlatformOpenRequests, IDisposable
{
    /// <summary>The intent extra with the number of the window an activity was started for.</summary>
    internal const string WindowIdExtra = "fuju.window";

    private static AndroidPlatform? s_shared;

    private readonly ITextSystem? _givenTextSystem;
    private readonly Handler _handler;
    private readonly List<AndroidWindow> _windows = [];
    private AndroidTextSystem? _ownTextSystem;
    private AndroidClipboard? _clipboard;
    private ISharedPreferences? _settings;
    private AndroidNotifications? _notifications;
    private AppSession? _session;
    private (FujuActivity Activity, ISurfaceHolder Holder, int Width, int Height)? _connecting;
    private WgpuContext? _context;
    private Action? _appearanceChanged;
    private int _nextWindowId;
    private bool _quitting;
    private bool _disposed;

    /// <summary>Creates the Android platform.</summary>
    /// <param name="textSystem">
    /// The text system to expose as <see cref="TextSystem"/>, or <see langword="null"/> for an
    /// <see cref="AndroidTextSystem"/> created on first use and disposed with the platform.
    /// </param>
    public AndroidPlatform(ITextSystem? textSystem = null)
    {
        _givenTextSystem = textSystem;
        _handler = new Handler(Looper.MainLooper!);
    }

    /// <summary>The platform of the process, which every activity's window belongs to.</summary>
    internal static AndroidPlatform Shared => s_shared ??= new AndroidPlatform();

    /// <summary>
    /// An activity was created: it shows the window it was started for, if that window waits for it. Otherwise it waits
    /// for its first surface (<see cref="OnFirstSurface"/>), unless it was started for a window that has closed since.
    /// Whether the activity is to wait.
    /// </summary>
    internal bool ConnectActivity(FujuActivity activity, FujuSurfaceView view, int windowId)
    {
        if (windowId != 0)
        {
            foreach (AndroidWindow window in _windows)
            {
                if (window.ActivityRequestId == windowId && !window.HasActivity)
                {
                    window.AttachActivity(activity, view);
                    return false;
                }
            }

            if (_session is not null)
            {
                activity.FinishAndRemoveTask(); // The window it was started for closed before it came.
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// An activity that shows no window yet has its first surface: it starts the application and shows the main window,
    /// or shows another window from the main window's description.
    /// </summary>
    internal void OnFirstSurface(FujuActivity activity, ISurfaceHolder holder, int width, int height, Func<App> createApp)
    {
        if (_disposed)
            return;
        _connecting = (activity, holder, width, height);
        try
        {
            if (_session is null)
            {
                _session = App.Start(createApp(), this);
                _session.OpenMainWindow();
            }
            else
            {
                _session.OpenNewWindow();
            }
        }
        finally
        {
            _connecting = null;
        }
    }

    /// <summary>The windows of the application, in the order they opened.</summary>
    internal List<AndroidWindow> Windows => _windows;

    internal int NextWindowId() => ++_nextWindowId;

    /// <summary>
    /// The device every window draws with, created with the first surface, compatible with it: a surface for
    /// <paramref name="holder"/> on that device, or on a new one.
    /// </summary>
    internal unsafe WgpuContext ContextFor(ISurfaceHolder holder, out nint nativeWindow, out WGPUSurface surface)
    {
        if (_context is null)
        {
            (nativeWindow, surface, _context) = AndroidWindow.CreateContextAndSurface(holder);
            return _context;
        }

        surface = AndroidWindow.CreateSurface(_context, holder, out nativeWindow);
        return _context;
    }

    /// <summary>The device every window draws with, if one has been created.</summary>
    internal WgpuContext? SharedContext => _context;

    /// <summary>A window has gone: once none is left, the device goes.</summary>
    internal void OnWindowDisposed(AndroidWindow window)
    {
        _windows.Remove(window);
        if (_windows.Count == 0 && _context is { } context)
        {
            _context = null;
            context.Dispose();
        }
    }

    private const string OpenFilesSwitch = "Fuju.OpenFiles.IsSupported";

    /// <summary>Whether the application declares document types (the feature switch <c>Fuju.OpenFiles.IsSupported</c>, true where it is not set).</summary>
    [FeatureSwitchDefinition(OpenFilesSwitch)]
    internal static bool OpensFiles => !AppContext.TryGetSwitch(OpenFilesSwitch, out bool on) || on;

    private readonly OpenRequestQueue _openRequests = new();

    /// <inheritdoc/>
    /// <remarks>
    /// The intents the activity is started with and given while it runs (<see cref="FujuActivity"/>'s
    /// <c>onNewIntent</c>, the activity being a single task in an application that declares document types):
    /// <c>ACTION_VIEW</c>'s data and <c>ACTION_SEND</c>'s or <c>ACTION_SEND_MULTIPLE</c>'s <c>EXTRA_STREAM</c>, as
    /// items read and written through the content resolver.
    /// </remarks>
    public void ObserveOpenRequests(Action<StorageItem[]>? requested) => _openRequests.Observe(requested);

    /// <summary>The documents an intent an activity was given hands the application, delivered as one request.</summary>
    internal void OpenIntent(Intent? intent)
    {
        if (!OpensFiles || intent is null || _disposed)
            return;
        List<StorageItem>? items = null;
        void Add(global::Android.Net.Uri? uri)
        {
            // The items the pickers give: writable where the intent granted it, kept across runs where the grant persists.
            if (uri is { Scheme: ContentResolver.SchemeContent } && AndroidStorage.ItemFor(uri) is FileItem file)
                (items ??= []).Add(file);
        }

        switch (intent.Action)
        {
            case Intent.ActionView:
                Add(intent.Data);
                break;
            case Intent.ActionSend:
#pragma warning disable CA1422 // The typed overload is API 33+; the untyped one is what every version answers.
                Add(intent.GetParcelableExtra(Intent.ExtraStream) as global::Android.Net.Uri);
                break;
            case Intent.ActionSendMultiple:
                if (intent.GetParcelableArrayListExtra(Intent.ExtraStream) is { } uris)
                {
                    foreach (Java.Lang.Object uri in uris)
                        Add(uri as global::Android.Net.Uri);
                }
#pragma warning restore CA1422
                break;
        }

        if (items is not null)
            _openRequests.Deliver([.. items]);
    }

    /// <inheritdoc/>
    public ITextSystem TextSystem
    {
        get
        {
            if (_givenTextSystem is not null)
                return _givenTextSystem;
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _ownTextSystem ??= new AndroidTextSystem();
        }
    }

    /// <inheritdoc/>
    public IImageDecoder? ImageDecoder => SharedImageDecoder.Instance;

    private static class SharedImageDecoder
    {
        public static readonly AndroidImageDecoder Instance = new();
    }

    /// <inheritdoc/>
    public IClipboard? Clipboard => _clipboard ??= new AndroidClipboard(CurrentContext);

    /// <inheritdoc/>
    public bool CanOpenUris => true;

    /// <inheritdoc/>
    public Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)
    {
        ArgumentNullException.ThrowIfNull(uri);
        var intent = new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(uri.AbsoluteUri));
        Context context = CurrentContext;
        if (context is not global::Android.App.Activity)
            intent.AddFlags(ActivityFlags.NewTask); // Started from outside an activity: it needs a task of its own.
        try
        {
            context.StartActivity(intent);
            return Task.FromResult(true);
        }
        catch (ActivityNotFoundException)
        {
            return Task.FromResult(false); // No application takes the URI's scheme.
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The application's default shared preferences (<c>&lt;package&gt;_preferences</c>, private to the application in its
    /// data directory, kept until it is uninstalled or its data cleared); a write is applied at once in memory and
    /// written to disk in the background, which the system finishes before the activity stops.
    /// </remarks>
    public string? ReadSetting(string key) => Settings.GetString(key, null);

    /// <inheritdoc/>
    public void WriteSetting(string key, string? value)
    {
        using ISharedPreferencesEditor editor = Settings.Edit()!;
        if (value is null)
            editor.Remove(key);
        else
            editor.PutString(key, value);
        editor.Apply();
    }

    private ISharedPreferences Settings
    {
        get
        {
            if (_settings is not null)
                return _settings;
            Context context = CurrentContext.ApplicationContext ?? CurrentContext;
            return _settings = context.GetSharedPreferences(context.PackageName + "_preferences", FileCreationMode.Private)!;
        }
    }

    /// <inheritdoc/>
    /// <remarks>Always <see langword="true"/>: every Android application can post notifications; see <c>AndroidNotifications</c>.</remarks>
    public bool CanShowNotifications => true;

    /// <inheritdoc/>
    /// <remarks>
    /// Posted to the <c>NotificationManager</c> in the application's channel, once the user has given the
    /// <c>POST_NOTIFICATIONS</c> permission where the system has it; the first notification asks. See
    /// <c>AndroidNotifications</c>.
    /// </remarks>
    public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events) =>
        ShowNotification(new NotificationRequest(title) { Body = body }, events);

    /// <inheritdoc/>
    public IPlatformNotification? ShowNotification(NotificationRequest request, INotificationEvents events)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);
        _notifications ??= new AndroidNotifications(CurrentContext, () => LaunchingActivity);
        return _notifications.Show(request, events);
    }

    /// <inheritdoc/>
    public bool ShowsNotificationImages => true;

    /// <inheritdoc/>
    /// <remarks>Three, the most a notification shows.</remarks>
    public int MaximumNotificationButtons => AndroidNotifications.MaximumButtons;

    /// <inheritdoc/>
    public PixelSize NotificationImagePixelSize => new(AndroidNotifications.ImagePixels, AndroidNotifications.ImagePixels);

    /// <inheritdoc/>
    public object? PrepareNotificationImage(DecodedImage image) => AndroidNotifications.CreateBitmap(image);

    internal void OnIntent(Intent intent) => _notifications?.OnIntent(intent);

    /// <inheritdoc/>
    public KeyModifiers PrimaryModifier => KeyModifiers.Control;

    /// <inheritdoc/>
    public bool HasWindowButtons => false;

    /// <inheritdoc/>
    /// <remarks>
    /// Whether the system shows another activity of the application beside the one in front: while an activity is in
    /// multi-window mode (split screen, a free-form window), on a large screen (a smallest width of 600 dp or more, where
    /// launching an activity beside another enters split screen), or where the system has free-form windows.
    /// </remarks>
    public bool SupportsMultipleWindows
    {
        get
        {
            foreach (AndroidWindow window in _windows)
            {
                if (window.Activity is { IsInMultiWindowMode: true })
                    return true;
            }

            Context context = CurrentContext;
            if (context.Resources?.Configuration is { SmallestScreenWidthDp: >= 600 })
                return true; // Source: Android's large-screen guidelines: 600 dp and wider is a large screen, where FLAG_ACTIVITY_LAUNCH_ADJACENT splits the screen.
            return context.PackageManager?.HasSystemFeature(global::Android.Content.PM.PackageManager.FeatureFreeformWindowManagement) == true;
        }
    }

    /// <inheritdoc/>
    public ScrollProfile WheelScrollProfile => ScrollProfile.Windows;

    /// <inheritdoc/>
    /// <remarks>Android 12 and later stretch what is pulled past an edge; before them, Fuju's content stops at the edge.</remarks>
    public TouchOverscroll TouchOverscroll => OperatingSystem.IsAndroidVersionAtLeast(31) ? TouchOverscroll.Stretch : TouchOverscroll.None;

    /// <inheritdoc/>
    public SystemAppearance Appearance => ReadAppearance();

    /// <inheritdoc/>
    /// <remarks>
    /// <c>AccessibilityManager.getRecommendedTimeoutMillis</c> on Android 10 and later, which gives the user's "Time to
    /// take action" where it is longer; <paramref name="original"/> before.
    /// </remarks>
    public TimeSpan RecommendedTimeout(TimeSpan original, Fuju.Accessibility.TimeoutContent content)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(29) ||
            CurrentContext.GetSystemService(Context.AccessibilityService) is not global::Android.Views.Accessibility.AccessibilityManager manager)
            return original;
        int millis = (int)Math.Clamp(original.TotalMilliseconds, 0, int.MaxValue);
        // The flags are Android's FLAG_CONTENT_ICONS, FLAG_CONTENT_TEXT and FLAG_CONTENT_CONTROLS, bit for bit.
        int recommended = manager.GetRecommendedTimeoutMillis(millis, (global::Android.Views.Accessibility.ContentMode)(int)content);
        return recommended > millis ? TimeSpan.FromMilliseconds(recommended) : original;
    }

    /// <inheritdoc/>
    public UiLocale Locale
    {
        get
        {
            Context context = CurrentContext;
            string? languages = context.Resources?.Configuration?.Locales?.ToLanguageTags();
            return UiLocale.FromPreferences(languages?.Split(',') ?? [],
                use24HourClock: global::Android.Text.Format.DateFormat.Is24HourFormat(context));
        }
    }

    /// <inheritdoc/>
    public void ObserveAppearance(Action? changed) => _appearanceChanged = changed;

    /// <inheritdoc/>
    /// <remarks><c>onTrimMemory</c> and <c>onLowMemory</c> of the application's context; see <see cref="AndroidMemory"/>.</remarks>
    public void ObserveMemoryPressure(Action<bool>? warned) => AndroidMemory.Observe(warned);

    internal void NotifyAppearanceChanged() => _appearanceChanged?.Invoke();

    /// <inheritdoc/>
    /// <remarks>
    /// The window that is being opened for an activity that has its first surface takes that activity. Any other window
    /// starts an activity of its own beside the one in front, where the system shows activities side by side
    /// (<see cref="SupportsMultipleWindows"/>), unless it opens hidden, in which case it starts it when first shown.
    /// </remarks>
    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);

        AndroidWindow window;
        if (_connecting is { } connecting)
        {
            _connecting = null;
            window = new AndroidWindow(this, connecting.Activity, connecting.Holder, connecting.Width, connecting.Height, events);
            window.OpenIn(options.State);
        }
        else if (_context is not null && SupportsMultipleWindows)
        {
            window = new AndroidWindow(this, options, events);
            window.OpenIn(options.State);
            if (!options.Hidden)
                window.StartActivity();
        }
        else
        {
            throw new InvalidOperationException("Android shows this application's activities one at a time here: check WindowHost.CanOpenWindows before opening another window.");
        }

        _windows.Add(window);
        return window;
    }

    /// <summary>The activity to start another from: the focused window's, else any window's.</summary>
    internal FujuActivity? LaunchingActivity
    {
        get
        {
            FujuActivity? any = null;
            foreach (AndroidWindow window in _windows)
            {
                if (window.Activity is { } activity)
                {
                    if (window.IsFocused)
                        return activity;
                    any ??= activity;
                }
            }

            return any;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Android's main loop is driven by the operating system (<see cref="Looper.MainLooper"/>), so this method
    /// invokes <paramref name="onReady"/> immediately and returns.
    /// </remarks>
    public void Run(Action onReady)
    {
        ArgumentNullException.ThrowIfNull(onReady);
        ObjectDisposedException.ThrowIf(_disposed, this);
        onReady();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Closes every window, each finishing its activity, and then ends the session, so that the next activity to start
    /// starts the application again.
    /// </remarks>
    public void Quit()
    {
        if (_quitting)
            return;
        _quitting = true;
        try
        {
            AndroidWindow[] windows = _windows.ToArray();
            for (int i = windows.Length - 1; i >= 0; i--)
                windows[i].Close();
        }
        finally
        {
            _quitting = false;
        }

        _handler.Post(() =>
        {
            if (_session is not { } session || HasOpenWindow())
                return; // A window has opened since: the application runs on.
            _session = null;
            session.Dispose();
        });
    }

    private bool HasOpenWindow()
    {
        foreach (AndroidWindow window in _windows)
        {
            if (!window.IsClosed)
                return true;
        }

        return false;
    }

    /// <inheritdoc/>
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (_disposed)
            return;
        _handler.Post(action);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _appearanceChanged = null;
        _notifications?.ForgetAll();
        _notifications = null;
        _settings?.Dispose();
        _settings = null;
        foreach (AndroidWindow window in _windows.ToArray())
            window.Dispose();
        _windows.Clear();
        _context?.Dispose();
        _context = null;
        _ownTextSystem?.Dispose();
        _ownTextSystem = null;
        if (ReferenceEquals(s_shared, this))
            s_shared = null;
    }

    private Context CurrentContext => (Context?)LaunchingActivity ?? global::Android.App.Application.Context;

    private SystemAppearance ReadAppearance()
    {
        Context context = CurrentContext;
        Configuration? config = context.Resources?.Configuration;
        bool isDark = config is not null && (config.UiMode & UiMode.NightMask) == UiMode.NightYes;

        Color? accent = null;
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            int argb = context.GetColor(global::Android.Resource.Color.SystemAccent1500);
            accent = Color.Argb((uint)argb | 0xFF000000u);
        }

        bool reducesMotion = false;
        bool showsPasswords = true;
        if (context.ContentResolver is { } resolver)
        {
            float durationScale = global::Android.Provider.Settings.Global.GetFloat(
                resolver,
                global::Android.Provider.Settings.Global.AnimatorDurationScale,
                1f);
            reducesMotion = durationScale == 0f;
            // "Show passwords", on unless the user turned it off (TextView reads it with a default of 1).
            showsPasswords = global::Android.Provider.Settings.System.GetInt(resolver, global::Android.Provider.Settings.System.TextShowPassword, 1) != 0;
        }

        float fontScale = config?.FontScale ?? 1f;
        float textScale = fontScale > 0 && float.IsFinite(fontScale) && fontScale != 1f
            ? Math.Clamp(fontScale, 0.5f, 4f)
            : 0f;

        float density = context.Resources?.DisplayMetrics?.Density ?? 0;
        global::Android.Views.ViewConfiguration? touch = density > 0 ? global::Android.Views.ViewConfiguration.Get(context) : null;

        return new SystemAppearance(isDark, IsHighContrast: false, ReducesMotion: reducesMotion, AccentColor: accent)
        {
            TextScale = textScale,
            LongPressMilliseconds = global::Android.Views.ViewConfiguration.LongPressTimeout, // The user's touch and hold delay.
            TouchSlop = touch is null ? 0 : touch.ScaledTouchSlop / density,
            MinimumFlingVelocity = touch is null ? 0 : touch.ScaledMinimumFlingVelocity / density,
            ShowsTypedPasswordCharacters = showsPasswords,
        };
    }
}
