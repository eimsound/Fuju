using Fuju;
using static Fuju.UI;

namespace ControlsBasic;

public sealed partial class Buttons : Component
{
    [State] public partial int Clicks { get; set; }
    [State] public partial int Volume { get; set; }
    [State] public partial bool MatchCase { get; set; }

    protected override Node Build() =>
        Column(
            // snippet: buttons
            Button("Cancel", () => Clicks--),
            AccentButton("Save", () => Clicks++),
            SubtleButton("More", () => Clicks++),
            HyperlinkButton("Privacy statement", () => Clicks++),
            // endsnippet: buttons
            // snippet: icon-buttons
            SubtleIconButton(Glyphs.Search, "Find", () => Clicks++),
            ToggleIconButton(Glyphs.Checkmark, "Match case", () => MatchCase, v => MatchCase = v),
            SubtleIconButton(Glyphs.More, "More options").MenuFlyout(MenuFlyoutItem("Settings", () => Clicks++)),
            // endsnippet: icon-buttons
            // snippet: button-content
            Button(Slot(() => Row(Icon(Glyphs.Search), Text("Find")).Gap(8)), () => Clicks++),
            CheckBox(Slot(() => $"Selected {Clicks}"), () => MatchCase, v => MatchCase = v), // a text that follows state
            // endsnippet: button-content
            // snippet: repeat
            RepeatButton("+", () => Volume++),
            // endsnippet: repeat
            Text(() => $"{Clicks}").TestId("clicks")
        );
}

public sealed partial class Toggles : Component
{
    [State] public partial bool Bold { get; set; }
    [State] public partial bool Done { get; set; }
    [State] public partial bool? SelectAll { get; set; } = false;
    [State] public partial bool Wifi { get; set; }

    protected override Node Build() =>
        Column(
            // snippet: toggle-button
            ToggleButton("Bold", () => Bold, v => Bold = v),
            // endsnippet: toggle-button
            // snippet: checkbox
            CheckBox("Done", () => Done, v => Done = v),
            CheckBox("Select all", () => SelectAll, v => SelectAll = v), // bool?: three states
            // endsnippet: checkbox
            // snippet: switch
            ToggleSwitch("Wi-Fi", () => Wifi, v => Wifi = v)
            // endsnippet: switch
        );
}

public enum Crust { Thin, Regular, Thick }

// snippet: radio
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
// endsnippet: radio

// snippet: radio-group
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
// endsnippet: radio-group

// snippet: radio-keyed
public sealed partial class Printers : Component
{
    [State] public partial string? Chosen { get; set; }

    public StateList<Printer> Found { get; } = [new("hall", "Hall", Online: true), new("attic", "Attic", Online: false)];

    protected override Node Build() =>
        RadioButtons(() => Found, p => p.Id, p => p.Name, () => Chosen, id => Chosen = id, isEnabled: p => p.Online);
}

public sealed record Printer(string Id, string Name, bool Online);
// endsnippet: radio-keyed

public sealed partial class Shirt : Component
{
    [State] public partial int Size { get; set; } = 1;

    protected override Node Build() =>
        // snippet: radio-columns
        RadioButtons(() => Size, v => Size = v, ["XS", "S", "M", "L", "XL"],
            new RadioButtonsOptions { Header = "Size", MaxColumns = 3 })
        // endsnippet: radio-columns
        ;
}


public sealed partial class Values : Component
{
    [State] public partial double Volume { get; set; } = 50;
    [State] public partial double Done { get; set; } = 30;
    [State] public partial bool Failed { get; set; }
    [State] public partial bool Open { get; set; }

    [State] public partial double Total { get; set; } = 100;

    [State] public partial int Unread { get; set; } = 3;

    protected override Node Build() =>
        Column(
            // snippet: slider
            Slider(() => Volume, v => Volume = v, minimum: 0, maximum: 100, step: 5).Width(200),
            // endsnippet: slider
            // snippet: progress
            ProgressBar(() => Done, showError: () => Failed).Width(200), // determinate
            ProgressBar(),                                                // indeterminate
            ProgressRing(() => Done),
            ProgressRing(),
            // endsnippet: progress
            // snippet: progress-options
            ProgressBar(() => Done).Indeterminate(() => Total == 0).Range(() => 0, () => Total).Thickness(6),
            ProgressRing().Colors(FluentColors.TextOnAccentFillColorPrimary).Width(16).Height(16),
            InfoBadge(() => Unread, InfoBadgeSeverity.Critical),
            // endsnippet: progress-options
            // snippet: separator
            Separator(),
            Row(Text("Left"), Separator(Orientation.Vertical), Text("Right")).Height(20),
            // endsnippet: separator
            // snippet: glyphs
            CheckGlyph(() => Done >= 100),        // a check mark that draws itself
            ExpanderChevron(() => Open),          // a chevron that turns over
            // endsnippet: glyphs
            // snippet: tooltip
            Button("Share", () => { }).ToolTip("Copy a link to this page")
            // endsnippet: tooltip
        );
}

// snippet: steps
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
// endsnippet: steps
