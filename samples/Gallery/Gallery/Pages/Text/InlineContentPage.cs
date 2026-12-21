using Fuju.Input;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("inline-content", "Inline code and objects", PageGroup.Text, Icon = nameof(FluentIcons.Code20Regular), Order = 7,
    Description = "Spans with a background and padding, as inline code is drawn, wrapped across lines and mixed with right-to-left text; and nodes placed in running text: icons, a button and a badge, aligned on the baseline, centred or at the line's edges, selected and copied as one character.",
    Keywords = "inline code background padding corner radius span highlight inline object icon image button badge baseline alignment selection copy alternative text fffc mention chip token autocomplete")]
public sealed partial class InlineContentPage : Component
{
    protected override Node Build() => Column(
            Note("A span's background is drawn under its text and links, with its padding inside, and the selection is drawn over it. An inline object is a node that is one character of the text: lines break around it and grow to fit it, and copying gives its alternative text."),
            Example<Mentions>("inline-mentions", "Mention someone", "Type @ and part of a name. Pick a person with the arrow keys and Enter or click a name. Try both Sams, open their profiles, remove one and undo. Send shows a copy of the message here."),
            Example<InlineCode>("inline-code", "Inline code", "Change the width: a span that wraps draws a box on each line, with its padding only at its two ends."),
            Example<Highlights>("inline-highlights", "Backgrounds and right-to-left text", "A span that right-to-left text splits draws one box per piece. The colours are tracked: the button changes them without laying the text out again."),
            Example<Objects>("inline-objects", "Inline objects", "An icon centred on the text, a button on the baseline, and a badge whose own text sits on the line's baseline. Select across them and copy: each gives its alternative text."),
            Example<Alignments>("inline-alignments", "Alignments", "A tall box sets the line's height; the small boxes are placed on the baseline, raised from it, centred, at the top and at the bottom."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Mentions : Component
    {
        public sealed record Person(string Id, string Name, string Team);

        private static readonly Person[] People = [new("s1", "Sam", "Design"), new("s2", "Sam", "Engineering"), new("a1", "Ada", "Support")];
        private readonly InlineDocument _draft = new();
        private TextEditorNode _box = null!;
        private int _start, _caret, _version;

        [State] public partial Person[] Matches { get; set; } = [];
        [State] public partial int Selected { get; set; }
        [State] public partial string Profile { get; set; } = "";
        [State] public partial InlineFragment Sent { get; set; } = InlineFragment.Empty;

        protected override Node Build()
        {
            _box = TextArea(_draft, item => Row(
                    Name(item.Token),
                    SubtleButton("×", () => item.TryRemove()).Enabled(() => item.CanRemove)
                        .AccessibleName($"Remove {item.Token.AlternativeText}"))
                .Background(FluentColors.SubtleFillColorSecondary).CornerRadius(8))
                .Placeholder("Write a message or type @").AccessibleName("Message")
                .OnEditStateChanged(Suggest).OnKeyDown(Choose)
                .OnFocusChanged(focused => { if (!focused) Matches = []; })
                .Height(96).TestId("mentions-draft");
            return Column(
                    _box,
                    ShowPopup(() => Matches.Length > 0, () => Column(
                        Dynamic(() => Column(Matches.Select((person, index) =>
                        {
                            string label = $"{person.Name} · {person.Team}";
                            return index == Selected ? AccentButton(label, () => Accept(person)) : SubtleButton(label, () => Accept(person));
                        }).ToArray()).AlignItems(Align.Stretch)))
                        .Padding(4).Background(FlyoutStyles.Background).Border(1, FlyoutStyles.Border).CornerRadius(FluentMetrics.OverlayCornerRadius),
                        new PopupOptions
                        {
                            AnchorRect = () => _box.CaretBoundsInWindow, Gap = 4, TakesKeyboard = false,
                            Dismissed = () => Matches = [],
                        }),
                    Row(AccentButton("Send", Send).Enabled(() => _draft.Length > 0 && !_draft.IsComposing).TestId("mentions-send"),
                        Text(() => Profile).TestId("mentions-profile")).Gap(12).AlignItems(Align.Center),
                    Dynamic(() => Text(Sent, Name).Wrap().Selectable().TestId("mentions-message")))
                .Gap(8).AlignItems(Align.Stretch);
        }

        private Node Name(InlineToken token)
        {
            var person = (Person)token.Value;
            return SubtleButton(token.AlternativeText, () => Profile = $"{person.Name} · {person.Team} ({person.Id})")
                .AccessibleName($"Show {person.Name} from {person.Team}");
        }

        private void Suggest(TextEditorNode editor)
        {
            Matches = [];
            (int anchor, int caret) = editor.Selection;
            if (_draft.IsComposing || !editor.IsFocused || anchor != caret)
                return;
            string prefix = _draft.GetText(Math.Max(0, caret - 32), caret);
            int at = prefix.LastIndexOf('@');
            if (at < 0 || (at > 0 && !char.IsWhiteSpace(prefix[at - 1])))
                return;
            _start = caret - prefix.Length + at;
            _caret = caret;
            _version = _draft.Version;
            Selected = 0;
            string query = prefix[(at + 1)..];
            Matches = People.Where(p => p.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        private void Choose(KeyEventArgs e)
        {
            if (_draft.IsComposing || Matches.Length == 0)
                return;
            if (e.Key == NamedKey.ArrowUp || e.Key == NamedKey.ArrowDown)
                Selected = (Selected + (e.Key == NamedKey.ArrowUp ? -1 : 1) + Matches.Length) % Matches.Length;
            else if (e.Key == NamedKey.Enter)
                Accept(Matches[Selected]);
            else if (e.Key == NamedKey.Escape)
                Matches = [];
            else
                return;
            e.Handled = true;
        }

        private void Accept(Person person)
        {
            if (_box.IsFocused && !_draft.IsComposing && _draft.Version == _version && _box.Selection == (_caret, _caret))
                _box.TryReplaceToken(_start, _caret, new InlineToken(person, "@" + person.Name));
        }

        private void Send()
        {
            if (_draft.IsComposing)
                return;
            Sent = _draft.GetFragment();
            _draft.TryReset();
        }
    }

    [Example]
    public sealed partial class InlineCode : Component
    {
        private static readonly FontFamily Mono = new("Cascadia Mono", "Consolas", "Menlo", "DejaVu Sans Mono");

        private static TextSpan Code(string text) =>
            Span(text).Font(Mono)
                .Color(FluentColors.InlineCodeForeground)
                .Background(FluentColors.InlineCodeBackground)
                .CornerRadius(4)
                .Padding(4);

        protected override Node Build() => Text(
                Span("Install the package with "),
                Code("dotnet add package Fuju"),
                Span(", then call "),
                Code("App.Run(new MainWindow())"),
                Span(" from "),
                Code("Main"),
                Span(". A long command such as "),
                Code("dotnet publish -c Release -r osx-arm64 -p:PublishAot=true"),
                Span(" wraps like any other text."))
            .Wrap()
            .Selectable();
    }

    [Example]
    public sealed partial class Highlights : Component
    {
        // Ours: two translucent highlighter colours for the example, a yellow and a teal.
        private static readonly Color Yellow = Color.Argb(0x66FFB900);
        private static readonly Color Teal = Color.Argb(0x6600B7C3);

        [State] public partial bool Warm { get; set; }

        protected override Node Build() => Column(
                Text(
                    Span("The words "),
                    Span("שלום עולם mean hello world").Background(() => Warm ? Yellow : Teal).CornerRadius(3).Padding(2),
                    Span(" in Hebrew."))
                    .Wrap()
                    .Selectable(),
                Button("Change the colour", () => Warm = !Warm))
            .Gap(12)
            .AlignItems(Align.Start);
    }

    [Example]
    public sealed partial class Objects : Component
    {
        [State] public partial int Undone { get; set; }

        protected override Node Build() => Column(
                Text(
                    Span("Press "),
                    InlineObject(Icon(FluentIcons.Save20Regular).Width(16).Height(16), "Save").Alignment(InlineAlignment.Center),
                    Span(" to keep your changes, or "),
                    InlineObject(Button("Undo", () => Undone++), "Undo"),
                    Span(" them. This build is "),
                    InlineObject(Text("PREVIEW").FontSize(10).FontWeight(600).Color(FluentColors.TextOnAccentFillColorPrimary)
                        .Padding(6, 2).Background(FluentColors.AccentFillColorDefault).CornerRadius(4), "preview"),
                    Span(".")).Wrap().Selectable(),
                Text(() => $"Undone {Undone} times").Color(FluentColors.TextFillColorSecondary))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Alignments : Component
    {
        private static Node Box(float size) =>
            Column().Width(size).Height(size).Background(FluentColors.AccentFillColorDefault).CornerRadius(2);

        protected override Node Build() => Text(
                Span("Tall "),
                InlineObject(Box(40), "tall"),
                Span(" baseline "),
                InlineObject(Box(10), "baseline"),
                Span(" raised "),
                InlineObject(Box(10), "raised").BaselineOffset(6),
                Span(" centre "),
                InlineObject(Box(10), "centre").Alignment(InlineAlignment.Center),
                Span(" top "),
                InlineObject(Box(10), "top").Alignment(InlineAlignment.Top),
                Span(" bottom "),
                InlineObject(Box(10), "bottom").Alignment(InlineAlignment.Bottom))
            .Wrap()
            .Selectable();
    }
}
