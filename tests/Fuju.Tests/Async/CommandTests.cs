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

        public int Saved { get; private set; }

        public StackLayout SaveButton { get; private set; } = null!;

        protected override Node Build() => Column(Text(() => Title), SaveButton = Button("Save", Save));

        private async Task SaveAsync(CancellationToken ct)
        {
            var done = new TaskCompletionSource();
            Saves.Add(done);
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

        Task previous = ui.Host.RootScope.Run(command.ExecuteAsync);
        Assert.IsTrue(command.CanExecute, "CancelPrevious stays executable while running.");
        ui.Host.RootScope.Run(command.Execute);
        Assert.HasCount(2, runs);
        Assert.IsTrue(tokens[0].IsCancellationRequested);
        Assert.IsTrue(command.IsRunning);

        runs[1].SetResult();
        ui.Pump();
        Assert.IsTrue(command.IsRunning, "The superseded action is still finishing.");
        Assert.IsFalse(previous.IsCompleted);

        runs[0].SetResult();
        ui.Pump();
        CollectionAssert.AreEqual(new[] { 1, 0 }, finished);
        Assert.IsNull(command.Error, "The superseded execution's failure is ignored.");
        Assert.IsTrue(previous.IsCanceled);
        Assert.IsFalse(command.IsRunning);
    }

    [TestMethod]
    public void ASharedCommandRemainsBusyAndKeepsTheErrorWhenItsButtonGoes()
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
            throw new IOException("Save failed");
        });
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => button = Button("Go", command))));

        ui.Window.Click(button);
        Assert.IsTrue(command.IsRunning);

        shown.Value = false;
        ui.Settle();
        Assert.IsTrue(token.IsCancellationRequested);
        Assert.IsTrue(command.IsRunning);
        Assert.IsFalse(command.CanExecute, "Another button must not start a second save.");

        gate.SetResult();
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "after" }, log);
        Assert.IsInstanceOfType<IOException>(command.Error);
        Assert.IsFalse(command.IsRunning);
        Assert.IsTrue(command.CanExecute);
        Assert.AreEqual(0, command.SubscriptionCount, "The removed button left no subscriptions on the command.");
    }

    [TestMethod]
    public void ExecuteAsyncWaitsForCancellationCleanup()
    {
        using var ui = Harness.Open(() => Stack());
        var scope = new Scope(ui.Host.RootScope);
        var released = new TaskCompletionSource();
        var command = new Command(async ct =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
            finally
            {
                await released.Task;
            }
        });

        Task execution = scope.Run(command.ExecuteAsync);
        scope.Dispose();
        ui.Pump();
        Assert.IsFalse(execution.IsCompleted);
        Assert.IsTrue(command.IsRunning);
        released.SetResult();
        ui.Pump();
        Assert.IsTrue(execution.IsCanceled);
        Assert.IsFalse(command.IsRunning);
        Assert.IsNull(command.Error);
    }
}
