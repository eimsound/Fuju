using System.Threading.Channels;
using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace Async.Tests;

[TestClass]
public sealed class AsyncTests
{
    [TestMethod]
    public void AnAsyncHandlerDisablesItsButtonUntilItsTaskEnds()
    {
        var store = new ControlledStore();
        using var ui = UITest.Mount(() => new NoteEditor(store));
        Node save = ui.FindByTestId("save");

        ui.Click(save);
        Assert.IsFalse(save.IsEnabled, "disabled while the task runs");
        ui.Click(ui.FindByText("Save")); // ignored: nothing is pending twice
        Assert.AreEqual(1, store.Calls);

        store.Pending!.SetResult();
        ui.RunUntilIdle();

        Assert.IsTrue(save.IsEnabled);
        Assert.AreEqual("Saved", ui.FindByTestId<TextNode>("status").Content);
    }

    [TestMethod]
    public void AFailedHandlerReachesTheApplication()
    {
        var store = new ControlledStore();
        var app = new NotesApp(store);
        UITest.Run(app, ui =>
        {
            ui.Click(ui.FindByTestId("save"));
            store.Pending!.SetException(new IOException("The disk is full."));
            ui.RunUntilIdle();

            Assert.AreEqual("The disk is full.", app.LastError);
            Assert.IsTrue(ui.FindByTestId("save").IsEnabled);
        });
    }

    [TestMethod]
    public void WithoutAnApplicationAFailureFailsTheTest()
    {
        var store = new ControlledStore();
        using var ui = UITest.Mount(() => new NoteEditor(store));
        ui.Click(ui.FindByTestId("save"));
        store.Pending!.SetException(new IOException("The disk is full."));

        Assert.ThrowsExactly<IOException>(ui.RunUntilIdle);
    }

    [TestMethod]
    public void BackgroundWorkComesBackToTheUIThread()
    {
        using var ui = UITest.Mount(() => new PrimeCounter());

        ui.Click(ui.FindByText("Count primes")); // runs until idle, which waits for the background work

        Assert.AreEqual("9592 primes below 100000", ui.FindByTestId<TextNode>("result").Content);
    }

    [TestMethod]
    public void UnmountingCancelsAndNothingAfterTheAwaitRuns()
    {
        var time = new ManualTimeProvider();
        int cleanUps = 0;
        var shown = new Signal<bool>(true);
        using var ui = UITest.Mount(() => Show(() => shown.Value, () => new Reminder(time, () => cleanUps++)));
        Reminder reminder = ui.Find<Reminder>();

        ui.Click(ui.FindByText("Remind me in a minute"));
        Assert.AreEqual("Waiting", reminder.Status);
        shown.Value = false;
        ui.RunUntilIdle();
        time.Advance(TimeSpan.FromMinutes(2));
        ui.RunUntilIdle();

        Assert.AreEqual("Waiting", reminder.Status);
        Assert.AreEqual(0, cleanUps, "the finally block did not run");
    }

    [TestMethod]
    public void WhileMountedTheAwaitResumes()
    {
        var time = new ManualTimeProvider();
        int cleanUps = 0;
        using var ui = UITest.Mount(() => new Reminder(time, () => cleanUps++));

        ui.Click(ui.FindByText("Remind me in a minute"));
        time.Advance(TimeSpan.FromMinutes(1));
        ui.RunUntilIdle();

        Assert.AreEqual("Time is up", ui.Find<Reminder>().Status);
        Assert.AreEqual(1, cleanUps);
    }

    [TestMethod]
    public void ACallbackOnTheScopesTokenRunsWhenTheComponentUnmounts()
    {
        var feed = new CountingFeed();
        var shown = new Signal<bool>(true);
        using var ui = UITest.Mount(() => Show(() => shown.Value, () => new LiveIndicator(feed)));
        Assert.AreEqual((1, 0), (feed.Opened, feed.Closed));

        shown.Value = false;
        ui.RunUntilIdle();

        Assert.AreEqual((1, 1), (feed.Opened, feed.Closed));
    }

    [TestMethod]
    public void ACommandEnablesItsButtonAndKeepsItsError()
    {
        var api = new ControlledPublishing();
        using var ui = UITest.Mount(() => new Publisher(api));
        Node publish = ui.FindByTestId("publish");
        Assert.IsFalse(publish.IsEnabled, "canExecute is false while the title is empty");

        ui.Type(ui.FindByTestId("title"), "Release notes");
        Assert.IsTrue(publish.IsEnabled);

        ui.Click(publish);
        Assert.IsFalse(publish.IsEnabled, "disabled while it runs");
        Assert.AreEqual("Publishing", ui.FindByTestId<TextNode>("status").Content);

        api.Pending!.SetException(new InvalidOperationException("The server refused."));
        ui.RunUntilIdle(); // a command's failure is kept in Error, not thrown

        Assert.AreEqual("The server refused.", ui.FindByTestId<TextNode>("status").Content);
        Assert.IsTrue(publish.IsEnabled);
    }

    [TestMethod]
    public void ExecutingACommandInATestReturnsATask()
    {
        var api = new ControlledPublishing();
        using var ui = UITest.Mount(() => new Publisher(api));
        Publisher publisher = ui.Find<Publisher>();
        publisher.Title = "Notes";
        ui.RunUntilIdle();

        Task done = publisher.Publish.ExecuteAsync();
        api.Pending!.SetResult();
        ui.Await(done);

        Assert.IsNull(publisher.Publish.Error);
    }

    [TestMethod]
    public void AwaitShowsLoadingThenTheContentAndReloadsWhenTheSourceChanges()
    {
        var users = new ControlledDirectory();
        using var ui = UITest.Mount(() => new UserCard(users));
        Assert.IsNotNull(ui.FindByText("Loading"));

        users.Names[0].SetResult("Ada");
        ui.RunUntilIdle();
        Assert.AreEqual("Ada", ui.FindByTestId<TextNode>("name").Content);

        ui.Find<UserCard>().UserId = 2;
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.FindByText("Loading"));

        users.Names[1].SetException(new TimeoutException("No answer."));
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.FindByText("Could not load the user: No answer."));
    }

    [TestMethod]
    public void AResourceDebouncesAndCancelsTheLoadItSupersedes()
    {
        var users = new ControlledDirectory();
        var time = new ManualTimeProvider();
        using var ui = UITest.Mount(() => new UserSearch(users, time));
        UserSearch search = ui.Find<UserSearch>();
        Assert.HasCount(1, users.Queries, "the first load starts at once");

        search.Query = "a";
        ui.RunUntilIdle();
        time.Advance(TimeSpan.FromMilliseconds(200));
        search.Query = "ad";
        ui.RunUntilIdle();
        time.Advance(TimeSpan.FromMilliseconds(200));
        ui.RunUntilIdle();
        Assert.HasCount(1, users.Queries, "still within 300 ms of the last change");
        Assert.AreEqual("Searching", ui.FindByTestId<TextNode>("busy").Content);
        Assert.IsTrue(users.Tokens[0].IsCancellationRequested, "the first load was superseded");

        time.Advance(TimeSpan.FromMilliseconds(100));
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { "", "ad" }, users.Queries);

        users.Searches[0].SetResult(["stale"]); // a superseded load's result is ignored
        users.Searches[1].SetResult(["Ada", "Adele"]);
        ui.RunUntilIdle();
        Assert.AreEqual("Ada, Adele", ui.FindByTestId<TextNode>("results").Content);
    }

    [TestMethod]
    public void AnInboxDeliversOnTheUIThread()
    {
        var thermometer = new ThreadedThermometer();
        using var ui = UITest.Mount(() => new TemperatureView(thermometer));

        thermometer.Publish(21.5);
        ui.RunUntil(() => ui.FindByTestId<TextNode>("temperature").Content == "21.5 degrees");
    }

    [TestMethod]
    public void ConsumeHandsAStreamToTheUIThreadAndStopsOnUnmount()
    {
        var channel = Channel.CreateUnbounded<string>();
        var shown = new Signal<bool>(true);
        using var ui = UITest.Mount(() => Show(() => shown.Value, () => new ChatView(channel.Reader.ReadAllAsync())));

        channel.Writer.TryWrite("hello");
        channel.Writer.TryWrite("there");
        ui.RunUntil(() => ui.FindByTestId<TextNode>("chat").Content == "2 messages, the last: there");

        ChatView chat = ui.Find<ChatView>();
        shown.Value = false;
        ui.RunUntilIdle();
        channel.Writer.TryWrite("late");
        ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
        Assert.HasCount(2, chat.Messages);
    }

    private sealed class CountingFeed : IFeed
    {
        public int Opened { get; private set; }
        public int Closed { get; private set; }

        public void Open() => Opened++;
        public void Close() => Closed++;
    }

    private sealed class ControlledStore : INoteStore
    {
        public int Calls { get; private set; }

        public TaskCompletionSource? Pending { get; private set; }

        public Task SaveAsync(string text, CancellationToken cancellationToken)
        {
            Calls++;
            Pending = new TaskCompletionSource();
            return Pending.Task;
        }
    }

    private sealed class ControlledPublishing : IPublishing
    {
        public TaskCompletionSource? Pending { get; private set; }

        public Task PublishAsync(string title, CancellationToken cancellationToken)
        {
            Pending = new TaskCompletionSource();
            return Pending.Task;
        }
    }

    private sealed class ControlledDirectory : IUserDirectory
    {
        public List<TaskCompletionSource<string>> Names { get; } = [];
        public List<TaskCompletionSource<string[]>> Searches { get; } = [];
        public List<string> Queries { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];

        public Task<string> GetNameAsync(int id, CancellationToken cancellationToken)
        {
            var source = new TaskCompletionSource<string>();
            Names.Add(source);
            return source.Task;
        }

        public Task<string[]> SearchAsync(string query, CancellationToken cancellationToken)
        {
            var source = new TaskCompletionSource<string[]>();
            Searches.Add(source);
            Queries.Add(query);
            Tokens.Add(cancellationToken);
            return source.Task;
        }
    }

    private sealed class ThreadedThermometer : IThermometer
    {
        private Func<double, bool>? _onReading;

        public void Subscribe(Func<double, bool> onReading) => _onReading = onReading;

        public void Publish(double value) => new Thread(() => _onReading!(value)).Start();
    }
}
