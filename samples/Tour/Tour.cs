using Fuju;
using Fuju.Imaging;
using static Fuju.UI;

namespace TourSample;

/// <summary>
/// A small application that uses what a real one does: text in several scripts, text fields, a scrolling list, raster
/// images, a popup and a second window. The end-to-end tests of each platform drive it.
/// </summary>
sealed partial class Tour : Component
{
    /// <summary>The scripts the text line shows: Latin, Hebrew, Arabic, CJK, Japanese, Thai and emoji.</summary>
    public const string Scripts = "Fuju שלום مرحبا 文字 日本語 สวัสดี \U0001F600";

    private static readonly int[] s_rows = Enumerable.Range(1, 60).ToArray();

    [State] public partial int Count { get; set; }

    [State] public partial string Name { get; set; } = "";

    [State] public partial bool MenuOpen { get; set; }

    [State] public partial bool SettingsOpen { get; set; }

    [State] public partial string Chosen { get; set; } = "nothing";

    /// <summary>The nodes the tests find their way by.</summary>
    public Node? ChosenLabel, CountLabel, Plus, NameField, Greeting, Rows, Picture, MenuButton, SettingsButton;

    protected override Node Build()
    {
        CountLabel = Text(() => $"Clicked {Count} times").FontSize(20);
        Plus = Button("+", () => Count++);
        NameField = TextField(() => Name, v => Name = v).Placeholder("Your name").Width(220);
        Greeting = Text(() => Name.Length == 0 ? "Hello" : $"Hello, {Name}");
        Rows = List(() => s_rows, static i => i, static i => Text($"Row {i}").Padding(2)).Height(120).Width(160);
        Picture = Image(ImageSource.FromResource(typeof(Tour).Assembly, "TourSample.quadrants.png")).Width(48).Height(48);
        MenuButton = Button("Menu", () => { MenuOpen = !MenuOpen; });
        SettingsButton = Button("Settings", () => { SettingsOpen = true; });
        return Column(
            Text(Scripts).FontSize(18),
            Row(CountLabel, Plus).Gap(8),
            Row(NameField, Greeting).Gap(8),
            Row(Rows, Column(Picture, Image(ImageSource.FromResource(typeof(Tour).Assembly, "TourSample.quadrants.jpg")).Width(48).Height(48)).Gap(8)).Gap(12),
            Row(MenuButton, SettingsButton, ChosenLabel = Text(() => $"Chose {Chosen}")).Gap(8),
            ShowPopup(() => MenuOpen, () => Column(
                    Button("Open", () => Choose("open")),
                    Button("Save", () => Choose("save"))).Padding(8).Gap(4),
                new PopupOptions { Anchor = MenuButton, Direction = PopupDirection.Below, Dismissed = () => MenuOpen = false }),
            ShowWindow(() => SettingsOpen, new Window("Settings", new Size(260, 120), () =>
                    Column(Text("Settings"), Text(() => $"Count is {Count}")).Padding(16).Gap(8)),
                closed: () => SettingsOpen = false)
        ).Padding(16).Gap(12);
    }

    private void Choose(string what)
    {
        Chosen = what;
        MenuOpen = false;
    }
}
