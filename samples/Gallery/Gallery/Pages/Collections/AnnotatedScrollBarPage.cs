using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("annotated-scroll-bar", "Annotated scroll bar", PageGroup.Collections, Icon = nameof(FluentIcons.ArrowSort20Regular),
    Description = "WinUI's AnnotatedScrollBar: section labels placed along a vertical rail that jump a scrolling collection directly, with a floating detail callout while scrubbing the thumb.",
    Keywords = "annotated scrollbar sections labels jump scrubbing callout contacts")]
public sealed partial class AnnotatedScrollBarPage : Component
{
    protected override Node Build() => Column(
            Example<SectionJumpList>("annotated-scrollbar-sections", "Alphabetical contacts with section labels",
                "Click any letter along the rail to jump, or drag the thumb to scrub with a floating detail callout."),
            Example<TimelineScrubBar>("annotated-scrollbar-detail", "Custom detail callout formatting",
                "Use .DetailLabel(...) to customize the floating tooltip text from the current scroll offset."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class SectionJumpList : Component
    {
        public sealed record Contact(string Name, string Initial);

        private static readonly Contact[] Contacts = BuildContacts();
        private static readonly AnnotatedScrollBarLabel[] Labels = BuildLabels(Contacts);

        private static Contact[] BuildContacts()
        {
            string[] letters = ["A", "B", "C", "D", "F", "H", "L", "M", "P", "R", "S", "T", "W", "Z"];
            var list = new List<Contact>();
            foreach (string letter in letters)
            {
                for (int i = 1; i <= 6; i++)
                    list.Add(new Contact($"{letter}Contact {i}", letter));
            }

            return [.. list];
        }

        private static AnnotatedScrollBarLabel[] BuildLabels(Contact[] contacts)
        {
            var labels = new List<AnnotatedScrollBarLabel>();
            string? current = null;
            for (int i = 0; i < contacts.Length; i++)
            {
                if (contacts[i].Initial != current)
                {
                    current = contacts[i].Initial;
                    labels.Add(new AnnotatedScrollBarLabel(current, i * ListViewNode.DefaultItemHeight));
                }
            }

            return [.. labels];
        }

        protected override Node Build()
        {
            ListViewNode<Contact, string> listView = ListView(() => Contacts, c => c.Name, c =>
                    Row(
                        Text(c.Name).TextStyle(FluentTextStyles.Body),
                        Spacer(),
                        Text(c.Initial).TextStyle(FluentTextStyles.Caption).Foreground(FluentColors.TextFillColorSecondary))
                    .AlignItems(Align.Center))
                .Grow();
            listView.Items.ScrollBars(false);

            return Row(
                    listView,
                    AnnotatedScrollBar(listView, () => Labels))
                .AlignItems(Align.Stretch)
                .Height(260);
        }
    }

    [Example]
    public sealed partial class TimelineScrubBar : Component
    {
        private static readonly AnnotatedScrollBarLabel[] Years =
        [
            new("2020", 0f),
            new("2022", 400f),
            new("2024", 800f),
            new("2026", 1200f),
        ];

        protected override Node Build()
        {
            ScrollViewNode scroller = ScrollView(
                    Column(
                            Text("2020 Archives").Height(400),
                            Text("2022 Milestones").Height(400),
                            Text("2024 Releases").Height(400),
                            Text("2026 Current").Height(400))
                        .Width(280)
                        .Padding(12))
                .ScrollBars(false)
                .Grow();

            return Row(
                    scroller,
                    AnnotatedScrollBar(scroller, () => Years, labelAreaWidth: 56)
                        .DetailLabel(e => e.Text = $"Year {e.Text} · {(int)e.ScrollOffset} px"))
                .AlignItems(Align.Stretch)
                .Height(200);
        }
    }
}
