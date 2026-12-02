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
