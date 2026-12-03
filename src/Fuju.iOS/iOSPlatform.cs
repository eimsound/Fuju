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
/// The <see cref="IPlatform"/> for iOS, hosted inside a <see cref="UIWindow"/> driven by <see cref="FujuSceneDelegate"/>
/// and <see cref="FujuAppDelegate"/>.
/// </summary>
public sealed class iOSPlatform : IPlatform, IPlatformUriLauncher, IPlatformSettingsStore, IPlatformNotifications, IPlatformOpenRequests, IDisposable
{
    private static Func<App>? s_pendingAppFactory;

    private readonly ITextSystem? _givenTextSystem;
    private readonly UIWindow? _uiWindow;
    private CoreTextSystem? _ownTextSystem;
    private iOSClipboard? _clipboard;
    private FujuViewController? _viewController;
    private iOSWindow? _window;
    private Action? _appearanceChanged;
    private IDisposable[]? _appearanceObservers;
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

    internal iOSPlatform(UIWindow uiWindow, ITextSystem? textSystem = null)
        : this(textSystem)
    {
        _uiWindow = uiWindow;
        _viewController = new FujuViewController(this);
        _uiWindow.RootViewController = _viewController;
    }

    internal static Func<App>? PendingAppFactory => s_pendingAppFactory;

    internal iOSWindow? Window => _window;

    /// <summary>
    /// Enters UIKit's event loop (<see cref="UIApplication.Main(string[], Type?, Type?)"/>) with
    /// <see cref="FujuAppDelegate"/> and creates the application from <paramref name="createApp"/> once the scene connects.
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
    /// The URL contexts UIKit hands the scene: those it connects with (the application was started to open a document)
    /// and <c>scene:openURLContexts:</c> while it runs. A document opened in place is read and written through its
    /// security-scoped URL; a copy in the application's Inbox is read only. See <see cref="FujuSceneDelegate"/>.
    /// </remarks>
    public void ObserveOpenRequests(Action<StorageItem[]>? requested) => _openRequests.Observe(requested);

    /// <summary>The files among URL contexts UIKit handed the scene, delivered as one request.</summary>
    internal void OpenUrlContexts(NSSet<UIOpenUrlContext>? contexts)
    {
        if (!OpensFiles || contexts is null || contexts.Count == 0)
            return;
        List<StorageItem>? items = null;
        foreach (UIOpenUrlContext context in contexts)
        {
            if (iOSOpenedFile.From(context.Url, context.Options?.OpenInPlace ?? false) is { } file)
                (items ??= []).Add(file);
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
    public bool SupportsMultipleWindows => false;

    /// <inheritdoc/>
    public ScrollProfile WheelScrollProfile => ScrollProfile.MacOS;

    /// <inheritdoc/>
    /// <remarks>
    /// The system's light or dark style comes from the window scene, not the window: <c>SetAppearance</c> overrides the
    /// window's style (and so its view controller's) to match the application's theme.
    /// </remarks>
    public SystemAppearance Appearance =>
        iOSAppearance.Read(_uiWindow?.WindowScene?.TraitCollection ?? _viewController?.TraitCollection, _uiWindow);

    /// <inheritdoc/>
    public void ObserveAppearance(Action? changed)
    {
        _appearanceChanged = changed;
        if (changed is not null && _appearanceObservers is null)
        {
            _appearanceObservers = iOSAppearance.Observe(NotifyAppearanceChanged, _uiWindow?.WindowScene);
        }
        else if (changed is null && _appearanceObservers is not null)
        {
            foreach (IDisposable token in _appearanceObservers)
                token.Dispose();
            _appearanceObservers = null;
        }
    }

    internal void NotifyAppearanceChanged() => _appearanceChanged?.Invoke();

    internal void OnWindowClosed(iOSWindow window)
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
            throw new InvalidOperationException("iOS hosts a single main window per scene.");
        if (_uiWindow is null || _viewController is null)
            throw new InvalidOperationException("Cannot create an iOS window without an active UIWindow scene.");

        _uiWindow.MakeKeyAndVisible();
        _window = new iOSWindow(this, _uiWindow, _viewController, _viewController.MetalView, options, events);
        return _window;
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
    public void Quit()
    {
        if (_window is not null)
            _window.Close();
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
    public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return iOSNotifications.Show(title, body, events);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ObserveAppearance(null);
        iOSNotifications.ForgetAll();
        _window?.Dispose();
        _window = null;
        _ownTextSystem?.Dispose();
        _ownTextSystem = null;
        _viewController?.Dispose();
        _viewController = null;
    }
}
