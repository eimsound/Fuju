using Fuju;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Testing;

namespace ControlsOverlays.Tests;

[TestClass]
public sealed class OverlaysTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Toolbar()))
        {
            ui.Click(ui.FindByText("View"));
            ui.Click(ui.FindByText("Show hidden files"));
            Assert.IsTrue(ui.Find<Toolbar>().ShowHidden);
        }

        using (var ui = UITest.Mount(() => new Suggestions()))
        {
            ui.Click(ui.FindByText("Suggest"));
            ui.FindByText("apricot");
        }

        using (var ui = UITest.Mount(() => new Track()))
        {
            ui.RightClick(ui.FindByText("Track 1"));
            ui.Click(ui.FindByText("Remove"));
            Assert.AreEqual(1, ui.Find<Track>().Removed);
        }

        using (var ui = UITest.Mount(() => new FruitPicker()))
        {
            ui.Click(ui.FindByText("Pick a fruit"));
            ui.Click(ui.FindByText("Banana"));
            Assert.AreEqual("Banana", ui.Find<FruitPicker>().Fruit);
        }

        using (var ui = UITest.Mount(() => new PlanPicker()))
        {
            ui.Click(ui.FindByText("Pick a plan"));
            ui.Click(ui.FindByText("Company"));
            Assert.IsNull(ui.Find<PlanPicker>().Chosen);
            ui.Click(ui.FindByText("8 a month"));
            Assert.AreEqual("Team", ui.Find<PlanPicker>().Chosen?.Name);
            ui.FindByText("Team (8)");
        }

        using (var ui = UITest.Mount(() => new Editor()))
        {
            ui.Click(ui.FindByText("Edit"));
            ui.Click(ui.FindByText("Word wrap"));
            Assert.IsTrue(ui.Find<Editor>().WordWrap);
        }

        using (var ui = UITest.Mount(() => new Board(), new Size(400, 300)))
        {
            Board board = ui.Find<Board>();
            ui.PressShortcut(Key.FromCodePoint('n'));
            Assert.AreEqual("new", board.Picked);
            board.Recent.Add("notes.md");
            ui.Click(ui.FindByText("File"));
            ui.Click(ui.FindByText("Recent"));
            ui.Click(ui.FindByText("notes.md"));
            Assert.AreEqual("notes.md", board.Picked);
            ui.RunAnimations();
        }

        using (var ui = UITest.Mount(() => new Labels()))
        {
            ui.Click(ui.FindByText("Label"));
            ui.Find<Labels>().Chinese = true;
            ui.RunUntilIdle();
            ui.FindByText("无");
            Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.MenuItem, "Red"), SemanticAction.Click));
            Assert.AreEqual("Red", ui.Find<Labels>().Label);
        }

        using (var ui = UITest.Mount(() => new Clipboard()))
        {
            ui.Click(ui.FindByText("Paste"));
            Assert.AreEqual("Paste", ui.Find<Clipboard>().Done);
            ui.Click(ui.FindByText("Move to"));
            ui.Click(ui.FindByText("Archive"));
            Assert.AreEqual("Archive", ui.Find<Clipboard>().Done);
        }

        using (var ui = UITest.Mount(() => new SelectionToolbar(), new Size(400, 300)))
        {
            ui.Click(ui.FindByText("Actions"));
            ui.Press(Key.Space);
            ui.Press(Key.FromNamed(NamedKey.ArrowDown));
            ui.Click(ui.FindByText("Delete"));
            ui.RunAnimations();
            Assert.AreEqual(1, ui.Find<SelectionToolbar>().Deletes);
        }

        using (var ui = UITest.Mount(() => new FileRow()))
        {
            ui.Click(ui.FindByText("Delete"));
            ui.Click(ui.FindAllContainingText("Delete").FindAll(t => t.Content == "Delete")[^1]);
            ui.RunUntilIdle();
            Assert.IsTrue(ui.Find<FileRow>().Deleted);
        }

        using (var ui = UITest.Mount(() => new ClosingEditor()))
        {
            ui.Click(ui.FindByText("Close"));
            ui.Click(ui.FindByText("Don't save"));
            ui.RunUntilIdle();
            Assert.AreEqual("discarded", ui.Find<ClosingEditor>().Outcome);
        }

        using (var ui = UITest.Mount(() => new SignIn()))
        {
            ui.Click(ui.FindByText("Sign in"));
            ui.Find<SignIn>().Password = "secret";
            ui.Press(Key.Enter);
            ui.RunUntilIdle();
            ui.RunAnimations();
            Assert.IsEmpty(ui.Host.OverlayRoots.ToArray());
        }

        using (var ui = UITest.Mount(() => new Connection()))
        {
            ui.Click(ui.FindByText("Connect"));
            ui.RunUntilIdle();
            Assert.IsTrue(ui.Find<Connection>().Connected);
        }

        using (var ui = UITest.Mount(() => new Uploader()))
        {
            ui.Click(ui.FindByText("Upload"));
            ui.RunAnimations();
        }

        using (var ui = UITest.Mount(() => new Deleter()))
        {
            ui.Click(ui.FindByText("Remove file"));
            ui.RunAnimations();
            ui.Click(ui.FindByText("Undo"));
            ui.RunAnimations();
        }

        using (var ui = UITest.Mount(() => new ShareButton(), new Size(500, 400)))
        {
            ui.Click(ui.FindByText("Share"));
            ui.RunAnimations();
            ui.Click(ui.FindByText("I understand"));
            Assert.IsTrue(ui.Find<ShareButton>().Accepted);
        }

        using (var ui = UITest.Mount(() => new SaveButton()))
        {
            ui.Click(ui.FindByText("Save"));
            ui.RunAnimations();
            ui.AdvanceTime(TimeSpan.FromMilliseconds(Toast.DefaultDurationMilliseconds));
            ui.RunAnimations();
        }

        using (var ui = UITest.Mount(() => new Status()))
        {
            ui.Find<Status>().Offline = true;
            ui.RunUntilIdle();
            ui.FindByText("Offline");
        }
    }
}
