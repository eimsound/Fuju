using Fuju;
using Fuju.Testing;

namespace Troubleshooting.Tests;

[TestClass]
public sealed class TrackingTests
{
    [TestMethod]
    public void AStringReadOnceNeverUpdates()
    {
        using var ui = UITest.Mount(() => new SnapshotCounter());
        ui.Click(ui.FindByText("+"));
        Assert.AreEqual(1, ui.Find<SnapshotCounter>().Count);
        ui.FindByText("Clicked 0 times");
    }

    [TestMethod]
    public void AFunctionFollowsTheState()
    {
        using var ui = UITest.Mount(() => new TrackedCounter());
        ui.Click(ui.FindByText("+"));
        ui.FindByText("Clicked 1 times");
    }

    [TestMethod]
    public void ADecisionInBuildIsTakenOnce()
    {
        using var ui = UITest.Mount(() => new WrongGreeting());
        ui.Click(ui.FindByText("Sign in"));
        Assert.IsTrue(ui.Find<WrongGreeting>().SignedIn);
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Welcome back" }));
        ui.FindByText("Sign in");
    }

    [TestMethod]
    public void ShowFollowsTheCondition()
    {
        using var ui = UITest.Mount(() => new Greeting());
        ui.Click(ui.FindByText("Sign in"));
        ui.FindByText("Welcome back");
    }

    [TestMethod]
    public void AWriteInBuildResetsTheStateOnEveryRebuild()
    {
        using var ui = UITest.Mount(() => new WrongVolume());
        ui.Click(ui.FindByText("Louder"));
        ui.FindByText("Volume 6");

        ui.Find<WrongVolume>().Rebuild();    // what Hot Reload does after an edit
        ui.RunUntilIdle();
        ui.FindByText("Volume 5");
    }

    [TestMethod]
    public void StateSetInTheConstructorSurvivesARebuild()
    {
        using var ui = UITest.Mount(() => new Volume());
        ui.Click(ui.FindByText("Louder"));
        ui.Find<Volume>().Rebuild();
        ui.RunUntilIdle();
        ui.FindByText("Volume 6");
    }

    [TestMethod]
    public void DynamicRebuildsEvenWhenTheChoiceStaysTheSame()
    {
        using var ui = UITest.Mount(() => new WrongBadge());
        TextNode before = ui.FindByText("New mail");
        ui.Find<WrongBadge>().Unread = 3;
        ui.RunUntilIdle();
        Assert.AreNotSame(before, ui.FindByText("New mail"), "Dynamic built a new node for the same choice.");
    }

    [TestMethod]
    public void ShowRebuildsOnlyWhenTheConditionFlips()
    {
        using var ui = UITest.Mount(() => new Badge());
        TextNode before = ui.FindByText("New mail");
        ui.Find<Badge>().Unread = 3;
        ui.RunUntilIdle();
        Assert.AreSame(before, ui.FindByText("New mail"));
        ui.Find<Badge>().Unread = 120;
        ui.RunUntilIdle();
        ui.FindByText("99+");
    }

    [TestMethod]
    public void ASetterThatBypassesSetNotifiesNothing()
    {
        var wrong = new WrongDocument();
        using (var ui = UITest.Mount(() => UI.Text(() => $"{wrong.Pages} pages")))
        {
            wrong.Pages = 3;
            ui.RunUntilIdle();
            ui.FindByText("0 pages");
        }

        var right = new Document();
        using (var ui = UITest.Mount(() => UI.Text(() => $"{right.Pages} pages")))
        {
            right.Pages = 3;
            ui.RunUntilIdle();
            ui.FindByText("3 pages");
        }
    }

    [TestMethod]
    public void AStatePropertyThatIsNotPartialIsNotTracked()
    {
        using var ui = UITest.Mount(() => new WrongToggle());
        ui.Find<WrongToggle>().On = true;
        ui.RunUntilIdle();
        ui.FindByText("off");
    }
}

[TestClass]
public sealed class RuntimeErrorTests
{
    [TestMethod]
    public void AListInAColumnWithoutALimitThrows()
    {
        var error = Assert.Throws<InvalidOperationException>(() => UITest.Mount(() => new Inbox()).Dispose());
        StringAssert.StartsWith(error.Message, "A List needs a bounded height");
    }

    [TestMethod]
    public void AGrowingListShowsItsItems()
    {
        using var ui = UITest.Mount(() => new GrowingInbox());
        ui.FindByText("Invoice");
    }

    [TestMethod]
    public void TwoItemsWithOneKeyThrow()
    {
        var error = Assert.Throws<InvalidOperationException>(() => UITest.Mount(() => new Contacts()).Dispose());
        Assert.AreEqual("For received the same key twice: Ada", error.Message);
    }

    [TestMethod]
    public void UniqueKeysShowEveryItem()
    {
        using var ui = UITest.Mount(() => new KeyedContacts());
        ui.FindByText("ada@example.com");
        ui.FindByText("ada@example.org");
    }

    [TestMethod]
    public void ANodeInTwoPlacesThrows()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Reuse.Twice());
        Assert.AreEqual("The node already has a parent.", error.Message);
        Assert.AreEqual(3, Reuse.Once().Children.Length);
    }

#if DEBUG
    // The check exists only where Hot Reload can: in Debug builds. The Native AOT test executable is a Release build.
    [TestMethod]
    public void StateWrittenFromAnotherThreadThrows()
    {
        var app = new ClockApp(() => new Clock());
        UITest.Run(app, ui =>
        {
            ui.Click(ui.FindByText("Refresh"));
            ui.RunUntil(() => app.Error is not null);
        });
        StringAssert.StartsWith(app.Error!.Message, "State was read or written on a thread other than the UI thread.");
    }
#endif

    // Fuju measures this only when Fuju itself is built in Debug, as it is for this project's Debug build.
    [TestMethod]
    public void MeasuringAChildTwiceThrowsInDebug()
    {
        var layout = new FirstFits();
        layout.Add(UI.Text("A"));
#if DEBUG
        var error = Assert.Throws<InvalidOperationException>(() =>
            UITest.Mount(() => layout).Dispose());
        StringAssert.StartsWith(error.Message, "A node was measured twice in one layout pass.");
#else
        UITest.Mount(() => layout).Dispose();
#endif
    }

    [TestMethod]
    public void BackgroundRunReturnsToTheUIThread()
    {
        var app = new ClockApp(() => new AsyncClock());
        UITest.Run(app, ui =>
        {
            ui.Click(ui.FindByText("Refresh"));
            ui.RunUntilIdle();
            Assert.AreNotEqual("", ui.Find<AsyncClock>().Time);
        });
        Assert.IsNull(app.Error);
    }

    private sealed class ClockApp(Func<Node> content) : App
    {
        public Exception? Error { get; private set; }

        protected override Window MainWindow() => Window("Clock", new Size(320, 200), content);

        protected override void OnUnhandledException(Exception exception) => Error = exception;
    }
}
