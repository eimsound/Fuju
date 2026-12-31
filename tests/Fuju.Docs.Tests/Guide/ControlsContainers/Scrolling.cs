using Fuju;
using static Fuju.UI;

namespace ControlsContainers;

// snippet: scroll
public sealed class LongPage : Component
{
    protected override Node Build()
    {
        Node end = Text("The end").TestId("end");
        ScrollViewNode scroll = ScrollView(Column(Text("The start"), Spacer().Height(2000), end)).Grow();
        return Column(
            Row(
                Button("Go to the end", () => Scroller.BringIntoView(end)),
                Button("Back to the top", () => scroll.ScrollTo(0, 0, animate: true))
            ).Gap(8),
            scroll
        ).Gap(8).Padding(16);
    }
}
// endsnippet: scroll

// snippet: scroll-offset
public sealed partial class Article(Signal<Point> place) : Component
{
    // Opens where the reader left it: the signal lives longer than the page.
    protected override Node Build() =>
        ScrollView(Column(Text("The start"), Spacer().Height(2000), Text("The end")))
            .ScrollOffset(() => place.Value, at => place.Value = at);
}
// endsnippet: scroll-offset

// snippet: list-offset
public sealed partial class Inbox(List<string> subjects, Signal<Point> place) : Component
{
    protected override Node Build() =>
        List(() => subjects, subject => subject, subject => Text(subject).Padding(8))
            .ScrollOffset(() => place.Value, at => place.Value = at);
}
// endsnippet: list-offset

// snippet: list
public sealed class Contacts(List<string> names) : Component
{
    protected override Node Build()
    {
        ListNode<string, string> list = List(() => names, name => name, name => Text(name).Padding(8)).Grow();
        return Column(Button("Jump to Zoe", () => list.ScrollToItem("Zoe")), list);
    }
}
// endsnippet: list

// snippet: program-only
public sealed class Steps : Component
{
    private int _shown;

    protected override Node Build()
    {
        Node[] steps = [Text("Your name").Width(300), Text("Your address").Width(300), Text("Done").Width(300)];
        ScrollViewNode strip = ScrollView(Row(steps), ScrollAxes.Horizontal).UserScrollEnabled(false).Width(300);
        return Column(
            strip,
            Button("Next", () => strip.ScrollIntoView(steps[_shown = Math.Min(_shown + 1, steps.Length - 1)], ScrollAlignment.Start)));
    }
}
// endsnippet: program-only
