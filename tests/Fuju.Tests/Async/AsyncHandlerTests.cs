using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class AsyncHandlerTests
{
    [TestMethod]
    public void TheButtonIsDisabledWhileItsHandlerRunsAndCannotBeReentered()
    {
        Saver saver = null!;
        using var ui = Harness.Open(() => saver = new Saver());
        StackLayout button = saver.SaveButton;

        ui.Window.Click(button);
        Assert.AreEqual(1, saver.Started);
        Assert.IsFalse(button.IsEnabled, "Disabled while the task runs.");
        ui.Settle();

        ui.Window.Click(button);
        ui.Pump();
        Assert.AreEqual(1, saver.Started, "A click while disabled is ignored.");
        Assert.AreEqual(0, saver.Saved);

        saver.Gate.SetResult();
        Assert.IsFalse(button.IsEnabled, "Nothing happens until the UI thread runs the continuation.");
        ui.Pump();
        Assert.AreEqual(1, saver.Saved);
        Assert.IsTrue(button.IsEnabled, "Enabled again when the task ends.");
        Assert.AreEqual("Saved 1", ui.All<TextNode>()[0].Content);

        saver.Gate = new TaskCompletionSource();
        ui.Window.Click(button);
        Assert.AreEqual(2, saver.Started, "Clickable again.");
    }

    [TestMethod]
    public void FailuresReachTheApplicationsHandlerOnTheUIThread()
    {
        var gate = new TaskCompletionSource();
        var platform = new TestPlatform();
        StackLayout button = null!;
        var app = new TestApp(() => button = Button("Fail", async () =>
        {
            await gate.Task;
            throw new FormatException("after await");
        }));
        platform.Script = p =>
        {
            TestWindow window = p.Windows[0];
            window.Settle();
            window.Click(button);
            gate.SetResult();
            p.DrainPosted();
            Assert.IsTrue(button.IsEnabled, "Re-enabled even though the handler failed.");
            window.Events.OnCloseRequested();
        };

        App.Run(app, platform);
        Assert.HasCount(1, app.Errors);
        Assert.IsInstanceOfType<FormatException>(app.Errors[0]);
    }

    [TestMethod]
    public void AnUnhandledFailureMeansWhatASynchronousOneMeans()
    {
        // A synchronous handler's exception leaves the pointer callback and so App.Run.
        var platform = new TestPlatform();
        StackLayout button = null!;
        platform.Script = p =>
        {
            p.Windows[0].Settle();
            p.Windows[0].Click(button);
        };
        Assert.ThrowsExactly<FormatException>(() =>
            App.Run(new TestApp(() => button = Button("Sync", () => throw new FormatException("sync")), handleErrors: false), platform));

        // An asynchronous handler's exception leaves the work item that reports it, and so App.Run.
        var gate = new TaskCompletionSource();
        platform = new TestPlatform();
        platform.Script = p =>
        {
            p.Windows[0].Settle();
            p.Windows[0].Click(button);
            gate.SetResult();
        };
        FormatException thrown = Assert.ThrowsExactly<FormatException>(() =>
            App.Run(new TestApp(() => button = Button("Async", async () =>
            {
                await gate.Task;
                throw new FormatException("async");
            }), handleErrors: false), platform));
        Assert.AreEqual("async", thrown.Message);
        Assert.Contains("AnUnhandledFailureMeansWhatASynchronousOneMeans", thrown.StackTrace!, "The original stack trace is kept.");
    }

    [TestMethod]
    public void RemovingABranchCancelsItsTokenButLetsHandlersCleanUpAndReportFailures()
    {
        var shown = new Signal<bool>(true);
        var log = new List<string>();
        var saved = new TaskCompletionSource();
        var released = new TaskCompletionSource();
        var error = new IOException("Save failed");
        StackLayout wait = null!, save = null!;
        CancellationToken token = default;
        var app = new TestApp(() => Column(Show(() => shown.Value, () => Row(
            wait = Button("Wait", async ct =>
            {
                token = ct;
                try
                {
                    await Task.Delay(Timeout.Infinite, ct);
                    log.Add("unexpected success");
                }
                finally
                {
                    log.Add("cleaning up");
                    await released.Task;
                    log.Add("released");
                }
            }),
            save = Button("Save", async () =>
            {
                shown.Value = false;
                await saved.Task;
                log.Add("saved");
                throw error;
            })))));

        var platform = new TestPlatform();
        platform.Script = p =>
        {
            TestWindow window = p.Windows[0];
            window.Settle();
            window.Click(wait);
            Assert.IsFalse(token.IsCancellationRequested);
            window.Click(save);
            window.Settle();
            Assert.IsTrue(token.IsCancellationRequested, "Removing the branch cancelled its token.");

            p.DrainPosted();
            CollectionAssert.AreEqual(new[] { "cleaning up" }, log);
            released.SetResult();
            saved.SetResult();
            p.DrainPosted();
            window.Settle();
            window.Events.OnCloseRequested();
        };

        App.Run(app, platform);
        CollectionAssert.AreEqual(new[] { "cleaning up", "released", "saved" }, log);
        CollectionAssert.AreEqual(new[] { error }, app.Errors, "Only the failed save is reported.");
    }

    [TestMethod]
    public void ACancellationThatIsNotTheScopesIsAFailure()
    {
        StackLayout button = null!;
        var platform = new TestPlatform();
        var app = new TestApp(() => button = Button("Timeout", async () =>
        {
            using var timeout = new CancellationTokenSource();
            timeout.Cancel();
            await Task.Delay(Timeout.Infinite, timeout.Token);
        }));
        platform.Script = p =>
        {
            p.Windows[0].Settle();
            p.Windows[0].Click(button);
            p.DrainPosted();
            p.Windows[0].Events.OnCloseRequested();
        };

        App.Run(app, platform);
        Assert.HasCount(1, app.Errors);
        Assert.IsInstanceOfType<OperationCanceledException>(app.Errors[0]);
    }

    [TestMethod]
    public void AnEffectStopsWithItsBranchButQueuedContinuationsKeepTheirOriginalScope()
    {
        var trigger = new Signal<int>(0);
        var shown = new Signal<bool>(true);
        var gates = new List<TaskCompletionSource>();
        var log = new List<int>();
        var resumed = new List<(Scope? Scope, bool Cancelled)>();

        async Task Load(int value, TaskCompletionSource gate)
        {
            await gate.Task;
            Scope? scope = Scope.CurrentScope;
            resumed.Add((scope, scope?.CancellationToken.IsCancellationRequested == true));
            log.Add(value);
        }

        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
        {
            Effect.Start(() =>
            {
                var gate = new TaskCompletionSource();
                gates.Add(gate);
                _ = Load(trigger.Value, gate);
            });
            return Stack();
        })));

        trigger.Value = 1;
        ui.Settle(); // The effect re-runs inside a flush, not while building.
        Assert.HasCount(2, gates);
        gates[0].SetResult();
        ui.Pump();
        CollectionAssert.AreEqual(new[] { 0 }, log);

        gates[1].SetResult();
        shown.Value = false;
        ui.Settle(); // Remove the branch before draining the already posted continuation.
        trigger.Value = 2;
        ui.Pump();
        Assert.HasCount(2, gates, "The removed effect no longer runs.");
        CollectionAssert.AreEqual(new[] { 0, 1 }, log);
        Assert.AreSame(resumed[0].Scope, resumed[1].Scope);
        Assert.IsFalse(resumed[0].Cancelled);
        Assert.IsTrue(resumed[1].Cancelled);
    }
}
