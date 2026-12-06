using Fuju.Imaging;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("tray-icon", "Tray icon", PageGroup.Desktop, Icon = nameof(FluentIcons.AppFolder20Regular),
    Description = "An icon of the application in the system's tray: the status area of the menu bar on macOS, the notification area of the taskbar on Windows, the panel's tray on Linux, with a title, a tooltip, a menu and an action that change while it is shown.",
    Keywords = "tray icon notification area status item nsstatusitem shell_notifyicon system tray menu bar extra taskbar template image title label statusnotifieritem appindicator dbusmenu panel")]
public sealed partial class TrayIconPage : Component
{
    protected override Node Build() => Column(
            Example<TrayIconExample>("tray-icon-shown", "An icon in the tray",
                "Show puts the icon in the tray; the other buttons change it while it is shown. Click it, right-click it on Windows and Linux, and choose from its menu: the last activation or choice shows below, and activating it or choosing Show the gallery brings this window forward. Hide the gallery puts the window away with the icon as the way back. Leaving the page removes the icon."),
            SystemNote("macOS, Windows and Linux", TrayIcon.IsSupported,
                "On macOS the icon is a status item in the menu bar: a click opens its menu, or activates it when it has none, and a template image takes the menu bar's colour, the title shows after the image, or alone with no image; while the gallery is hidden, a click on its Dock icon also brings it back. On Windows it is in the notification area: a click activates it, a right-click or the menu key opens its menu in the taskbar's theme, and the tooltip shows on hover. On Linux it is in the tray of the panel of KDE Plasma, Xfce, LXQt, Cinnamon, MATE, Budgie, COSMIC or waybar, or of GNOME with the AppIndicator extension; stock GNOME shows none. The panel decides what a click does (most activate it with the primary button and open its menu with the secondary one) and draws the menu itself; the tooltip shows where the panel shows tooltips, and the title beside the image in GNOME's AppIndicator extension. Windows shows no title. While no panel shows tray icons, the buttons change only what this page says, and a hidden gallery comes back by itself after five seconds; the icon appears if such a panel starts later."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class TrayIconExample : Component
    {
        private static readonly ImageSource Star = ImageSource.FromResource(typeof(TrayIconExample).Assembly, "Gallery.Images.star.png");

        private static readonly SvgSource Bell = SvgSource.FromText(
            """
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 20 20">
              <path d="M10 2a5 5 0 0 0-5 5v3.6L3.3 14h13.4L15 10.6V7a5 5 0 0 0-5-5zm-2 13a2 2 0 0 0 4 0z"/>
            </svg>
            """);

        private static readonly SvgSource Sun = SvgSource.FromText(
            """
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 64 64">
              <circle cx="32" cy="32" r="14" fill="#FFB900"/>
              <g stroke="#FFB900" stroke-width="4" stroke-linecap="round">
                <path d="M32 4v8M32 52v8M4 32h8M52 32h8M12 12l6 6M46 46l6 6M12 52l6-6M46 18l6-6"/>
              </g>
            </svg>
            """);

        // The last is no image: on macOS an icon with a title then shows the title alone; elsewhere nothing shows.
        private static readonly (string Name, ImageSource? Source)[] Images = [("a bell", Bell), ("a sun", Sun), ("a star", Star), ("no image", null)];

        private static readonly string?[] Titles = [null, "3", "Fuju Gallery"];

        private TrayIcon? _tray;

        [State] public partial bool IsShown { get; set; }

        [State] public partial int ImageIndex { get; set; }

        [State] public partial int ToolTipChanges { get; set; }

        [State] public partial int TitleIndex { get; set; }

        [State] public partial int MenuIndex { get; set; }

        [State] public partial bool IsTemplate { get; set; } = true;

        [State] public partial bool Notifications { get; set; } = true;

        [State] public partial string Status { get; set; } = "Online";

        [State] public partial string LastEvent { get; set; } = "nothing yet";

        private string ToolTipText => ToolTipChanges == 0 ? "Fuju Gallery" : "Fuju Gallery, tooltip changed " + ToolTipChanges + (ToolTipChanges == 1 ? " time" : " times");

        // Three menus to switch between while the icon is shown; the last is none, so that a click on macOS activates.
        private MenuEntry[]? MenuFor(int index) => index switch
        {
            0 =>
            [
                MenuFlyoutItem("Show the gallery", ShowGallery),
                MenuFlyoutItem("Say hello", () => LastEvent = "Say hello, from the menu"),
                ToggleMenuFlyoutItem("Notifications", () => Notifications, v => { Notifications = v; LastEvent = v ? "Notifications on" : "Notifications off"; }),
                MenuFlyoutSubItem("Status",
                    RadioMenuFlyoutItem("Online", () => Status == "Online", () => { Status = "Online"; LastEvent = "Status: online"; }),
                    RadioMenuFlyoutItem("Away", () => Status == "Away", () => { Status = "Away"; LastEvent = "Status: away"; })),
                MenuFlyoutSeparator(),
                MenuFlyoutItem("Disabled", () => LastEvent = "Disabled (never)", isEnabled: () => false),
                MenuFlyoutItem("Remove the icon", Remove),
            ],
            1 =>
            [
                MenuFlyoutItem("Show the gallery", ShowGallery),
                MenuFlyoutItem("The second menu", () => LastEvent = "The second menu, from the menu", accelerator: "Ctrl+2"),
                MenuFlyoutItem("Remove the icon", Remove),
            ],
            _ => null,
        };

        private static string MenuName(int index) => index switch { 0 => "the first menu", 1 => "the second menu", _ => "no menu" };

        /// <summary>What a click on the icon does with the menu it has now, on each system.</summary>
        private static string ClickDoes(int index) => index == 2
            ? "No menu: a click on the icon activates it on macOS and Windows, and on Linux in the panels that activate icons, which brings the gallery forward."
            : "With " + MenuName(index) + ": a click opens it on macOS; on Windows a click activates the icon (the gallery comes forward) and a right-click opens it; on Linux the panel decides, and most do as Windows does.";

        private Node MenuButton(int index) => Button("Menu: " + MenuName(index) + ". Switch to " + MenuName((index + 1) % 3), () =>
        {
            MenuIndex = (index + 1) % 3;
            if (_tray is not null)
                _tray.Menu = MenuFor(MenuIndex);
        }).TestId("tray-icon-menu");

        /// <summary>The gallery's window, brought forward from the tray (shown first if it was hidden).</summary>
        private void ShowGallery()
        {
            LastEvent = "Show the gallery, from the menu";
            _window?.Activate();
        }

        private AppWindow? _window;

        [State] public partial bool GalleryHidden { get; set; }

        [State] public partial bool InDock { get; set; } = true;

        private static string DockText(bool inDock) => !TrayIcon.IsSupported || !OperatingSystem.IsMacOS()
            ? "ShowsInDock is " + inDock + ": this system has no Dock, so the setting does nothing and reads true."
            : inDock
                ? "ShowsInDock is true: the gallery is in the Dock and the application switcher, with its menu bar when in front."
                : "ShowsInDock is false: no Dock icon, not in Cmd+Tab, no menu bar of its own; the window and the tray icon are the ways back.";

        /// <summary>
        /// Hides the gallery's window. With the icon in the tray, the icon brings it back (and on macOS the Dock icon);
        /// without one, it comes back by itself after five seconds, so that it is never left hidden.
        /// </summary>
        private async Task HideGallery(CancellationToken cancellationToken)
        {
            AppWindow window = _window ??= AppWindow.Current;
            bool trayShown = IconVisible;
            window.Hide();
            GalleryHidden = true;
            LastEvent = trayShown ? "Hidden: the tray icon brings the gallery back" : "Hidden: back by itself in five seconds";
            if (trayShown)
                return;
            await Delay(5000, cancellationToken);
            window.Activate();
        }

        /// <summary>
        /// Whether the system shows the icon: it is in a tray that shows icons and has an image, or on macOS a title,
        /// which macOS shows alone.
        /// </summary>
        private bool IconVisible => IsShown && TrayIcon.IsSupported
            && (Images[ImageIndex].Source is not null || (OperatingSystem.IsMacOS() && Titles[TitleIndex] is not null));

        private void Show()
        {
            if (_tray is not null)
                return;
            _tray = new TrayIcon
            {
                Icon = Images[ImageIndex].Source,
                IsTemplate = IsTemplate,
                Title = Titles[TitleIndex],
                ToolTip = ToolTipText,
                Menu = MenuFor(MenuIndex),
                Activated = () =>
                {
                    LastEvent = "Activated";
                    _window?.Activate();
                },
            };
            IsShown = true;
        }

        private void Remove()
        {
            _tray?.Dispose();
            _tray = null;
            IsShown = false;
            if (_window is { IsVisible: false } window)
                window.Activate(); // The icon was the way back: the gallery comes back with it gone.
        }

        protected override Node Build()
        {
            _window ??= AppWindow.Current;
            AppWindow window = _window;
            return Column(
                Text(TrayIcon.IsSupported
                        ? "This system has a tray: TrayIcon.IsSupported is true."
                        : "No tray shows icons now: TrayIcon.IsSupported is false, and the icon does not show. On Linux it appears if a panel that shows tray icons starts later.")
                    .Wrap()
                    .TestId("tray-icon-supported"),
                Row(
                    Button("Show the icon", Show).TestId("tray-icon-show"),
                    Button("Remove it", Remove).TestId("tray-icon-remove"))
                .Gap(8),
                Row(
                    Button("Change the image", () =>
                    {
                        ImageIndex = (ImageIndex + 1) % Images.Length;
                        if (_tray is not null)
                            _tray.Icon = Images[ImageIndex].Source;
                    }).TestId("tray-icon-image"),
                    Button("Change the title", () =>
                    {
                        TitleIndex = (TitleIndex + 1) % Titles.Length;
                        if (_tray is not null)
                            _tray.Title = Titles[TitleIndex];
                    }).TestId("tray-icon-title"),
                    Button("Change the tooltip", () =>
                    {
                        ToolTipChanges++;
                        if (_tray is not null)
                            _tray.ToolTip = ToolTipText;
                    }).TestId("tray-icon-tooltip"),
                    // One button per menu, so that its label says which menu the icon has now and which comes next.
                    UI.Show(() => MenuIndex == 0, () => MenuButton(0)),
                    UI.Show(() => MenuIndex == 1, () => MenuButton(1)),
                    UI.Show(() => MenuIndex == 2, () => MenuButton(2)))
                .Gap(8),
                Row(
                    Button("Hide the gallery", HideGallery).TestId("tray-icon-hide"),
                    Text(() => window.IsVisible ? "The gallery is shown." : "The gallery is hidden.").TestId("tray-icon-window"))
                .Gap(8)
                .AlignItems(Align.Center),
                ToggleSwitch("In the Dock (macOS: App.ShowsInDock)", () => InDock, v =>
                {
                    App.Current.ShowsInDock = v;
                    InDock = App.Current.ShowsInDock; // Reads true where there is no Dock.
                }).TestId("tray-icon-dock"),
                Text(() => DockText(InDock)).Wrap().TestId("tray-icon-dock-state"),
                ToggleSwitch("Template image (macOS: drawn in the menu bar's colour)", () => IsTemplate, v =>
                {
                    IsTemplate = v;
                    if (_tray is not null)
                        _tray.IsTemplate = v;
                }).TestId("tray-icon-template"),
                Text(() => (IconVisible ? "Shown" : IsShown ? "Created, with nothing the tray shows" : "Not shown") + ", with " + Images[ImageIndex].Name + ", " + (Titles[TitleIndex] is { } title ? "the title \"" + title + "\"" : "no title") + " and " + MenuName(MenuIndex) + ". Tooltip: " + ToolTipText + ".")
                    .Wrap()
                    .TestId("tray-icon-state"),
                Text(() => ClickDoes(MenuIndex)).Wrap().TestId("tray-icon-click"),
                Text(() => "Last activation or choice: " + LastEvent).TestId("tray-icon-last"))
            .Gap(12);
        }

        protected override void OnUnmount()
        {
            // The icon belongs to this example: take it out of the tray when the page goes, and the gallery back in the Dock.
            _tray?.Dispose();
            _tray = null;
            if (!InDock)
                App.Current.ShowsInDock = true;
            base.OnUnmount();
        }
    }
}
