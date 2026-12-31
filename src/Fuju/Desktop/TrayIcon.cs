using Fuju.Imaging;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// An icon of the application in the system's tray: the status area of the menu bar on macOS, the notification area
/// of the taskbar on Windows, the panel's tray of the desktops that host StatusNotifierItems on Linux. It has an image, a
/// title, a tooltip, a menu and an action, each of which can change while it is shown.
/// </summary>
/// <remarks>
/// <para>
/// <c>var tray = new TrayIcon { Icon = ImageSource.File("tray.png"), ToolTip = "Sync", Menu = [MenuFlyoutItem("Quit", Quit)], Activated = Open };</c>
/// </para>
/// <para>
/// The icon shows once its image has been read and decoded, off the UI thread, at the size the tray shows it, so it is
/// sharp at the display's scale: a file's high-DPI variants (<c>tray@2x.png</c>) are read as for
/// <see cref="UI.Image(ImageSource)"/>, and an <see cref="SvgSource"/> is rasterised at that size. Only the first frame of
/// an animated image is shown. Until an image has loaded, and while <see cref="Icon"/> is <see langword="null"/>, the
/// system shows no icon, except on macOS for an icon with a <see cref="Title"/>, which shows the title alone; an image
/// that cannot be read or decoded leaves the image shown before, if any.
/// <see cref="Dispose"/> removes the icon, and every tray icon is removed when the application ends.
/// </para>
/// <para>
/// Each system's own convention decides what the user does with it. On Windows a click with the primary button, or
/// <c>Enter</c> or <c>Space</c> on the focused icon, runs <see cref="Activated"/>; a click with the secondary button,
/// or the menu key or <c>Shift</c>+<c>F10</c>, opens <see cref="Menu"/> as the system's popup menu in the light or
/// dark theme of the taskbar (Windows 10 version 1903 and later); <see cref="ToolTip"/> shows when the pointer rests
/// on the icon. The icon is added again when Explorer restarts, and decoded again when the display's scale changes. On
/// macOS a click opens <see cref="Menu"/> as an <c>NSMenu</c> below the icon when there is one, as status items do,
/// and runs <see cref="Activated"/> otherwise; <see cref="Title"/> shows after the image in the menu bar's font;
/// <see cref="ToolTip"/> is the icon's tool tip; <see cref="IsTemplate"/>
/// lets the system tint the image for a light or dark menu bar. The menus show the entries' texts, separators,
/// headers (on macOS a section header, on Windows a disabled item), submenus and check marks, and read whether an entry is enabled, checked or selected each time they open, as
/// <see cref="Modifiers.NativeContextMenu{T}(T, MenuEntry[])"/> does; icons are not shown.
/// </para>
/// <para>
/// On Linux the icon is a StatusNotifierItem on the session bus, which the panel of KDE Plasma, Xfce, LXQt, Cinnamon,
/// MATE, Budgie, COSMIC or waybar shows, and GNOME with the AppIndicator extension; stock GNOME shows none. The panel
/// decides what a click does: most run <see cref="Activated"/> on a click with the primary button and open
/// <see cref="Menu"/> with the secondary one, and an icon with a menu and no <see cref="Activated"/> opens the menu on
/// either. The menu is drawn by the panel, with the entries' texts, separators, submenus, check and radio marks (a
/// header is an item that is never enabled, as the panels' menus have no header), read
/// whether an entry is enabled, checked or selected each time it opens; accelerators and icons are not shown.
/// <see cref="ToolTip"/> shows where the panel shows tooltips. The icon shows only while the desktop has a panel that
/// hosts such icons, which can come and go while the application runs: it appears when one comes and comes back after
/// one restarts.
/// </para>
/// <para>
/// On the web the system's tray is not used: the icon does nothing, reports no error, and <see cref="IsSupported"/> is
/// <see langword="false"/>.
/// </para>
/// <para>
/// Create it on the UI thread while the application runs: in <see cref="App"/>'s <c>OnStarted</c>, or from any
/// component's code. <see cref="Activated"/> and the menu's actions run on the UI thread in the scope of the code that
/// created the icon, as <see cref="SystemMenuBar"/>'s do: created in <c>OnStarted</c>, the main window's. Once that
/// scope has gone, they run outside every window's code. The icon is not tied to that scope: it stays until it is
/// disposed or the application ends, so a component that creates one disposes it when it goes.
/// </para>
/// <para>
/// On Windows and Linux the application ends when its last window closes, tray icon or not, unless an icon shown by
/// the system has
/// <see cref="KeepsApplicationRunning"/>: then it runs on without a window until <see cref="App.Quit"/> is called (from
/// the icon's menu, for example) or until no shown icon keeps it running any more, and <see cref="App.ShowMainWindow"/>
/// opens the main window again. On macOS an application runs on without windows anyway, as the system's convention is,
/// unless it overrides <c>App.QuitsWithLastWindow</c>; the setting then keeps it running as elsewhere. Its windows have closed then; an
/// application that wants its window back from the tray hides it instead (<see cref="Window.HidesOnClose"/>,
/// <see cref="AppWindow.Hide"/>) and brings it back with <see cref="AppWindow.Activate"/> from <see cref="Activated"/>
/// or a menu entry: a hidden window is open, so the application runs on without this setting.
/// </para>
/// </remarks>
public sealed class TrayIcon : IDisposable
{
    private readonly IPlatform _platform;
    private readonly IPlatformTrayIcons? _tray;
    private readonly IPlatformTrayIcon? _native;
    private readonly Scope? _scope;
    private readonly Resident? _resident;
    private ImageSource? _icon;
    private string? _toolTip;
    private string? _title;
    private string? _sentTitle; // The title the platform has: null while there is none, or while it is held back.
    private bool _awaitingImage; // Nothing is shown yet and the first image is loading: the title waits for it.
    private MenuEntry[]? _menu;
    private bool _isTemplate;
    private bool _keepsRunning;
    private bool _hasImage; // The platform has been given an image: the system shows the icon if it shows tray icons.
    private Action? _activated;
    private bool _disposed;
    private AppWindow? _directionWindow; // The window whose direction the menu follows.
    private Effect? _direction;
    private int _load; // Which load is current: a newer image, or none, makes an older load's result stale.

    /// <summary>Creates an icon with no image; the system shows it once <see cref="Icon"/> has loaded.</summary>
    /// <exception cref="InvalidOperationException">No application is running and no window's code is running.</exception>
    public TrayIcon()
    {
        _platform = Platform ?? throw new InvalidOperationException("A TrayIcon is created while the application runs, on the UI thread.");
        _scope = Scope.Current;
        if (_platform is not IPlatformTrayIcons tray)
            return;
        _tray = tray;
        _native = tray.CreateTrayIcon(new Events(this));
        _resident = new Resident(this);
        App.AddResident(_resident);
        FollowDirection(WindowHost.Ambient ?? _scope?.Host);
    }

    /// <summary>
    /// Whether the system of the running application has a tray that shows the icon now: <see langword="true"/> on
    /// macOS and Windows; on Linux while the desktop has a panel that hosts tray icons, which can change while the
    /// application runs.
    /// </summary>
    /// <remarks>
    /// <see langword="false"/> while no application runs. On Linux the first read asks the session bus and waits for
    /// the answer, at most about a second; later reads answer at once.
    /// </remarks>
    public static bool IsSupported => Platform is IPlatformTrayIcons { ShowsTrayIcons: true };

    /// <summary>
    /// The image, or <see langword="null"/> (the default) for none, which leaves the icon out of the tray (on macOS,
    /// unless it has a <see cref="Title"/>). A square image fills the tray's slot; another is fitted into it. Changing
    /// it reads and decodes the new image, and the old one shows until the new one is ready.
    /// </summary>
    public ImageSource? Icon
    {
        get => _icon;
        set
        {
            if (_icon == value)
                return;
            _icon = value;
            Reload();
        }
    }

    /// <summary>The text the system shows when the pointer rests on the icon; <see langword="null"/> (the default) for none.</summary>
    /// <remarks>Windows shows at most 127 characters of it.</remarks>
    public string? ToolTip
    {
        get => _toolTip;
        set
        {
            if (string.Equals(_toolTip, value, StringComparison.Ordinal))
                return;
            _toolTip = value;
            if (!_disposed)
                _native?.SetToolTip(value);
        }
    }

    /// <summary>
    /// The text the system shows beside the image in the tray; <see langword="null"/> (the default) or empty for none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// On macOS it is the status item's title, after the image, in the menu bar's font; an icon with a title and no
    /// <see cref="Icon"/> is the title alone, which is shown and keeps the application running
    /// (<see cref="KeepsApplicationRunning"/>) as an image does. A title set while the first image of an icon that shows
    /// nothing yet is loading waits for that image, so that the icon appears whole; one set before <see cref="Icon"/>
    /// shows alone until the image has loaded.
    /// </para>
    /// <para>
    /// On Linux it is the label the panel shows beside the image where the panel shows one (GNOME with the
    /// AppIndicator extension, through <c>XAyatanaLabel</c>); other panels show the image only, and no panel shows a
    /// title without an image. On Windows, whose notification area shows images only, it does nothing.
    /// </para>
    /// </remarks>
    public string? Title
    {
        get => _title;
        set
        {
            if (string.Equals(_title, value, StringComparison.Ordinal))
                return;
            _title = value;
            bool wasShown = IsShown;
            UpdateTitle();
            ShownMayHaveChanged(wasShown);
        }
    }

    /// <summary>
    /// The menu the icon opens, described with the same entries as a drawn menu; <see langword="null"/> (the default)
    /// for none. The array is read when it is set: set a new one to change the entries' texts or structure.
    /// </summary>
    /// <remarks>
    /// It is laid out in the direction of the window whose code created the icon (<see cref="AppWindow.Direction"/>), as
    /// it changes; once that window has closed, in the direction of the main window opened after it.
    /// </remarks>
    public MenuEntry[]? Menu
    {
        get => _menu;
        set
        {
            if (value is not null)
            {
                for (int i = 0; i < value.Length; i++)
                    ArgumentNullException.ThrowIfNull(value[i], nameof(value));
            }

            _menu = value;
            if (!_disposed)
                _native?.SetMenu(value);
        }
    }

    /// <summary>What runs when the user activates the icon, by the system's convention (see the remarks of <see cref="TrayIcon"/>).</summary>
    /// <remarks>
    /// On macOS an icon with a <see cref="Menu"/> opens it instead. On Linux an icon with a <see cref="Menu"/> and no
    /// action tells the panel that a click opens the menu.
    /// </remarks>
    public Action? Activated
    {
        get => _activated;
        set
        {
            bool had = _activated is not null;
            _activated = value;
            if (had != value is not null && !_disposed)
                _native?.SetActivates(value is not null);
        }
    }

    /// <summary>
    /// On macOS, whether the image is a template image: only its opacity is used, and the system draws it in the menu
    /// bar's colour, light or dark, as it draws its own status items. Elsewhere it does nothing. <see langword="false"/>
    /// by default.
    /// </summary>
    public bool IsTemplate
    {
        get => _isTemplate;
        set
        {
            if (_isTemplate == value)
                return;
            _isTemplate = value;
            if (!_disposed)
                _native?.SetTemplate(value);
        }
    }

    /// <summary>
    /// Whether the application keeps running after its last window has closed while the system shows this icon;
    /// <see langword="false"/> by default. It then runs until <see cref="App.Quit"/> is called, or until no icon shown
    /// with this setting is left: disposing the icon, setting this to <see langword="false"/> or <see cref="Icon"/> to
    /// <see langword="null"/> (on macOS, with no <see cref="Title"/> either) then ends it. Where the system has no tray
    /// (<see cref="IsSupported"/> is <see langword="false"/>) nothing is shown, and the application ends with its last
    /// window. A hidden window (<see cref="AppWindow.Hide"/>) is not a closed one: it keeps the application running
    /// whatever this says.
    /// </summary>
    /// <remarks>
    /// On Linux the icon is shown only while the desktop has a panel that hosts tray icons: closing the last window
    /// while there is none ends the application, so that it never runs on with no way back to it. When the panel goes
    /// while the application runs only for the icon, the icon still counts as shown for a few seconds, so that a panel
    /// that restarts finds the application still there; if none comes back in that time, the application ends.
    /// </remarks>
    public bool KeepsApplicationRunning
    {
        get => _keepsRunning;
        set
        {
            if (_keepsRunning == value)
                return;
            _keepsRunning = value;
            App.OnResidentChanged();
        }
    }

    /// <summary>Removes the icon from the tray. Later changes to the properties are kept but show nothing.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _load++;
        _hasImage = false;
        _direction?.Dispose();
        _direction = null;
        _native?.Dispose();
        if (_resident is not null)
            App.RemoveResident(_resident);
    }

    /// <summary>
    /// Whether the system shows the icon: it has an image, or a title where the system shows one alone, and the
    /// platform shows it.
    /// </summary>
    internal bool IsShown =>
        !_disposed && _native is { IsShown: true } && (_hasImage || (_sentTitle is not null && _tray is { ShowsTitleWithoutImage: true }));

    /// <summary>
    /// Keeps the menu's direction that of <paramref name="host"/>'s window, as it changes; without a window, that of the
    /// application's language as the system reports it.
    /// </summary>
    private void FollowDirection(WindowHost? host)
    {
        _direction?.Dispose();
        _direction = null;
        if (host is null or { IsClosed: true })
        {
            UiLocale preferences = (_platform as IPlatformLocale)?.Locale ?? UiLocale.System;
            _native!.SetMenuDirection(UiLocale.System.Resolve(preferences).Direction ?? LayoutDirection.LeftToRight);
            return;
        }

        AppWindow window = host.AppWindow;
        _directionWindow = window;
        Scope.Activation activation = Scope.EnterNone(); // The icon outlives the scope that made it.
        try
        {
            _direction = Effect.Start(() => _native!.SetMenuDirection(
                window.Direction == LayoutDirection.RightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight));
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private static IPlatform? Platform => App.RunningPlatform ?? WindowHost.Ambient?.Platform ?? UIDispatcher.Current?.Platform;

    /// <summary>Reads and decodes <see cref="Icon"/> again, or removes the icon from the tray when there is none.</summary>
    private void Reload()
    {
        int load = ++_load;
        if (_disposed || _tray is null || _native is null)
            return;
        if (_icon is not { } source)
        {
            bool wasShown = IsShown;
            _native.SetImage(null, default);
            _hasImage = false;
            _awaitingImage = false;
            UpdateTitle();
            ShownMayHaveChanged(wasShown);
            return;
        }

        _awaitingImage = !_hasImage && _sentTitle is null;

        // Resumes on the UI thread whatever scope set the icon, and whether or not that scope lasts.
        Scope.Activation activation = Scope.EnterNone();
        try
        {
            _ = LoadAsync(source, _tray.TrayIconPixelSize, (int)MathF.Ceiling(_tray.TrayIconScale), load);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private async Task LoadAsync(ImageSource source, PixelSize box, int scale, int load)
    {
        IPlatform platform = _platform;
        Decoded? decoded;
        try
        {
            decoded = await Task.Run(() => Decode(source, box, scale, platform)).ConfigureAwait(true);
        }
        catch (Exception)
        {
            decoded = null; // The icon keeps the image it has, if any.
        }

        if (load != _load || _disposed || _native is null)
            return;
        bool wasShown = IsShown;
        if (decoded is not null)
        {
            _native.SetImage(decoded.Image, decoded.Size);
            _hasImage = true;
        }

        _awaitingImage = false;
        UpdateTitle();
        ShownMayHaveChanged(wasShown);
    }

    /// <summary>
    /// Gives the platform the title, or none. A title waits while the first image of an icon not yet shown loads, so
    /// that a system that shows a title alone does not show it first and the image after.
    /// </summary>
    private void UpdateTitle()
    {
        if (_disposed || _native is null)
            return;
        string? title = string.IsNullOrEmpty(_title) || _awaitingImage ? null : _title;
        if (string.Equals(title, _sentTitle, StringComparison.Ordinal))
            return;
        _sentTitle = title;
        _native.SetTitle(title);
    }

    /// <summary>Tells the application when the icon starts or stops being shown, which decides whether it keeps running.</summary>
    private void ShownMayHaveChanged(bool wasShown)
    {
        if (IsShown != wasShown)
            App.OnResidentChanged();
    }

    /// <summary>Reads the image and decodes it to fit <paramref name="box"/>, keeping its aspect ratio. Off the UI thread.</summary>
    private static async Task<Decoded> Decode(ImageSource source, PixelSize box, int scale, IPlatform platform)
    {
        EncodedImage encoded = await source.Data.ReadAsync(Math.Max(scale, 1), CancellationToken.None).ConfigureAwait(false);
        ReadOnlySpan<byte> data = encoded.Data.Span;
        SourceInfo info = source.ReadInfo(data, platform);
        float fit = Math.Min((float)Math.Max(box.Width, 1) / info.Width, (float)Math.Max(box.Height, 1) / info.Height);
        var desired = new PixelSize(Math.Max(1, (int)MathF.Round(info.Width * fit)), Math.Max(1, (int)MathF.Round(info.Height * fit)));
        DecodedImage image = source.Decode(data, desired, monochrome: false, platform, CancellationToken.None);
        return new Decoded(image, new Size(info.Width / encoded.Scale, info.Height / encoded.Scale));
    }

    /// <summary>Runs <see cref="Activated"/> in the scope of the code that created the icon.</summary>
    private void OnActivated()
    {
        if (_disposed || _activated is not { } activated)
            return;
        Scope.Activation activation = _scope is { IsDisposed: false } live ? live.Enter() : Scope.EnterNone();
        try
        {
            activated();
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private void OnMenuEntryChosen(MenuEntry entry)
    {
        if (!_disposed)
            MenuBehaviour.InvokeIn(_scope, null, entry);
    }

    private sealed class Decoded(DecodedImage image, Size size)
    {
        public DecodedImage Image { get; } = image;

        public Size Size { get; } = size;
    }

    /// <summary>What the platform's icon reports, passed on to the icon.</summary>
    private sealed class Events(TrayIcon icon) : ITrayIconEvents
    {
        public void OnActivated() => icon.OnActivated();

        public void OnMenuEntryChosen(MenuEntry entry) => icon.OnMenuEntryChosen(entry);

        public void OnIconSizeChanged()
        {
            if (icon._icon is not null)
                icon.Reload();
        }

        public void OnShownChanged()
        {
            if (!icon._disposed)
                App.OnResidentChanged();
        }
    }

    /// <summary>The icon as the running application sees it: whether it keeps the application running, and its removal at the end.</summary>
    private sealed class Resident(TrayIcon icon) : App.Resident
    {
        internal override bool KeepsRunning => icon._keepsRunning && icon.IsShown;

        internal override void OnApplicationEnding() => icon.Dispose();

        internal override void OnMainWindowOpened(WindowHost host)
        {
            if (icon._directionWindow is not { IsOpen: true })
                icon.FollowDirection(host); // The window it followed is gone, or there was none.
        }
    }
}
