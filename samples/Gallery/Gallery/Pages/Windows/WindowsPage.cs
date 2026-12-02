using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("windows", "Windows", PageGroup.Windows, Icon = nameof(FluentIcons.WindowMultiple20Regular),
    Description = "Second windows that exist while a condition holds, and a window's size, position, state, limits and title as application state through AppWindow: maximise, minimise, full screen, always on top, a window that refuses to close, and a placement remembered between runs.",
    Keywords = "window second window multiple windows state maximize minimize full screen always on top size limits position placement remember close confirm")]
public sealed partial class WindowsPage : Component
{
    protected override Node Build() => Column(
            SecondWindowsNote(),
            Example<Second>("windows-second", "A second window", "ShowWindow opens it while the condition holds; closing it with its close button calls back so that the condition follows."),
            Example<Control>("windows-state", "Size, position and state as state",
                "Every property of AppWindow is tracked: the window's own changes (you maximise it, move it) show here, and writing one changes the window."),
            Example<Limits>("windows-limits", "Size limits, closing and remembered placement", "The window cannot be resized below 320 x 200 or above 640 x 480; closing it with unsaved changes asks first; it opens where it was last time."),
            SystemNote("Windows", OperatingSystem.IsWindows(), "On Windows, maximising and minimising from code activates the window; always on top is set when the window is created and changing it while it runs has not been tried on a real window."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    /// <summary>The content of the small windows this page opens.</summary>
    public static Node WindowContent(string text) =>
        Column(Text(text).Wrap()).Padding(24).Gap(12);

    [Example]
    public sealed partial class Second : Component
    {
        [State] public partial bool Open { get; set; }
        [State] public partial int Clicks { get; set; }

        protected override Node Build() => Row(
                ToggleSwitch("Second window", () => Open, v => Open = v).TestId("windows-second-switch"),
                ShowWindow(() => Open,
                    new Window("A second window", new Size(360, 200), () => Column(
                            Text("Its own tree, focus and theme; its state is the page's."),
                            Button("Click", () => Clicks++),
                            Text(() => $"Clicked {Clicks} times in either window")).Padding(24).Gap(12)),
                    closed: () => Open = false),
                Button("Click here too", () => Clicks++))
            .Gap(12)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class Control : Component
    {
        [State] public partial bool Open { get; set; }

        private readonly AppWindow _window = new() { Title = "Controlled window" };

        protected override Node Build() => Column(
                ToggleSwitch("Controlled window", () => Open, v => Open = v).TestId("windows-state-switch"),
                ShowWindow(() => Open,
                    new Window("Controlled window", new Size(420, 260), () => WindowContent("Change me from the gallery, or maximise, move and resize me yourself."))
                    {
                        Control = _window,
                    },
                    closed: () => Open = false),
                Wrap(
                    Button("Maximise", _window.Maximize).TestId("windows-maximize"),
                    Button("Minimise", _window.Minimize),
                    Button("Restore", _window.Restore),
                    Button("Full screen", _window.ToggleFullScreen).TestId("windows-full-screen"),
                    ToggleButton("Always on top", () => _window.IsAlwaysOnTop, v => _window.IsAlwaysOnTop = v).TestId("windows-on-top"),
                    Button("Make it 600 x 400", () => _window.Size = new Size(600, 400)),
                    Button("Move it to 100, 100", () => _window.Position = new Point(100, 100)))
                .Gap(8, 8)
                .Enabled(() => Open),
                TextField(() => _window.Title, v => _window.Title = v).Header("Title").Width(280).Enabled(() => Open),
                Text(() => string.Create(CultureInfo.InvariantCulture,
                    $"{StateName(_window.State)}, {_window.Size.Width:0} x {_window.Size.Height:0} at {_window.Position.X:0}, {_window.Position.Y:0}{(_window.IsAlwaysOnTop ? ", always on top" : "")}"))
                    .Color(FluentColors.TextFillColorSecondary)
                    .TestId("windows-state-text"))
            .Gap(12);

        private static string StateName(WindowState state) => state switch
        {
            WindowState.Maximized => "Maximised",
            WindowState.Minimized => "Minimised",
            WindowState.FullScreen => "Full screen",
            _ => "Normal",
        };
    }

    [Example]
    public sealed partial class Limits : Component
    {
        [State] public partial bool Open { get; set; }
        [State] public partial bool Unsaved { get; set; }

        protected override Node Build() => Row(
                ToggleSwitch("Limited window", () => Open, v => Open = v).TestId("windows-limits-switch"),
                ShowWindow(() => Open,
                    new Window("Limited window", new Size(400, 260), () => Column(
                            Text("Resize me: 320 x 200 at least, 640 x 480 at most."),
                            CheckBox("Unsaved changes (closing asks first)", () => Unsaved, v => Unsaved = v),
                            Button("Close from code", () => AppWindow.Current.Close()).TestId("windows-limits-close"))
                        .Padding(24).Gap(12))
                    {
                        MinSize = new Size(320, 200),
                        MaxSize = new Size(640, 480),
                        PlacementKey = "gallery-limited-window",
                        // Asked for the close button, Alt+F4, Cmd+W, AppWindow.Close and App.Quit alike; it can await a dialog.
                        CanCloseAsync = async () => !Unsaved || await Dialog.Show(new ContentDialog
                        {
                            Title = "Discard your changes?",
                            PrimaryButtonText = "Discard",
                            CloseButtonText = "Cancel",
                        }) == ContentDialogResult.Primary,
                    },
                    closed: () => Open = false))
            .Gap(12);
    }
}
