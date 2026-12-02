using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("check-box", "Check box", PageGroup.BasicInput, Icon = nameof(FluentIcons.CheckboxChecked20Regular), Order = 1,
    Description = "Two-state and three-state check boxes, with and without a label, disabled, and a parent that summarises its children.",
    Keywords = "checkbox check box tick three-state indeterminate select all toggle")]
public sealed partial class CheckBoxPage : Component
{
    protected override Node Build() => Column(
            Example<TwoState>("checkbox-two-state", "A two-state check box", "Click it, or Tab to it and press Space; the check draws itself in."),
            Example<ThreeState>("checkbox-three-state", "A three-state check box", "A click cycles unchecked, checked, indeterminate."),
            Example<Disabled>("checkbox-disabled", "Disabled, in each state"),
            Example<SelectAll>("checkbox-select-all", "Select all", "The parent is indeterminate while some of its children are checked; clicking it checks or clears them all."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class TwoState : Component
    {
        [State] public partial bool Subscribed { get; set; }

        protected override Node Build() => Column(
            CheckBox("Subscribe to the newsletter", () => Subscribed, v => Subscribed = v).TestId("checkbox-subscribe"),
            Row(CheckBox(() => Subscribed, v => Subscribed = v).AccessibleName("Subscribed, without a label"),
                Text("The same value, in a check box without a label").Color(FluentColors.TextFillColorSecondary)).Gap(8).AlignItems(Align.Center),
            Text(() => Subscribed ? "Subscribed" : "Not subscribed").TestId("checkbox-subscribe-state"))
            .Gap(8);
    }

    [Example]
    public sealed partial class ThreeState : Component
    {
        [State] public partial bool? Value { get; set; } = false;

        protected override Node Build() => Column(
            CheckBox("Three states", () => Value, v => Value = v).TestId("checkbox-three"),
            Text(() => Value switch { true => "Checked", false => "Unchecked", null => "Indeterminate" }).TestId("checkbox-three-state-value"))
            .Gap(8);
    }

    [Example]
    public sealed partial class Disabled : Component
    {
        protected override Node Build() => Row(
            CheckBox("Unchecked", () => false, _ => { }).Enabled(false),
            CheckBox("Checked", () => true, _ => { }).Enabled(false),
            CheckBox("Indeterminate", () => (bool?)null, _ => { }).Enabled(false))
            .Gap(16);
    }

    [Example]
    public sealed partial class SelectAll : Component
    {
        [State] public partial bool Apples { get; set; }
        [State] public partial bool Pears { get; set; }
        [State] public partial bool Plums { get; set; }

        private bool? All => (Apples && Pears && Plums) ? true : (Apples || Pears || Plums) ? null : false;

        private void SetAll(bool? value)
        {
            // Clicking the indeterminate parent checks every child, as WinUI's sample does.
            bool on = All != true;
            Apples = Pears = Plums = on;
        }

        protected override Node Build() => Column(
            CheckBox("Select all", () => All, SetAll).TestId("checkbox-all"),
            Column(
                CheckBox("Apples", () => Apples, v => Apples = v).TestId("checkbox-apples"),
                CheckBox("Pears", () => Pears, v => Pears = v),
                CheckBox("Plums", () => Plums, v => Plums = v))
            .Padding(start: 28));
    }
}
