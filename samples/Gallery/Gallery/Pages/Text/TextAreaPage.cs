using System.Globalization;
using System.Text;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("text-area", "Text area and documents", PageGroup.Text, Icon = nameof(FluentIcons.TextDescription20Regular), Order = 3,
    Description = "Multi-line text entry: bound to a string, or editing a TextDocument in place, with line counts, undo and redo shared by every area that shows it, changes from code, read-only and unwrapped text, and a document of a hundred thousand lines.",
    Keywords = "text area multiline textarea document editor undo redo lines large read-only wrap")]
public sealed partial class TextAreaPage : Component
{
    protected override Node Build() => Column(
            Example<Bound>("text-area-bound", "A text area bound to a string", "Enter inserts a line break; the count below follows."),
            Example<Document>("text-area-document", "Two text areas over one TextDocument", "Type in either: both follow, and undo (from the keyboard or the buttons) undoes the last edit wherever it was made."),
            Example<ReadOnlyAndUnwrapped>("text-area-read-only", "Read-only, and without wrapping"),
            Example<Large>("text-area-large", "A large document", "A hundred thousand lines: only the lines in view are shaped."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Bound : Component
    {
        [State] public partial string Notes { get; set; } = "First line\nSecond line";

        protected override Node Build() => Column(
            TextArea(() => Notes, v => Notes = v).Header("Notes").Height(120).TestId("text-area-notes"),
            Text(() => $"{Notes.Length} characters, {Notes.Count(c => c == '\n') + 1} lines").TestId("text-area-count"))
            .Gap(8)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Document : Component
    {
        private readonly TextDocument _document = new("Shopping\n- bread\n- milk");

        protected override Node Build() => Column(
            Row(
                TextArea(_document).Height(140).Grow().AccessibleName("First view").TestId("text-area-first"),
                TextArea(_document).Height(140).Grow().AccessibleName("Second view"))
            .Gap(12),
            Row(
                Button("Undo", () => _document.Undo()).Enabled(() => _document.CanUndo).TestId("text-area-undo"),
                Button("Redo", () => _document.Redo()).Enabled(() => _document.CanRedo),
                Button("Add a line at the top", () => _document.Insert(0, "- eggs\n")).TestId("text-area-insert"),
                Text(() => $"{_document.LineCount} lines, {_document.Length} characters").TestId("text-area-lines"))
            .Gap(8)
            .AlignItems(Align.Center))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class ReadOnlyAndUnwrapped : Component
    {
        private const string Log = "2026-11-29 08:00:01 INFO  The gallery started on the first frame without a single allocation in the steady state.\n2026-11-29 08:00:02 WARN  This line is long on purpose, so that it runs past the edge and the area scrolls sideways instead of wrapping.";

        protected override Node Build() => Column(
                TextArea(Log).ReadOnly(true).Header("Read-only (select and copy)").Height(90),
                TextArea(Log).Wrap(false).Header("Without wrapping").Height(90),
                TextArea("Disabled").Header("Disabled").Height(60).Enabled(false))
            .Gap(16)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Large : Component
    {
        private TextDocument? _document;

        [State] public partial bool Loaded { get; set; }

        protected override Node Build() => Column(
            Show(() => !Loaded,
                () => Button("Make a document of 100,000 lines", () => Loaded = true).TestId("text-area-make-large"),
                () => Column(
                    TextArea(_document ??= new TextDocument(Lines(100_000))).Height(240).AccessibleName("Large document"),
                    Text(() => $"{_document.LineCount.ToString("N0", CultureInfo.InvariantCulture)} lines").TestId("text-area-large-lines"))
                    .Gap(8)
                    .AlignItems(Align.Stretch)))
            .AlignItems(Align.Stretch);

        private static string Lines(int count)
        {
            var text = new StringBuilder(count * 32);
            for (int i = 1; i <= count; i++)
                text.Append("Line ").Append(i.ToString(CultureInfo.InvariantCulture)).Append(" of the large document.").Append('\n');
            return text.ToString(0, text.Length - 1);
        }
    }
}
