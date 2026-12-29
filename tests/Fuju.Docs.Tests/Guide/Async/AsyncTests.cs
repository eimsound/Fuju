using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace Async.Tests;

[TestClass]
public sealed class AsyncTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        var store = new ControlledStore();
        using (var ui = UITest.Mount(() => new NoteEditor(store)))
        {
            ui.Click(ui.FindByTestId("save"));
            store.Pending!.SetResult();
            ui.RunUntilIdle();
            Assert.AreEqual("Saved", ui.FindByTestId<TextNode>("status").Content);
        }

        var failedStore = new ControlledStore();
        var app = new NotesApp(failedStore);
        UITest.Run(app, ui =>
        {
            ui.Click(ui.FindByTestId("save"));
            failedStore.Pending!.SetException(new IOException("The disk is full."));
            ui.RunUntilIdle();
            Assert.AreEqual("The disk is full.", app.LastError);
        });

        using (var ui = UITest.Mount(() => new PrimeCounter()))
        {
            ui.Click(ui.FindByText("Count primes"));
            Assert.AreEqual("9592 primes below 100000", ui.FindByTestId<TextNode>("result").Content);
        }

        var reminderTime = new ManualTimeProvider();
        var shownReminder = new Signal<bool>(true);
        int cleanedUp = 0;
        var reminder = new Reminder(reminderTime, () => cleanedUp++);
        using (var ui = UITest.Mount(() => Show(() => shownReminder.Value, () => reminder)))
        {
            ui.Click(ui.FindByText("Remind me in a minute"));
            shownReminder.Value = false;
            ui.RunUntil(() => cleanedUp == 1);
            reminderTime.Advance(TimeSpan.FromMinutes(2));
            ui.RunUntilIdle();
            Assert.AreEqual("Waiting", reminder.Status);
            Assert.AreEqual(1, cleanedUp);
        }

        var feed = new CountingFeed();
        var shownFeed = new Signal<bool>(true);
        using (var ui = UITest.Mount(() => Show(() => shownFeed.Value, () => new LiveIndicator(feed))))
        {
            shownFeed.Value = false;
            ui.RunUntilIdle();
            Assert.AreEqual((1, 1), (feed.Opened, feed.Closed));
        }

        var publishing = new ControlledPublishing();
        using (var ui = UITest.Mount(() => new Publisher(publishing)))
        {
            ui.Type(ui.FindByTestId("title"), "Release notes");
            ui.Click(ui.FindByTestId("publish"));
            publishing.Pending!.SetResult();
            ui.RunUntilIdle();
        }

        var directory = new ControlledDirectory();
        using (var ui = UITest.Mount(() => new UserCard(directory)))
        {
            directory.Names[0].SetResult("Ada");
            ui.RunUntilIdle();
            Assert.AreEqual("Ada", ui.FindByTestId<TextNode>("name").Content);
        }

        var team = new ControlledDirectory();
        using (var ui = UITest.Mount(() => new TeamList(team)))
        {
            team.Searches[0].SetResult(["Ada"]);
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Refresh"));
            Assert.AreEqual("Updating", ui.FindByTestId<TextNode>("updating").Content);
            Assert.IsNotNull(ui.FindByText("Ada"), "kept while it loads again");
            team.Searches[1].SetResult(["Ada", "Grace"]);
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.FindByText("Grace"));
        }

        var searchDirectory = new ControlledDirectory();
        var searchTime = new ManualTimeProvider();
        using (var ui = UITest.Mount(() => new UserSearch(searchDirectory, searchTime)))
        {
            ui.Find<UserSearch>().Query = "ad";
            ui.RunUntilIdle();
            searchTime.Advance(TimeSpan.FromMilliseconds(350));
            ui.RunUntilIdle();
            searchDirectory.Searches[^1].SetResult(["Ada"]);
            ui.RunUntilIdle();
        }

        var thermometer = new ThreadedThermometer();
        using (var ui = UITest.Mount(() => new TemperatureView(thermometer)))
        {
            thermometer.Publish(21.5);
            ui.RunUntil(() => ui.FindByTestId<TextNode>("temperature").Content == "21.5 degrees");
        }

        var channel = Channel.CreateUnbounded<string>();
        var gotToken = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var shownChat = new Signal<bool>(true);
        using (var ui = UITest.Mount(() => Show(() => shownChat.Value, () => new ChatView(ObserveCancellation(channel.Reader, gotToken)))))
        {
            ui.Await(gotToken.Task);
            channel.Writer.TryWrite("hello");
            ui.RunUntil(() => ui.FindByTestId<TextNode>("chat").Content.StartsWith("1 messages", StringComparison.Ordinal));
            shownChat.Value = false;
            channel.Writer.Complete();
            ui.RunUntilIdle();
        }

        static async IAsyncEnumerable<string> ObserveCancellation(
            ChannelReader<string> reader,
            TaskCompletionSource<CancellationToken> gotToken,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            gotToken.TrySetResult(cancellationToken);
            await foreach (string item in reader.ReadAllAsync(cancellationToken))
                yield return item;
        }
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
        public TaskCompletionSource? Pending { get; private set; }

        public Task SaveAsync(string text)
        {
            Pending = new TaskCompletionSource();
            return Pending.Task;
        }
    }

    private sealed class ControlledPublishing : IPublishing
    {
        public TaskCompletionSource? Pending { get; private set; }

        public Task PublishAsync(string title)
        {
            Pending = new TaskCompletionSource();
            return Pending.Task;
        }
    }

    private sealed class ControlledDirectory : IUserDirectory
    {
        public List<TaskCompletionSource<string>> Names { get; } = [];
        public List<TaskCompletionSource<string[]>> Searches { get; } = [];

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
