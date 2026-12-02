using Fuju;
using static Fuju.UI;

namespace LayoutGuide;

public static class RightToLeft
{
    // snippet: header
    public static Node Header() =>
        Row(
            Text("Back").TestId("back"),
            Spacer(),
            Text("Inbox").TestId("title")
        ).Padding(start: 16, end: 8);
    // endsnippet: header

    // snippet: segments
    public static Node Segments() =>
        Row(
            Stack(Text("Day")).Padding(12, 4).CornerRadius(RelativeCornerRadii.Start(4)).TestId("first"),
            Stack(Text("Week")).Padding(12, 4),
            Stack(Text("Month")).Padding(12, 4).CornerRadius(RelativeCornerRadii.End(4)).TestId("last")
        ).Gap(1);
    // endsnippet: segments

    // snippet: translate
    public static Node Nudged() =>
        Stack(
            Stack().Width(10).Height(10).Background(Color.Hex(0xC42B1C)).Translate(20, 0).TestId("nudged")
        ).AlignItems(Align.Center).Width(100).Height(10);
    // endsnippet: translate

    // snippet: subtree
    public static Node PhoneNumber() =>
        Column(
            Text("رقم الهاتف"),
            Row(Text("+1"), Text("555 0100")).Gap(4).Direction(LayoutDirection.LeftToRight).TestId("number")
        );
    // endsnippet: subtree
}

public sealed class ArabicApp : App
{
    // snippet: window
    protected override Window MainWindow() =>
        new Window("الملاحظات", new Size(480, 320), () => RightToLeft.Header())
        {
            Direction = LayoutDirection.RightToLeft,
        };
    // endsnippet: window
}
