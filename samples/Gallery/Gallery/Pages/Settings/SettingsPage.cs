using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("settings", "Settings", PageGroup.Settings, Icon = nameof(FluentIcons.Settings20Regular),
    Description = "The gallery's appearance and behaviour, kept between runs. Theme, accent, motion and scroll bars are the framework's application-wide settings (AppTheme); direction applies to the whole window's content.",
    Keywords = "settings preferences theme dark light contrast accent direction rtl motion scroll bars backdrop")]
public sealed class SettingsPage : Component
{
    private static readonly (string Name, Color? Color)[] Accents =
    [
        ("System", null), ("Blue", Color.Hex(0x0078D4)), ("Purple", Color.Hex(0x8764B8)), ("Green", Color.Hex(0x107C10)),
        ("Orange", Color.Hex(0xCA5010)), ("Red", Color.Hex(0xC42B1C)), ("Teal", Color.Hex(0x038387)),
    ];

    protected override Node Build()
    {
        Settings s = AppState.Get().Settings;
        return Column(
                Section("Appearance"),
                Card("Theme", RadioButtons(() => (int)s.Theme, i => { s.Theme = (ThemeMode)i; s.Apply(); }, "Use the system setting", "Light", "Dark", "High contrast").TestId("settings-theme")),
                Card("Accent colour", Wrap(For(() => Accents, a => a.Name, a =>
                    RadioButton(a.Name, () => Nullable.Equals(s.Accent, a.Color), () => { s.Accent = a.Color; s.Apply(); }))).Gap(16, 4).TestId("settings-accent")),
                Card("Layout direction", RadioButtons(() => s.Direction == LayoutDirection.RightToLeft ? 1 : 0,
                    i => { s.Direction = i == 1 ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight; }, "Left to right", "Right to left").TestId("settings-direction")),
                Section("Behaviour"),
                Card("Animations", RadioButtons(() => s.ReducesMotion switch { null => 0, false => 1, true => 2 },
                    i => { s.ReducesMotion = i switch { 1 => false, 2 => true, _ => null }; s.Apply(); }, "Use the system setting", "Always animate", "Reduce motion").TestId("settings-motion")),
                Card("Scroll bars", RadioButtons(() => s.ScrollBars switch { null => 0, ScrollBarMode.AutoHide => 1, ScrollBarMode.AlwaysShown => 2, _ => 3 },
                    i => { s.ScrollBars = i switch { 1 => ScrollBarMode.AutoHide, 2 => ScrollBarMode.AlwaysShown, 3 => ScrollBarMode.AlwaysBeside, _ => null }; s.Apply(); },
                    "Use the system setting", "Hide when not scrolling", "Always shown, over the content", "Always shown, beside the content").TestId("settings-scrollbars")),
                Card("Source code", ToggleSwitch("Show the source code under each example", () => s.ShowsSource, v => s.ShowsSource = v)),
                Card("Window backdrop", ComboBox(() => s.WindowBackdrop, v => { s.WindowBackdrop = v; AppWindow.Current.Backdrop = Backdrops.ForWindow(v); }, Backdrops.Names).AccessibleName("Window backdrop").TestId("settings-backdrop")),
                Section("Reset"),
                Row(
                    Button("Restore the defaults", s.Reset).TestId("settings-reset"),
                    Button("Quit the gallery", () => App.Current.Quit()).TestId("settings-quit")).Gap(8))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    private static Node Card(string title, Node content) =>
        Column(Text(title).TextStyle(FluentTextStyles.BodyStrong), content)
            .Gap(8)
            .Padding(16)
            .Background(GalleryTokens.ExampleBackground)
            .Border(1, GalleryTokens.PageBorder)
            .CornerRadius(FluentMetrics.OverlayCornerRadius);
}
