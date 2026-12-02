using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class CommandTests
{
    /// <summary>The usual declaration pattern, with a save whose completion the test controls.</summary>
    private sealed class Editor : Component
    {
        public string Title { get => Get(ref field); set => Set(ref field, value); } = "";

        public Command Save => field ??= new(SaveAsync, canExecute: () => Title.Length > 0);

        public List<TaskCompletionSource> Saves { get; } = [];

        public List<CancellationToken> Tokens { get; } = [];

        public int Saved { get; private set; }

        public StackLayout SaveButton { get; private set; } = null!;

        protected override Node Build() => Column(Text(() => Title), SaveButton = Button("Save", Save));

        private async Task SaveAsync(CancellationToken ct)
        {
            var done = new TaskCompletionSource();
            Saves.Add(done);
            Tokens.Add(ct);
            await done.Task.WaitAsync(ct);
            Saved++;
        }
    }

    private static (Harness Ui, Editor Editor) Open()
    {
        Editor editor = null!;
        Harness ui = Harness.Open(() => editor = new Editor());
        return (ui, editor);
    }

    [TestMethod]
    public void CanExecuteFollowsItsConditionAndTheButtonFollowsCanExecute()
    {
        (Harness ui, Editor editor) = Open();
        using (ui)
        {
            Assert.IsFalse(editor.Save.CanExecute);
            Assert.IsFalse(editor.SaveButton.IsEnabled);

            editor.Title = "Draft";
            ui.Settle();
            Assert.IsTrue(editor.Save.CanExecute);
            Assert.IsTrue(editor.SaveButton.IsEnabled, "The binding re-ran when the condition's input changed.");

            editor.Save.Execute();
            Assert.HasCount(1, editor.Saves, "Execute outside any scope runs, in no scope.");
            Assert.IsFalse(editor.Save.CanExecute);
            ui.Settle();
            Assert.IsFalse(editor.SaveButton.IsEnabled, "Disabled while it runs, whoever started it.");
        }
    }

    [TestMethod]
    public void ExecutingMovesThroughRunningToIdle()
    {
        (Harness ui, Editor editor) = Open();
        using (ui)
        {
            editor.Title = "Draft";
            ui.Settle();
            Command save = editor.Save;
            Assert.IsFalse(save.IsRunning);
            Assert.IsNull(save.Error);

            ui.Window.Click(editor.SaveButton);
            Assert.IsTrue(save.IsRunning);
            Assert.IsFalse(save.CanExecute, "Disallow: not while running.");
            ui.Settle();
            Assert.IsFalse(editor.SaveButton.IsEnabled);

            ui.Window.Click(editor.SaveButton);
            save.Execute();
            Assert.HasCount(1, editor.Saves, "Executions while running are ignored.");

            editor.Saves[0].SetResult();
            ui.Pump();
            Assert.IsFalse(save.IsRunning);
            Assert.IsTrue(save.CanExecute);
            Assert.IsNull(save.Error);
            Assert.AreEqual(1, editor.Saved);
            Assert.IsTrue(editor.SaveButton.IsEnabled);
        }
    }

    [TestMethod]
    public void AFailureSetsErrorAndTheNextExecutionClearsIt()
    {
        using var ui = Harness.Open(() => Stack());
        var gate = new TaskCompletionSource();
        var command = new Command(async () =>
        {
            await gate.Task;
            throw new FormatException("save failed");
        });
        var errorSeen = new List<Exception?>();
        ui.Host.RootScope.Run(() => Effect.Start(() => errorSeen.Add(command.Error)));

        Task done = ui.Host.RootScope.Run(command.ExecuteAsync);
        gate.SetResult();
        ui.Pump();
        Assert.IsInstanceOfType<FormatException>(command.Error);
        Assert.IsFalse(command.IsRunning);
        Assert.IsTrue(done.IsCompletedSuccessfully, "ExecuteAsync does not fail; the error is in Error.");
        Assert.AreEqual(2, errorSeen.Count, "Error is tracked.");

        gate = new TaskCompletionSource();
        ui.Host.RootScope.Run(command.Execute);
        Assert.IsNull(command.Error, "Starting again clears the error.");
        command.ClearError();
    }

    [TestMethod]
    public void CancelEndsTheExecutionWithoutAnError()
    {
        (Harness ui, Editor editor) = Open();
        using (ui)
        {
            editor.Title = "Draft";
            ui.Settle();
            ui.Window.Click(editor.SaveButton);
            Assert.IsTrue(editor.Save.IsRunning);

            editor.Save.Cancel();
            Assert.IsTrue(editor.Tokens[0].IsCancellationRequested);
            ui.Pump();
            Assert.IsFalse(editor.Save.IsRunning);
            Assert.IsNull(editor.Save.Error, "Cancellation is not a failure.");
            Assert.AreEqual(0, editor.Saved);
        }
    }

    [TestMethod]
    public void CancelPreviousRestartsAndIgnoresTheSupersededOutcome()
    {
        using var ui = Harness.Open(() => Stack());
        var runs = new List<TaskCompletionSource>();
        var tokens = new List<CancellationToken>();
        var finished = new List<int>();
        var command = new Command(async ct =>
        {
            int n = runs.Count;
            var gate = new TaskCompletionSource();
            runs.Add(gate);
            tokens.Add(ct);
            await gate.Task; // Ignores the token on purpose.
            finished.Add(n);
            if (n == 0)
                throw new FormatException("stale failure");
        }, reentrancy: CommandReentrancy.CancelPrevious);

        ui.Host.RootScope.Run(command.Execute);
        Assert.IsTrue(command.CanExecute, "CancelPrevious stays executable while running.");
        ui.Host.RootScope.Run(command.Execute);
        Assert.HasCount(2, runs);
        Assert.IsTrue(tokens[0].IsCancellationRequested);
        Assert.IsTrue(command.IsRunning);

        runs[1].SetResult();
        ui.Pump();
        Assert.IsFalse(command.IsRunning);

        runs[0].SetResult();
        ui.Pump();
        CollectionAssert.AreEqual(new[] { 1, 0 }, finished);
        Assert.IsNull(command.Error, "The superseded execution's failure is ignored.");
        Assert.IsFalse(command.IsRunning);
    }

    [TestMethod]
    public void AllowRunsExecutionsSideBySide()
    {
        using var ui = Harness.Open(() => Stack());
        var runs = new List<TaskCompletionSource>();
        var command = new Command(() =>
        {
            var gate = new TaskCompletionSource();
            runs.Add(gate);
            return gate.Task;
        }, reentrancy: CommandReentrancy.Allow);

        ui.Host.RootScope.Run(command.Execute);
        ui.Host.RootScope.Run(command.Execute);
        Assert.HasCount(2, runs);
        runs[0].SetResult();
        ui.Pump();
        Assert.IsTrue(command.IsRunning, "One is still running.");
        runs[1].SetResult();
        ui.Pump();
        Assert.IsFalse(command.IsRunning);
    }

    [TestMethod]
    public void AFalseConditionMakesExecuteDoNothing()
    {
        int runs = 0;
        var command = new Command(() =>
        {
            runs++;
            return Task.CompletedTask;
        }, canExecute: () => false);
        Assert.IsTrue(command.ExecuteAsync().IsCompletedSuccessfully);
        command.Execute();
        Assert.AreEqual(0, runs);
    }

    [TestMethod]
    public void ASynchronousCompletionGoesStraightBackToIdle()
    {
        int runs = 0;
        var command = new Command(() =>
        {
            runs++;
            return Task.CompletedTask;
        });
        Task done = command.ExecuteAsync();
        Assert.IsTrue(done.IsCompletedSuccessfully);
        Assert.IsFalse(command.IsRunning);
        Assert.AreEqual(1, runs);
    }

    [TestMethod]
    public void DisposingTheStartingScopeAbandonsTheExecutionAtOnce()
    {
        var shown = new Signal<bool>(true);
        var gate = new TaskCompletionSource();
        var log = new List<string>();
        CancellationToken token = default;
        var command = new Command(async ct =>
        {
            token = ct;
            await gate.Task;
            log.Add("after");
        });
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => button = Button("Go", command))));

        ui.Window.Click(button);
        Assert.IsTrue(command.IsRunning);

        shown.Value = false;
        ui.Settle();
        Assert.IsTrue(token.IsCancellationRequested);
        Assert.IsFalse(command.IsRunning, "Abandoned at once, not when the action notices.");
        Assert.IsTrue(command.CanExecute, "The shared command is usable from elsewhere.");

        gate.SetResult();
        ui.Pump();
        Assert.IsEmpty(log, "Nothing of the abandoned execution ran.");
        Assert.IsNull(command.Error);
        Assert.AreEqual(0, command.SubscriptionCount, "The removed button left no subscriptions on the command.");
    }

    [TestMethod]
    public void ExecuteAsyncIsCancelledWhenTheExecutionIsAbandoned()
    {
        using var ui = Harness.Open(() => Stack());
        var scope = new Scope(ui.Host.RootScope);
        var command = new Command(() => new TaskCompletionSource().Task);
        Task done = scope.Run(command.ExecuteAsync);
        scope.Dispose();
        Assert.IsTrue(done.IsCanceled);
        Assert.IsFalse(command.IsRunning);
    }

    [TestMethod]
    public void IsRunningIsTracked()
    {
        using var ui = Harness.Open(() => Stack());
        var gate = new TaskCompletionSource();
        var command = new Command(() => gate.Task);
        var seen = new List<bool>();
        ui.Host.RootScope.Run(() => Effect.Start(() => seen.Add(command.IsRunning)));
        ui.Host.RootScope.Run(command.Execute);
        ui.Settle();
        gate.SetResult();
        ui.Pump();
        CollectionAssert.AreEqual(new[] { false, true, false }, seen);
    }
}
