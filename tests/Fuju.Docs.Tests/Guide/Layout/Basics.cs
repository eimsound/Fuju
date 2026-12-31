using Fuju;
using static Fuju.UI;

namespace LayoutGuide;

public static class Basics
{
    // snippet: toolbar
    public static Node Toolbar(Action save) =>
        Row(
            Text("Untitled document"),
            Spacer(),
            Button("Save", save).TestId("save")
        ).Gap(8).Padding(start: 12, top: 8, end: 12, bottom: 8).AlignItems(Align.Center);
    // endsnippet: toolbar

    // snippet: form
    public static Node Form() =>
        Column(
            Text("Sign in").FontSize(20),
            Stack().Height(32).TestId("field"),
            Button("Continue", () => { }).AlignSelf(Align.End).TestId("continue")
        ).Gap(12).Padding(16).AlignItems(Align.Stretch);
    // endsnippet: form

    // snippet: baseline
    public static Node NameRow() =>
        Row(
            Icon(Glyphs.Search).Width(16).Height(16).TestId("icon"),
            Text("Name").TestId("label"),
            TextField("Ada").TestId("field"),
            Button("Save", () => { }).TestId("save")
        ).Gap(8).AlignItems(Align.Baseline);
    // endsnippet: baseline

    // snippet: last-baseline
    public static Node OrderRow() =>
        Row(
            Text("Two tickets\nand a programme").AlignSelf(Align.LastBaseline).TestId("order"),
            Text("48.00").FontSize(20).TestId("total")
        ).Gap(12).AlignItems(Align.Baseline);
    // endsnippet: last-baseline

    // snippet: header
    public static Node Header(Action close) =>
        Row(
            Row(Icon(Glyphs.InfoBadge).Width(16).Height(16).TestId("header-icon"), Text("Saved").TestId("header-title"))
                .Gap(12).AlignItems(Align.Baseline).AlignSelf(Align.Start).Grow(),
            Stack(Icon(Glyphs.Close)).AlignItems(Align.Center).Width(32).Height(32).Clickable(close).TestId("close")
        ).AlignItems(Align.Baseline);
    // endsnippet: header

    // snippet: justify
    public static Node Pager() =>
        Column(
            Text("Results"),
            Row(
                Button("Previous", () => { }).TestId("previous"),
                Text("Page 2 of 7"),
                Button("Next", () => { }).TestId("next")
            ).Justify(Justify.SpaceBetween).AlignItems(Align.Center).AlignSelf(Align.Stretch)
        );
    // endsnippet: justify

    // snippet: grow
    public static Node Split() =>
        Row(
            Stack().Grow(1).TestId("list"),
            Stack().Grow(2).TestId("detail"),
            Stack().Width(48).TestId("rail")
        );
    // endsnippet: grow

    // snippet: stack
    public static Node Badge() =>
        Stack(
            Stack().Width(40).Height(40).TestId("avatar"),
            Stack().Width(10).Height(10).AlignSelf(Align.End, Align.Start).TestId("dot")
        );
    // endsnippet: stack
}
