using System.Globalization;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("control-family", "A custom control family", PageGroup.Styling, Icon = nameof(FluentIcons.PuzzlePiece20Regular), Order = 3,
    Description = "Controls of the application's own, built as Fuju builds its own: nodes, behaviours and shared styles, with tokens that follow light, dark and high contrast, keyboard support and accessible names. The number box is a candidate for the framework (WinUI's NumberBox).",
    Keywords = "custom control chip segmented number box numberbox spin family tokens behaviour checkable selectable")]
public sealed partial class ControlFamilyPage : Component
{
    protected override Node Build() => Column(
            Note("The family's tokens alias Fluent's, with a high-contrast role each, so the family follows every theme without code of its own. Switch the theme in Settings to see it."),
            Example<Chips>("control-family-chips", "Filter chips", "Checkable chips: click or Space toggles; screen readers hear a toggle button."),
            Example<Segmented>("control-family-segmented", "Segmented control", "A single choice among segments; arrow keys move it, as in a radio group."),
            Example<NumberBoxExample>("control-family-number", "Number box", "Type a number, or step with the buttons and the Up and Down keys; invalid text is shown, and reverts when focus leaves."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Chips : Component
    {
        /// <summary>The family's tokens: Fluent's values, each with the high-contrast role WinUI would use.</summary>
        public static class ChipTokens
        {
            public static readonly ColorToken Rest = ColorToken.DefineAlias(FluentColors.ControlFillColorDefault, HighContrastRole.ButtonFace);
            public static readonly ColorToken Hover = ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.Highlight);
            public static readonly ColorToken Border = ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.ButtonText);
            public static readonly ColorToken Selected = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);
            public static readonly ColorToken SelectedHover = ColorToken.DefineAlias(FluentColors.AccentFillColorSecondary, HighContrastRole.Highlight);
            public static readonly ColorToken SelectedText = ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText);
            public static readonly ColorToken Text = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText);
        }

        /// <summary>The family's shared styles: the whole look, padding included, in one place.</summary>
        public static class ChipStyles
        {
            public static readonly Style Unselected = new Style()
                .Padding(new Insets(12, 4, 12, 5))
                .Background(ChipTokens.Rest).Border(1, ChipTokens.Border).Foreground(ChipTokens.Text)
                .CornerRadius(14)
                .Hover(s => s.Background(ChipTokens.Hover))
                .Pressed(s => s.Scale(0.96f))
                .FocusVisible(s => s.FocusVisual())
                .Disabled(s => s.Foreground(FluentColors.TextFillColorDisabled))
                .Transition(StyleProperties.Colors | StyleProperties.Scale, FluentMotion.ControlFaster);

            public static readonly Style Selected = new Style()
                .Padding(new Insets(12, 4, 12, 5))
                .Background(ChipTokens.Selected).Border(1, ChipTokens.Selected).Foreground(ChipTokens.SelectedText)
                .CornerRadius(14)
                .Hover(s => s.Background(ChipTokens.SelectedHover))
                .Pressed(s => s.Scale(0.96f))
                .FocusVisible(s => s.FocusVisual())
                .Transition(StyleProperties.Colors | StyleProperties.Scale, FluentMotion.ControlFaster);
        }

        private static readonly string[] Labels = ["Unread", "Flagged", "Attachments", "Mentions me", "This week"];

        private readonly HashSet<string> _on = new(StringComparer.Ordinal);

        [State] public partial int Version { get; set; }

        protected override Node Build() => Column(
            Wrap(For(() => Labels, l => l, Chip)).Gap(8, 8),
            Text(() => { _ = Version; return _on.Count == 0 ? "No filter" : "Filtering by " + string.Join(", ", Labels.Where(_on.Contains)); }))
            .Gap(12);

        private Node Chip(string label) =>
            Stack(Text(label))
                .Style(() => IsOn(label) ? ChipStyles.Selected : ChipStyles.Unselected)
                .Checkable(() => IsOn(label), v => { if (v) _on.Add(label); else _on.Remove(label); Version++; })
                .AccessibleName(label);

        private bool IsOn(string label)
        {
            _ = Version;
            return _on.Contains(label);
        }
    }

    [Example]
    public sealed partial class Segmented : Component
    {
        private static readonly string[] Views = ["List", "Grid", "Calendar", "Map"];

        /// <summary>A segment's look, chosen or not: padding, corners, fills and focus in the styles, not on the node.</summary>
        public static class SegmentStyles
        {
            public static readonly Style Chosen = Segment(FluentColors.ControlFillColorDefault);
            public static readonly Style Other = Segment(FluentColors.SubtleFillColorTransparent);

            private static Style Segment(ColorToken fill) => new Style()
                .Padding(new Insets(16, 4, 16, 4))
                .CornerRadius(3)
                .Background(fill)
                .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
                .FocusVisible(s => s.FocusVisual());
        }

        [State] public partial int Choice { get; set; }

        protected override Node Build() => Column(
            Row(For(() => Enumerable.Range(0, Views.Length), i => i, Segment))
                .Gap(2)
                .Padding(2)
                .Background(FluentColors.ControlAltFillColorSecondary)
                .Border(1, FluentColors.ControlStrokeColorDefault)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Role(SemanticRole.RadioGroup)
                .AccessibleName("View")
                .OnKeyDown(Move),
            Text(() => "Showing the " + Views[Choice].ToLowerInvariant() + " view"))
            .Gap(12);

        private Node Segment(int index) =>
            Stack(Text(Views[index]))
                .Style(() => Choice == index ? SegmentStyles.Chosen : SegmentStyles.Other)
                .Selectable(() => Choice == index, () => Choice = index)
                .AccessibleName(Views[index]);

        /// <summary>Arrow keys move the choice, towards the end with the arrow that points there in the layout's direction.</summary>
        private void Move(KeyEventArgs e)
        {
            if (e.Key == NamedKey.ArrowRight || e.Key == NamedKey.ArrowLeft)
            {
                bool forward = e.Key == NamedKey.ArrowRight;
                Choice = (Choice + (forward ? 1 : Views.Length - 1)) % Views.Length;
                e.Handled = true;
            }
        }
    }

    [Example]
    public sealed partial class NumberBoxExample : Component
    {
        [State] public partial double Quantity { get; set; } = 3;

        protected override Node Build() => Column(
            new NumberBox("Quantity", () => Quantity, v => Quantity = v, minimum: 0, maximum: 99),
            Text(() => "Total: " + (Quantity * 4.5).ToString("F2", CultureInfo.InvariantCulture)))
            .Gap(12);

        /// <summary>
        /// A number box composed from a text field and two repeat buttons: the value is clamped to a range, the Up and Down
        /// keys step it, and text that is not a number shows as an error until it is fixed or focus leaves.
        /// </summary>
        public sealed partial class NumberBox : Component
        {
            private readonly string header;
            private readonly Func<double> value;
            private readonly Action<double> setValue;
            private readonly double minimum, maximum, step;

            public NumberBox(string header, Func<double> value, Action<double> setValue, double minimum, double maximum, double step = 1)
            {
                (this.header, this.value, this.setValue, this.minimum, this.maximum, this.step) = (header, value, setValue, minimum, maximum, step);
                Draft = Format(Reactive.Untracked(value));
            }

            [State] public partial string Draft { get; set; }
            [State] public partial bool IsInvalid { get; set; }

            protected override Node Build()
            {
                return Column(
                    Text(header).Color(TextFieldStyles.HeaderForeground),
                    Row(
                        TextField(() => Draft, OnTyped)
                            .Validation(() => IsInvalid ? Validation.Error("Enter a number from " + Format(minimum) + " to " + Format(maximum)) : Validation.None)
                            .Width(96)
                            .AccessibleName(header)
                            .OnKeyDown(OnKey)
                            .OnFocusChanged(focused => { if (!focused) Revert(); }),
                        RepeatButton("−", () => Step(-step)).AccessibleName("Decrease " + header),
                        RepeatButton("+", () => Step(step)).AccessibleName("Increase " + header))
                        .Gap(4)
                        .AlignItems(Align.Start))
                    .Gap(4)
                    .Semantics(b => b.Role(SemanticRole.SpinButton).Name(header).Range(value(), minimum, maximum, step));
            }

            private void OnTyped(string text)
            {
                Draft = text;
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && parsed >= minimum && parsed <= maximum)
                {
                    IsInvalid = false;
                    setValue(parsed);
                }
                else
                {
                    IsInvalid = true;
                }
            }

            private void OnKey(KeyEventArgs e)
            {
                if (e.Key == NamedKey.ArrowUp || e.Key == NamedKey.ArrowDown)
                {
                    Step(e.Key == NamedKey.ArrowUp ? step : -step);
                    e.Handled = true;
                }
            }

            private void Step(double by)
            {
                double next = Math.Clamp(value() + by, minimum, maximum);
                setValue(next);
                Draft = Format(next);
                IsInvalid = false;
            }

            private void Revert()
            {
                Draft = Format(value());
                IsInvalid = false;
            }

            private static string Format(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
