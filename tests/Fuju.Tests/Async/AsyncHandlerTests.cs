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
    public void TheDisabledStyleIsPaintedWhileTheHandlerRuns()
    {
        Saver saver = null!;
        using var ui = Harness.Open(() => saver = new Saver());
        StackLayout button = saver.SaveButton;
        ui.Window.Click(button);
        ui.Window.Leave();
        ui.Settle();
        Color disabled = button.PeekStyle().Background;
        saver.Gate.SetResult();
        ui.Pump();
        Color enabled = button.PeekStyle().Background;
        Assert.AreNotEqual(enabled, disabled);
    }

    [TestMethod]
    public void AHandlerThatCompletesSynchronouslyReenablesAtOnce()
    {
        int clicks = 0;
        StackLayout button = null!;
        using var ui = Harness.Open(() => button = Button("Go", () =>
        {
            clicks++;
            return Task.CompletedTask;
        }));

        ui.Window.Click(button);
        ui.Window.Click(button);
        Assert.AreEqual(2, clicks);
        Assert.IsTrue(button.IsEnabled);
    }

    [TestMethod]
    public void AccentAndSubtleButtonsTakeAsynchronousHandlersAndCommands()
    {
        var gate = new TaskCompletionSource();
        var allowed = new Signal<bool>(true);
        var command = new Command(() => Task.CompletedTask, () => allowed.Value);
        StackLayout accent = null!, subtle = null!, accentToken = null!, subtleCommand = null!;
        CancellationToken seen = default;
        using var ui = Harness.Open(() => Column(
            accent = AccentButton("Save", async () => await gate.Task),
            subtle = SubtleButton("Later", async () => await gate.Task),
            accentToken = AccentButton("Token", ct => { seen = ct; return Task.CompletedTask; }),
            subtleCommand = SubtleButton("Run", command)));

        ui.Window.Click(accent);
        ui.Window.Click(subtle);
        Assert.IsFalse(accent.IsEnabled, "The accent button is disabled while its task runs.");
        Assert.IsFalse(subtle.IsEnabled, "The subtle button is disabled while its task runs.");
        ui.Window.Click(accentToken);
        Assert.IsTrue(seen.CanBeCanceled, "The handler gets its scope's token.");
        gate.SetResult();
        ui.Pump();
        Assert.IsTrue(accent.IsEnabled);
        Assert.IsTrue(subtle.IsEnabled);

        Assert.IsTrue(subtleCommand.IsEnabled);
        allowed.Value = false;
        ui.Settle();
        Assert.IsFalse(subtleCommand.IsEnabled, "A command button follows CanExecute.");
    }

    [TestMethod]
    public void AnAsyncLambdaPicksTheAsynchronousClickableOverload()
    {
        var gate = new TaskCompletionSource();
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(50).Height(50).Clickable(async () => await gate.Task));
        ui.Window.Click(box);
        Assert.IsFalse(box.IsEnabled, "An async lambda became Func<Task>, not async void.");
        gate.SetResult();
        ui.Pump();
        Assert.IsTrue(box.IsEnabled);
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
    public void ASynchronousThrowFromAHandlerReachesTheApplicationsHandlerToo()
    {
        var platform = new TestPlatform();
        StackLayout button = null!;
        var app = new TestApp(() => button = Button("Fail", (Func<Task>)(() => throw new FormatException("before any await"))));
        platform.Script = p =>
        {
            p.Windows[0].Settle();
            p.Windows[0].Click(button);
            p.DrainPosted();
            p.Windows[0].Events.OnCloseRequested();
        };

        App.Run(app, platform);
        Assert.HasCount(1, app.Errors);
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
    public void WithoutAnApplicationAFailureLeavesTheEventLoop()
    {
        var gate = new TaskCompletionSource();
        StackLayout button = null!;
        using var ui = Harness.Open(() => button = Button("Fail", async () =>
        {
            await gate.Task;
            throw new FormatException("no app");
        }));
        ui.Window.Click(button);
        gate.SetResult();
        Assert.ThrowsExactly<FormatException>(() => ui.Platform.DrainPosted());
        Assert.IsTrue(button.IsEnabled);
    }

    [TestMethod]
    public void DisposingTheScopeCancelsTheHandlerAndNothingAfterTheAwaitRuns()
    {
        var shown = new Signal<bool>(true);
        var log = new List<string>();
        var ignoresToken = new TaskCompletionSource();
        StackLayout cooperative = null!, stubborn = null!;
        CancellationToken token = default;
        var app = new TestApp(() => Column(Show(() => shown.Value, () => Row(
            cooperative = Button("A", async ct =>
            {
                token = ct;
                log.Add("a started");
                await Task.Delay(Timeout.Infinite, ct);
                log.Add("a after");
            }),
            stubborn = Button("B", async () =>
            {
                log.Add("b started");
                await ignoresToken.Task;
                log.Add("b after");
            })))));

        var platform = new TestPlatform();
        long dropped = 0;
        platform.Script = p =>
        {
            TestWindow window = p.Windows[0];
            window.Settle();
            window.Click(cooperative);
            window.Click(stubborn);
            Assert.IsFalse(token.IsCancellationRequested);

            dropped = UIDispatcher.Dropped;
            shown.Value = false;
            window.Settle();
            Assert.IsTrue(token.IsCancellationRequested, "Removing the branch cancelled its token.");

            ignoresToken.SetResult();
            p.DrainPosted();
            window.Settle();
            window.Events.OnCloseRequested();
        };

        App.Run(app, platform);
        CollectionAssert.AreEqual(new[] { "a started", "b started" }, log);
        Assert.IsEmpty(app.Errors, "Cancellation of the scope is not an error.");
        Assert.IsGreaterThanOrEqualTo(dropped + 2, UIDispatcher.Dropped, "Both continuations were dropped.");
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
    public void WorkStartedWhileBuildingBelongsToTheComponent()
    {
        var gate = new TaskCompletionSource();
        var shown = new Signal<bool>(true);
        Loader loader = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => loader = new Loader(gate.Task))));
        Assert.AreEqual(0, loader.Loaded);

        shown.Value = false;
        ui.Settle();
        gate.SetResult();
        ui.Pump();
        Assert.AreEqual(0, loader.Loaded, "The component is gone, so the rest of its build-time work never ran.");
        Assert.AreEqual(0, loader.SubscriptionCount);
    }

    [TestMethod]
    public void WorkStartedByAnEffectRerunBelongsToTheEffectsScope()
    {
        var trigger = new Signal<int>(0);
        var shown = new Signal<bool>(true);
        var gates = new List<TaskCompletionSource>();
        var log = new List<int>();

        async Task Load(int value, TaskCompletionSource gate)
        {
            await gate.Task;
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

        shown.Value = false;
        ui.Settle();
        gates[1].SetResult();
        ui.Pump();
        CollectionAssert.AreEqual(new[] { 0 }, log, "The re-run's work died with the branch.");
    }

    private sealed class Loader(Task source) : Component
    {
        public int Loaded { get => Get(ref field); set => Set(ref field, value); }

        protected override Node Build()
        {
            _ = LoadAsync();
            return Text(() => Loaded.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private async Task LoadAsync()
        {
            await source;
            Loaded++;
        }
    }
}
