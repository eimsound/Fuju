extern alias ios;

using Fuju.Apple.Imaging;
using Fuju.Apple.Interop;
using Fuju.Apple.Typography;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Typography;
using System.Diagnostics.CodeAnalysis;
using ios::Foundation;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// The <see cref="IPlatform"/> for iOS: one for the application's process, whose windows are shown each in a window
/// scene of its own, driven by <see cref="FujuSceneDelegate"/> and <see cref="FujuAppDelegate"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Scenes and windows.</b> The first scene that connects starts the application and shows its main window. Where the
/// system shows several scenes of an application (an iPad; <see cref="SupportsMultipleWindows"/>), another window asks
/// the system for a scene of its own (<c>activateSceneSessionForRequest:</c>, with a user activity that names the
/// window), and appears once the scene connects; until then it is open but not on the screen, its size the one it was
/// described with. A scene the system opens of its own accord shows another window from the main window's description
/// (<see cref="AppSession.OpenNewWindow"/>). A scene the user closes closes its window; a window the application closes
/// asks the system to destroy its scene. On an iPhone an application has one scene, and the calls that would open
/// another window open nothing.
/// </para>
/// <para>
/// <b>The application's lifetime.</b> The application ends when its last window closes (<see cref="Quit"/>); a scene
/// that connects later starts it again.
/// </para>
/// </remarks>
public sealed partial class iOSPlatform : IPlatform, IPlatformLocale, IPlatformUriLauncher, IPlatformSettingsStore, IPlatformNotifications, IPlatformOpenRequests, IPlatformStorageAccess, IDisposable
{
    private static Func<App>? s_pendingAppFactory;
    private static iOSPlatform? s_shared;

    private readonly ITextSystem? _givenTextSystem;
    private readonly List<iOSWindow> _windows = [];
    private CoreTextSystem? _ownTextSystem;
    private iOSClipboard? _clipboard;
    private AppSession? _session;
    private (FujuSceneDelegate Delegate, UIWindowScene Scene)? _connecting;
    private Action? _appearanceChanged;
    private IDisposable[]? _appearanceObservers;
    private int _nextWindowId;
    private bool _quitting;
    private bool _disposed;

    /// <summary>Creates the iOS platform.</summary>
    /// <param name="textSystem">
    /// The text system to expose as <see cref="TextSystem"/>, or <see langword="null"/> for a
    /// <see cref="CoreTextSystem"/> created on first use and disposed with the platform.
    /// </param>
    public iOSPlatform(ITextSystem? textSystem = null)
    {
        _givenTextSystem = textSystem;
    }

    /// <summary>The type of the user activity with which a window asks for its scene; its user info names the window.</summary>
    internal static string WindowActivityType => (NSBundle.MainBundle.BundleIdentifier ?? "application") + ".window";

    /// <summary>The key of the window's number in the user activity's user info.</summary>
    internal const string WindowIdKey = "window";

    /// <summary>
    /// Enters UIKit's event loop (<see cref="UIApplication.Main(string[], Type?, Type?)"/>) with
    /// <see cref="FujuAppDelegate"/> and creates the application from <paramref name="createApp"/> once the first scene
    /// connects.
    /// </summary>
    /// <param name="args">Command-line arguments passed to <c>Main</c>.</param>
    /// <param name="createApp">Factory creating the application instance.</param>
    public static void RunApplication(string[] args, Func<App> createApp)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(createApp);
        s_pendingAppFactory = createApp;
        UIApplication.Main(args, null, typeof(FujuAppDelegate));
    }

    private const string OpenFilesSwitch = "Fuju.OpenFiles.IsSupported";

    /// <summary>Whether the application declares document types (the feature switch <c>Fuju.OpenFiles.IsSupported</c>, true where it is not set).</summary>
    [FeatureSwitchDefinition(OpenFilesSwitch)]
    internal static bool OpensFiles => !AppContext.TryGetSwitch(OpenFilesSwitch, out bool on) || on;

    private readonly OpenRequestQueue _openRequests = new();

    /// <inheritdoc/>
    /// <remarks>
    /// The URL contexts UIKit hands a scene: those it connects with (the application was started to open a document)
    /// and <c>scene:openURLContexts:</c> while it runs. A document opened in place is read and written through its
    /// security-scoped URL; a copy in the application's Inbox is read only. See <see cref="FujuSceneDelegate"/>.
    /// </remarks>
    public void ObserveOpenRequests(Action<StorageItem[]>? requested) => _openRequests.Observe(requested);

    /// <summary>The files among URL contexts UIKit handed a scene, delivered as one request to the running application.</summary>
    internal static void OpenUrlContexts(NSSet<UIOpenUrlContext>? contexts)
    {
        if (!OpensFiles || contexts is null || contexts.Count == 0 || s_shared is not { _disposed: false } platform)
            return;
        List<StorageItem>? items = null;
        foreach (UIOpenUrlContext context in contexts)
        {
            // Opened in place: the document itself, through its security scope. Otherwise the copy iOS made in the
            // application's Inbox, which is not written back.
            if (context.Url is { IsFileUrl: true, Path.Length: > 0 } url)
                (items ??= []).Add(new iOSFileItem(url, url, context.Options?.OpenInPlace == true ? null : false));
        }

        if (items is not null)
            platform._openRequests.Deliver([.. items]);
    }

    /// <summary>A window scene connected: it shows the window that asked for it, the main window, or another one.</summary>
    internal static void ConnectScene(FujuSceneDelegate sceneDelegate, UIWindowScene scene, UISceneConnectionOptions options)
    {
        if (s_pendingAppFactory is not { } factory)
            return;
        (s_shared ??= new iOSPlatform()).Connect(sceneDelegate, scene, options, factory);
    }

    private void Connect(FujuSceneDelegate sceneDelegate, UIWindowScene scene, UISceneConnectionOptions options, Func<App> factory)
    {
        if (_disposed)
            return;
        if (RequestedWindowId(options) is { } id)
        {
            foreach (iOSWindow window in _windows)
            {
                if (window.SceneRequestId == id && !window.HasScene)
                {
                    window.AttachScene(sceneDelegate, scene);
                    return;
                }
            }

            if (_session is not null)
            {
                // The window that asked for the scene closed before the scene came.
                UIApplication.SharedApplication.RequestSceneSessionDestruction(scene.Session, null, null);
                return;
            }
        }

        _connecting = (sceneDelegate, scene);
        try
        {
            if (_session is null)
            {
                _session = App.Start(factory(), this);
                _session.OpenMainWindow();
            }
            else
            {
                _session.OpenNewWindow();
            }
        }
        catch (Exception e)
        {
            // UIKit drops an exception thrown out of connecting a scene and leaves an empty window on the screen; an
            // application that cannot start or open its window ends, with the exception in the crash report and the
            // device log.
            Environment.FailFast("The application failed to open a window.", e);
        }
        finally
        {
            _connecting = null;
        }
    }

    /// <summary>The number of the window that asked for a scene, from the scene's connection options.</summary>
    private static int? RequestedWindowId(UISceneConnectionOptions options)
    {
        if (options.UserActivities is not { } activities)
            return null;
        string type = WindowActivityType;
        foreach (NSUserActivity activity in activities)
        {
            if (activity.ActivityType == type && activity.UserInfo?[WindowIdKey] is NSNumber number)
                return number.Int32Value;
        }

        return null;
    }

    /// <inheritdoc/>
    public ITextSystem TextSystem
    {
        get
        {
            if (_givenTextSystem is not null)
                return _givenTextSystem;
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _ownTextSystem ??= new CoreTextSystem();
        }
    }

    /// <inheritdoc/>
    public IImageDecoder? ImageDecoder => SharedImageDecoder.Instance;

    private static class SharedImageDecoder
    {
        public static readonly ImageIODecoder Instance = new();
    }

    /// <inheritdoc/>
    public IClipboard? Clipboard => _clipboard ??= new iOSClipboard();

    /// <inheritdoc/>
    public KeyModifiers PrimaryModifier => KeyModifiers.Meta;

    /// <inheritdoc/>
    public bool HasWindowButtons => false;

    /// <inheritdoc/>
    /// <remarks>
    /// Whether the system shows several scenes of the application (<c>UIApplication.supportsMultipleScenes</c>): on an
    /// iPad, not on an iPhone. Every Fuju application declares that it supports them (<c>Fuju.iOS.Scene.plist</c>).
    /// </remarks>
    public bool SupportsMultipleWindows => UIApplication.SharedApplication.SupportsMultipleScenes;

    /// <inheritdoc/>
    public ScrollProfile WheelScrollProfile => ScrollProfile.MacOS;

    /// <inheritdoc/>
    /// <remarks><c>UIScrollView</c>'s <c>bounces</c>, on by default.</remarks>
    public TouchOverscroll TouchOverscroll => TouchOverscroll.Bounce;

    /// <inheritdoc/>
    /// <remarks>A trackpad's scroll comes from a pan recognizer, which ends when the fingers lift: UIKit's own scroll views decelerate by themselves.</remarks>
    public bool FlingsScrollGestures => true;

    /// <inheritdoc/>
    public UiLocale Locale => AppleLocale.Read();

    /// <inheritdoc/>
    /// <remarks>
    /// The system's light or dark style comes from a window scene, not a window: <c>SetAppearance</c> overrides each
    /// window's style (and so its view controller's) to match the application's theme. Every window watches its scene's
    /// style and reports a change here.
    /// </remarks>
    public SystemAppearance Appearance
    {
        get
        {
            iOSWindow? shown = null;
            foreach (iOSWindow window in _windows)
            {
                if (window.HasScene)
                {
                    shown = window;
                    break;
                }
            }

            return iOSAppearance.Read(shown?.SceneTraits, shown?.UIWindow);
        }
    }

    /// <inheritdoc/>
    /// <remarks>A dispatch source of the system's memory pressure, as on macOS (<see cref="MemoryPressure"/>).</remarks>
    public void ObserveMemoryPressure(Action<bool>? warned) => MemoryPressure.Observe(warned);

    /// <inheritdoc/>
    public void ObserveAppearance(Action? changed)
    {
        _appearanceChanged = changed;
        if (changed is not null && _appearanceObservers is null)
        {
            _appearanceObservers = iOSAppearance.Observe(NotifyAppearanceChanged);
        }
        else if (changed is null && _appearanceObservers is not null)
        {
            foreach (IDisposable token in _appearanceObservers)
                token.Dispose();
            _appearanceObservers = null;
        }
    }

    internal void NotifyAppearanceChanged() => _appearanceChanged?.Invoke();

    /// <summary>The scale of a screen the application shows on, for a window that has no scene yet.</summary>
    internal float AnyScreenScale
    {
        get
        {
            foreach (iOSWindow window in _windows)
            {
                if (window.UIWindow is { } shown && shown.Screen.Scale > 0)
                    return (float)shown.Screen.Scale;
            }

            return 2; // Ours: every iPhone and iPad this release runs on has a scale of 2 or 3; corrected when the scene comes.
        }
    }

    internal int NextWindowId() => ++_nextWindowId;

    internal void OnWindowClosed(iOSWindow window) => _windows.Remove(window);

    /// <inheritdoc/>
    /// <remarks>
    /// The window that is being opened for a scene that has connected takes that scene. Any other window asks the system
    /// for a scene of its own where the system shows several (<see cref="SupportsMultipleWindows"/>), unless it opens
    /// hidden, in which case it asks when it is first shown.
    /// </remarks>
    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);

        iOSWindow window;
        if (_connecting is { } connecting)
        {
            _connecting = null;
            window = new iOSWindow(this, connecting.Delegate, connecting.Scene, options, events);
            window.OpenIn(options.State);
        }
        else if (SupportsMultipleWindows)
        {
            window = new iOSWindow(this, null, null, options, events);
            window.OpenIn(options.State);
            if (!options.Hidden)
                window.RequestScene();
        }
        else
        {
            throw new InvalidOperationException("An iPhone shows one scene of an application: check WindowHost.CanOpenWindows before opening another window.");
        }

        _windows.Add(window);
        return window;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// UIKit owns the main run loop via <see cref="RunApplication"/>, so this method invokes
    /// <paramref name="onReady"/> immediately and returns.
    /// </remarks>
    public void Run(Action onReady)
    {
        ArgumentNullException.ThrowIfNull(onReady);
        ObjectDisposedException.ThrowIf(_disposed, this);
        onReady();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Closes every window, each taking its scene with it where the system shows several, and then ends the session, so
    /// that the next scene to connect starts the application again.
    /// </remarks>
    public void Quit()
    {
        if (_quitting)
            return;
        _quitting = true;
        try
        {
            iOSWindow[] windows = _windows.ToArray();
            for (int i = windows.Length - 1; i >= 0; i--)
                windows[i].Close();
        }
        finally
        {
            _quitting = false;
        }

        Post(() =>
        {
            if (_windows.Count > 0 || _session is not { } session)
                return; // A window has opened since: the application runs on.
            _session = null;
            session.Dispose();
        });
    }

    /// <inheritdoc/>
    public void Post(Action action) => MainThreadQueue.Post(action);

    /// <inheritdoc/>
    /// <remarks>Always <see langword="true"/>: <c>UIApplication</c> opens URIs for every application.</remarks>
    public bool CanOpenUris => true;

    /// <inheritdoc/>
    /// <remarks>
    /// <c>UIApplication</c> opens the URI in the application the system has for its scheme (Safari for a web address,
    /// Mail for <c>mailto:</c>), which comes to the front; the task completes with whether it did. The owner is not
    /// used: the system shows nothing over the window.
    /// </remarks>
    public Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (NSUrl.FromString(uri.AbsoluteUri) is not { } url)
            return Task.FromResult(false); // Not a URL as Foundation reads it.
        var opened = new TaskCompletionSource<bool>();
        UIApplication.SharedApplication.OpenUrl(url, new UIApplicationOpenUrlOptions(), opened.SetResult);
        return opened.Task;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The application's standard user defaults (<c>NSUserDefaults.standardUserDefaults</c>), the domain of its bundle
    /// identifier, kept in the application's container (<c>Library/Preferences/&lt;bundle identifier&gt;.plist</c>) until
    /// it is deleted; the system writes them to disk by itself.
    /// </remarks>
    public string? ReadSetting(string key) => NSUserDefaults.StandardUserDefaults.StringForKey(key);

    /// <inheritdoc/>
    public void WriteSetting(string key, string? value)
    {
        if (value is null)
            NSUserDefaults.StandardUserDefaults.RemoveObject(key);
        else
            NSUserDefaults.StandardUserDefaults.SetString(value, key);
    }

    /// <inheritdoc/>
    /// <remarks>Always <see langword="true"/>: every iOS application can ask to notify; see <c>iOSNotifications</c>.</remarks>
    public bool CanShowNotifications => true;

    /// <inheritdoc/>
    /// <remarks>
    /// A request to the notification centre (<c>UNUserNotificationCenter</c>), added once the user has allowed the
    /// application's notifications; the first one asks. See <c>iOSNotifications</c>.
    /// </remarks>
    public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events) =>
        ShowNotification(new NotificationRequest(title) { Body = body }, events);

    /// <inheritdoc/>
    public IPlatformNotification? ShowNotification(NotificationRequest request, INotificationEvents events)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return iOSNotifications.Show(request, events);
    }

    /// <inheritdoc/>
    public bool ShowsNotificationImages => true;

    /// <inheritdoc/>
    /// <remarks>Ten, the most a notification category holds.</remarks>
    public int MaximumNotificationButtons => iOSNotifications.MaximumButtons;

    /// <inheritdoc/>
    public PixelSize NotificationImagePixelSize => new(iOSNotifications.ImagePixels, iOSNotifications.ImagePixels);

    /// <inheritdoc/>
    /// <remarks>A PNG in the temporary directory, which the notification centre moves into its own store.</remarks>
    public object? PrepareNotificationImage(DecodedImage image) =>
        NotificationImageFile.Write(Path.Combine(Path.GetTempPath(), "notifications"), image);

    /// <inheritdoc/>
    /// <remarks>
    /// The tokens of files and folders the document picker or a drop gave are bookmarks; one that no longer resolves, or
    /// whose item has gone, gives <see langword="null"/>. A bookmark the system reports stale still resolves, and the
    /// restored item's <see cref="StorageItem.Remember"/> gives a fresh one.
    /// </remarks>
    public Task<StorageItem?> RestoreAsync(string token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<StorageItem?>(cancellationToken);
        return Task.FromResult(iOSStorage.Restore(token));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ObserveAppearance(null);
        iOSNotifications.ForgetAll();
        foreach (iOSWindow window in _windows.ToArray())
            window.Dispose();
        _windows.Clear();
        _ownTextSystem?.Dispose();
        _ownTextSystem = null;
        if (ReferenceEquals(s_shared, this))
            s_shared = null;
    }
}
