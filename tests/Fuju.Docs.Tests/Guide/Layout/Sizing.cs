using Fuju;
using static Fuju.UI;

namespace LayoutGuide;

public static class Sizing
{
    // snippet: sizes
    public static Node Sidebar() =>
        Row(
            Column(Text("Folders")).Width(240).MinWidth(180).TestId("sidebar"),
            Column(Text("Messages")).Grow().MaxWidth(720).TestId("content")
        );
    // endsnippet: sizes

    // snippet: parent-wins
    public static Node Narrow() =>
        Column(
            Stack().Width(300).Height(20).TestId("wide")
        ).Width(100);
    // endsnippet: parent-wins

    // snippet: aspect
    public static Node Video() =>
        Column(
            Stack().AspectRatio(16f / 9).TestId("video")
        ).Width(320);
    // endsnippet: aspect

    // snippet: border
    public static Node Bordered() =>
        Stack(Text("OK")).Padding(8).Border(4, Color.Hex(0x0078D4)).TestId("bordered");
    // endsnippet: border
}
