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

namespace Fuju.Android;

/// <summary>
/// The <see cref="IPlatform"/> for Android, hosted inside a <see cref="FujuActivity"/>.
/// </summary>
public sealed class AndroidPlatform : IPlatform, IPlatformUriLauncher, IPlatformSettingsStore, IPlatformNotifications, IPlatformOpenRequests, IDisposable
{
    private readonly ITextSystem? _givenTextSystem;
    private readonly Handler _handler;
    private AndroidTextSystem? _ownTextSystem;
    private AndroidClipboard? _clipboard;
    private ISharedPreferences? _settings;
    private AndroidNotifications? _notifications;
    private FujuActivity? _activity;
    private FujuSurfaceView? _surfaceView;
    private AndroidWindow? _window;
    private Action? _appearanceChanged;
    private ISurfaceHolder? _initialHolder;
    private int _initialWidth;
    private int _initialHeight;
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

    internal AndroidPlatform(FujuActivity activity, FujuSurfaceView surfaceView, ITextSystem? textSystem = null)
        : this(textSystem)
    {
        _activity = activity;
        _surfaceView = surfaceView;
    }

    internal FujuActivity? Activity => _activity;

    internal AndroidWindow? Window => _window;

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

    /// <summary>The documents an intent hands the application, delivered as one request.</summary>
    internal void OpenIntent(Intent? intent)
    {
        if (!OpensFiles || intent is null || _activity is not { } context)
            return;
        bool canWrite = (intent.Flags & ActivityFlags.GrantWriteUriPermission) != 0;
        List<StorageItem>? items = null;
        void Add(global::Android.Net.Uri? uri)
        {
            if (AndroidOpenedFile.From(context, uri, canWrite) is { } file)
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
    public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);
        _notifications ??= new AndroidNotifications(CurrentContext, () => _activity);
        return _notifications.Show(title, body, events);
    }

    internal void OnNotificationPermissionResult(bool granted) => _notifications?.OnPermissionResult(granted);

    internal void OnIntent(Intent intent) => _notifications?.OnIntent(intent);

    /// <inheritdoc/>
    public KeyModifiers PrimaryModifier => KeyModifiers.Control;

    /// <inheritdoc/>
    public bool HasWindowButtons => false;

    /// <inheritdoc/>
    public bool SupportsMultipleWindows => false;

    /// <inheritdoc/>
    public ScrollProfile WheelScrollProfile => ScrollProfile.Windows;

    /// <inheritdoc/>
    public SystemAppearance Appearance => ReadAppearance();

    /// <inheritdoc/>
    public void ObserveAppearance(Action? changed) => _appearanceChanged = changed;

    internal void SetInitialSurface(ISurfaceHolder holder, int width, int height)
    {
        _initialHolder = holder;
        _initialWidth = width;
        _initialHeight = height;
    }

    internal void NotifyAppearanceChanged() => _appearanceChanged?.Invoke();

    internal void OnWindowClosed(AndroidWindow window)
    {
        if (ReferenceEquals(_window, window))
            _window = null;
    }

    /// <inheritdoc/>
    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_window is not null)
            throw new InvalidOperationException("Android hosts a single main window per activity.");
        if (_surfaceView is null || _initialHolder is null || _initialWidth <= 0 || _initialHeight <= 0)
            throw new InvalidOperationException("Cannot create an Android window before the hosting surface is ready.");

        _window = new AndroidWindow(this, _surfaceView, _initialHolder, _initialWidth, _initialHeight, events);
        return _window;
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
    public void Quit() => _activity?.Finish();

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
        _window?.Dispose();
        _window = null;
        _ownTextSystem?.Dispose();
        _ownTextSystem = null;
        _initialHolder = null;
        _surfaceView = null;
        _activity = null;
    }

    private Context CurrentContext =>
        (Context?)_activity ?? global::Android.App.Application.Context;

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
        if (context.ContentResolver is { } resolver)
        {
            float durationScale = global::Android.Provider.Settings.Global.GetFloat(
                resolver,
                global::Android.Provider.Settings.Global.AnimatorDurationScale,
                1f);
            reducesMotion = durationScale == 0f;
        }

        float fontScale = config?.FontScale ?? 1f;
        float textScale = fontScale > 0 && float.IsFinite(fontScale) && fontScale != 1f
            ? Math.Clamp(fontScale, 0.5f, 4f)
            : 0f;

        return new SystemAppearance(isDark, IsHighContrast: false, ReducesMotion: reducesMotion, AccentColor: accent)
        {
            TextScale = textScale,
        };
    }
}
