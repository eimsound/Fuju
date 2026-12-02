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
