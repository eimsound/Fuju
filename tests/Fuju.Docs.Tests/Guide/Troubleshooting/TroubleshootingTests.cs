using Fuju;
using Fuju.Testing;

namespace Troubleshooting.Tests;

[TestClass]
public sealed class TroubleshootingTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new SnapshotCounter()))
            ui.Click(ui.FindByText("+"));
        using (var ui = UITest.Mount(() => new TrackedCounter()))
            ui.Click(ui.FindByText("+"));
        using (var ui = UITest.Mount(() => new WrongGreeting()))
            ui.Click(ui.FindByText("Sign in"));
        using (var ui = UITest.Mount(() => new Greeting()))
            ui.Click(ui.FindByText("Sign in"));
        using (var ui = UITest.Mount(() => new WrongVolume()))
        {
            ui.Find<WrongVolume>().Rebuild();
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new Volume()))
        {
            ui.Find<Volume>().Rebuild();
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new WrongBadge()))
        {
            ui.Find<WrongBadge>().Unread = 3;
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new Badge()))
        {
            ui.Find<Badge>().Unread = 120;
            ui.RunUntilIdle();
        }

        var wrongDoc = new WrongDocument();
        using (var ui = UITest.Mount(() => UI.Text(() => $"{wrongDoc.Pages} pages")))
            wrongDoc.Pages = 3;
        var doc = new Document();
        using (var ui = UITest.Mount(() => UI.Text(() => $"{doc.Pages} pages")))
            doc.Pages = 3;

        using (var ui = UITest.Mount(() => new WrongToggle()))
            ui.Find<WrongToggle>().On = true;

        Assert.Throws<InvalidOperationException>(() => UITest.Mount(() => new Inbox()).Dispose());
        using (var ui = UITest.Mount(() => new GrowingInbox()))
            ui.FindByText("Invoice");
        Assert.Throws<InvalidOperationException>(() => UITest.Mount(() => new Contacts()).Dispose());
        using (var ui = UITest.Mount(() => new KeyedContacts()))
            ui.FindByText("ada@example.com");

        Assert.Throws<InvalidOperationException>(() => Reuse.Twice());
        _ = Reuse.Once();

#if DEBUG
        var clockApp = new ClockApp(() => new Clock());
        UITest.Run(clockApp, ui =>
        {
            ui.Click(ui.FindByText("Refresh"));
            ui.RunUntil(() => clockApp.Error is not null);
        });
        StringAssert.StartsWith(clockApp.Error!.Message, "State was read or written on a thread other than the UI thread.");
#endif

        var layout = new FirstFits();
        layout.Add(UI.Text("A"));
#if DEBUG
        Assert.Throws<InvalidOperationException>(() => UITest.Mount(() => layout).Dispose());
#else
        UITest.Mount(() => layout).Dispose();
#endif

        var asyncApp = new ClockApp(() => new AsyncClock());
        UITest.Run(asyncApp, ui =>
        {
            ui.Click(ui.FindByText("Refresh"));
            ui.RunUntilIdle();
        });
        Assert.IsNull(asyncApp.Error);
    }

    private sealed class ClockApp(Func<Node> content) : App
    {
        public Exception? Error { get; private set; }

        protected override Window MainWindow() => Window("Clock", new Size(320, 200), content);

        protected override void OnUnhandledException(Exception exception) => Error = exception;
    }
}
