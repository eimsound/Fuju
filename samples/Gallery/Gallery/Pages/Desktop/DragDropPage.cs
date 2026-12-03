using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("drag-drop", "Drag and drop", PageGroup.Desktop, Icon = nameof(FluentIcons.ArrowMove20Regular),
    Description = "System drag and drop: drop targets for files, text and links with enter, over, leave and drop handlers and a DragOver style; drag sources of text and of the application's own objects, to other applications and between the gallery's windows.",
    Keywords = "drag drop drop target drag source files text url finder explorer nautilus dolphin custom format between windows")]
public sealed partial class DragDropPage : Component
{
    protected override Node Build() => Column(
            SystemNote("Desktop, iPad and multi-window Android", WindowHost.Current?.CanOpenWindows ?? !IsMobile,
                "The second window opens where this system opens second windows: macOS, Windows, Linux, an iPad, and Android showing applications side by side. On iOS and Android a long press lifts a drag source."),
            Example<DropZone>("drag-drop-target", "A drop target", "Drag files from Finder, Explorer or the file manager, text from an editor, or a link from a browser. Hold Option or Ctrl to change copy into move or link where the source allows."),
            Example<Sources>("drag-drop-source", "Drag sources", "Drag the text into an editor or onto the drop target above; drag a card onto the drop zone of the second window, or back."),
            Example<TwoWindows>("drag-drop-windows", "Between two windows", "Open the second window and drag cards between it and this page: a drop within the application reads the object directly."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    /// <summary>The application's own format for cards.</summary>
    public static readonly DataFormat CardFormat = DataFormat.Custom("dev.fuju.gallery.card");

    /// <summary>A surface to drop on.</summary>
    public static Node Zone(string text, Func<string> status) =>
        Column(Text(text).TextStyle(FluentTextStyles.BodyStrong), Text(status).Wrap().Color(FluentColors.TextFillColorSecondary))
            .Gap(8)
            .Padding(24)
            .MinHeight(120)
            .Background(FluentColors.SubtleFillColorSecondary)
            .Border(1, FluentColors.ControlStrongStrokeColorDefault)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .DragOver(s => s.Background(FluentColors.AccentFillColorSecondary).BorderColor(FluentColors.AccentFillColorDefault).Foreground(FluentColors.TextOnAccentFillColorPrimary));

    [Example]
    public sealed partial class DropZone : Component
    {
        [State] public partial string Status { get; set; } = "Nothing dropped yet";

        protected override Node Build() =>
            Zone("Drop files, text or a link here", () => Status)
                .DropTarget(DragEffects.Copy | DragEffects.Move | DragEffects.Link, DataFormat.Files, DataFormat.Text, DataFormat.Url)
                .OnDragEnter(e => Status = "A drag is over me: " + Describe(e.Effect))
                .OnDragOver(e => Status = "Over me at " + e.LocalPosition.X.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ", " + e.LocalPosition.Y.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ": " + Describe(e.Effect))
                .OnDragLeave(() => Status = "The drag left")
                .OnDrop(async e =>
                {
                    if (e.Data.Contains(DataFormat.Files) && await e.Data.GetFilesAsync() is { } files)
                        Status = "Dropped " + files.Length + (files.Length == 1 ? " file: " : " files: ") + string.Join(", ", files.Select(f => f.Name));
                    else if (e.Data.Contains(DataFormat.Url) && await e.Data.GetUrlAsync() is { } url)
                        Status = "Dropped a link: " + url;
                    else if (await e.Data.GetTextAsync() is { } text)
                        Status = "Dropped text: " + text;
                })
                .TestId("drag-drop-zone");

        private static string Describe(DragEffects effect) =>
            effect == DragEffects.Copy ? "copy" : effect == DragEffects.Move ? "move" : effect == DragEffects.Link ? "link" : "refused";
    }

    [Example]
    public sealed partial class Sources : Component
    {
        [State] public partial string Status { get; set; } = "Drag one of these";

        protected override Node Build() => Column(
                Row(
                    Text("Drag this text out")
                        .Padding(12, 8)
                        .Background(FluentColors.ControlFillColorDefault)
                        .Border(1, FluentColors.ControlStrokeColorDefault)
                        .CornerRadius(FluentMetrics.ControlCornerRadius)
                        .Cursor(CursorShape.Grab)
                        .DragSource(() => new DragContent { Text = () => "Text dragged out of Fuju Gallery", AllowedEffects = DragEffects.Copy },
                            r => Status = r.IsCancelled ? "Nobody took the text" : "The text was taken")
                        .TestId("drag-drop-text-source"),
                    Text("Drag a link")
                        .Padding(12, 8)
                        .Background(FluentColors.ControlFillColorDefault)
                        .Border(1, FluentColors.ControlStrokeColorDefault)
                        .CornerRadius(FluentMetrics.ControlCornerRadius)
                        .Cursor(CursorShape.Grab)
                        .DragSource(() => new DragContent { Url = () => "https://github.com/microsoft/fluentui-system-icons", Text = () => "Fluent UI System Icons" }))
                .Gap(12),
                Text(() => Status).Color(FluentColors.TextFillColorSecondary).TestId("drag-drop-source-status"))
            .Gap(12);
    }

    /// <summary>A card the two windows move between them.</summary>
    public sealed record Card(int Id, string Title);

    [Example]
    public sealed partial class TwoWindows : Component
    {
        [State] public partial bool Open { get; set; }

        private readonly StateList<Card> _here = new([new Card(1, "Draft the report"), new Card(2, "Review the gallery"), new Card(3, "Book the room")]);
        private readonly StateList<Card> _there = new();

        protected override Node Build() => Column(
                ToggleSwitch("Second window", () => Open, v => Open = v).TestId("drag-drop-windows-switch"),
                Board("This window", _here, _there).TestId("drag-drop-here"),
                ShowWindow(() => Open,
                    new Window("Drop cards here", new Size(360, 320), () => Board("The second window", _there, _here).Padding(16)),
                    closed: () => Open = false))
            .Gap(12);

        /// <summary>A list of cards that takes cards from the other list.</summary>
        private static Node Board(string title, StateList<Card> cards, StateList<Card> other) =>
            Column(
                    Text(title).TextStyle(FluentTextStyles.BodyStrong),
                    For(() => cards, c => c.Id, c => Text(c.Title)
                        .Padding(12, 8)
                        .Background(FluentColors.CardBackgroundFillColorDefault)
                        .Border(1, FluentColors.CardStrokeColorDefault)
                        .CornerRadius(FluentMetrics.ControlCornerRadius)
                        .Cursor(CursorShape.Grab)
                        .DragSource(() => new DragContent { Text = () => c.Title, AllowedEffects = DragEffects.Move }.Add(CardFormat, () => c),
                            r => { if (r.Effect == DragEffects.Move) cards.Remove(c); })
                        .TestId("card:" + c.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))),
                    Text(() => cards.Count == 0 ? "Drop cards here" : "").Color(FluentColors.TextFillColorSecondary))
                .Gap(8)
                .Padding(12)
                .MinHeight(160)
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(FluentMetrics.OverlayCornerRadius)
                .DropTarget(DragEffects.Move, CardFormat)
                .OnDragEnter(e => { if (e.Data.GetLocal(CardFormat) is Card card && cards.Contains(card)) e.Effect = DragEffects.None; })
                .OnDrop(e => { if (e.Data.GetLocal(CardFormat) is Card card && !cards.Contains(card)) cards.Add(card); })
                .DragOver(s => s.Background(FluentColors.AccentFillColorSecondary));
    }
}
