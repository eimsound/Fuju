# Basic controls

This page shows each of Fuju's basic controls in a few lines: buttons, toggles, checkboxes, radio buttons, the
slider, progress indicators, separators and tooltips. Read [State and structure](../state.md) first: controls that
hold a value bind to your state two ways, as `CheckBox("Done", () => Done, v => Done = v)`: the first lambda
reads the value and is tracked, the second writes the value the user chose.

Every control looks like its WinUI 3 counterpart (Fluent Design 2) on every system, in light, dark and high
contrast, and works with the keyboard and screen readers.

Each is built from ordinary nodes, so the usual
modifiers apply: `.Enabled(false)` disables a control, `.Width(...)` sizes it, `.TestId(...)` names it for tests.
Images and icons are on [Images and icons](../images-and-icons.md); text boxes on [Text input](text-input.md). The
gallery application in [`samples/Gallery`](../../../samples/Gallery) shows every control in every state, with its
code.

## Buttons

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#buttons -->
```csharp
Button("Cancel", () => Clicks--),
AccentButton("Save", () => Clicks++),
SubtleButton("More", () => Clicks++),
HyperlinkButton("Privacy statement", () => Clicks++),
```
<!-- endsnippet -->

- `Button(label, onClick)` is the standard push button. `AccentButton` is filled with the accent colour, for the
  one primary action of a view. `SubtleButton` is transparent until the pointer is over it.
- `HyperlinkButton(label, onClick)` looks like a link: accent-coloured text, not underlined (as in WinUI 3), with
  the pointing-hand cursor. It does not open web addresses itself: the handler does what the link means.
- A click runs `onClick` when the button is released with the pointer over it. With keyboard focus, `Space` (on
  release) and `Enter` (on press) click it too.
- `Button`, `AccentButton` and `SubtleButton` also take an async handler (`AccentButton("Save", async ct => ...)`)
  or a `Command` (see [Asynchronous work](../async.md)), or no action at all for a button that only opens a flyout or a
  menu attached to it: `Button("View").Flyout(...)`.

What a button, check box or switch shows is its [label, content or icon](README.md#labels-content-and-icons): a
string, or through `Slot` a text that follows state or any content. This goes for every button on this page,
`ToggleButton`, `CheckBox`, and a `ToggleSwitch`'s header and state labels.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#button-content -->
```csharp
Button(Slot(() => Row(Icon(Glyphs.Search), Text("Find")).Gap(8)), () => Clicks++),
CheckBox(Slot(() => $"Selected {Clicks}"), () => MatchCase, v => MatchCase = v), // a text that follows state
```
<!-- endsnippet -->

A control shown with content other than text is named by the name given with it (`Slot(content, "Find")`), else by
the text inside it.

### Buttons with an icon

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#icon-buttons -->
```csharp
SubtleIconButton(Glyphs.Search, "Find", () => Clicks++),
ToggleIconButton(Glyphs.Checkmark, "Match case", () => MatchCase, v => MatchCase = v),
SubtleIconButton(Glyphs.More, "More options").MenuFlyout(MenuFlyoutItem("Settings", () => Clicks++)),
```
<!-- endsnippet -->

- `IconButton(icon, name, onClick)` and `SubtleIconButton` show a 16 px [icon](README.md#labels-content-and-icons) and no label, in a 32 px square. The name
  says what the button does: assistive technologies read it and the tooltip shows it, so it cannot be left out.
- `ToggleIconButton(icon, name, isChecked, setChecked)` is a `ToggleButton` with an icon: a find bar's "Match case".
- Without an action, an icon button opens what is attached to it: `SubtleIconButton(Glyphs.More, "More options").MenuFlyout(...)`.

## RepeatButton

A button that clicks repeatedly while it is held: at once, again after 500 ms, then every 33 ms (WinUI's
values), while the pointer stays over it or `Space` is held. `Enter` clicks once.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#repeat -->
```csharp
RepeatButton("+", () => Volume++),
```
<!-- endsnippet -->

## ToggleButton

A button that stays pressed. Unchecked it looks like `Button`; checked, like `AccentButton`. A click, `Space` or
`Enter` toggles it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#toggle-button -->
```csharp
ToggleButton("Bold", () => Bold, v => Bold = v),
```
<!-- endsnippet -->

A form taking `Func<bool?>` and `Action<bool?>` has a third state, indeterminate, that looks unchecked.

## CheckBox

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#checkbox -->
```csharp
CheckBox("Done", () => Done, v => Done = v),
CheckBox("Select all", () => SelectAll, v => SelectAll = v), // bool?: three states
```
<!-- endsnippet -->

- `CheckBox(label, () => Value, v => Value = v)` with a `bool` has two states. With a `bool?` it has three: a click
  goes from unchecked to checked to indeterminate (`null`, a dash) and back to unchecked, as WinUI's three-state
  checkbox does. Set `null` from code to show "some of these are checked".
- The label is optional: `CheckBox(() => Done, v => Done = v)`.
- The whole row is the control: a click anywhere on it toggles the box. `Space` toggles it; `Enter` does not. The
  keypad's `+` and `-` check and uncheck a two-state box.

## RadioButton

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#radio -->
```csharp
public sealed partial class Crusts : Component
{
    [State] public partial Crust Choice { get; set; }
    [State] public partial int Speed { get; set; }

    protected override Node Build() =>
        Column(
            // Radio buttons bound to one value form a group.
            RadioButton("Thin", () => Choice == Crust.Thin, () => Choice = Crust.Thin),
            RadioButton("Thick", () => Choice == Crust.Thick, () => Choice = Crust.Thick),
            // A group by index: one Tab stop, the arrows select.
            RadioButtons(() => Speed, v => Speed = v, "Slow", "Normal", "Fast")
        );
}
```
<!-- endsnippet -->

- `RadioButton(label, isSelected, select)` is one button. It is selected while `isSelected` returns true, and a
  click or `Space` calls `select`; `Enter` does not. Buttons that read and write the same value form a group,
  because selecting one changes what the others read. The arrow keys move focus between sibling radio buttons
  without selecting, and each button is a `Tab` stop.
- `RadioButtons(() => Index, v => Index = v, "A", "B", "C")` is WinUI's `RadioButtons` control: a column of
  buttons selecting an index (-1 for none), one `Tab` stop for the whole group, and the up and down arrows move
  and select as they go (with `Control` held they only move). Prefer it for a choice of a few labelled options.
  A fourth argument says which buttons can be chosen; the others are greyed and skipped.
- A `RadioGroup` gives buttons placed anywhere (a row, a grid, between other content) the same behaviour: create
  one, make each button with `group.RadioButton(label, isSelected, select, isEnabled)`, and the group is one `Tab`
  stop whose arrows (all four, mirrored in right-to-left layout) move and select in the order the buttons have in the tree.
  Buttons may come and go, in a `For` or a `Show`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#radio-group -->
```csharp
public sealed partial class Sizes : Component
{
    [State] public partial int Picked { get; set; }
    [State] public partial bool Premium { get; set; }

    protected override Node Build()
    {
        // One group laid out in a row: one Tab stop, the arrows select, a disabled button is skipped.
        var size = new RadioGroup();
        return Column(
            Row(
                size.RadioButton("Small", () => Picked == 0, () => Picked = 0),
                size.RadioButton("Medium", () => Picked == 1, () => Picked = 1),
                size.RadioButton("Large", () => Picked == 2, () => Picked = 2, isEnabled: () => Premium)).Gap(16),
            // The same for a column of labels: which index can be chosen.
            RadioButtons(() => Picked, v => Picked = v, ["Small", "Medium", "Large"], i => i < 2 || Premium));
    }
}
```
<!-- endsnippet -->

A label may follow state or be any content (`RadioButton(Slot(() => Words.Small), ...)`, see
[labels, content and icons](README.md#labels-content-and-icons)). For choices from a list, give the key and the label:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#radio-keyed -->
```csharp
public sealed partial class Printers : Component
{
    [State] public partial string? Chosen { get; set; }

    public StateList<Printer> Found { get; } = [new("hall", "Hall", Online: true), new("attic", "Attic", Online: false)];

    protected override Node Build() =>
        RadioButtons(() => Found, p => p.Id, p => p.Name, () => Chosen, id => Chosen = id, isEnabled: p => p.Online);
}

public sealed record Printer(string Id, string Name, bool Online);
```
<!-- endsnippet -->

`RadioButtonsOptions` gives a group its title, which names it for screen readers, and up to `MaxColumns` columns. The
buttons fill the first column, then the next, with fewer columns where the width has no room. Up and down go through them
in that order, left and right to the button beside:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#radio-columns -->
```csharp
RadioButtons(() => Size, v => Size = v, ["XS", "S", "M", "L", "XL"],
    new RadioButtonsOptions { Header = "Size", MaxColumns = 3 })
```
<!-- endsnippet -->

## ToggleSwitch

An on and off switch, for a setting that takes effect at once. It shows a header above and "On" or "Off" after
the track (pass other labels as the last two arguments). Content given without a name is seen, while assistive
technologies still read the state as "On" or "Off".

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#switch -->
```csharp
ToggleSwitch("Wi-Fi", () => Wifi, v => Wifi = v)
```
<!-- endsnippet -->

A click on the switch or its label, or `Space`, toggles it; the knob can also be dragged. `Enter` and the arrows do
nothing, as in WinUI. In a right-to-left layout it is mirrored. The header is optional:
`ToggleSwitch(() => On, v => On = v)`.

## Slider

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#slider -->
```csharp
Slider(() => Volume, v => Volume = v, minimum: 0, maximum: 100, step: 5).Width(200),
```
<!-- endsnippet -->

- `Slider(() => Value, v => Value = v, minimum, maximum, step)` works on a `double`. Dragging the thumb, or pressing
  the track, follows the pointer and lands on a multiple of `step` when released.
- The left and right arrows (mirrored in a right-to-left layout) and the up and down arrows move it by
  `smallChange`, which is `step` unless you give it (1 for a continuous slider, `step: 0`), so the keyboard lands
  on the same steps as the pointer; `Home` and `End` go to the ends.
- Other parameters: `orientation` (a vertical slider needs a height), `tickFrequency` and `ticks` for tick
  marks, `reversed`, and `largeChange`, which is only reported to screen readers.
- While the thumb is dragged its value shows over it; `ValueText` writes it, for the tooltip and for screen readers,
  and `IsThumbToolTipEnabled = false` turns the tooltip off.
- A range, a step or ticks that change while the slider is shown are read from functions: `Limits`, `Steps`, `Ticks`.
  On a node of your own, `.Adjustable` takes its bounds and steps as functions too.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#slider-range -->
```csharp
Slider(() => Position, v => Position = v)
    .Limits(static () => 0, () => Length) // Each track has its own length.
    .ValueText(seconds => TimeSpan.FromSeconds(seconds).ToString(@"m\:ss", CultureInfo.InvariantCulture))
    .Width(240)
```
<!-- endsnippet -->

### Steps and values

An arrow key, a number box's spin button and a screen reader's increment ask for one more or one less. The control works
out a value from the one it shows, limits it to the range, and sets it if it is different. Where others change the value
too, that loses steps: two people who both see 0 and press the arrow once both set 1. `.OnStep(...)` receives the step
itself instead:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#steps -->
```csharp
/// <summary>A count that others change as well, so it adds a step to what it holds by then.</summary>
public sealed partial class Tally : Observable
{
    [State] public partial double Count { get; set; }
    public int Edits { get; private set; }

    public void Add(double amount) => Count = Math.Clamp(Count + amount, 0, 10);
    public void EndEdit() => Edits++;
}

public sealed class TallySlider(Tally tally) : Component
{
    protected override Node Build() =>
        Slider(() => tally.Count, v => tally.Count = v, minimum: 0, maximum: 10)
            .OnStep(tally.Add) // an arrow key: 1 or -1, and nothing is set
            .OnDrag(e =>       // the values of one drag are one edit
            {
                if (e.Phase is DragPhase.Ended or DragPhase.Cancelled)
                    tally.EndEdit();
            });
}
```
<!-- endsnippet -->

- `.OnStep(amount => ...)` works on a slider, a number box (its arrow and page keys, spin buttons and wheel) and anything
  `.Adjustable`. The control sets nothing for a step it hands over, and hands over every one, at the end of the range
  too. The amount is negative for less, whichever way the control runs: in a right-to-left layout, that is a slider's
  right arrow.
- The setter still receives what names a value: a drag, `Home` and `End`, a typed number (and a step from one not yet
  committed), a value a screen reader sets.
- `.OnDrag(e => ...)` on a slider reports where a drag starts and ends around the values it sets, to take them as one
  change. A drag that started ends once, with `DragPhase.Ended` or `DragPhase.Cancelled`; a cancelled one keeps the last
  value it set.

## Number box

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#number-box -->
```csharp
NumberBoxNode count = NumberBox(() => Count, v => Count = v, minimum: 0)
    .Limits(static () => 0, () => Stock);       // follows the stock
count.Field.Header("Quantity");

// No value is NaN: an emptied box writes it. A format and a parse of your own write and read the text.
NumberBoxNode price = NumberBox(() => Price, v => Price = v, placeholder: "Any price")
    .Formatter(
        v => $"{v.ToString("N2", UiLocale.Current.Numbers)} €",
        text => double.TryParse(text.TrimEnd('€', ' '), NumberStyles.Number, UiLocale.Current.Numbers, out double v) ? v : null);
```
<!-- endsnippet -->

The number is written and read as the user's region writes it: its decimal and group separators and its digits.
`numberFormat` is a .NET numeric format, replaced while shown by `Format`; `Formatter` replaces both directions, and
its parse returns `null` for a text it does not take. `Limits` and `Changes` follow state. An empty box has no value,
which is `double.NaN`. `.OnStep` takes over its arrow keys, spin buttons and wheel, as a slider's.

## Calendar, date and time pickers

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#calendar -->
```csharp
CalendarDatePicker(() => Arrival, v => Arrival = v, placeholder: "Arrival")
    .SelectableDates(d => !Full.Contains(d))                    // the others are disabled
    .DayContent(d => Holidays.Contains(d) ? "★" : null)         // below the day's number
    .StartsWeekAsRegion(),                                      // Sunday unless asked
CalendarDatePicker(() => Departure, v => Departure = v, placeholder: "Departure")
    .DateRange(() => Arrival, static () => null),               // never before the arrival
// Several dates: a test that says which are selected, and what a click does.
CalendarView(Holidays.Contains, d => { if (!Holidays.Remove(d)) Holidays.Add(d); }),
```
<!-- endsnippet -->

- A date that `SelectableDates` refuses is disabled to the pointer, the keyboard (the arrows pass over it) and screen
  readers. What it reads is tracked, so data that arrives later shows.
- `DayContent` puts a text or any content below a day's number; a text, or the name given with the content, is the
  day's accessible description. The content is for show: the cell is what is clicked.
- Weeks start on Sunday, as in WinUI; `StartsWeekOn` and `StartsWeekAsRegion` say otherwise.
- `CalendarView` has the same members. Its `isSelected` and `toggle` form selects several dates.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#date-time-pickers -->
```csharp
DatePicker(() => Arrival, v => Arrival = v),                    // unset shows "month day year"
DatePicker(() => Arrival, v => Arrival = v).VisibleColumns(day: false).ColumnFormats(month: "MM", year: "yy"),
TimePicker(() => Alarm, v => Alarm = v, minuteIncrement: 5)
```
<!-- endsnippet -->

A date or time that may be unset is a `DateOnly?` or `TimeOnly?`. The flyout then starts at today or the current time,
and accepting writes what its columns show. `VisibleColumns` and `ColumnFormats` choose what a date picker shows, and
`MinYear`, `MaxYear`, `MinuteIncrement` and `Use24HourClock` can be set while it is shown.

### Their flyouts on another node

A button of your own, a table's cell or a chip opens the same flyouts with `.DatePickerFlyout`, `.TimePickerFlyout` and
`.CalendarFlyout`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#picker-flyouts -->
```csharp
Button("Snooze until", static () => { }).DatePickerFlyout(() => Until, d => Until = d, new DatePickerFlyoutOptions { IsYearVisible = false }),
Button("Add an alarm", static () => { }).TimePickerFlyout(static () => null, Alarms.Add),
Button("Due", static () => { }).CalendarFlyout(() => CalendarView(() => Until, d => Until = d).StartsWeekAsRegion())
```
<!-- endsnippet -->

The date or time is read as the flyout opens and written when the user accepts. A calendar closes on the date chosen,
unless it selects several. The flyout opens below the node, centred on it, or where `Placement` says.
`PickerFlyoutBehaviour.Of(node)` opens and closes it from code.

### Validation

`NumberBox`, `CalendarDatePicker`, `DatePicker` and `TimePicker` take `.Validation(...)` as a text box does
([Validation](text-input.md#validation)): the message shows below the control, an error turns its border red and marks
it invalid for screen readers, and the message describes it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#picker-validation -->
```csharp
NumberBox(() => Guests, v => Guests = v, minimum: 1)
    .Validation(() => Guests > 8 ? Validation.Error("A table seats eight at most.") : Validation.None),
CalendarDatePicker(() => Day, v => Day = v)
    .Validation(() => Day is null ? Validation.Error("Choose a day.") : Validation.None)
```
<!-- endsnippet -->

`.Header(...)` puts a title above a combo box, a `CalendarDatePicker`, a `DatePicker` or a `TimePicker`, and
`.HelpText(...)` a description below it, as they do for a text box. The title names the control for screen readers.

### Any control with a title and a message

`Field` puts the same around a control that has none of these itself: a check box, radio buttons, a slider, a switch, a
color picker. The message and the description describe the control for screen readers and an error marks it invalid; the
title names it, unless it has a label of its own.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#field -->
```csharp
Field(CheckBox("I accept the terms", () => Accepts, v => Accepts = v))
    .Validation(() => Accepts ? Validation.None : Validation.Error("Accept the terms to go on.")),
Field(Slider(() => Volume, v => Volume = v))
    .Header("Volume")
    .HelpText("Of the alarm, not of the music.")
    .Validation(() => Volume > 80 ? Validation.Warning("Loud for a night stand.") : Validation.None)
```
<!-- endsnippet -->

### A picker's columns

The column a picker scrolls in its flyout is a control of its own, for a choice the pickers do not have: a duration, a
size. It builds only the rows in view. The arrows and `Page Up`, `Page Down`, `Home` and `End` move the selection, and
left and right go between the columns of `PickerColumns`. `PickerActions` is the flyout's accept and dismiss bar.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#picker-column -->
```csharp
PickerColumns(
    PickerColumn(static () => 60, static i => $"{i} min", () => Minutes, i => Minutes = i),
    PickerColumn(static () => 60, static i => $"{i} s", () => Seconds, i => Seconds = i));
```
<!-- endsnippet -->

## Colour picker

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#color-picker -->
```csharp
ColorPickerNode picker = ColorPicker(() => Fill, v => Fill = v)
    .PreviousColor(static () => Color.Black)
    .ValueRange(0.2, 1)                                       // no darker colours
    .OnDrag(e => { if (e.Phase == DragPhase.Ended) Edits++; }); // one drag, one step of undo
picker.SpectrumComponents = ColorSpectrumComponents.HueSaturation;
picker.Orientation = Orientation.Horizontal;
picker.IsMoreButtonVisible = true;
```
<!-- endsnippet -->

The spectrum shows two numbers of the colour and the slider below it the third: saturation and value with a hue slider
by default. `SpectrumComponents` (`components:` on `ColorSpectrum`) chooses the two;
`ColorSpectrumComponents.HueSaturation`, hue and saturation with a value slider, is WinUI's default. `HueRange`, `SaturationRange` and `ValueRange` limit what the pointer and keyboard choose. The hex field,
the channel inputs and the alpha parts can be shown or hidden while the picker is shown
(`IsHexInputVisible`, `IsChannelInputsVisible`, `IsAlphaEnabled`).

The spectrum, a slider of one number and the hex field are also controls of their own, over an `HsvColor`, which keeps
its hue while the colour is grey or black:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pickers.cs#color-parts -->
```csharp
ColorSpectrum(() => Tint, c => Tint = c, shape: ColorSpectrumShape.Ring).Width(200),
ColorSlider(ColorChannel.Value, () => Tint, c => Tint = c),
ColorHexBox(() => Tint.ToColor(), c => Tint = HsvColor.FromColor(c, Tint), isAlphaEnabled: false)
```
<!-- endsnippet -->

## ProgressBar and ProgressRing

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#progress -->
```csharp
ProgressBar(() => Done, showError: () => Failed).Width(200), // determinate
ProgressBar(),                                                // indeterminate
ProgressRing(() => Done),
ProgressRing(),
```
<!-- endsnippet -->

- `ProgressBar(() => Value, minimum, maximum)` shows a value, 0 to 100 by default; changes slide the bar's end.
  It fills the width it is given. `showPaused` and `showError` (tracked lambdas returning `bool`) recolour it in
  the caution or critical colour; error wins.
- `ProgressBar()` without a value is indeterminate: two bars sweeping across in a 2 s loop.
- `ProgressRing(() => Value)` is a ring filled clockwise from twelve o'clock; `ProgressRing()` spins. It is 32 px;
  set another size with `.Width` and `.Height` (at least 16).
- `.Indeterminate(() => ...)` and `.Range(minimum, maximum)` change, while it is shown, whether the value is known and
  what it runs between. `.Colors(indicator, track)` colours one bar or ring, and `.Thickness` makes a bar thicker
  than 3 px.
- `InfoBadge(() => count)` is WinUI's badge for a number; it also comes as a dot or an icon. Its `Severity` can be
  set, a fixed number's `Value` too, and above `MaximumValue` (99) it reads `99+`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#progress-options -->
```csharp
ProgressBar(() => Done).Indeterminate(() => Total == 0).Range(() => 0, () => Total).Thickness(6),
ProgressRing().Colors(FluentColors.TextOnAccentFillColorPrimary).Width(16).Height(16),
InfoBadge(() => Unread, InfoBadgeSeverity.Critical),
```
<!-- endsnippet -->
- With the system's reduce-motion setting on, a change of value jumps instead of sliding (see
  [Animation](../animation.md)).

## Separator

A 1 px line in the theme's divider colour, filling the width it is given (or, vertical, the height). It takes no
focus and no input.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#separator -->
```csharp
Separator(),
Row(Text("Left"), Separator(Orientation.Vertical), Text("Right")).Height(20),
```
<!-- endsnippet -->

## Animated glyphs

The check mark of a check box and the chevron of an expander are nodes of their own, for a row or a header you build
yourself: WinUI's `AnimatedAcceptVisualSource` and `AnimatedChevronUpDownSmallVisualSource`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#glyphs -->
```csharp
CheckGlyph(() => Done >= 100),        // a check mark that draws itself
ExpanderChevron(() => Open),          // a chevron that turns over
```
<!-- endsnippet -->

- `CheckGlyph(state, size)` follows a `bool?`: a check mark for `true`, a dash for `null`, nothing for `false`.
- `ExpanderChevron(isExpanded, header, size)` points down while closed and up while open. Given the control that opens
  it as `header`, it is also nudged while that is pressed.
- Both take the foreground they are placed in and change at once with reduced motion. They are no elements to
  assistive technologies: say what is checked or expanded on the control around them (`.Checkable`, for one).

## ToolTip

`.ToolTip(text)` on any node shows a tooltip when the pointer rests on it, when it gets keyboard focus, or while a finger presses and holds it (unless the hold opens a context menu).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Controls.cs#tooltip -->
```csharp
Button("Share", () => { }).ToolTip("Copy a link to this page")
```
<!-- endsnippet -->

- It opens after twice the system's hover time (2 × 400 ms when the system reports none), sooner when another
  tooltip of the window closed within 200 ms. One tooltip shows at a time.
- It closes when the pointer leaves the node and the tooltip, when the node is pressed (and stays closed until the
  pointer leaves), and when focus leaves.
- The pointer need not move: when a layout or a scroll moves content under a still pointer, what is under it now is
  hovered, so a node scrolled away from the pointer closes its tooltip and the one scrolled under it starts its own.
- It is a popup of its own, which may extend past the window where popups are system windows (macOS, Windows,
  Linux), on the system's tooltip material.
- `.ToolTip(() => node)` shows content of your own, built each time it opens.
- Screen readers read the tooltip's text as the node's help text, unless it is the node's name.

In a test, hover and move time on: `ui.Hover(node)`, `ui.AdvanceTime(...)`, then
`ToolTipBehaviour.Of(node).IsOpen`.

## Building your own

Each control above is ordinary nodes with a behaviour modifier, and the behaviours are public, so a control of
your own gets the same mouse, keyboard, focus and accessibility handling:

| Modifier | Behaviour |
|---|---|
| `.Clickable(onClick)` | a button: click, `Space` and `Enter`, focus, the pressed state |
| `.Checkable(() => On, v => On = v)` | a checkbox or toggle, two or three states (`bool?`) |
| `.Selectable(isSelected, select)` | one item of a group that a click selects, as a radio button or a tab |
| `.Adjustable(() => V, v => V = v, minimum, maximum, ...)` | a value in a range the arrow keys adjust, as a slider |
| `.OnStep(amount => ...)` | takes the [steps](#steps-and-values) of a control that adjusts a number from its setter; a control with stepping of its own hands each over with `node.InvokeStep(amount)` |
| `.Repeating(onClick)` | clicks repeatedly while held |
| `.NestedScroll(connection)` | [shares a touch or pen pan and its fling](containers.md#nested-touch-scrolling) with scrolling containers at or below this node |
| `.Draggable(e => ..., threshold)` | reports a pointer drag, with its phase and distance; with `axis:`, only a drag along that axis, leaving a finger moving across it to the scroll view around (a flip view, a list item's swipe, a slider), with `direction:` too, only that way along it (a pull to refresh: `DragDirection.Forward`, a pull down), and with `pointers:`, only from those kinds of pointer (`DragPointers.HeldTouch`: a finger only once held still, as tabs are lifted); each step has its `Timestamp` and the pointer's `Velocity` for telling a flick from a slow release |
| `.OnDoubleClick(action)` | a double click with the primary button, by the system's double-click speed |
| `.OnPointerPressed(e => ...)`, `.OnPointerMoved`, `.OnPointerReleased`, `.OnPointerCanceled` | every press, move and release over the node, any button, and a pointer the system took away |
| `.OnHoverChanged(over => ...)` | the pointer comes over the node or a descendant (`true`) and leaves them, or the node goes from under it (`false`); a look alone needs only the style's `.Hover(...)` |
| `.OnPinch(e => ...)` | two fingers pinching over the node, or a trackpad's pinch: the scale and the turn (radians, clockwise) since it started and the point between the fingers |
| `.TabStop(false)` | keeps a focusable node out of `Tab` order |
| `.InteractionStateFrom(node)` | a part that shows another node's hover, press and focus |

### Double clicks and pointer events

`.OnDoubleClick(action)` runs on the second press of a series the system counts as a double click, so the user's
own double-click speed applies (`NSEvent.doubleClickInterval` on macOS, `GetDoubleClickTime` on Windows; on Linux
KDE's `DoubleClickInterval` or GNOME's `double-click` through the settings portal, and on X11 XSETTINGS'
`Net/DoubleClickTime` and `Net/DoubleClickDistance` first; 400 ms and 5 pixels, GTK's defaults, where the desktop reports
none). A finger's double tap goes by the system's own setting where it has one (`ViewConfiguration` on Android, the touch
setting of Pen and Touch on Windows, the double-click time on Linux), else by Android's default, 300 ms. Each press is still a click, as in WinUI, so a
row that selects on click and opens on double click needs both. A double click has no keyboard equivalent; give the
same action a key as well:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pointer.cs#double-click -->
```csharp
public sealed partial class FileRow(string name) : Component
{
    [State] public partial bool IsSelected { get; set; }
    [State] public partial int Opened { get; set; }

    protected override Node Build() =>
        Text(name)
            .Padding(8, 4)
            .Clickable(() => IsSelected = true) // each press selects
            .OnDoubleClick(() => Opened++)      // the second press of a double click opens
            .OnKeyDown(e =>                     // and so does Enter, for the keyboard
            {
                if (e.Key == Key.Enter)
                {
                    Opened++;
                    e.Handled = true;
                }
            });
}
```
<!-- endsnippet -->

`.OnPointerPressed`, `.OnPointerMoved` and `.OnPointerReleased` report every press, move and release over the node or
a descendant, with the button, the click count, the modifiers, the kind of device and the position in the node. Like
scrolling, an event goes to the deepest node under the pointer and up through its ancestors until a handler sets
`e.Handled`; disabled nodes are skipped. They run before the window's own handling (focus, clicks, drags), which
handling them does not cancel. To follow a press wherever the pointer goes, use `.Draggable`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pointer.cs#pointer-events -->
```csharp
public sealed partial class Sketch : Component
{
    [State] public partial string Last { get; set; } = "";

    protected override Node Build() =>
        Stack()
            .Width(200).Height(120)
            .OnPointerPressed(e => Last = $"{e.Button} down at {e.Position.X:0}, {e.Position.Y:0}")
            .OnPointerMoved(e => Last = $"moved to {e.Position.X:0}, {e.Position.Y:0}")
            .OnPointerReleased(e => Last = $"{e.Button} up");
}
```
<!-- endsnippet -->

`.OnHoverChanged` is for what happens elsewhere while the pointer is over a node: a legend that highlights a series, a
preview. Give what it shows another way in as well, such as the focus here, since a finger does not hover. For the
node's own look, use the style's `.Hover(...)`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Pointer.cs#hover-changed -->
```csharp
public sealed partial class Legend(IReadOnlyList<string> series) : Component
{
    [State] public partial string? Highlighted { get; set; } // what a chart beside it draws stronger

    protected override Node Build() =>
        Column(
            For(() => series, name => name, name => Text(name)
                .Padding(8, 4)
                .Focusable()
                .OnHoverChanged(over => Highlighted = over ? name : null)
                .OnFocusChanged(focused => Highlighted = focused ? name : null)));
}
```
<!-- endsnippet -->

In a test, `ui.DoubleClick(node)`, `ui.Click`, `ui.RightClick` and `ui.Hover` drive them.

`.Selectable(isSelected, select)` is not the same as `.Selectable()` on text, which lets the user select the text
(see [Text](../text.md#selectable-text)).

How to give such a control its look in every state is on [Styling and themes](../styling.md).

## Not on this page

Scroll areas, lists, tabs, the split panel, the expander, popups, flyouts, the combo box, menus, dialogs, toasts,
info bars, tables and trees are on the other [control pages](README.md).

Next: [Text input](text-input.md).
