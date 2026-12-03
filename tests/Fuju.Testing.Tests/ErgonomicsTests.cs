using Fuju.Platform;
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

#if DEBUG
    [TestMethod]
    public void StateUsedOffTheTestsThreadThrowsUnderMount()
    {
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
    }
#endif
}
