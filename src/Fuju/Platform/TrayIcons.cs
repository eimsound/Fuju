using Fuju.Imaging;

namespace Fuju.Platform;

/// <summary>
/// Icons in the system's tray (<see cref="TrayIcon"/>). A platform implements it alongside <see cref="IPlatform"/> where
/// the system has a tray; the core finds it by a type test, so an application that never creates a tray icon keeps none
/// of it.
/// </summary>
/// <remarks>
/// <para>
/// macOS implements it with status items in the menu bar (<c>NSStatusItem</c>), Windows with icons in the taskbar's
/// notification area (<c>Shell_NotifyIconW</c>), Linux with StatusNotifierItems on the session bus, which the desktop's
/// panel shows while it hosts them. The web does not implement it, and a <see cref="TrayIcon"/> does nothing there.
/// </para>
/// <para>
/// Calls come on the UI thread. The core reads the image, decodes it off the UI thread to cover
/// <see cref="TrayIconPixelSize"/> keeping its aspect ratio, and hands the pixels to the icon.
/// </para>
/// </remarks>
public interface IPlatformTrayIcons
{
    /// <summary>
    /// The size, in device pixels, the system shows a tray icon's image at: the core decodes the image to cover it.
    /// Read each time an image is decoded, and again after <see cref="ITrayIconEvents.OnIconSizeChanged"/>.
    /// </summary>
    PixelSize TrayIconPixelSize { get; }

    /// <summary>
    /// Device pixels per logical pixel where the tray shows: decides which high-DPI variant of an image file is read
    /// (<c>logo@2x.png</c>).
    /// </summary>
    float TrayIconScale { get; }

    /// <summary>
    /// Whether the system shows tray icons now: <see cref="TrayIcon.IsSupported"/>. <see langword="true"/> unless a
    /// platform says otherwise; a platform whose desktop can gain or lose its tray while the application runs (Linux)
    /// answers for the moment it is asked.
    /// </summary>
    bool ShowsTrayIcons => true;

    /// <summary>
    /// Whether the system shows an icon that has a title (<see cref="IPlatformTrayIcon.SetTitle"/>) and no image: the
    /// title alone, as macOS shows a status item of text. <see langword="false"/> unless a platform says otherwise: the
    /// icon is then shown only while it has an image.
    /// </summary>
    bool ShowsTitleWithoutImage => false;

    /// <summary>
    /// Creates an icon, not yet shown: the system shows it once it has an image (<see cref="IPlatformTrayIcon.SetImage"/>),
    /// or a title where <see cref="ShowsTitleWithoutImage"/>.
    /// </summary>
    /// <param name="events">Receives the user's activations and choices, on the UI thread.</param>
    IPlatformTrayIcon CreateTrayIcon(ITrayIconEvents events);
}

/// <summary>One icon in the system's tray, created by <see cref="IPlatformTrayIcons.CreateTrayIcon"/>.</summary>
/// <remarks>
/// Calls come on the UI thread. Every setter may be called while the icon is shown, and the system's icon changes in
/// place. <see cref="IDisposable.Dispose"/> removes the icon from the system; calls after it do nothing.
/// </remarks>
public interface IPlatformTrayIcon : IDisposable
{
    /// <summary>
    /// Shows the icon with an image, or changes its image; <see langword="null"/> removes the image, keeping the icon's
    /// other settings, and the icon with it until the next image, unless it has a title that the system shows alone
    /// (<see cref="IPlatformTrayIcons.ShowsTitleWithoutImage"/>).
    /// </summary>
    /// <param name="image">
    /// The image's first frame is used: premultiplied RGBA at the size decoded, which covers
    /// <see cref="IPlatformTrayIcons.TrayIconPixelSize"/> in at least one dimension unless the image is smaller.
    /// </param>
    /// <param name="size">The image's size in logical pixels (its natural size); ignored when <paramref name="image"/> is null.</param>
    void SetImage(DecodedImage? image, Size size);

    /// <summary>Sets the text the system shows when the pointer rests on the icon; <see langword="null"/> or empty for none.</summary>
    void SetToolTip(string? text);

    /// <summary>
    /// Sets the text the system shows beside the image in the tray (<see cref="TrayIcon.Title"/>); <see langword="null"/>
    /// for none, never empty. Where <see cref="IPlatformTrayIcons.ShowsTitleWithoutImage"/>, an icon with a title and no
    /// image shows the title alone. A platform whose system shows no text in its tray ignores it.
    /// </summary>
    /// <param name="text">The title, or <see langword="null"/> for none.</param>
    void SetTitle(string? text)
    {
    }

    /// <summary>
    /// Sets the menu the icon opens; <see langword="null"/> for none. The platform reads titles, accelerators and
    /// structure during the call and reads the enabled, checked and selected state each time the menu opens.
    /// </summary>
    /// <param name="items">The entries; the array the application gave.</param>
    void SetMenu(MenuEntry[]? items);

    /// <summary>
    /// Sets the direction the menu is laid out in: the application's interface direction, given before the first menu
    /// opens and again when it changes. Left to right until the first call. The default ignores it, for a system whose
    /// tray menus have no direction of their own.
    /// </summary>
    /// <param name="direction"><see cref="LayoutDirection.LeftToRight"/> or <see cref="LayoutDirection.RightToLeft"/>.</param>
    void SetMenuDirection(LayoutDirection direction)
    {
    }

    /// <summary>
    /// Whether the image is a template, which the system tints for the light or dark menu bar (macOS). A platform whose
    /// system has no such images ignores it.
    /// </summary>
    void SetTemplate(bool template);

    /// <summary>
    /// Whether <see cref="TrayIcon.Activated"/> is set; <see langword="false"/> until the first call. A system that lets
    /// an icon say that a click opens its menu (Linux's <c>ItemIsMenu</c>) says so for an icon with a menu and no action.
    /// Ignored where the system has no such setting.
    /// </summary>
    /// <param name="activates">Whether an action runs when the icon is activated.</param>
    void SetActivates(bool activates)
    {
    }

    /// <summary>
    /// Whether the system shows the icon now that it has an image (or a title shown alone). <see langword="true"/> unless
    /// a platform says otherwise; one whose desktop can stop showing icons by itself (Linux, when the panel that hosts
    /// them goes) reports each change with <see cref="ITrayIconEvents.OnShownChanged"/>. Read only while the icon has an
    /// image, or a title where <see cref="IPlatformTrayIcons.ShowsTitleWithoutImage"/>.
    /// </summary>
    bool IsShown => true;
}

/// <summary>What a tray icon reports to the core. Called on the UI thread.</summary>
public interface ITrayIconEvents
{
    /// <summary>The user activated the icon (by the system's convention: a click, or the keyboard).</summary>
    void OnActivated();

    /// <summary>The user chose an entry of the icon's menu (never a header, a separator or a submenu).</summary>
    void OnMenuEntryChosen(MenuEntry entry);

    /// <summary>
    /// <see cref="IPlatformTrayIcons.TrayIconPixelSize"/> or <see cref="IPlatformTrayIcons.TrayIconScale"/> changed (the
    /// display's scale changed): the core decodes the image again.
    /// </summary>
    void OnIconSizeChanged();

    /// <summary>
    /// <see cref="IPlatformTrayIcon.IsShown"/> changed by the system's doing: the desktop started or stopped showing the
    /// icon. Not reported for the platform's own calls that remove the icon (an image of <see langword="null"/>,
    /// <see cref="IDisposable.Dispose"/>).
    /// </summary>
    void OnShownChanged()
    {
    }
}
