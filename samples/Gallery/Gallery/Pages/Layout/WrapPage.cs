using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("wrap", "Wrap", PageGroup.Layout, Icon = nameof(FluentIcons.TextWrap20Regular), Order = 2,
    Description = "Wrap flows children along an axis and starts a new line when the next one does not fit, with gaps between items and between lines, justified along the line; horizontal flow is mirrored right to left.",
    Keywords = "wrap flow tags chips line gap justify orientation vertical")]
public sealed partial class WrapPage : Component
{
    protected override Node Build() => Column(
            Example<Tags>("wrap-tags", "Tags", "Change the width: the tags flow onto as many lines as they need."),
            Example<Justified>("wrap-justify", "Justified lines", "Each line's spare space goes to the start, the centre, the end or between the items."),
            Example<Vertical>("wrap-vertical", "Vertical", "Flowing down columns in a box of limited height."),
            Example<LineGaps>("wrap-line-gap", "Gaps between lines", "LineGap spaces the lines apart independently of the gap between items."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class LineGaps : Component
    {
        protected override Node Build() =>
            Wrap(Box("One"), Box("Two"), Box("Three"), Box("Four"), Box("Five"), Box("Six"), Box("Seven"), Box("Eight"))
            .Gap(4)
            .LineGap(20)
            .Width(260)
            .Area();
    }

    [Example]
    public sealed partial class Tags : Component
    {
        public static readonly string[] Words = ["Fluent", "Native AOT", "GPU", "Layout", "Retained", "Themes", "Animation", "Accessibility", "Text", "Images", "Icons", "Popups", "Windows", "Async"];

        [State] public partial double Width { get; set; } = 360;

        protected override Node Build() => Column(
            Slider(() => Width, v => Width = v, 160, 640).Width(240).AccessibleName("Width"),
            Wrap(For(() => Words, w => w, w => Box(w)))
                .Gap(8, 8)
                .Width(() => (float)Width)
                .Area())
            .Gap(12);
    }

    [Example]
    public sealed partial class Justified : Component
    {
        protected override Node Build() => Column(
            Wrap(For(() => Tags.Words.Take(7), w => w, w => Box(w))).Gap(8, 8).Justify(Justify.Start).Width(360).Area(),
            Wrap(For(() => Tags.Words.Take(7), w => w, w => Box(w))).Gap(8, 8).Justify(Justify.Center).Width(360).Area(),
            Wrap(For(() => Tags.Words.Take(7), w => w, w => Box(w))).Gap(8, 8).Justify(Justify.SpaceBetween).Width(360).Area())
            .Gap(8);
    }

    [Example]
    public sealed partial class Vertical : Component
    {
        protected override Node Build() =>
            Wrap(For(() => Tags.Words, w => w, w => Box(w)))
                .Orientation(Orientation.Vertical)
                .Gap(8, 8)
                .Height(180)
                .Area();
    }
}
