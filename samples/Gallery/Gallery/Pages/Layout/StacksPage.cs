using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("stacks", "Rows, columns and stacks", PageGroup.Layout, Icon = nameof(FluentIcons.LayoutColumnTwo20Regular), Order = 0,
    Description = "Row and Column lay children out along an axis, with a gap, alignment across the axis, justification along it and children that grow; Stack overlays them. Padding is inside a node. (Box and Area are the gallery's coloured swatches.)",
    Keywords = "row column stack spacer gap padding align alignitems alignself justify grow layout linear")]
public sealed partial class StacksPage : Component
{
    protected override Node Build() => Column(
            Example<RowsAndColumns>("stacks-basic", "Row and Column", "Gap is the space between children; Padding the space inside the container."),
            Example<Alignment>("stacks-align", "Alignment across the axis", "AlignItems for all children, AlignSelf for one; Stretch makes them as tall (or wide) as the container."),
            Example<Justification>("stacks-justify", "Justification along the axis", "Where the children go when there is room to spare."),
            Example<Growing>("stacks-grow", "Growing and Spacer", "Children with Grow share the free space in proportion to their factors; Spacer() is an empty child that grows."),
            Example<Overlay>("stacks-stack", "Stack", "Every child over the one before, each aligned on its own; as large as its largest child."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class RowsAndColumns : Component
    {
        [State] public partial double Gap { get; set; } = 8;

        protected override Node Build() => Column(
            Slider(() => Gap, v => Gap = v, 0, 32).Width(200).AccessibleName("Gap"),
            Row(
                Row(Box("A"), Box("B"), Box("C")).Gap(() => (float)Gap).Area(),
                Column(Box("A"), Box("B"), Box("C")).Gap(() => (float)Gap).Area())
                .Gap(24).AlignItems(Align.Start))
            .Gap(12);
    }

    [Example]
    public sealed partial class Alignment : Component
    {
        protected override Node Build() => Row(
            Column(Text("Start"), Row(Box("A").Height(24), Box("B").Height(48), Box("C").Height(36)).Gap(8).AlignItems(Align.Start).Height(72).Area()).Gap(4),
            Column(Text("Center"), Row(Box("A").Height(24), Box("B").Height(48), Box("C").Height(36)).Gap(8).AlignItems(Align.Center).Height(72).Area()).Gap(4),
            Column(Text("End"), Row(Box("A").Height(24), Box("B").Height(48), Box("C").Height(36)).Gap(8).AlignItems(Align.End).Height(72).Area()).Gap(4),
            Column(Text("Stretch, C at end"), Row(Box("A"), Box("B"), Box("C").Height(24).AlignSelf(Align.End)).Gap(8).AlignItems(Align.Stretch).Height(72).Area()).Gap(4))
            .Gap(16);
    }

    [Example]
    public sealed partial class Justification : Component
    {
        protected override Node Build() => Column(
            Row(Box("A"), Box("B"), Box("C")).Gap(8).Justify(Justify.Start).Area(),
            Row(Box("A"), Box("B"), Box("C")).Gap(8).Justify(Justify.Center).Area(),
            Row(Box("A"), Box("B"), Box("C")).Gap(8).Justify(Justify.End).Area(),
            Row(Box("A"), Box("B"), Box("C")).Gap(8).Justify(Justify.SpaceBetween).Area())
            .Gap(8)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Growing : Component
    {
        protected override Node Build() => Column(
            Row(Box("Fixed"), Box("Grow 1", 1).Grow(1), Box("Grow 2", 2).Grow(2)).Gap(8).Area(),
            Row(Box("Start"), Spacer(), Box("End")).Gap(8).Area(),
            Row(Box("Back"), Spacer(), Box("Cancel"), Box("Save", 1)).Gap(8).Area())
            .Gap(8)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Overlay : Component
    {
        protected override Node Build() => Stack(
            Stack().Width(240).Height(120).Background(FluentColors.AccentFillColorTertiary).CornerRadius(8),
            Box("Top start").AlignSelf(Align.Start, Align.Start),
            Box("Centre").AlignSelf(Align.Center, Align.Center),
            Box("Bottom end").AlignSelf(Align.End, Align.End))
            .Padding(8)
            .Area();
    }
}
