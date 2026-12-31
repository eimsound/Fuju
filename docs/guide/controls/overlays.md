# Popups, menus and dialogs

This page covers the controls that appear over the rest of the interface: flyouts, drop-down selection, menus and
context menus, which open in popups; and dialogs, toasts and info bars, which are drawn inside the window. Read
[State and structure](../state.md) first, because every one of them is opened and closed through state or a call from
a handler. Every control with all of its options is shown in the [gallery](../../../samples/Gallery).

## Popups and in-window overlays

A **popup** is a surface of its own that the framework opens beside a node and closes again. On macOS, Windows and
Linux it is a separate system window, so it may extend beyond the main window's edges, and the system keeps it on
screen; on the web it is an element over the page, and on Android and iOS a view over the window, kept inside the
window's safe area and above the on-screen keyboard. Flyouts, menus, the drop-down list of a `ComboBox` and tooltips
are popups. The geometry and colours are Fluent's on every system; only
the material behind a popup is the system's own (acrylic on Windows, Liquid Glass on macOS), described with the other
materials in [Windows, popups and materials](../windows.md).

On Linux, popups open on Wayland and on X11, behind the compositor's blur where it offers one. A menu, a flyout or a
drop-down takes the pointer grab (`xdg_popup`'s grab on Wayland, a grab of the pointer on X11, as GTK's and Qt's menus
do), so a press on another application, a panel, the desktop or the window manager's title bar closes it. Where the
grab cannot be had (on X11 another client holds one; on Wayland the popup opened before any press, or from a tooltip),
such a press is not seen, and the popup closes when the window loses focus. A tooltip never grabs.

Dialogs, toasts and info bars are not popups. They are drawn inside the window, move and resize with it, and work on
every system.

All the popups on this page are **light-dismissed**: they close on a press outside them (in the window, in another
window, on the title bar), on `Escape`, and when the window loses focus. A press outside that closes a popup does only
that: it does not also click what is under it. In the flyout example below, the first click on "Refresh" while the
flyout is open closes the flyout and does not refresh.

## Popup

`ShowPopup(when, content, options)` is the general form the controls below are built on: a popup that exists while a
condition holds. It opens when the condition becomes true and is destroyed, with its state, when it becomes false.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#popup -->
```csharp
public sealed partial class Suggestions : Component
{
    [State] public partial bool IsOpen { get; set; }

    protected override Node Build()
    {
        Node button = Button("Suggest", () => IsOpen = true);
        return Column(
            button,
            ShowPopup(() => IsOpen,
                () => Column(Text("apple"), Text("apricot")).Style(FlyoutStyles.Presenter).Padding(8),
                new PopupOptions
                {
                    Anchor = button,
                    Direction = PopupDirection.Below,
                    Gap = 4,
                    Margin = FlyoutStyles.SurfaceMargin, // Room for the shadow.
                    Dismissed = () => IsOpen = false,
                }));
    }
}
```
<!-- endsnippet -->

`PopupOptions` places it: `Anchor` (the enclosing node by default) or `AnchorRect` (a point, for a context menu),
`Direction` (`Below` by default, `Above`, `Start`, `End`), `Align` (`Start`, `Center`, `End`), `Gap`, and `Margin`, room
around the content for its shadow. When the user dismisses it, the popup closes and calls `Dismissed`, where you set
the condition's state back, as above; until the condition becomes false and true again, it stays closed. With
`LightDismiss = false` it closes only when its condition stops holding. A popup has its own tree and focus, but never
takes keyboard focus from its window: while it is open, the window's keys go to it. More about popups, and the
materials behind them, is in [Windows, popups and materials](../windows.md).

## Flyout

`.Flyout(content, placement)` attaches a flyout to a node: a click on the node (or `Enter` or `Space` while it has
focus) opens the content in a popup beside it. The node becomes clickable if it was not and keeps any click it had;
a button that only opens it needs no action of its own: `Button("View").Flyout(...)`. Content closes the flyout it is
in with `PopupNode.Current?.Close()`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#flyout -->
```csharp
public sealed partial class Toolbar : Component
{
    [State] public partial bool ShowHidden { get; set; }

    protected override Node Build() =>
        Row(
            Button("View").Flyout(() =>
                CheckBox("Show hidden files", () => ShowHidden, v => ShowHidden = v), FlyoutPlacement.Bottom),
            Button("Refresh", Refresh)
        ).Gap(8);

    public int Refreshes { get; private set; }

    private void Refresh() => Refreshes++;
}
```
<!-- endsnippet -->

- **Placement.** `FlyoutPlacement.Top` (the default, as in WinUI), `Bottom`, `Start`, `End` (start and end follow the
  layout direction) open it centred on that side of the target. `TopStart`, `TopEnd`, `BottomStart` and `BottomEnd` line
  it up with the target's start or end edge, `StartTop`, `StartBottom`, `EndTop` and `EndBottom` with its top or bottom.
  It is 4 px away from the target and flips to the other side when the screen has no room.
- **One that differs.** `.Flyout(content, new FlyoutOptions { ... })` gives a flyout its own `Placement`, `Padding`,
  `MinWidth`, `MaxWidth`, `MinHeight` and `MaxHeight`, or a `Presenter` that draws all of it.
- **Content.** The function runs each time the flyout opens; the content is destroyed when it closes. The presenter is
  between 96 and 456 px wide and 40 and 758 px high, and scrolls content taller than that.
- **Focus.** Focus moves to the first focusable node of the content; `Tab` cycles inside the flyout; when it closes,
  the keyboard is back on the target.
- **From code.** `FlyoutBehaviour.Of(node)` returns the flyout attached to a node, with `IsOpen` (tracked), `Open()`
  and `Close()`.

## ComboBox

`ComboBox(...)` is a drop-down selection: WinUI's `ComboBox`. The box shows the selected item's text, or
the placeholder while nothing is selected.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#combobox -->
```csharp
public sealed partial class FruitPicker : Component
{
    [State] public partial string? Fruit { get; set; }

    protected override Node Build() =>
        ComboBox(() => Fruit, v => Fruit = v, ["Apple", "Banana", "Cherry"], placeholder: "Pick a fruit");
}
```
<!-- endsnippet -->

The form above takes strings. For your own items, `ComboBox(selected, select, items, key, text, placeholder)` takes the
selected item (`null` for none), a function that writes the chosen one, the items as `For` takes them, a key that
identifies an item and the text to show for it. The placeholder is a [slot](README.md#labels-content-and-icons): a text,
one that follows state, or any content.

`.ItemTemplate(...)` shows content of your own for each item, in the list and in the box; `.SelectionTemplate(...)` shows
something else in the box. The item's text stays its accessible name and what typing searches.
`.ItemContainer((item, row) => ...)` reaches an item's row with any modifier, as for
[other controls](README.md#one-items-container); the keyboard and typing pass over a row it disables:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#combobox-items -->
```csharp
public sealed record Plan(string Name, string Price, bool IsAvailable = true);

public sealed partial class PlanPicker : Component
{
    private static readonly Plan[] Plans = [new("Free", "0"), new("Team", "8"), new("Company", "20", IsAvailable: false)];

    [State] public partial Plan? Chosen { get; set; }

    protected override Node Build() =>
        ComboBox(() => Chosen, v => Chosen = v, () => Plans, p => p.Name, p => p.Name,
                placeholder: Slot(() => Row(Icon(Glyphs.Add), Text("Pick a plan")).Gap(8), "Pick a plan"))
            .ItemTemplate(p => Column(Text(p.Name), Text($"{p.Price} a month").Foreground(FluentColors.TextFillColorSecondary)))
            .SelectionTemplate(p => Text($"{p.Name} ({p.Price})"))
            .ItemContainer((p, row) => row.TestId("plan-" + p.Name).Enabled(p.IsAvailable));
}
```
<!-- endsnippet -->

The function also runs for a row that is never shown, to learn whether an item without one (while the list is closed, or
out of view) is enabled, so let it change nothing but the row.

The list opens over the box with the selected item on it and grows from there, as WinUI's does, at least as wide as the box; a list taller
than 504 px (about 14 items; `MaxDropDownHeight` on the node changes it) opens below and scrolls. Only the rows in view
are built, so a list of every time zone opens as fast as one of three colours, and it widens when a wider row scrolls in.
While it is open it follows its items: those that load late fill in, and focus stays on its item.

| Keys | Closed | Open |
|---|---|---|
| `Up`, `Down`, `Home`, `End` | change the selection, without wrapping | move focus |
| `Enter`, `Space`, `F4`, `Alt`+`Down` | open the list | `Enter` and `Space` select and close |
| `Escape`, `Tab` | | close (`Tab` also moves on) |
| letters | select the next item that starts with what was typed within one second | the same |

`.Validation(...)` shows a message below the box, as [for a text box](text-input.md#validation); an error also turns
the box's border red and marks it invalid for screen readers:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#combobox-validation -->
```csharp
public sealed partial class Delivery : Component
{
    [State] public partial string? Day { get; set; }

    protected override Node Build() =>
        ComboBox(() => Day, v => Day = v, ["Monday", "Friday"], placeholder: "Pick a day")
            .Validation(() => Day is null ? Validation.Error("Pick a delivery day.") : Validation.None);
}
```
<!-- endsnippet -->

### A box to type in

`EditableComboBox(...)` is WinUI's `ComboBox` with `IsEditable`: the user chooses from the list or types. Typing fills in
the rest of the first item that starts with the text. Over strings it takes any other text too:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#combobox-editable -->
```csharp
public sealed partial class FontSizePicker : Component
{
    [State] public partial string? Size { get; set; } = "14";

    protected override Node Build() =>
        EditableComboBox(() => Size, v => Size = v, ["10", "12", "14", "18", "24"]).Header("Font size");
}
```
<!-- endsnippet -->

What the box says is written on `Enter` or `Tab`, and when the box loses focus or the list closes; `Escape` takes back
what was typed. `Up`, `Down`, `F4` and the arrow open the list, below the box, and the arrows then move through it.

For your own items, `EditableComboBox(selected, select, items, key, text, customText, submitText)` calls `submitText`
with a text that no item has: keep it for `customText`, which the box says while no item is selected, or add an item and
select it. Without `submitText` only items can be chosen, and another text is taken back. `.ItemTemplate`,
`.ItemContainer`, `.Validation`, `.Header` and `.HelpText` work as for a `ComboBox`, and `Field` is the text box.

## Menus and context menus

`.MenuFlyout(entries)` attaches a menu that a click on the node opens below it. `.ContextMenu(entries)` gives a node a
menu that opens at the pointer on a secondary click. Both take the same entries:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#menus -->
```csharp
public sealed partial class Editor : Component
{
    [State] public partial bool WordWrap { get; set; }
    [State] public partial int Zoom { get; set; } = 100;
    [State] public partial int Deleted { get; set; }

    protected override Node Build() =>
        Column(
            Button("Edit").MenuFlyout(
                MenuFlyoutItem("Copy", Copy, accelerator: "Ctrl+C"),
                MenuFlyoutSeparator(),
                MenuFlyoutHeader("View"),
                ToggleMenuFlyoutItem("Word wrap", () => WordWrap, v => WordWrap = v),
                MenuFlyoutSubItem("Zoom",
                    RadioMenuFlyoutItem("100 %", () => Zoom == 100, () => Zoom = 100),
                    RadioMenuFlyoutItem("200 %", () => Zoom == 200, () => Zoom = 200))),
            Text("A line of the document").ContextMenu(
                MenuFlyoutItem("Delete line", () => Deleted++))
        ).Gap(8);

    private static void Copy() { }
}
```
<!-- endsnippet -->

- `MenuFlyoutItem(text, onClick, icon, accelerator, isEnabled)` runs an action; `ToggleMenuFlyoutItem` is bound as a `CheckBox`
  is, `RadioMenuFlyoutItem` as a `RadioButton` is; `MenuFlyoutSeparator()` draws a line; `MenuFlyoutSubItem(text, entries)` opens a submenu.
  Invoking an item closes the menu and its submenus.
- `MenuFlyoutHeader(text)` names the entries after it, up to the next header or separator ("View" above names "Word
  wrap" and "Zoom"). It is text, not an item: it cannot be clicked, takes no focus, and the keyboard and type-ahead
  pass over it. For assistive technology the entries it names are a group whose name is the header's text, which is
  not read a second time; a header with no entry after it names nothing and is not exposed.
- The accelerator is only text shown at the end of the item; it registers no shortcut. `.WithShortcut(chord)` on an entry
  shows the chord as the system writes it (`Ctrl+S`, `⌘S` on Apple systems), and in a `MenuBar` the chord also runs the
  entry from anywhere in the window while the entry is enabled. A menu flyout or a context menu only shows it: register
  the key with `.Shortcut(...)` on the node the command belongs to.
- An item's action runs in the scope of the component that built the menu, not in the menu's: what it starts outlives
  the menu it closes.
- Keyboard: the first item has focus when the menu opens (a menu of headers only has nothing to focus, and `Escape`
  closes it); `Up` and `Down` move through the enabled items, wrapping;
  `Home` and `End`; `Enter` or `Space` invokes; the arrow towards the end opens a submenu and the arrow towards the
  start or `Escape` closes it (mirrored in right-to-left layout); typed letters move to the next item that starts with
  them. Under the pointer a submenu opens after the system's menu show delay (Windows' setting; 400 ms where the system
  reports none).
- A menu taller than the screen is shrunk to it and scrolls.
- `.MenuFlyout(() => entries, new MenuFlyoutOptions { ... })` gives one menu its own `Placement`, or a `Presenter` that
  draws it and its submenus.

Give a function instead of the entries to make them each time the menu opens. A submenu, a `MenuBarItem`, `.MenuFlyout`,
`.ContextMenu` and `.NativeContextMenu` take one; for the last two it can also take the request, with the pointer's
position (`null` when the keyboard asked). A context menu whose function returns no entries does not open, and the
request goes on to the nodes around it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#menus-by-function -->
```csharp
public sealed partial class Board : Component
{
    [State] public partial string Picked { get; set; } = "";

    public List<string> Recent { get; } = ["plan.md"];

    protected override Node Build() =>
        Column(
            MenuBar(
                MenuBarItem("File",
                    MenuFlyoutItem("New", () => Picked = "new").WithShortcut(new KeyChord('n', KeyModifiers.Primary)),
                    MenuFlyoutSubItem("Recent", () => [.. Recent.Select(name => MenuFlyoutItem(name, () => Picked = name))]))),
            Stack().Width(300).Height(200).ContextMenu(e => e.Position is { X: < 150 }
                ? [MenuFlyoutItem("Edit the card", () => Picked = "card")]
                : [])
        ).ContextMenu(MenuFlyoutItem("Board settings", () => Picked = "settings"));
}
```
<!-- endsnippet -->

An entry's text and icon, and a `MenuBarItem`'s title, are [slots](README.md#labels-content-and-icons): a text can follow
state while the menu is open, and either can be any content. Give content a name: typed letters find the entry by it,
assistive technology reads it, and the system's own menus, which show text only, show it. `.ItemContainer(...)` changes
the entry's row:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#menu-content -->
```csharp
public sealed partial class Labels : Component
{
    [State] public partial string Label { get; set; } = "";
    [State] public partial bool Chinese { get; set; }

    protected override Node Build() =>
        Button("Label").MenuFlyout(
            MenuFlyoutItem(Slot(() => Chinese ? "无" : "None"), () => Label = ""),
            MenuFlyoutItem(Slot(() => Stack().Width(48).Height(12).Background(Color.Hex(0xD13438)), "Red"), () => Label = "Red")
                .ItemContainer(row => row.ToolTip("Urgent")));
}
```
<!-- endsnippet -->

`MenuBar(() => items, item => key)` follows a function too: the button of a key that stays is kept, with its focus and its
open menu. For a menu below something else in one popup, `MenuContent(entries, close)` gives the entries as a node, with
their keyboard, type-ahead and submenus; the popup around it draws the surface.

What opens a context menu:

| | Windows | macOS, iOS | Linux, Android | Web |
|---|---|---|---|---|
| Secondary button | on release | on press | on press | on press |
| `Control`-click | | yes | | where the browser runs on an Apple system |
| Menu key, `Shift`+`F10` (focus in the node) | below the node's start corner | the same | the same | the same |

A touch held still for 500 ms opens it too, where the system delivers touch input; the lift that follows clicks nothing.

`.NativeContextMenu(entries)` takes the same entries and opens on the same requests, but shows the system's own menu
where the system has one:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#native-context-menu -->
```csharp
public sealed partial class Track : Component
{
    [State] public partial int Removed { get; set; }
    [State] public partial bool Repeat { get; set; }

    protected override Node Build() =>
        Text("Track 1").NativeContextMenu(
            MenuFlyoutItem("Remove", () => Removed++, accelerator: "Ctrl+Delete"),
            MenuFlyoutSeparator(),
            ToggleMenuFlyoutItem("Repeat", () => Repeat, v => Repeat = v));
}
```
<!-- endsnippet -->

| | Windows | macOS | Linux, web, Android, iOS |
|---|---|---|---|
| The menu | A Win32 popup menu, at the pointer, or below the node's start corner for the keyboard. | An `NSMenu`, at the pointer, or below the node's start corner for the keyboard. | The drawn menu, as `.ContextMenu(...)` shows it. |
| Accelerators | Their text at the end of the item, as written; the menu handles no shortcut. | Key equivalents, shown at the end. | |
| Check and radio items | A check mark; a radio mark. | A check mark for both. | |
| Headers | A disabled item: Win32 menus have no header. | AppKit's section header. | |
| Right to left | In a right-to-left node, laid out from right to left with its top-right corner at the point. | In a right-to-left node, laid out from right to left. | |

On Windows and macOS the system's menu shows the entries' texts, separators, headers and submenus; icons are not shown; whether
an item is enabled, checked or selected is read when the menu (on Windows, each submenu) opens; and the system handles
everything else as in its own menus: the keyboard inside the menu, closing it when the user clicks elsewhere (on
Windows that click then goes on to what is under the pointer), and its animation. On Windows the menu has the
window's light or dark theme from Windows 10 version 1903 on, and the light theme before. On macOS an accelerator is read as
for the [system menu bar](../desktop-integration.md#the-system-menu-bar). An item's action runs in the scope of the component that attached the menu, as with
`.ContextMenu(...)`. For accessibility the node is described as with `.ContextMenu(...)`, and `MenuBehaviour.Of(node)`
finds the menu; opening it through accessibility or `Open()` shows the drawn menu. In tests the test platform has no
system menu, so the drawn menu opens.

`MenuBehaviour.Of(node)` returns the menu attached to a node, with `IsOpen`, `Open()`, `OpenAt(point)` and `Close()`;
`FlyoutOf(node)` and `ContextOf(node)` tell the two apart on a node that has both.
To react to a context request in your own way, use `.OnContextRequested(e => ...)` and set `e.Handled`. A long
press (`e.Source == ContextRequestSource.Hold`) that it handles ends the press, so lifting the finger clicks nothing;
`e.WhenReleased(action)` calls the action once when that finger lifts, the system cancels the touch or the window
closes, so that a tooltip shown by a long press can stay while the finger is held and go after.

## Split and drop-down buttons

`DropDownButton(label, entries)` is a button with a chevron that opens a menu. `SplitButton(label, onClick, entries)` has a
half that runs an action beside a half that opens the menu, and `ToggleSplitButton(label, isChecked, setChecked, entries)`
a half that turns on and off (all in `Fuju.Fluent`). `Alt`+`Down` or `F4` opens a split button's menu from either half.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#split-buttons -->
```csharp
public sealed partial class Clipboard : Component
{
    [State] public partial string Done { get; set; } = "";

    public List<string> Folders { get; } = ["Inbox", "Archive"];

    protected override Node Build() =>
        Row(
            SplitButton("Paste", () => Done = "Paste", MenuFlyoutItem("Paste as text", () => Done = "Paste as text")),
            DropDownButton("Move to", () => [.. Folders.Select(folder => MenuFlyoutItem(folder, () => Done = folder))])
        ).Gap(8);
}
```
<!-- endsnippet -->

The entries can be a function, as for any menu, and the two split buttons also take the content of a flyout. The label is a
[slot](README.md#labels-content-and-icons): a split button that applies a colour shows it with `Slot(() => ..., "Red")`.

## Tooltips

`.ToolTip(text)` shows a text beside the pointer after a short rest on the node, beside the node when the keyboard brought
the focus to it, and above a finger held on it. The text is a [slot](README.md#labels-content-and-icons), so it can follow
state while it shows, or be any content. `.ToolTip(text, FlyoutPlacement.End)` opens it on that side of the node instead,
for the buttons of a vertical bar. A node has one tooltip: a second `.ToolTip(...)` replaces the first, also the one an icon
button gives itself.

## CommandBarFlyout

`.CommandBarFlyout(primary, secondary, placement, showMode)` and `.CommandBarContextFlyout(primary, secondary, showMode)`
(in `Fuju.Fluent`) pair a compact row of primary icon or toggle buttons above an expandable secondary menu: WinUI's
`CommandBarFlyout`, as text editing and selection context menus use. `CommandBarFlyoutShowMode.Standard` (the default)
opens with both sections visible when secondary commands are given; `Transient` shows only the primary bar until the
user clicks the overflow `More` button or presses `Down`. Clicking a primary or secondary button closes the flyout,
while toggle buttons keep it open; `CommandBarFlyoutBehaviour.Of(node)` exposes `IsOpen`, `IsExpanded`, `Open()`,
`OpenAt(point)`, `Close()`, `Expand()` and `Collapse()`. The entries are those of a
[command bar](containers.md#commandbar), with their labels and icons, menus, content of your own and `.Visible(...)`;
`.ItemContainer(...)` reaches a primary command's button and a secondary command's row. The flyout shows a command's
shortcut and does not register it, as a context menu does. Given functions instead of lists,
`.CommandBarFlyout(() => commands, () => more)`, the flyout follows state, also while it is open.

The primary row is one `Tab` stop, with the left and right arrows inside it; `Down` goes on to the secondary commands. Those
are a menu, with a menu's keys: the arrows, `Home`, `End` and typing the start of a label. A primary command that opens a
menu leaves the flyout open. A secondary one opens a submenu, and choosing in it closes the flyout.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Popups.cs#command-bar-flyout -->
```csharp
public sealed partial class SelectionToolbar : Component
{
    [State] public partial bool Bold { get; set; }
    [State] public partial int Copies { get; set; }
    [State] public partial int Deletes { get; set; }

    protected override Node Build() =>
        Button("Actions").CommandBarFlyout(
            [
                AppBarToggleButton("Bold", () => Bold, v => Bold = v, Glyphs.Checkmark),
                AppBarButton("Copy", () => Copies++, Glyphs.Clock),
            ],
            [
                AppBarButton("Delete", () => Deletes++),
            ],
            placement: FlyoutPlacement.BottomStart,
            showMode: CommandBarFlyoutShowMode.Transient);
}
```
<!-- endsnippet -->

## Dialogs

`Dialog.Show(new ContentDialog { ... })` shows a modal dialog in the window whose code is running (a click handler's)
and completes when it closes. Await it for the button that closed it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#dialog -->
```csharp
public sealed partial class FileRow : Component
{
    [State] public partial bool Deleted { get; set; }

    protected override Node Build() =>
        Button("Delete", async () =>
        {
            ContentDialogResult result = await Dialog.Show(new ContentDialog
            {
                Title = "Delete the file?",
                Content = () => Text("You cannot undo this."),
                PrimaryButtonText = "Delete",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
            });
            if (result == ContentDialogResult.Primary)
                Deleted = true;
        });
}
```
<!-- endsnippet -->

- A `ContentDialog` has a title, content (created each time it is shown), up to three buttons (primary, secondary and
  close; a button with no text is not shown), a default button and tracked `IsPrimaryButtonEnabled` and
  `IsSecondaryButtonEnabled`. `Dialog.Show(title, text, primary, secondary, close, defaultButton)` is the short form
  (its `close` button says "Close" when left out, is not shown when `null`, and can be any content with `Slot`);
  `Dialog.Show(node, dialog)` shows it in the window a node is in, for code that is not running in a window.
- As WinUI's, the dialog is as wide as its content needs, from 320 to 548 px: text wraps at the greatest width, and
  the buttons, in equal columns, widen it enough for the longest.
- The dialog is drawn inside its window, as WinUI's is, over a smoke layer that covers the whole window. Nothing under
  it takes input; `Tab` stays inside it and the window's shortcuts outside it are inactive. Focus goes to the first
  focusable node of the content, else the default button, and comes back where it was when the dialog closes.
- `Enter` presses the default button if it is enabled. `Escape` presses the close button (without one it just closes);
  that and closing the window complete it with `ContentDialogResult.None`. A window shows one dialog at a time; showing
  a second throws.
- The title and the buttons take [a text, a tracked text or any content](README.md#labels-content-and-icons), through
  `TitleContent`, `PrimaryButtonTextContent`, `SecondaryButtonTextContent` and `CloseButtonTextContent` (`Title` and
  the rest set the same with a string): `TitleContent = Slot(() => Name)`. `PrimaryButtonStyle`, `SecondaryButtonStyle` and
  `CloseButtonStyle` restyle a button (the default button keeps the accent style, as in WinUI), and `MinWidth`,
  `MaxWidth`, `MinHeight` and `MaxHeight` replace WinUI's 320, 548, 184 and 756.

A button closes the dialog unless its handler (`PrimaryButtonClick`, `SecondaryButtonClick`, `CloseButtonClick`) sets
`Cancel`. A handler that finishes later takes a deferral, and presses are ignored until it is completed:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#dialog-wait -->
```csharp
public sealed partial class SignIn : Component
{
    [State] public partial string Password { get; set; } = "";

    [State] public partial string Error { get; set; } = "";

    protected override Node Build() =>
        Button("Sign in", () => Dialog.Show(new ContentDialog
        {
            Title = "Sign in",
            Content = () => Column(PasswordBox(() => Password, v => Password = v), Text(() => Error)),
            PrimaryButtonText = "Sign in",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            PrimaryButtonClick = async e =>
            {
                using ContentDialogDeferral deferral = e.GetDeferral();
                e.Cancel = true; // Stays open unless the check succeeds.
                if (await Check(Password))
                    e.Cancel = false;
                else
                    Error = "Wrong password.";
            },
        }));

    private static async Task<bool> Check(string password)
    {
        await Task.Yield();
        return password == "secret";
    }
}
```
<!-- endsnippet -->

Code closes a dialog through the operation `Show` returned, `Close(result)` (WinUI's `Hide()`):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#dialog-close -->
```csharp
ContentDialogOperation waiting = Dialog.Show(new ContentDialog { Title = "Connecting…" });
Connect(() =>
{
    waiting.Close();
    Connected = true;
});
```
<!-- endsnippet -->

`Closing` is asked before the dialog closes, by a button, `Escape` or `Close`, and keeps it open with `Cancel`; a closing
window does not ask.

**The result is a struct, not an enum.** `ContentDialogResult` has three values, `None`, `Primary` and `Secondary`, and
is compared with `==`. Because they are properties, not constants, `case ContentDialogResult.Primary:` does not
compile; in a `switch`, use guards:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#dialog-switch -->
```csharp
ContentDialogResult result = await Dialog.Show("Save changes?", "Your changes are lost if you don't save them.",
    primary: "Save", secondary: "Don't save", close: "Cancel", defaultButton: ContentDialogButton.Primary);
Outcome = result switch
{
    _ when result == ContentDialogResult.Primary => "saved",
    _ when result == ContentDialogResult.Secondary => "discarded",
    _ => "cancelled",
};
```
<!-- endsnippet -->

The reason is size: completing a task of an enum makes the enum reflectable under Native AOT, which keeps `Enum`'s
formatting and its reflection metadata. For a similar reason `Dialog.Show` returns Fuju's
own awaitable, `ContentDialogOperation`, rather than a `Task`: a task brings the thread pool, so a dialog shown from a
synchronous handler (and not awaited) carries none of it. It can be awaited once, and the code after the `await` runs on the UI thread after the event that closed
the dialog. `IsCompleted` and `Result` can also be read without awaiting. The `async` handler you await it in still brings
the base library's task machinery, as any async handler does.

## Toasts

`Toast.Show(message)` shows a short message over the window that goes away by itself. It is not modal (presses beside
it reach the window) and it never takes focus.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#toast -->
```csharp
public sealed class SaveButton : Component
{
    protected override Node Build() =>
        Button("Save", () => Toast.Show("Saved", InfoBarSeverity.Success));
}
```
<!-- endsnippet -->

The other parameters are the severity (which picks the icon and its colour), the duration in milliseconds and
`closable`, which adds a close button. `Toast.Show(node, message, ...)` shows it in the window a node is in. WinUI has
no toast control, so the values follow Fluent 2's written guidance for Toast and, where it says nothing, Fluent UI
React v9's implementation (`Toaster`, at commit `bf336f64`); where they differ, the guidance wins:

| Value | Fuju | Source |
|---|---|---|
| Place | the window's bottom end corner (or `Toast.Position`), 20 px from the side edge and 16 px from the bottom or top; the newest at the edge | Fluent UI, `getPositionStyles.ts` (the guidance says "usually top-right or bottom-right") |
| Shown at once | 4 (`Toast.MaxShown`, or `Toast.Limit`); the rest wait in order | guidance: "Don't show more than four toasts in a toaster" |
| Duration | 7 s (`Toast.DefaultDurationMilliseconds`), counted after the entrance, paused while the pointer is over the toast | guidance: "time out after seven seconds"; Fluent UI's code defaults to 3 s |
| Gap between toasts | 16 px | guidance and Fluent UI |
| Motion | the space opens over 200 ms, then a 400 ms fade in; the exit fades over 400 ms, then the space closes over 200 ms | Fluent UI, `CollapseDelayed` |

The full list of sources, and the colours mapped from Fluent UI's web tokens to WinUI's, are in
`src/Fuju.Fluent/Theming/FluentTokens.md`, section "Toast". Screen readers announce a toast as a status: politely for
information, assertively for the other severities.

`Show` returns a `ToastHandle`, which dismisses the toast (or takes it out of the queue) and changes its severity:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#toast-handle -->
```csharp
ToastHandle toast = Toast.Show("Uploading report.pdf", durationMilliseconds: 60_000, closable: true);
// Later, when the upload has failed:
toast.Severity = InfoBarSeverity.Error;
// Or once there is nothing to say any more:
toast.Dismiss();
```
<!-- endsnippet -->

`Toast.Position` (a corner or the middle of the top or bottom edge) and `Toast.Limit` apply to every window. One toast
goes elsewhere with `Toast.Show("Copied", ToastPosition.Top)`; the toasts of each place stack there. A toast
reads in the language and direction of the node or handler it was shown from.

The message, the `body` under it and the `footer` of actions are each
[a text, a tracked text or any content](README.md#labels-content-and-icons), so a toast that reports progress follows
`Slot(() => ...)`, and buttons go in the footer:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#toast-footer -->
```csharp
ToastHandle? removed = null;
removed = Toast.Show("File deleted", body: "report.pdf", footer: Slot(() => Button("Undo", () => removed!.Dismiss())));
```
<!-- endsnippet -->

## Info bars

`InfoBar(severity, title, message, isOpen, closed, action)` is WinUI's `InfoBar`: an inline message in the layout, in
the severity's colours, with an optional action button and a close button.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#infobar -->
```csharp
public sealed partial class Status : Component
{
    [State] public partial bool Offline { get; set; }

    protected override Node Build() =>
        Column(
            InfoBar(InfoBarSeverity.Warning, "Offline", "Changes are kept on this computer until you reconnect.",
                isOpen: () => Offline, closed: () => Offline = false),
            Text("The document"));
}
```
<!-- endsnippet -->

The title and message are each [a text, a tracked text or any content](README.md#labels-content-and-icons): a message
that changes is `Slot(() => Error)`. A severity that changes is given as a condition and two severities,
`InfoBar(() => Failed, InfoBarSeverity.Error, InfoBarSeverity.Success, ...)`. `icon` replaces the severity's badge and
`isIconVisible: false` leaves it out.

It is shown while `isOpen` holds (always, without it). The close button is there only if you pass `closed`, and it only
calls it: your state closes the bar. The title and message sit in a row when they fit on one line each, and are stacked
otherwise, as WinUI's `InfoBarPanel` decides. It shows and hides at once, as in WinUI.

## Teaching tips

`TeachingTip(title, subtitle, target, ...)`, or `.TeachingTip(...)` on the target, is WinUI's `TeachingTip`: a callout
that points at a node, or sits at the bottom of the window without one. `Open` and `Close` show and hide it, or an
`isOpen` lambda does. The texts and button labels are
[texts, tracked texts or any content](README.md#labels-content-and-icons). On the node, `Content` puts anything between the text and the buttons, `IsActionButtonEnabled`
disables the action button, and `ActionButtonStyle` and `CloseButtonStyle` restyle the two:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsOverlays/Messages.cs#teaching-tip -->
```csharp
public sealed partial class ShareButton : Component
{
    [State] public partial bool Accepted { get; set; }

    protected override Node Build()
    {
        StackLayout share = Button("Share");
        share.TeachingTip("Share a link", "Anyone with the link can read the page.", actionButtonContent: "Copy link");
        TeachingTipNode tip = TeachingTipNode.Of(share)!;
        tip.Content = Slot(() => CheckBox("I understand", () => Accepted, v => Accepted = v));
        tip.IsActionButtonEnabled = () => Accepted;
        return share.Clickable(tip.Open);
    }
}
```
<!-- endsnippet -->

A design moves tips its own way by overriding `FluentPopupPresenter.AnimateTeachingTip`.

## Testing them

`Fuju.Testing` finds and clicks nodes in a window's popups and overlays as in the window itself: `ui.FindByText("Copy")`
finds a menu item once the menu is open. `ui.Window.Popups` lists the open popups as `TestPopup`s, with their
`ScreenBounds`, so a test can check that a popup opened, closed, or extends past the window. A dialog's or toast's exit
is animated: advance time (`ui.AdvanceTime`) before asserting that it is gone.

Next: [tables and trees](data.md), [windows, popups and materials](../windows.md).
