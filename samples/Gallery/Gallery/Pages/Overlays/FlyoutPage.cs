using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("flyout", "Flyout", PageGroup.Overlays, Icon = nameof(FluentIcons.ChatBubblesQuestion20Regular),
    Description = "A light-dismissed popup attached to a control: WinUI's Button.Flyout. It opens on a click, Enter or Space, takes the keyboard while open, and goes away on a press outside, Escape or the window losing focus.",
    Keywords = "flyout popup popover attached placement light dismiss")]
public sealed partial class FlyoutPage : Component
{
    protected override Node Build() => Column(
            Example<Basic>("flyout-basic", "A flyout on a button", "Click the button; click outside or press Escape to close it."),
            Example<Placements>("flyout-placements", "Placements", "Above (WinUI's default), below, on the start and end sides, and below aligned with the start edge. A flyout flips to the other side when there is no room; in right to left, start and end swap."),
            Example<Form>("flyout-form", "A form, closed from inside", "Focus moves to the first field when the flyout opens; Tab cycles inside it. The button inside closes it."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Basic : Component
    {
        protected override Node Build() => Row(
            Button("Empty cart", () => { })
                .Flyout(() => Column(
                    Text("All items will be removed. Do you want to continue?").Wrap().MaxWidth(240),
                    AccentButton("Yes, empty my cart", () => { }))
                    .Gap(12)));
    }

    [Example]
    public sealed partial class Placements : Component
    {
        protected override Node Build() => Wrap(
                Button("Top").Flyout(() => Text("Above the target"), FlyoutPlacement.Top),
                Button("Bottom").Flyout(() => Text("Below the target"), FlyoutPlacement.Bottom),
                Button("Start").Flyout(() => Text("On the start side"), FlyoutPlacement.Start),
                Button("End").Flyout(() => Text("On the end side"), FlyoutPlacement.End),
                Button("Bottom, start-aligned").Flyout(() => Text("Below, from the start edge"), FlyoutPlacement.BottomStart))
            .Gap(8, 8);
    }

    [Example]
    public sealed partial class Form : Component
    {
        [State] public partial string Name { get; set; } = "";
        [State] public partial string Sent { get; set; } = "Nothing sent yet";

        protected override Node Build()
        {
            StackLayout share = Button("Share…", () => { });
            share.Flyout(() => Column(
                    Text("Share with").TextStyle(FluentTextStyles.BodyStrong),
                    TextField(() => Name, v => Name = v).Placeholder("Name or email").Width(220),
                    Row(
                        AccentButton("Send", () =>
                        {
                            Sent = "Sent to " + (Name.Length > 0 ? Name : "nobody");
                            FlyoutBehaviour.Of(share)?.Close();
                        }),
                        Button("Cancel", () => FlyoutBehaviour.Of(share)?.Close())).Gap(8))
                .Gap(12),
                FlyoutPlacement.BottomStart);
            return Column(share, Text(() => Sent).Color(FluentColors.TextFillColorSecondary)).Gap(12);
        }
    }
}
