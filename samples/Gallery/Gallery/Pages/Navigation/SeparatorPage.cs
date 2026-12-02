using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("separator", "Separator", PageGroup.Navigation, Icon = nameof(FluentIcons.LineHorizontal120Regular),
    Description = "A 1 px divider in Fluent's divider colour, horizontal across the width it is given or vertical down the height.",
    Keywords = "separator divider line rule hr")]
public sealed partial class SeparatorPage : Component
{
    protected override Node Build() => Column(
            Example<Horizontal>("separator-horizontal", "Between groups of content"),
            Example<Vertical>("separator-vertical", "Between commands in a row"))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Horizontal : Component
    {
        protected override Node Build() => Column(
            Text("Account").TextStyle(FluentTextStyles.BodyStrong),
            Text("Signed in as ada@example.com"),
            Separator(),
            Text("Privacy").TextStyle(FluentTextStyles.BodyStrong),
            Text("Diagnostics are off."))
            .Gap(8)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Vertical : Component
    {
        protected override Node Build() => Row(
            SubtleButton("Bold", () => { }),
            SubtleButton("Italic", () => { }),
            Separator(Orientation.Vertical).Height(24),
            SubtleButton("Left", () => { }),
            SubtleButton("Centre", () => { }),
            Separator(Orientation.Vertical).Height(24),
            SubtleButton("Link", () => { }))
            .Gap(4)
            .AlignItems(Align.Center);
    }
}
