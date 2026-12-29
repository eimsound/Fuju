using Fuju;
using Fuju.Theming;
using static Fuju.UI;

namespace TextGuide;

// snippet: rich
public sealed partial class Notice : Component
{
    [State] public partial int Opened { get; set; }

    protected override Node Build() =>
        Text(
            Span("Read "),
            Span("the terms").SemiBold(),
            Span(" before you "),
            Span("continue").Underline().Color(FluentColors.AccentTextFillColorPrimary),
            Span(". "),
            Span(() => $"Opened {Opened} times. ").FontSize(12),
            Hyperlink("Open them", () => Opened++)
        ).Wrap();
}
// endsnippet: rich

// snippet: link-container
public sealed class Sources(Action<string> open, Action<string> copy) : Component
{
    protected override Node Build() =>
        Text(Span("See "), Link("the guide", "https://example.org/guide"), Span(" and "), Link("the notes", "https://example.org/notes"), Span("."));

    private HyperlinkSpan Link(string text, string address) =>
        Hyperlink(text, () => open(address))
            .ItemContainer(link => link.ToolTip(address).ContextMenu(MenuFlyoutItem("Copy link", () => copy(address))));
}
// endsnippet: link-container

// snippet: streaming
public sealed class Answer : Component
{
    private readonly TextSpan _reply = Span("");
    private TextNode _text = null!;

    protected override Node Build() =>
        _text = Text(Span("Assistant: ").SemiBold(), _reply).Wrap().Selectable();

    // A piece of the streamed reply: only the new text is laid out, and a selection in what came before stays.
    public void Receive(string piece) => _reply.Append(piece);

    // A source, as a link after the reply.
    public void Cite(string title, Action open) => _text.AppendSpan(Hyperlink(title, open));
}
// endsnippet: streaming

// snippet: inline-code
public sealed class InstallHint : Component
{
    private static readonly FontFamily Mono = new("Cascadia Mono", "Consolas", "Menlo", "DejaVu Sans Mono");

    protected override Node Build() =>
        Text(
            Span("Run "),
            Code("dotnet add package Fuju"),
            Span(" in the project's folder.")
        ).Wrap();

    // Inline code: a monospaced span on a rounded box, with room on its two ends.
    private static TextSpan Code(string text) =>
        Span(text).Font(Mono)
            .Color(FluentColors.InlineCodeForeground)
            .Background(FluentColors.InlineCodeBackground)
            .CornerRadius(4)
            .Padding(4);
}
// endsnippet: inline-code

// snippet: inline-object
public sealed partial class SaveHint : Component
{
    [State] public partial int Undone { get; set; }

    protected override Node Build() =>
        Text(
            Span("Press "),
            InlineObject(Icon(FluentIcons.Save20Regular).Width(16).Height(16), "the Save button")
                .Alignment(InlineAlignment.Center),
            Span(" to keep your changes, or "),
            InlineObject(Button("Undo", () => Undone++), "Undo"),
            Span(" them.")
        ).Wrap().Selectable();
}
// endsnippet: inline-object

// snippet: selectable
public sealed class ErrorDetails : Component
{
    protected override Node Build() =>
        Column(
            Text("The request failed. Copy the code below for support.").Selectable(),
            Text("ERR-4021").Selectable().TabStop(true),
            Button("Retry", () => { })
        ).Gap(8);
}
// endsnippet: selectable

// snippet: direction
public sealed class Mixed : Component
{
    protected override Node Build() =>
        Column(
            Text("שלום, world"),                                 // a Hebrew paragraph: right to left
            Text("Hello, עולם"),                                 // a Latin paragraph: left to right
            Text("123").TextDirection(TextDirection.RightToLeft) // forced
        ).Direction(LayoutDirection.RightToLeft);                // a mirrored layout
}
// endsnippet: direction
