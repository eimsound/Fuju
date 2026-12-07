using System.Globalization;
using Fuju.Input;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("keyboard", "Keyboard and focus", PageGroup.Accessibility, Icon = nameof(FluentIcons.Keyboard20Regular), Order = 2,
    Description = "Focus visuals that show for the keyboard only, the Tab order and how to change it, focus scopes that keep Tab inside a region, shortcuts, and key events as they arrive.",
    Keywords = "keyboard focus tab order focus visual focusable scope shortcut key chord hotkey keydown keyup accelerator")]
public sealed partial class KeyboardPage : Component
{
    protected override Node Build() => Column(
            Example<FocusVisuals>("keyboard-focus", "Focus visuals", "Click a control: no ring. Press Tab: the two-ring Fluent focus visual follows the keyboard, around rounded corners, and hides while the window is not active."),
            Example<TabOrder>("keyboard-order", "Tab order", "Tree order by default; FocusOrder changes it within a scope."),
            Example<Scope>("keyboard-scope", "A focus scope that contains", "Once focus is inside, Tab wraps within the region, and only its own shortcuts work, as in a modal dialog."),
            Example<Shortcuts>("keyboard-shortcuts", "Shortcuts", "Primary is Command on macOS and Control elsewhere. Shortcuts work anywhere in the window unless a containing scope holds focus."),
            Example<KeyLog>("keyboard-log", "Key events", "Focus the box and type: each press and release as the application receives it, after input methods and before text."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class FocusVisuals : Component
    {
        [State] public partial string Focused { get; set; } = "nothing";
        [State] public partial bool On { get; set; }
        [State] public partial double Volume { get; set; } = 40;

        protected override Node Build() => Column(
            Wrap(
                Button("Button", () => { }).OnFocusChanged(f => Track(f, "the button")),
                CheckBox("Check box", () => On, v => On = v).OnFocusChanged(f => Track(f, "the check box")),
                Slider(() => Volume, v => Volume = v).Width(160).AccessibleName("Volume").OnFocusChanged(f => Track(f, "the slider")),
                Stack(Text("A custom focusable node"))
                    .Padding(12, 6)
                    .Border(1, FluentColors.ControlStrokeColorDefault)
                    .CornerRadius(8)
                    .Focusable()
                    .Focused(s => s.Background(FluentColors.SubtleFillColorSecondary))
                    .FocusVisible(s => s.FocusVisual())
                    .OnFocusChanged(f => Track(f, "the custom node"))
                    .TestId("keyboard-custom"))
                .Gap(12, 12)
                .AlignItems(Align.Center),
            Text(() => "Focused: " + Focused).TestId("keyboard-focused"))
            .Gap(12);

        private void Track(bool focused, string what)
        {
            if (focused)
                Focused = what;
            else if (Focused == what)
                Focused = "nothing";
        }
    }

    [Example]
    public sealed partial class TabOrder : Component
    {
        protected override Node Build() => Row(
            Button("Third", () => { }).FocusOrder(3).TestId("keyboard-third"),
            Button("First", () => { }).FocusOrder(1).TestId("keyboard-first"),
            Button("Second", () => { }).FocusOrder(2).TestId("keyboard-second"))
            .Gap(8)
            .FocusScope();
    }

    [Example]
    public sealed partial class Scope : Component
    {
        [State] public partial bool Open { get; set; }
        [State] public partial string Name { get; set; } = "";

        protected override Node Build() => Column(
            Button("Open the region", () => Open = true).TestId("keyboard-open-scope"),
            Show(() => Open, () =>
                Column(
                    Text("Rename").FontSize(16),
                    TextField(() => Name, v => Name = v).Placeholder("New name").Width(240).TestId("keyboard-scope-field"),
                    Row(
                        AccentButton("Done", () => Open = false).TestId("keyboard-scope-done"),
                        Button("Cancel", () => Open = false)).Gap(8))
                    .Gap(8)
                    .Padding(16)
                    .Border(1, FluentColors.CardStrokeColorDefault)
                    .CornerRadius(FluentMetrics.OverlayCornerRadius)
                    .FocusScope(contain: true)
                    // Not .Shortcut(new KeyChord(Key.Escape), ...): while a text field has focus only chords with Control or
                    // Meta are shortcuts, so Escape typed in the field would not close the region. A key handler on the
                    // region sees the Escape the field leaves unhandled.
                    .OnKeyDown(e =>
                    {
                        if (e.Key == Key.Escape)
                        {
                            Open = false;
                            e.Handled = true;
                        }
                    })
                    .TestId("keyboard-scope-region")))
            .Gap(12);
    }

    [Example]
    public sealed partial class Shortcuts : Component
    {
        [State] public partial int Bold { get; set; }
        [State] public partial int Refreshed { get; set; }

        private static string Primary => OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";

        protected override Node Build() => Column(
            Text(() => $"{Primary}+B pressed {Bold} times, F5 pressed {Refreshed} times").TestId("keyboard-shortcut-count"),
            Text($"Press {Primary}+B or F5 anywhere in the window while focus is not in a text field (a field keeps the keys without {Primary})."))
            .Gap(8)
            .Shortcut(new KeyChord(Key.FromCodePoint('b'), KeyModifiers.Primary), () => Bold++)
            .Shortcut(new KeyChord(NamedKey.F5), () => Refreshed++);
    }

    [Example]
    public sealed partial class KeyLog : Component
    {
        public StateList<string> Events { get; } = [];

        protected override Node Build() => Column(
            Stack(Text("Focus here and type"))
                .Padding(16)
                .Border(1, FluentColors.ControlStrokeColorDefault)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Focusable()
                .FocusVisible(s => s.FocusVisual())
                .OnKeyDown(e => Log("down", e))
                .OnKeyUp(e => Log("up", e))
                .TestId("keyboard-log-target"),
            Column(For(() => Events, e => e, e => Text(e).Font(GalleryTokens.Code).FontSize(12))).TestId("keyboard-log-lines"))
            .Gap(8);

        private void Log(string kind, KeyEventArgs e)
        {
            string line = (Events.Count + 1).ToString(CultureInfo.InvariantCulture) + " " + kind + " " + Describe(e.Key, e.Modifiers) + (e.IsRepeat ? " (repeat)" : "");
            Events.Insert(0, line);
            if (Events.Count > 6)
                Events.RemoveAt(Events.Count - 1);
            e.Handled = e.Key != Key.Tab; // Leave Tab to move focus.
        }

        /// <summary>A key and its modifiers as text: "Shift+A", "Ctrl+Enter".</summary>
        public static string Describe(Key key, KeyModifiers modifiers)
        {
            string text = "";
            if ((modifiers & KeyModifiers.Control) != 0)
                text += "Ctrl+";
            if ((modifiers & KeyModifiers.Alt) != 0)
                text += OperatingSystem.IsMacOS() ? "Option+" : "Alt+";
            if ((modifiers & KeyModifiers.Meta) != 0)
                text += OperatingSystem.IsMacOS() ? "Cmd+" : "Win+";
            if ((modifiers & KeyModifiers.Shift) != 0)
                text += "Shift+";
            return text + key.Named switch
            {
                NamedKey.Character => key.CodePoint == ' ' ? "Space" : char.ConvertFromUtf32(key.CodePoint).ToUpperInvariant(),
                NamedKey.Enter => "Enter",
                NamedKey.Tab => "Tab",
                NamedKey.Escape => "Esc",
                NamedKey.Backspace => "Backspace",
                NamedKey.Delete => "Delete",
                NamedKey.ArrowUp => "Up",
                NamedKey.ArrowDown => "Down",
                NamedKey.ArrowLeft => "Left",
                NamedKey.ArrowRight => "Right",
                NamedKey.Home => "Home",
                NamedKey.End => "End",
                NamedKey.PageUp => "Page Up",
                NamedKey.PageDown => "Page Down",
                NamedKey.Shift => "Shift",
                NamedKey.Control => "Control",
                NamedKey.Alt => OperatingSystem.IsMacOS() ? "Option" : "Alt",
                NamedKey.Meta => OperatingSystem.IsMacOS() ? "Command" : "Windows",
                NamedKey.CapsLock => "Caps Lock",
                NamedKey.Dead => "dead key",
                NamedKey.Process => "input method",
                NamedKey.ContextMenu => "Menu",
                >= NamedKey.F1 and <= NamedKey.F12 => "F" + (key.Named - NamedKey.F1 + 1).ToString(CultureInfo.InvariantCulture),
                _ => "another key",
            };
        }
    }
}
