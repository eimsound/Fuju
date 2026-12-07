using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Gallery.Pages;

[GalleryPage("home", "Fuju Gallery", PageGroup.Overview, Icon = nameof(FluentIcons.Home20Regular), Order = -1,
    Description = "Every control and capability of Fuju, each beside the code that produces it. Try some of them here; a card's link opens its page. Use the pane or search (Ctrl+F, Cmd+F on a Mac) to find the rest.",
    Keywords = "start welcome overview playground")]
public sealed partial class HomePage : Component
{
    private sealed record Track(string Id, string Title, string Artist);

    private static readonly Track[] Tracks =
    [
        new("1", "Morning Light", "The Lanterns"),
        new("2", "Paper Boats", "Mira Hale"),
        new("3", "Northbound", "Glass Harbour"),
        new("4", "Slow Tide", "Ana Brook"),
    ];

    private static readonly string[] Flavours = ["Vanilla", "Chocolate", "Strawberry", "Pistachio"];
    private static readonly string[] Views = ["Recent", "Shared", "Favourites"];

    private static readonly (VectorPath Icon, string Name)[] SomeIcons =
    [
        (FluentIcons.Home24Regular, "Home"), (FluentIcons.Search24Regular, "Search"), (FluentIcons.Mail24Regular, "Mail"),
        (FluentIcons.Calendar24Regular, "Calendar"), (FluentIcons.Camera24Regular, "Camera"), (FluentIcons.MusicNote224Regular, "Music"),
        (FluentIcons.Cloud24Regular, "Cloud"), (FluentIcons.Heart24Regular, "Heart"), (FluentIcons.Star24Regular, "Star"),
        (FluentIcons.Share24Regular, "Share"), (FluentIcons.Edit24Regular, "Edit"), (FluentIcons.Settings24Regular, "Settings"),
    ];

    [State] public partial int Clicks { get; set; }
    [State] public partial bool ByTen { get; set; }
    [State] public partial bool Email { get; set; } = true;
    [State] public partial bool Texts { get; set; }
    [State] public partial int Size { get; set; } = 1;
    [State] public partial bool WiFi { get; set; } = true;
    [State] public partial double Volume { get; set; } = 60;
    [State] public partial string Name { get; set; } = "";
    [State] public partial string Password { get; set; } = "";
    [State] public partial string? Flavour { get; set; } = "Pistachio";
    [State] public partial DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [State] public partial int View { get; set; }
    [State] public partial IReadOnlySet<string> Selected { get; set; } = new HashSet<string> { "2" };
    [State] public partial bool DetailsOpen { get; set; } = true;
    [State] public partial bool UpdateShown { get; set; } = true;
    [State] public partial string LastCommand { get; set; } = "Nothing chosen yet.";

    protected override Node Build() =>
        Masonry.Of(minimumColumnWidth: 300, gap: 12,
                Card("Buttons", "buttons", Column(
                        Row(
                                Button("Standard", Count),
                                AccentButton("Accent", Count),
                                SubtleButton("Subtle", Count))
                            .Gap(8),
                        Row(
                                ToggleButton("Count by ten", () => ByTen, v => ByTen = v),
                                HyperlinkButton("Hyperlink", Count))
                            .Gap(8),
                        Text(() => $"Count: {Clicks}").TextStyle(FluentTextStyles.BodyStrong).TestId("home-count"))
                    .Gap(12)),
                Card("Choices", "check-box", Column(
                        CheckBox("Email me the news", () => Email, v => Email = v),
                        CheckBox("Text me the news", () => Texts, v => Texts = v),
                        RadioButtons(() => Size, i => Size = i, "Small", "Medium", "Large"),
                        ToggleSwitch("Wi-Fi", () => WiFi, v => WiFi = v))
                    .Gap(12)),
                Card("Slider and progress", "slider", Column(
                        Slider(() => Volume, v => Volume = v).AccessibleName("Volume").TestId("home-volume"),
                        ProgressBar(() => Volume),
                        Row(
                                ProgressRing(() => Volume),
                                Text(() => $"{Volume:0} %"))
                            .Gap(16)
                            .AlignItems(Align.Center))
                    .Gap(16)
                    .AlignItems(Align.Stretch)),
                Card("Text and pickers", "text-field", Column(
                        TextField(() => Name, v => Name = v).Header("Name").Placeholder("Your name"),
                        PasswordBox(() => Password, v => Password = v).Header("Password"),
                        ComboBox(() => Flavour, v => Flavour = v, Flavours, "Pick a flavour").AccessibleName("Flavour"),
                        DatePicker(() => Date, v => Date = v).AccessibleName("Date"))
                    .Gap(12)
                    .AlignItems(Align.Stretch)),
                Card("List view", "list-view", Column(
                        SelectorBar(() => View, i => View = i, SelectorBarItem(Views[0]), SelectorBarItem(Views[1]), SelectorBarItem(Views[2])),
                        ListView(() => Tracks, t => t.Id, t =>
                                Row(
                                        Text(t.Title).TextStyle(FluentTextStyles.BodyStrong),
                                        Spacer(),
                                        Text(t.Artist).TextStyle(FluentTextStyles.Caption).Foreground(FluentColors.TextFillColorSecondary))
                                    .AlignItems(Align.Center)
                                    .Gap(12))
                            .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
                            .Height(176))
                    .Gap(8)
                    .AlignItems(Align.Stretch)),
                Card("Status", "info-bar", Column(
                        Show(() => UpdateShown, () => InfoBar(InfoBarSeverity.Success, "Saved", "Your changes are safe.",
                            () => UpdateShown, () => UpdateShown = false)),
                        Row(
                                Button("Show a toast", () => Toast.Show("Hello from Fuju.")),
                                Button("Bring back the bar", () => UpdateShown = true))
                            .Gap(8),
                        Expander("Details", () => Text("An expander keeps what is secondary out of the way until it is wanted.").Wrap(),
                            () => DetailsOpen, v => DetailsOpen = v))
                    .Gap(12)
                    .AlignItems(Align.Stretch)),
                Card("Icons", "icons", Wrap(SomeIcons.Select(i =>
                        (Node)Icon(i.Icon).Width(24).Height(24).AccessibleName(i.Name).ToolTip(i.Name)).ToArray())
                    .Gap(16, 16)),
                Card("Menus", "menus", Column(
                        Row(
                                DropDownButton("Sort by",
                                    MenuFlyoutItem("Name", () => LastCommand = "Sorted by name"),
                                    MenuFlyoutItem("Date", () => LastCommand = "Sorted by date"),
                                    MenuFlyoutItem("Size", () => LastCommand = "Sorted by size")),
                                SplitButton("Paste", () => LastCommand = "Pasted",
                                    MenuFlyoutItem("Paste as text", () => LastCommand = "Pasted as text"),
                                    MenuFlyoutItem("Paste and match style", () => LastCommand = "Pasted, matching the style")))
                            .Gap(8),
                        Text(() => LastCommand).Color(FluentColors.TextFillColorSecondary))
                    .Gap(12)));

    private void Count() => Clicks += ByTen ? 10 : 1;

    /// <summary>A card of controls to try: its title, a link to the page that shows them all with their code, and the controls.</summary>
    private static Node Card(string title, string pageId, Node content)
    {
        AppState state = AppState.Get();
        return Column(
                Row(
                        Text(title).TextStyle(FluentTextStyles.BodyStrong).Heading(3),
                        Spacer(),
                        HyperlinkButton("Open page", () => state.Navigate(pageId)).AccessibleName("Open the " + PageRegistry.Find(pageId)!.Title + " page"))
                    .AlignItems(Align.Center),
                content)
            .Gap(12)
            .Padding(16)
            .Background(GalleryTokens.ExampleBackground)
            .Border(1, GalleryTokens.PageBorder)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .AlignItems(Align.Stretch)
            .TestId("card:" + pageId);
    }

    /// <summary>
    /// Cards in columns, as many as fit at <c>minimumColumnWidth</c>, that share the width; each card goes to the
    /// column that is shortest so far, so that the columns end close together and leave no holes.
    /// </summary>
    private sealed class Masonry : Layout
    {
        private float _minimumColumnWidth;
        private float _gap;

        public static Masonry Of(float minimumColumnWidth, float gap, params Node[] cards)
        {
            var masonry = new Masonry { _minimumColumnWidth = minimumColumnWidth, _gap = gap };
            foreach (Node card in cards)
                masonry.AddChild(card);
            return masonry;
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            float width = constraints.HasBoundedWidth ? constraints.MaxWidth : _minimumColumnWidth;
            int columns = Math.Clamp((int)((width + _gap) / (_minimumColumnWidth + _gap)), 1, Math.Max(1, children.Count));
            float columnWidth = (width - _gap * (columns - 1)) / columns;
            Span<float> heights = stackalloc float[columns];
            for (int i = 0; i < children.Count; i++)
            {
                int shortest = 0;
                for (int c = 1; c < columns; c++)
                {
                    if (heights[c] < heights[shortest])
                        shortest = c;
                }

                Size size = children[i].Measure(new Constraints(columnWidth, columnWidth, 0, float.PositiveInfinity));
                children[i].Place(shortest * (columnWidth + _gap), heights[shortest]);
                heights[shortest] += size.Height + _gap;
            }

            float height = 0;
            foreach (float h in heights)
                height = MathF.Max(height, h);
            return new Size(width, MathF.Max(0, height - _gap));
        }
    }
}
