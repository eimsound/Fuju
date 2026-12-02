using Fuju;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: open-uri
public sealed partial class About : Component
{
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() =>
        Column(
            Text(Span("Read the "), Hyperlink("documentation", () => _ = UriLauncher.Open("https://example.com/docs"))),
            Button("Write to us", async () =>
                Status = await UriLauncher.Open("mailto:hello@example.com") ? "" : "No mail program answered"),
            Text(() => Status).TestId("status")
        ).Gap(8);
}
// endsnippet: open-uri

// snippet: open-uri-schemes
public sealed partial class Contact(string number) : Component
{
    protected override Node Build() =>
        // The application decides that telephone links may leave it; the three default schemes no longer apply.
        Button("Call", () => _ = UriLauncher.Open("tel:" + number, "tel")).Enabled(UriLauncher.IsSupported);
}
// endsnippet: open-uri-schemes
