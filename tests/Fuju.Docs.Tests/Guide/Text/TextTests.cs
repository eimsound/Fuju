using Fuju;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Typography;
using static Fuju.UI;

namespace TextGuide.Tests;

[TestClass]
public sealed class TextTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Inbox()))
        {
            ui.Find<Inbox>().Unread = 3;
            ui.RunUntilIdle();
            Assert.AreEqual("3 unread", ui.FindByTestId<TextNode>("unread").Content);
        }

        using (var ui = UITest.Mount(() => new Fonts(), new TestOptions { TextSystem = new TestTextSystem { Runs = [] } }))
            Assert.AreEqual(28, ui.FindByText("Settings").TextSize);

        var scoresText = new TestTextSystem { Runs = [] };
        using (var ui = UITest.Mount(() => new Scores(), new TestOptions { TextSystem = scoresText }))
            Assert.IsTrue(scoresText.Runs.Exists(r => r.Features?.ValueOf("tnum") == 1 && r.Features.ValueOf("smcp") == 1));

        var fontText = new TestTextSystem();
        using (var ui = UITest.Mount(() => new Welcome(), new TestOptions { TextSystem = fontText }))
            _ = AppFonts.Brand;

        using (var ui = UITest.Mount(() => new Greetings(), new TestOptions { TextSystem = new TestTextSystem { Runs = [] } }))
            Assert.IsNotEmpty(ui.FindAll<TextNode>());

        using (var ui = UITest.Mount(() => CountBadge.Count(7)))
        {
            Rect badge = ui.FindByTestId("count").BoundsInWindow, digits = ui.FindByText("7").BoundsInWindow;
            Assert.AreEqual(badge.Y + (badge.Height / 2), digits.Y + (digits.Height / 2), 0.51f);
        }

        using (var ui = UITest.Mount(() => new Price(12.5m)))
            Assert.IsNotEmpty(ui.FindAll<TextNode>());

        using (var ui = UITest.Mount(() => new MapLabels()))
            Assert.AreEqual(3, ui.FindByText("Harbour Street").TextStroke.Width);

        using (var ui = UITest.Mount(() => new ShapedTitle("Title", "Roboto", "Bold Italic") { Tracking = 2 }, new TestOptions { PaintsIntoSink = true }))
        {
            string painted = ui.Window.RecordingSink!.Describe(ui.Find<ShapedTitle>());
            Assert.AreEqual(2, painted.Split("DrawPath").Length - 1, "filled and stroked");
        }

        using (var ui = UITest.Mount(() => new Inherited()))
            Assert.AreEqual(12, ui.FindByText("Caption one").TextSize);

        using (var ui = UITest.Mount(() => new Justified()))
            Assert.IsGreaterThan(2, ui.FindByText("A paragraph set flush with both edges, as in a book or a newspaper column: its last line stays at the start.").LineCount);

        using (var ui = UITest.Mount(() => new Wrapping()))
            Assert.IsTrue(ui.FindByText("A long title cut short with an ellipsis").IsTrimmed);

        using (var ui = UITest.Mount(() => new Notice()))
        {
            ui.Tab();
            ui.Press(Key.Enter);
            Assert.AreEqual(1, ui.Find<Notice>().Opened);
        }

        using (var ui = UITest.Mount(() => new SearchableText("Fuju draws text."), new Size(400, 300)))
        {
            ui.Find<SearchableText>().Query = "DRAWS";
            ui.Click(ui.FindByText("Find"));
            Assert.AreEqual("draws", SelectionArea.Of(ui.FindByText("Fuju draws text."))!.GetText());
        }

        string opened = "";
        using (var ui = UITest.Mount(() => new Sources(address => opened = address, _ => { })))
        {
            ui.Tab();
            ui.Press(Key.Enter);
            Assert.AreEqual("https://example.org/guide", opened);
        }

        using (var ui = UITest.Mount(() => new Answer()))
        {
            ui.Find<Answer>().Receive("Hello ");
            ui.Find<Answer>().Cite("Source", () => { });
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new InstallHint()))
            ui.Find<TextNode>();

        using (var ui = UITest.Mount(() => new SaveHint()))
        {
            ui.Click(ui.FindByText("Undo"));
            Assert.AreEqual(1, ui.Find<SaveHint>().Undone);
        }

        using (var ui = UITest.Mount(() => new ErrorDetails()))
            ui.Tab();

        using (var ui = UITest.Mount(() => new ReleaseNotes(), new Size(400, 400)))
        {
            ui.Drag(ui.FindByText("Version 2"), ui.FindByText("Copy any part of these notes as one piece of text."));
            ui.PressShortcut(Key.FromCodePoint('c'));
        }

        using (var ui = UITest.Mount(() => new Palette()))
            _ = SelectionArea.Of(ui.FindByText("Accent"))!.GetText();

        using (var ui = UITest.Mount(() => new Recipe()))
        {
            SelectionArea area = SelectionArea.Of(ui.FindByText("Ingredients"))!;
            area.SelectAll();
            Assert.IsTrue(area.Copy());
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new Note("Shopping", "Eggs and flour.")))
            _ = SelectionArea.Of(ui.FindByText("Shopping"))!.GetText();

        using (var ui = UITest.Mount(() => new NotesPage()))
            _ = SelectionArea.Of(ui.FindByText("Today"))!.GetText();

        var messages = new StateList<ChatMessage>();
        for (int i = 0; i < 10; i++)
            messages.Add(new ChatMessage(i, "Ada", "Message " + i));
        using (var ui = UITest.Mount(() => new Conversation(messages), new Size(300, 300)))
        {
            ui.Click(ui.FindByText("Message 0"));
            ui.PressShortcut(Key.FromCodePoint('a'));
            ui.PressShortcut(Key.FromCodePoint('c'));
        }

        using (var ui = UITest.Mount(() => new Mixed(), new TestOptions { TextSystem = new TestTextSystem { Runs = [] } }))
            Assert.AreEqual(TextDirection.RightToLeft, ui.FindByText("123").ReadingDirection);

        using (var ui = UITest.Mount(() => new Reactions(), new TestOptions { TextSystem = new TestTextSystem { ColorGlyphs = true } }))
        {
            ui.Focus(ui.FindByTestId<TextEditorNode>("message"));
            ui.Press(Key.FromNamed(NamedKey.End));
            ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
        }

        TextNode revealText = null!;
        using (var ui = UITest.Mount(() => Column(revealText = Text("Words appear one by one").Wrap().Width(80))))
        {
            revealText.Reveal(0, revealText.Content.Length, Staggers.WordByWord);
            ui.RunAnimations();
            revealText.Reveal(0, revealText.Content.Length, Staggers.LineByLine);
            ui.RunAnimations();
            revealText.Reveal(0, revealText.Content.Length, new DropIn());
            ui.RunAnimations();
            Assert.IsFalse(revealText.HasActiveEffects);
        }
    }
}
