using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Testing.Tests;

internal sealed partial class Deleter : Component
{
    [State] public partial string Outcome { get; set; } = "";

    protected override Node Build() =>
        Button("Delete", async () =>
        {
            ContentDialogResult result = await Dialog.Show(new ContentDialog
            {
                Title = "Delete the file?",
                Content = () => Text("You cannot undo this."),
                PrimaryButtonText = "Delete",
                CloseButtonText = "Cancel",
            });
            Outcome = result == ContentDialogResult.Primary ? "deleted" : "kept";
        });
}

[TestClass]
public sealed class ErgonomicsTests
{
    [TestMethod]
    public void RunAnimationsFinishesADialogsExit()
    {
        using var ui = UITest.Mount(() => new Deleter());
        ui.Click(ui.FindByText("Delete"));
        ui.FindByText("Delete the file?");
        ui.Press(Key.Escape);
        ui.RunAnimations();
        Assert.AreEqual("kept", ui.Find<Deleter>().Outcome);
        Assert.IsEmpty(ui.FindAllContainingText("Delete the file?"), "the dialog has gone once its exit has played");
    }

    [TestMethod]
    public void AWindowReportsTheFeaturesItOpenedWith()
    {
        var window = new Window("Limited", new Size(300, 200), () => Text("x"))
        {
            MinSize = new Size(200, 100),
            MaxSize = new Size(800, 600),
            AlwaysOnTop = true,
            Backdrop = new Backdrop { Windows = WindowsBackdrop.Mica },
        };
        using var ui = UITest.Mount(window);
        Assert.AreEqual(new Size(200, 100), ui.Window.MinSize);
        Assert.AreEqual(new Size(800, 600), ui.Window.MaxSize);
        Assert.IsTrue(ui.Window.AlwaysOnTop);
        Assert.AreEqual(WindowsMaterial.Mica, ui.Window.Backdrop.Windows.Material);
        Assert.AreEqual("Limited", ui.Window.Title);
    }

    [TestMethod]
    public void ClickingANodeOutOfViewScrollsItInFirst()
    {
        int clicks = 0;
        StackLayout last = null!;
        using var ui = UITest.Mount(() =>
        {
            var column = Column();
            for (int i = 0; i < 40; i++)
                column.Add(Text("Row " + i).Height(30));
            last = Button("Last", () => clicks++);
            column.Add(last);
            return ScrollView(column).Height(200);
        }, new Size(300, 200));

        Assert.IsGreaterThan(200f, UITest.BoundsOf(last).Y, "below the fold to start with");
        ui.Click(last);
        Assert.AreEqual(1, clicks);
        Assert.IsLessThan(200f, UITest.BoundsOf(last).Y);
    }

    [TestMethod]
    public void FindingWithinAContainerAndNamingEveryMatch()
    {
        using var ui = UITest.Mount(() => Column(
            Column(Text("Title"), Button("Delete", () => { })).TestId("first"),
            Column(Text("Title"), Button("Delete", () => { })).TestId("second")));

        UITestException error = Assert.ThrowsExactly<UITestException>(() => ui.FindByText("Delete"));
        StringAssert.Contains(error.Message, "\"first\"");
        StringAssert.Contains(error.Message, "\"second\"");
        TextNode second = ui.Within("second").FindByText("Delete");
        Assert.IsTrue(IsInside(second, ui.FindByTestId("second")));
        Assert.HasCount(1, ui.Within("first").FindAll<TextNode>().FindAll(t => t.Content == "Title"));
        Assert.ThrowsExactly<UITestException>(() => ui.Within("first").Within(ui.FindByTestId("second")));
    }

    private static bool IsInside(Node node, Node ancestor)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n == ancestor)
                return true;
        }

        return false;
    }

    [TestMethod]
    public void ATestIdOnTwoNodesOfDifferentTypesIsAClashNotAChoice()
    {
        // A card's identifier given again to the text inside it: the typed lookup used to pick the text silently.
        using var ui = UITest.Mount(() => Column(Text("Card title").TestId("card")).TestId("card"));
        UITestException error = Assert.ThrowsExactly<UITestException>(() => ui.FindByTestId<TextNode>("card"));
        StringAssert.StartsWith(error.Message, "2 nodes with the test identifier \"card\" were found");
    }

    [TestMethod]
    public void AComponentThatTakesItsClockInItsConstructorRunsOnTheTestsClock()
    {
        using (var ui = UITest.Mount(time => new Stopwatch(time)))
        {
            ui.Click(ui.FindByText("Start"));
            ui.AdvanceTime(TimeSpan.FromSeconds(2));
            Assert.IsFalse(ui.Find<Stopwatch>().IsDone);
            ui.AdvanceTime(TimeSpan.FromSeconds(1));
            Assert.IsTrue(ui.Find<Stopwatch>().IsDone);
        }

        var shared = new ManualTimeProvider();
        using var other = UITest.Mount(() => Text("x"), new TestOptions { Time = shared });
        Assert.AreSame(shared, other.Time);
    }

    [TestMethod]
    public void TypingPressesKeysSoTypeAheadWorks()
    {
        var colour = new Signal<string>("Red");
        using (var ui = UITest.Mount(() => ComboBox(() => colour.Value, v => colour.Value = v, ["Red", "Green", "Blue", "Grey"]).TestId("box")))
        {
            ui.Focus(ui.FindByTestId("box"));
            ui.Type("gre");
            Assert.AreEqual("Green", colour.Value);
        }

        var text = new Signal<string>("");
        using var field = UITest.Mount(() => TextField(() => text.Value, v => text.Value = v).TestId("field"));
        field.Type(field.FindByTestId("field"), "Hello, World");
        Assert.AreEqual("Hello, World", text.Value);
        field.Commit(" again");
        Assert.AreEqual("Hello, World again", text.Value);
    }

    [TestMethod]
    public void StateUsedOffTheTestsThreadThrowsUnderMount()
    {
#if DEBUG
        var count = new Signal<int>(0);
        var ui = UITest.Mount(() => Text(() => count.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Exception? error = null;
        try
        {
            var thread = new Thread(() =>
            {
                try
                {
                    count.Value = 1;
                }
                catch (Exception e)
                {
                    error = e;
                }
            });
            thread.Start();
            thread.Join();
        }
        finally
        {
            ui.Dispose();
        }

        Assert.IsInstanceOfType<InvalidOperationException>(error);
        StringAssert.Contains(error.Message, "UI thread");

        // Once the test is disposed the claim is given back.
        var after = new Thread(() => count.Value = 2);
        after.Start();
        after.Join();
        Assert.AreEqual(2, count.Peek());
#else
        Assert.Inconclusive("The thread check exists only in Debug builds.");
#endif
    }

    [TestMethod]
    public void ResolvedColoursFollowTheThemeAndTheState()
    {
        using var ui = UITest.Mount(() => Column(Button("Save", () => { }).TestId("save"), Text("Note").TestId("note").Color(FluentColors.TextFillColorSecondary)));
        Node save = ui.FindByTestId("save");
        Assert.AreEqual(ui.Theme.Get(FluentColors.ControlFillColorDefault), save.ResolvedColors.Background);
        Assert.AreEqual(ui.Theme.Get(FluentColors.TextFillColorSecondary), ui.FindByTestId("note").ResolvedColors.Foreground);
        Assert.AreEqual(ui.Theme.Get(FluentColors.TextFillColorPrimary), ui.FindByText("Save").ResolvedColors.Foreground);

        ui.Hover(save);
        ui.RunAnimations();
        Assert.AreEqual(ui.Theme.Get(FluentColors.ControlFillColorSecondary), save.ResolvedColors.Background);

        ui.SetThemeMode(ThemeMode.Dark);
        Assert.AreEqual(AppTheme.Dark.Get(FluentColors.TextFillColorSecondary), ui.FindByTestId("note").ResolvedColors.Foreground);
    }

    [TestMethod]
    public void AFieldLabelledByTextReadsBackWithThatNameAndItsRelations()
    {
        TextNode label = null!, hint = null!;
        using var ui = UITest.Mount(() =>
        {
            label = Text("Email address");
            hint = Text("We never share it.");
            return Column(label, TextField("").LabelledBy(label).DescribedBy(hint).TestId("field"), hint);
        });
        AccessibleElement field = ui.AccessibleElementOf(ui.FindByTestId("field"))!;
        Assert.AreEqual("Email address", field.Name);
        Assert.AreEqual("We never share it.", field.Description);
        Assert.AreSame(label, field.LabelledBy!.Node);
        Assert.AreSame(hint, field.DescribedBy!.Node);
        Assert.AreEqual(field.Id, ui.FindAccessible(SemanticRole.TextInput, "Email address").Id);
    }
}

internal sealed partial class Stopwatch(TimeProvider clock) : Component
{
    [State] public partial bool IsDone { get; set; }

    protected override Node Build() =>
        Button("Start", async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(3), clock, ct);
            IsDone = true;
        });
}
