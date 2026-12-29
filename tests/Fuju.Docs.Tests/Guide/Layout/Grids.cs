using Fuju;
using static Fuju.UI;

namespace LayoutGuide;

public static class Grids
{
    // snippet: tracks
    public static Node Columns() =>
        Grid(columns: [Auto, Star, 2 * Star, 120],
            Text("Name").TestId("auto"),
            Stack().TestId("star"),
            Stack().TestId("two-stars"),
            Stack().TestId("fixed")
        ).Width(600);
    // endsnippet: tracks

    // snippet: cells
    public static Node Settings() =>
        Grid(columns: [Auto, Star],
            Text("Settings").FontSize(20).Cell(0, 0).Span(columns: 2).TestId("title"),
            Text("Name").Cell(0, 1),
            Stack().Height(32).Cell(1, 1).TestId("name-field"),
            Text("E-mail address").Cell(0, 2),
            Stack().Height(32).Cell(1, 2).TestId("mail-field")
        ).Gap(columns: 12, rows: 8).AlignItems(Align.Start, Align.Center);
    // endsnippet: cells

    // snippet: form
    public static Node Profile() =>
        Grid(columns: [Auto, Star],
            Text("Name").FontSize(12).TestId("name-label"),
            TextField("Ada").FontSize(16).TestId("name"),
            Text("E-mail address").FontSize(12).TestId("mail-label"),
            TextField("ada@example.com").FontSize(16).TestId("mail")
        ).Gap(columns: 12, rows: 8).AlignItems(Align.Stretch, Align.Baseline);
    // endsnippet: form

    // snippet: wrap
    public static Node Tags(string[] tags) =>
        Wrap(
            For(() => tags, tag => tag, tag => Stack(Text(tag)).Padding(8, 2))
        ).Gap(items: 8, lines: 4).Width(200);
    // endsnippet: wrap

    // snippet: overflow-row
    public static Node Filters(string[] tags, Action<string> open) =>
        OverflowRow(() => tags, tag => tag, tag => Stack(Text(tag)).Padding(8, 2),
            row => Text(() => $"+{row.OverflowedCount}").MenuFlyout(
                () => [.. row.GetOverflowedItems().Select(tag => MenuFlyoutItem(tag, () => open(tag)))])
        ).Gap(8);
    // endsnippet: overflow-row

    // snippet: viewbox
    public static Node ScaledBadge() =>
        Viewbox(
            Stack(Text("Hi")).Width(80).Height(40).TestId("inner")
        ).Stretch(Stretch.Uniform).Width(160).Height(120).TestId("viewbox");
    // endsnippet: viewbox

    // snippet: relative
    public static Node AnchoredToolbar()
    {
        StackLayout icon = Stack().Width(24).Height(24).AlignStartWithPanel().AlignVerticalCenterWithPanel().TestId("icon");
        StackLayout action = Stack().Width(48).Height(24).AlignEndWithPanel().AlignVerticalCenterWithPanel().TestId("action");
        StackLayout title = Stack().Height(24).EndOf(icon).StartOf(action).AlignVerticalCenterWithPanel().TestId("title");
        return RelativePanel(icon, title, action).ColumnGap(8).Width(240).Height(40);
    }
    // endsnippet: relative

    // snippet: absolute
    public static Node PinnedCanvas() =>
        Absolute(
                Stack(Text("Banner")).Height(28).Start(12).End(12).Top(12).TestId("banner"),
                Stack(Text("Corner")).Width(72).Height(28).End(12).Bottom(12).ZIndex(2).TestId("corner"),
                Stack(Text("Placed")).Width(80).Height(28).At(16, 48).ZIndex(1).TestId("placed"))
            .Width(240)
            .Height(140)
            .Clip();
    // endsnippet: absolute
}
