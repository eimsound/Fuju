using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("radio", "Radio buttons", PageGroup.BasicInput, Icon = nameof(FluentIcons.RadioButton20Regular), Order = 2,
    Description = "A group that selects one of several options: RadioButtons with one Tab stop and arrow keys, or single radio buttons bound to a value, in any arrangement.",
    Keywords = "radio button option group choice select one")]
public sealed partial class RadioPage : Component
{
    protected override Node Build() => Column(
            Example<Group>("radio-group", "RadioButtons", "One Tab stop; the up and down arrows move the selection."),
            Example<Horizontal>("radio-horizontal", "Single radio buttons in a row", "Each is bound to the same value; the left and right arrows move focus without selecting."),
            Example<Disabled>("radio-disabled", "Disabled options"),
            Example<GroupObject>("radio-group-object", "A group laid out in a row, with an option that cannot be chosen",
                "A RadioGroup makes buttons placed anywhere one Tab stop whose arrows select; Lifetime is skipped until Premium is on. RadioButtons takes the same condition per index."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Group : Component
    {
        [State] public partial int Choice { get; set; } = 1;

        protected override Node Build() => Column(
            Text("Size").TextStyle(FluentTextStyles.BodyStrong),
            RadioButtons(() => Choice, i => Choice = i, "Small", "Medium", "Large").TestId("radio-sizes"),
            Text(() => "Selected: " + (Choice switch { 0 => "Small", 1 => "Medium", _ => "Large" })).TestId("radio-size-state"))
            .Gap(8);
    }

    [Example]
    public sealed partial class Horizontal : Component
    {
        private static readonly string[] Colours = ["Red", "Green", "Blue"];

        [State] public partial string Colour { get; set; } = "Green";

        protected override Node Build() => Column(
            Row(For(() => Colours, c => c, c => RadioButton(c, () => Colour == c, () => Colour = c).TestId("radio-" + c.ToLowerInvariant()))).Gap(8),
            Text(() => "Colour: " + Colour).TestId("radio-colour-state"))
            .Gap(8);
    }

    [Example]
    public sealed partial class GroupObject : Component
    {
        [State] public partial int Picked { get; set; }
        [State] public partial bool Premium { get; set; }

        protected override Node Build()
        {
            var size = new RadioGroup();
            return Column(
                Row(
                    size.RadioButton("Monthly", () => Picked == 0, () => Picked = 0),
                    size.RadioButton("Yearly", () => Picked == 1, () => Picked = 1),
                    size.RadioButton("Lifetime", () => Picked == 2, () => Picked = 2, isEnabled: () => Premium))
                    .Gap(16)
                    .TestId("radio-group-row"),
                RadioButtons(() => Picked, i => Picked = i, ["Monthly", "Yearly", "Lifetime"], i => i < 2 || Premium).TestId("radio-group-column"),
                ToggleSwitch("Premium", () => Premium, v => Premium = v))
                .Gap(12);
        }
    }

    [Example]
    public sealed partial class Disabled : Component
    {
        [State] public partial int Plan { get; set; }

        protected override Node Build() => Column(
            RadioButton("Free", () => Plan == 0, () => Plan = 0),
            RadioButton("Team (sold out)", () => Plan == 1, () => Plan = 1).Enabled(false),
            RadioButton("Selected and disabled", () => true, () => { }).Enabled(false));
    }
}
