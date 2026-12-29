using Fuju.Imaging;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("buttons", "Buttons", PageGroup.BasicInput, Icon = nameof(FluentIcons.ControlButton20Regular),
    Description = "The standard, accent, subtle, hyperlink, repeat and toggle buttons, at rest, disabled and with an asynchronous handler.",
    Keywords = "button accent subtle hyperlink repeat toggle click command")]
public sealed partial class ButtonsPage : Component
{
    protected override Node Build() => Column(
            Example<Kinds>("buttons-kinds", "The three Fluent buttons", "Hover, press and Tab to them to see their states; the focus visual shows only for the keyboard."),
            Example<Disabled>("buttons-disabled", "Disabled buttons"),
            Example<AsyncClick>("buttons-async", "An asynchronous handler", "While the handler runs the button is disabled; a second click is not taken."),
            Example<AsyncKinds>("buttons-async-kinds", "Accent and subtle buttons with asynchronous work", "The accent button awaits a handler; the subtle one runs a command and is enabled while the command can run."),
            Example<Repeat>("buttons-repeat", "Repeat button", "Held down, it clicks again and again."),
            Example<Toggle>("buttons-toggle", "Toggle buttons", "Two states, or three with an indeterminate one."),
            Example<Hyperlink>("buttons-hyperlink", "Hyperlink button"),
            Example<Content>("buttons-content", "Any content, and labels that follow state",
                "A label is a text, a text that follows state or any content; an icon is a path, an image or any content."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Kinds : Component
    {
        [State] public partial int Clicks { get; set; }

        protected override Node Build() => Column(
            Row(
                Button("Standard", () => Clicks++),
                AccentButton("Accent", () => Clicks++),
                SubtleButton("Subtle", () => Clicks++)).Gap(8),
            Text(() => $"Clicked {Clicks} times").TestId("buttons-clicks"))
            .Gap(12);
    }

    [Example]
    public sealed partial class Disabled : Component
    {
        protected override Node Build() => Row(
            Button("Standard", () => { }).Enabled(false),
            AccentButton("Accent", () => { }).Enabled(false),
            SubtleButton("Subtle", () => { }).Enabled(false)).Gap(8);
    }

    [Example]
    public sealed partial class AsyncClick : Component
    {
        [State] public partial string Status { get; set; } = "Not saved";

        protected override Node Build() => Row(
            Button("Save", async ct =>
            {
                Status = "Saving…";
                await Delay(1500, ct);
                Status = "Saved at " + DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
            }),
            Text(() => Status).TestId("buttons-async-status"))
            .Gap(12)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class AsyncKinds : Component
    {
        [State] public partial string Status { get; set; } = "Nothing published";
        [State] public partial bool HasDraft { get; set; } = true;

        protected override Node Build()
        {
            var discard = new Command(async ct =>
            {
                await Delay(500, ct);
                HasDraft = false;
                Status = "Draft discarded";
            }, () => HasDraft);
            return Row(
                AccentButton("Publish", async ct =>
                {
                    Status = "Publishing…";
                    await Delay(1500, ct);
                    Status = "Published";
                }),
                SubtleButton("Discard draft", discard),
                Text(() => Status).TestId("buttons-async-kinds-status"))
                .Gap(12)
                .AlignItems(Align.Center);
        }
    }

    [Example]
    public sealed partial class Repeat : Component
    {
        [State] public partial int Value { get; set; }

        protected override Node Build() => Row(
            RepeatButton("−", () => Value--),
            Text(() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture)).Width(48).TextAlign(TextAlignment.Center),
            RepeatButton("+", () => Value++))
            .Gap(8)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class Toggle : Component
    {
        [State] public partial bool Bold { get; set; }
        [State] public partial bool? Mixed { get; set; }

        protected override Node Build() => Column(
            Row(
                ToggleButton("Bold", () => Bold, v => Bold = v),
                ToggleButton("Three states", () => Mixed, v => Mixed = v)).Gap(8),
            Text(() => $"Bold: {Bold}, three states: {(Mixed is null ? "indeterminate" : Mixed.Value.ToString())}"))
            .Gap(12);
    }

    [Example]
    public sealed partial class Hyperlink : Component
    {
        [State] public partial string Status { get; set; } = "";

        protected override Node Build() => Row(
            HyperlinkButton("Fuju on GitHub", () => _ = Open()),
            Text(() => Status).Color(FluentColors.TextFillColorSecondary))
            .Gap(12)
            .AlignItems(Align.Center);

        private async Task Open() =>
            Status = await UriLauncher.Open("https://github.com/eimsound/Fuju") ? "Opened in the browser" : "Not opened";
    }

    [Example]
    public sealed partial class Content : Component
    {
        [State] public partial int Unread { get; set; } = 3;

        protected override Node Build() => Row(
            Button(Slot(() => Row(Icon(FluentIcons.Mail16Regular), Text("Inbox"), InfoBadge(() => Unread)).Gap(8).AlignItems(Align.Center), "Inbox"),
                () => Unread = 0),
            AccentButton(() => $"Receive ({Unread})", () => Unread++).TestId("buttons-content-receive"),
            SubtleIconButton(Slot(() => Unread > 0 ? FluentIcons.MailUnread16Regular : FluentIcons.MailRead16Regular), "Mark as read", () => Unread = 0),
            IconButton(Slot(() => PersonPicture("Ada Lovelace").Width(20).Height(20)), "Account", () => { }),
            IconButton(ImageSource.FromResource(typeof(Content).Assembly, "Gallery.Images.star.png"), "Favourites", () => { }))
            .Gap(8)
            .AlignItems(Align.Center);
    }
}
