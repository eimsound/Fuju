using Fuju.Apple.MacOS;
using Fuju.Apple.Typography;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Apple;

/// <summary>
/// The <see cref="IPlatform"/> of Apple's systems. On macOS it drives <c>NSApplication</c>, opens
/// <c>NSWindow</c>s whose content is drawn by <see cref="Metal.MetalRenderer"/>, and paces frames
/// with each window's display link.
/// </summary>
/// <remarks>
/// <para>
/// All members must be called on the main thread. There is one AppKit application per process, so
/// every instance of this class drives the same one.
/// </para>
/// <para>
/// Exceptions thrown by the application inside platform callbacks (<see cref="IWindowEvents"/> and
/// the <c>onReady</c> callback of <see cref="Run"/>) never reach native code: the first one stops the
/// event loop and is rethrown, with its original stack trace, by <see cref="Run"/>.
/// </para>
/// </remarks>
public sealed class ApplePlatform : IPlatform, IPlatformScrollBarWatch, IPlatformSettingsStore, IPlatformMenuBar, IPlatformTrayIcons, IPlatformNotifications, IPlatformUriLauncher, IPlatformStorageAccess, IPlatformOpenRequests, IPlatformPermissionSources, IDisposable
{
    private readonly ITextSystem? _givenTextSystem;
    private CoreTextSystem? _ownTextSystem;
    private bool _disposed;
    private MacClipboard? _clipboard;

    /// <summary>Creates the platform.</summary>
    /// <param name="textSystem">
    /// The text system to expose as <see cref="TextSystem"/>, or <see langword="null"/> for a
    /// <see cref="CoreTextSystem"/> that the platform creates on first use and disposes with itself.
    /// A text system passed here stays the caller's to dispose.
    /// </param>
    public ApplePlatform(ITextSystem? textSystem = null)
    {
        _givenTextSystem = textSystem;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Unless one was passed to the constructor, this is a <see cref="CoreTextSystem"/> owned by the
    /// platform, created the first time this property is read.
    /// </remarks>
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

    /// <summary>Releases the text system the platform created, if any.</summary>
    /// <remarks>
    /// Call it after <see cref="Run"/> has returned and every window has closed. Windows are not closed
    /// by this method.
    /// </remarks>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _ownTextSystem?.Dispose();
        _ownTextSystem = null;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The window is shown immediately, centred, without activating the application. Its renderer
    /// is a <see cref="Metal.MetalRenderer"/>. <see cref="IWindowEvents.OnResize"/> is called only for
    /// changes after creation; the initial values are <see cref="IPlatformWindow.Size"/> and
    /// <see cref="IPlatformWindow.Scale"/>. Before each <see cref="IWindowEvents.OnResize"/> the
    /// platform has already resized the renderer's surface.
    /// </remarks>
    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) =>
        MacApplication.Instance.CreateWindow(options, events);

    /// <inheritdoc />
    /// <remarks>
    /// Returns after <see cref="Quit"/>, after the last window has closed, or after the user quits the
    /// application (Cmd+Q). It may be called again after it has returned.
    /// </remarks>
    public void Run(Action onReady) => MacApplication.Instance.Run(onReady);

    /// <inheritdoc />
    public void Quit() => MacApplication.Instance.Quit();

    /// <inheritdoc/>
    /// <remarks>The application's user defaults; see <c>MacSettings</c>.</remarks>
    public string? ReadSetting(string key) => MacOS.MacSettings.Read(key);

    /// <inheritdoc/>
    public void WriteSetting(string key, string? value) => MacOS.MacSettings.Write(key, value);

    /// <inheritdoc/>
    /// <remarks>
    /// The screen's menu bar: the application menu (with Quit) stays first, and each item becomes an <c>NSMenu</c> after
    /// it, built by <c>MacMenu</c>.
    /// </remarks>
    public void SetMenuBar(MenuBarItem[] items, Action<MenuEntry> invoke)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(invoke);
        MacMenu.SetBar(MacApplication.Instance.NativeApplication, items, invoke);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Images are decoded for the main screen's scale, up to 18 points tall and four times as wide (see
    /// <c>MacStatusItem</c>).
    /// </remarks>
    public PixelSize TrayIconPixelSize => MacStatusItem.PixelSize;

    /// <inheritdoc/>
    /// <remarks>The main screen's backing scale factor.</remarks>
    public float TrayIconScale => MacStatusItem.Scale;

    /// <inheritdoc/>
    /// <remarks>A status item of text alone, as macOS shows them.</remarks>
    public bool ShowsTitleWithoutImage => true;

    /// <inheritdoc/>
    /// <remarks>
    /// A status item in the menu bar (<c>NSStatusItem</c>), created when the icon is first given an image or a title; see
    /// <c>MacStatusItem</c>. A click opens the icon's menu when it has one, as for the system's status items, and
    /// otherwise reports an activation.
    /// </remarks>
    public IPlatformTrayIcon CreateTrayIcon(ITrayIconEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        _ = MacApplication.Instance.NativeApplication; // The status bar belongs to the application.
        return new MacStatusItem(events);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <see langword="true"/> when the process runs from an application bundle (<c>.app</c>) with a bundle identifier,
    /// which the UserNotifications framework needs; see <c>MacNotifications</c>.
    /// </remarks>
    public bool CanShowNotifications => MacNotifications.IsAvailable;

    /// <inheritdoc/>
    /// <remarks>
    /// A request to Notification Centre (<c>UNUserNotificationCenter</c>), added once the user has allowed the
    /// application's notifications; the first one asks. It shows while the application is in front too. See
    /// <c>MacNotifications</c>.
    /// </remarks>
    public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(events);
        return MacNotifications.Show(title, body, events);
    }

    /// <inheritdoc/>
    public void ObserveQuitRequests(Action? requested) => MacApplication.Instance.QuitObserver = requested;

    /// <inheritdoc/>
    /// <remarks>macOS's convention: an application stays in the Dock after its last window closes, until the user quits it.</remarks>
    public bool RunsWithoutWindows => true;

    /// <inheritdoc/>
    public bool HasDock => true;

    /// <inheritdoc/>
    /// <remarks>
    /// The activation policy: <c>NSApplicationActivationPolicyRegular</c> in the Dock, <c>NSApplicationActivationPolicyAccessory</c>
    /// out of it. An accessory application has no Dock icon and no menu bar, and is not in Cmd+Tab; it is activated by
    /// <c>NSApplication.activate</c> (a window's activation) and by clicks on its windows. Changing back to regular puts
    /// the icon in the Dock again and gives the application its menu bar the next time it is in front.
    /// </remarks>
    public void SetShowsInDock(bool shows) => MacApplication.Instance.ShowsInDock = shows;

    /// <inheritdoc/>
    /// <remarks>A click on the Dock icon (or opening the running application again) while no window of the application is on the screen; see <c>MacApplication.OnReopenRequested</c>.</remarks>
    public void ObserveReopenRequests(Func<bool>? requested) => MacApplication.Instance.ReopenObserver = requested;

    /// <inheritdoc/>
    /// <remarks>
    /// The application delegate's <c>application:openURLs:</c>, registered only in an application that declares document
    /// types: files opened from the Finder, with <c>open</c>, or dropped on the Dock icon. Those the application is
    /// launched with arrive before <c>applicationDidFinishLaunching:</c> or just after it and are held until the core
    /// observes. URLs that are not files are ignored. See <c>MacApplication.OnOpenUrls</c>.
    /// </remarks>
    public void ObserveOpenRequests(Action<StorageItem[]>? requested) => MacApplication.Instance.OpenRequests.Observe(requested);

    /// <inheritdoc />
    /// <remarks>
    /// Actions run from the main run loop in all common modes, so they also run during a live
    /// resize or while a menu is tracking. Actions posted while <see cref="Run"/> is not executing
    /// wait until the main run loop runs again. An exception thrown by an action is handled like
    /// one thrown by any other platform callback: <see cref="Run"/> stops and rethrows it.
    /// </remarks>
    public void Post(Action action) => Interop.MainThreadQueue.Post(action);

    /// <inheritdoc/>
    /// <remarks>Always <see langword="true"/>: <c>NSWorkspace</c> is there for every process.</remarks>
    public bool CanOpenUris => true;

    /// <inheritdoc/>
    /// <remarks>
    /// <c>NSWorkspace</c> opens the URI in the default application for its scheme; the task is complete when it is
    /// returned. <see langword="false"/> when no application is registered for the scheme. The owner is not used:
    /// the system shows nothing over the window.
    /// </remarks>
    public Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return MacUriLauncher.Open(uri);
    }

    /// <inheritdoc />
    /// <remarks>In the App Sandbox, a security-scoped bookmark (<see cref="MacBookmarks"/>); outside it, the path.</remarks>
    public string? RememberPath(string path) => MacBookmarks.IsSandboxed ? MacBookmarks.Create(path) : null;

    /// <inheritdoc />
    public Task<StorageItem?> RestoreAsync(string token, CancellationToken cancellationToken) =>
        Task.FromResult(MacBookmarks.Resolve(token) is { } path && Path.Exists(path) ? StorageItem.FromPath(path) : null);

    /// <inheritdoc />
    /// <remarks>The general <c>NSPasteboard</c>. Both operations complete synchronously.</remarks>
    public IClipboard? Clipboard => _clipboard ??= MacClipboard.General();

    /// <inheritdoc />
    /// <remarks>An <see cref="Imaging.ImageIODecoder"/>, created on first use; it holds no state and is thread-safe.</remarks>
    public Fuju.Imaging.IImageDecoder? ImageDecoder => SharedImageDecoder.Instance;

    /// <summary>The decoder, in a class of its own so that a platform that never decodes keeps not even a field for it.</summary>
    private static class SharedImageDecoder
    {
        public static readonly Imaging.ImageIODecoder Instance = new();
    }

    /// <inheritdoc />
    /// <remarks><see cref="KeyModifiers.Meta"/>: <c>Command</c>.</remarks>
    public KeyModifiers PrimaryModifier => KeyModifiers.Meta;

    /// <inheritdoc />
    public ScrollProfile WheelScrollProfile => ScrollProfile.MacOS;

    /// <inheritdoc />
    /// <remarks>
    /// Dark when the application's effective appearance is Dark Aqua (or a variant of it); high contrast when
    /// "Increase contrast" is on; reduced motion from "Reduce motion"; the accent is
    /// <c>NSColor.controlAccentColor</c> in sRGB. macOS has no high-contrast palette to report.
    /// </remarks>
    public SystemAppearance Appearance => MacAppearance.Read();

    /// <inheritdoc />
    /// <remarks>
    /// Changes are observed through the system's appearance, accessibility and system-colour notifications,
    /// delivered on the main run loop.
    /// </remarks>
    public void ObserveAppearance(Action? changed) => MacAppearance.Observe(changed);

    /// <inheritdoc />
    /// <remarks>
    /// Suspended while the computer sleeps, from <c>NSWorkspaceWillSleepNotification</c> to
    /// <c>NSWorkspaceDidWakeNotification</c>; see <see cref="MacOS.MacSleep"/>.
    /// </remarks>
    public void ObserveSuspension(Action<bool>? changed) => MacOS.MacSleep.Observe(changed);

    /// <inheritdoc />
    /// <remarks>
    /// A quit request that carries the reason of the session's end (log out, restart, shut down), after which AppKit ends
    /// the process; and the signals <c>SIGTERM</c>, <c>SIGINT</c> and <c>SIGHUP</c>, after which the event loop ends.
    /// While a window asks before closing, a session's end is refused and the window asks, as for any quit request.
    /// </remarks>
    public void ObserveTermination(Action? terminating) => MacApplication.Instance.ObserveTermination(terminating);

    /// <inheritdoc />
    /// <remarks>A dispatch source of the system's memory pressure; see <see cref="Interop.MemoryPressure"/>.</remarks>
    public void ObserveMemoryPressure(Action<bool>? warned) => Interop.MemoryPressure.Observe(warned);

    /// <inheritdoc/>
    void IPlatformScrollBarWatch.WatchScrollBars() => MacAppearance.WatchScrollBars();

    private PermissionSource? _camera, _microphone, _location, _notificationPermission;

    /// <inheritdoc/>
    /// <remarks>AVFoundation's authorisation for video; see <see cref="MacOS.MacPermissions"/> for the usage description it needs.</remarks>
    PermissionSource? IPlatformPermissionSources.Camera => _camera ??= new MacOS.MacCapturePermission(audio: false);

    /// <inheritdoc/>
    /// <remarks>AVFoundation's authorisation for audio.</remarks>
    PermissionSource? IPlatformPermissionSources.Microphone => _microphone ??= new MacOS.MacCapturePermission(audio: true);

    /// <inheritdoc/>
    /// <remarks>CoreLocation's authorisation.</remarks>
    PermissionSource? IPlatformPermissionSources.Location => _location ??= new AppleLocationPermission(
        // macOS shows NSLocationUsageDescription; the key iOS reads is accepted too, as Xcode's templates write it.
        MacOS.MacPermissions.Declares("NSLocationUsageDescription") || MacOS.MacPermissions.Declares("NSLocationWhenInUseUsageDescription"),
        MacOS.MacPermissions.PrivacyPage("Privacy_LocationServices"));

    /// <inheritdoc/>
    /// <remarks>The notification centre's authorisation; denied outside an application bundle.</remarks>
    PermissionSource? IPlatformPermissionSources.Notifications => _notificationPermission ??= new MacOS.MacNotificationPermission();
}
