using Fuju;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace TextGuide.Tests;

[TestClass]
public sealed class TextTests
{
    [TestMethod]
    public void ATrackedLabelFollowsItsState()
    {
        using var ui = UITest.Mount(() => new Inbox());
        Assert.AreEqual("0 unread", ui.FindByTestId<TextNode>("unread").Content);

        ui.Find<Inbox>().Unread = 3;
        ui.RunUntilIdle();

        Assert.AreEqual("3 unread", ui.FindByTestId<TextNode>("unread").Content);
        Assert.AreEqual("Inbox", ui.FindByText("Inbox").Content);
    }

    [TestMethod]
    public void SizesStylesAndWeightsReachTheTextSystem()
    {
        var text = new TestTextSystem { Runs = [] };
        using var ui = UITest.Mount(() => new Fonts(), new TestOptions { TextSystem = text });

        Assert.AreEqual(28, ui.FindByText("Settings").TextSize);   // Title: 28/36
        Assert.AreEqual(20, ui.FindByText("Larger").TextSize);
        Assert.AreEqual(60, UITest.BoundsOf(ui.FindByText("Larger")).Width); // 6 glyphs of half the size
        // The test text system resolves weights of 600 and more to face 2, italic to face 4.
        Assert.IsTrue(text.Runs.Exists(r => r.Font.Value == 2 && r.Length == "Bold body".Length));
        Assert.IsTrue(text.Runs.Exists(r => r.Font.Value == 4 && r.Length == "Quote".Length));
    }

    [TestMethod]
    public void TheApplicationsOwnFontIsLoadedAndUsed()
    {
        var text = new TestTextSystem();
        using var ui = UITest.Mount(() => new Welcome(), new TestOptions { TextSystem = text });
        CollectionAssert.AreEqual(new[] { "Brand Sans" }, AppFonts.Brand.Names.ToArray());
        Assert.HasCount(2, text.AddedFaces, "both faces of the collection reached the text system");
        Assert.AreEqual(700, text.AddedFaces[1].Weight);
    }

    [TestMethod]
    public void TheLanguageReachesTheTextSystem()
    {
        var text = new TestTextSystem { Runs = [] };
        using var ui = UITest.Mount(() => new Greetings(), new TestOptions { TextSystem = text });
        CollectionAssert.AreEqual(new[] { "ja", "zh-Hans", "zh-Hant" }, text.Runs.ConvertAll(r => r.Language).ToArray());
    }

    [TestMethod]
    public void UnderInvariantGlobalizationTheCurrencyIsTheGenericSign()
    {
        // This project runs with InvariantGlobalization=true, as the template's applications do.
        using var ui = UITest.Mount(() => new Price(12.5m));
        Assert.AreEqual("\u00A412.50", ui.FindByText("\u00A412.50").Content);
    }

    [TestMethod]
    public void TextInheritsSizeAndColourFromItsAncestors()
    {
        using var ui = UITest.Mount(() => new Inherited());
        Assert.AreEqual(12, ui.FindByText("Caption one").TextSize);
        Assert.AreEqual(12, ui.FindByText("Warning").TextSize);

        // The test text system draws each glyph as a filled box, so a pixel inside the first one is the text's colour.
        Image image = ui.Capture();
        Pixel InkOf(string text)
        {
            Rect b = UITest.BoundsOf(ui.FindByText(text));
            return image[(int)b.X + 3, (int)(b.Y + (b.Height * 0.4f))];
        }

        Assert.AreEqual(InkOf("Caption one"), InkOf("Caption two")); // both inherit the secondary colour
        Assert.AreNotEqual(InkOf("Caption one"), InkOf("Warning"));  // its own colour wins
        Assert.AreNotEqual(image[image.Width - 1, image.Height - 1], InkOf("Caption one")); // ink, not background
    }

    [TestMethod]
    public void JustifiedLinesReachBothEdgesButTheLast()
    {
        using var ui = UITest.Mount(() => new Justified());
        TextNode text = ui.FindByText("A paragraph set flush with both edges, as in a book or a newspaper column: its last line stays at the start.");
        Rect b = UITest.BoundsOf(text);
        Assert.AreEqual(200, b.Width);
        Assert.IsTrue(text.LineCount > 2);

        // The test text system draws each glyph as a filled box: every line but the last has ink at the right edge.
        Image image = ui.Capture();
        float lineHeight = b.Height / text.LineCount;
        Pixel background = image[image.Width - 1, image.Height - 1];
        for (int line = 0; line < text.LineCount; line++)
        {
            Pixel end = image[(int)(b.X + b.Width - 2), (int)(b.Y + (line * lineHeight) + (lineHeight * 0.4f))];
            if (line < text.LineCount - 1)
                Assert.AreNotEqual(background, end, "line " + line + " reaches the end edge");
            else
                Assert.AreEqual(background, end, "the last line stays at the start");
        }
    }

    [TestMethod]
    public void WrappingEllipsisAndLineBreaks()
    {
        using var ui = UITest.Mount(() => new Wrapping());

        TextNode wrapped = ui.FindByText("A long description that wraps between words at the width it is given.");
        Assert.IsTrue(wrapped.LineCount > 1);
        Assert.IsTrue(UITest.BoundsOf(wrapped).Width <= 120);

        TextNode cut = ui.FindByText("A long title cut short with an ellipsis");
        Assert.AreEqual(1, cut.LineCount);
        Assert.IsTrue(cut.IsTrimmed);

        Assert.AreEqual(2, ui.FindByText("First line\nSecond line").LineCount);
    }

    [TestMethod]
    public void SpansJoinIntoOneTextAndTheLinkWorksByKeyboard()
    {
        using var ui = UITest.Mount(() => new Notice());
        TextNode text = ui.Find<TextNode>();
        Assert.AreEqual(7, text.Spans.Length);
        Assert.AreEqual("Read the terms before you continue. Opened 0 times. Open them", text.Content);
        Assert.AreEqual(600, text.Spans[1].Weight);
        Assert.AreEqual(TextDecorations.Underline, text.Spans[3].Decorations);

        ui.Tab();          // the link is a Tab stop
        ui.Press(Key.Enter);

        Assert.AreEqual(1, ui.Find<Notice>().Opened);
        Assert.AreEqual("Read the terms before you continue. Opened 1 times. Open them", text.Content);
    }

    [TestMethod]
    public void AStreamedAnswerGrowsAndEndsWithALink()
    {
        int opened = 0;
        using var ui = UITest.Mount(() => new Answer());
        Answer answer = ui.Find<Answer>();
        foreach (string piece in new[] { "The ", "answer ", "is ", "42. " })
        {
            answer.Receive(piece);
            ui.RunUntilIdle();
        }

        answer.Cite("Source", () => opened++);
        ui.RunUntilIdle();
        TextNode text = ui.Find<TextNode>();
        Assert.AreEqual("Assistant: The answer is 42. Source", text.Content);
        Assert.AreEqual(3, text.Spans.Length);

        ui.Tab();          // the new link is a Tab stop
        ui.Press(Key.Enter);
        Assert.AreEqual(1, opened);
    }

    [TestMethod]
    public void InlineCodeIsDrawnOnItsOwnRoundedBox()
    {
        using var ui = UITest.Mount(() => new InstallHint());
        TextNode text = ui.Find<TextNode>();
        TextSpan code = text.Spans[1];
        Assert.AreEqual(4, code.HorizontalPadding);
        Assert.AreEqual("Run dotnet add package Fuju in the project's folder.", text.Content);

        Color box = ui.Host.Theme.Get(FluentColors.InlineCodeBackground);
        Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Background == box && q.CornerRadii == new CornerRadii(4)), "the code's box is drawn");
    }

    [TestMethod]
    public void InlineObjectsSitInTheTextAndCopyAsTheirAlternativeText()
    {
        using var ui = UITest.Mount(() => new SaveHint());
        TextNode text = ui.FindByText("Press ￼ to keep your changes, or ￼ them.");
        Assert.AreEqual("Press the Save button to keep your changes, or Undo them.", ui.AccessibleElementOf(text)!.Value);

        ui.Click(ui.FindByText("Undo"));
        Assert.AreEqual(1, ui.Find<SaveHint>().Undone, "a button in the text takes its own clicks");
        ui.Tab();
        ui.Press(Key.Space);
        Assert.AreEqual(2, ui.Find<SaveHint>().Undone, "and is a Tab stop");
    }

    [TestMethod]
    public void SelectableTextIsSkippedByTabUnlessItIsATabStop()
    {
        using var ui = UITest.Mount(() => new ErrorDetails());

        ui.Tab();
        Assert.AreSame(ui.FindByText("ERR-4021"), ui.FocusedNode);
        ui.PressShortcut(Key.FromCodePoint('a'));
        ui.PressShortcut(Key.FromCodePoint('c'));
        Assert.AreEqual("ERR-4021", ui.Platform.TestClipboard.Text);

        ui.Tab();
        Assert.AreSame(ui.FindByText("Retry").Parent, ui.FocusedNode);
    }

    [TestMethod]
    public void ADoubleClickSelectsAWordOfSelectableText()
    {
        using var ui = UITest.Mount(() => Text("ERR-4021").Selectable());
        ui.DoubleClick(ui.Find<TextNode>());
        ui.PressShortcut(Key.FromCodePoint('c'));
        Assert.IsFalse(string.IsNullOrEmpty(ui.Platform.TestClipboard.Text));
    }

    [TestMethod]
    public void ASelectionAreaSelectsAcrossItsTextsAndLeavesOutControlsAndExcludedText()
    {
        using var ui = UITest.Mount(() => new ReleaseNotes(), new Size(400, 400));
        TextNode title = ui.FindByText("Version 2");
        ui.Drag(title, ui.FindByText("Copy any part of these notes as one piece of text."));
        ui.PressShortcut(Key.FromCodePoint('c'));
        StringAssert.Contains(ui.Platform.TestClipboard.Text, "2\nText can now be selected across paragraphs: see the guide.\nCopy any");

        ui.PressShortcut(Key.FromCodePoint('a'));
        ui.PressShortcut(Key.FromCodePoint('c'));
        Assert.AreEqual(
            "Version 2\nText can now be selected across paragraphs: see the guide.\nCopy any part of these notes as one piece of text.",
            ui.Platform.TestClipboard.Text);
        Assert.IsNull(SelectionArea.Of(ui.FindByText("Sponsored")));
        Assert.IsNull(SelectionArea.Of(ui.FindByText("Download")));
    }

    [TestMethod]
    public void ACustomParticipantAndAContainerSupplyTheirContent()
    {
        using (var ui = UITest.Mount(() => new Palette()))
        {
            SelectionArea area = SelectionArea.Of(ui.FindByText("Accent"))!;
            area.SelectAll();
            Assert.AreEqual("Accent\n#0078D4\nUsed for links and the focus ring.", area.GetText());
        }

        using (var ui = UITest.Mount(() => new Recipe()))
        {
            SelectionArea area = SelectionArea.Of(ui.FindByText("Ingredients"))!;
            area.SelectAll();
            Assert.IsTrue(area.Copy());
            ui.RunUntilIdle();
            Assert.AreEqual("Ingredients\n- 2 eggs\n- 100 g flour", ui.Platform.TestClipboard.Text);
            Assert.AreEqual("- 2 eggs\n- 100 g flour", ui.Platform.TestClipboard.GetFormat("text/markdown"));
        }
    }

    [TestMethod]
    public void AJoinedAreaSelectsOnItsOwnAndWithThePageAroundIt()
    {
        using (var ui = UITest.Mount(() => new Note("Shopping", "Eggs and flour.")))
        {
            SelectionArea area = SelectionArea.Of(ui.FindByText("Shopping"))!;
            area.SelectAll();
            Assert.AreEqual("Shopping\nEggs and flour.", area.GetText());
        }

        using (var ui = UITest.Mount(() => new NotesPage()))
        {
            SelectionArea area = SelectionArea.Of(ui.FindByText("Today"))!;
            Assert.AreSame(area, SelectionArea.Of(ui.FindByText("Shopping")));
            area.SelectAll();
            Assert.AreEqual("Today\nShopping\nEggs and flour.\nTomorrow", area.GetText());
        }
    }

    [TestMethod]
    public void ASelectionThroughAListCopiesTheMessagesOutOfView()
    {
        var messages = new StateList<ChatMessage>();
        for (int i = 0; i < 300; i++)
            messages.Add(new ChatMessage(i, "Ada", "Message " + i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        using var ui = UITest.Mount(() => new Conversation(messages), new Size(300, 300));
        ui.Click(ui.FindByText("Message 0"));
        ui.PressShortcut(Key.FromCodePoint('a'));
        ui.PressShortcut(Key.FromCodePoint('c'));
        string copied = ui.Platform.TestClipboard.Text!;
        StringAssert.StartsWith(copied, "Ada\nMessage 0\nAda\nMessage 1\n");
        StringAssert.EndsWith(copied, "Ada\nMessage 299");

        messages.Add(new ChatMessage(300, "Ada", "Message 300"));
        ui.RunUntilIdle();
        ui.PressShortcut(Key.FromCodePoint('c'));
        StringAssert.EndsWith(ui.Platform.TestClipboard.Text!, "Ada\nMessage 299", "a message added after the selection is not in it");
    }

    [TestMethod]
    public void EachParagraphTakesItsDirectionFromItsFirstStrongCharacter()
    {
        var text = new TestTextSystem { Runs = [] };
        using (UITest.Mount(() => Text("שלום, world"), new TestOptions { TextSystem = text }))
        {
            // Base direction right to left (level 1); the Latin word inside it at level 2.
            Assert.AreEqual(1, text.Runs[0].BidiLevel);
            Assert.IsTrue(text.Runs.Exists(r => r.BidiLevel == 2));
        }

        text.Runs.Clear();
        using (UITest.Mount(() => Text("Hello, עולם"), new TestOptions { TextSystem = text }))
        {
            Assert.AreEqual(0, text.Runs[0].BidiLevel);
            Assert.IsTrue(text.Runs.Exists(r => r.BidiLevel == 1));
        }
    }

    [TestMethod]
    public void TheMirroredExampleLaysOut()
    {
        var text = new TestTextSystem { Runs = [] };
        using var ui = UITest.Mount(() => new Mixed(), new TestOptions { TextSystem = text });
        Assert.AreEqual(TextDirection.RightToLeft, ui.FindByText("123").ReadingDirection);
        Assert.IsTrue(text.Runs.Exists(r => r.Length == 3 && r.BidiLevel == 2)); // digits in a right-to-left paragraph
    }

    [TestMethod]
    public void StartAndEndFollowTheLayoutDirection()
    {
        // A Latin label aligned to the start sits at the right edge of a mirrored layout.
        using var ui = UITest.Mount(() =>
            Column(Text("Hi").TextAlign(TextAlignment.Start).Width(200)).Direction(LayoutDirection.RightToLeft));
        Rect bounds = UITest.BoundsOf(ui.FindByText("Hi"));
        Image image = ui.Capture();
        int y = (int)(bounds.Y + bounds.Height / 2);
        Pixel background = image[(int)bounds.X + 1, y];
        int firstInk = -1;
        for (int x = (int)bounds.X; x < (int)(bounds.X + bounds.Width); x++)
        {
            if (!image[x, y].Equals(background))
            {
                firstInk = x;
                break;
            }
        }

        Assert.IsTrue(firstInk > bounds.X + bounds.Width / 2, $"ink starts at {firstInk} in {bounds}");
    }
}
