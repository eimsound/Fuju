using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("async", "Commands, resources and inboxes", PageGroup.Async, Icon = nameof(FluentIcons.ArrowSync20Regular),
    Description = "Asynchronous work as state: a Command that disables its button while it runs, a Resource that loads again when what it reads changes, Await that shows loading, failure and the result, and an Inbox that brings data from another thread.",
    Keywords = "async await task command resource inbox background cancel debounce loading error thread")]
public sealed partial class AsyncPage : Component
{
    protected override Node Build() => Column(
            Example<CommandExample>("async-command", "Command", "Running, cancellable, and its error shown as state."),
            Example<ResourceExample>("async-resource", "Resource", "Type to search: the load is debounced, and a newer query cancels the older one."),
            Example<AwaitExample>("async-await", "Await", "Loading, then the value, or the error with a retry."),
            Example<InboxExample>("async-inbox", "Inbox and Background", "A background thread produces values; the inbox hands them to the UI thread in order."),
            Example<StreamExample>("async-stream", "An asynchronous stream", "Inbox.Consume enumerates an IAsyncEnumerable on the thread pool and hands each item to the UI thread; it stops when the component goes away."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class StreamExample : Component
    {
        [State] public partial int Ticks { get; set; }

        private static async IAsyncEnumerable<int> Clock([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            for (int i = 1; !ct.IsCancellationRequested; i++)
            {
                await Task.Delay(InstantDelays ? 500 : 1000, ct);
                yield return i;
            }
        }

        protected override Node Build()
        {
            Inbox.Consume(Clock(), tick => Ticks = tick);
            return Text(() => $"{Ticks} seconds since this example appeared").TestId("async-stream-ticks");
        }
    }

    [Example]
    public sealed partial class CommandExample : Component
    {
        [State] public partial int Saved { get; set; }
        [State] public partial bool Fails { get; set; }

        public Command Save => field ??= new(async ct =>
        {
            await Delay(1200, ct);
            if (Fails)
                throw new InvalidOperationException("The server said no.");
            Saved++;
        });

        protected override Node Build() => Column(
            Row(
                Button("Save", Save).TestId("async-save"),
                Button("Cancel", () => Save.Cancel()).Enabled(() => Save.IsRunning),
                CheckBox("Fail next time", () => Fails, v => Fails = v)).Gap(8).AlignItems(Align.Center),
            Show(() => Save.IsRunning, () => ProgressBar().Width(200)),
            Text(() => Save.Error is { } error ? "Failed: " + error.Message : $"Saved {Saved} times")
                .Color(() => Save.Error is null ? FluentColors.TextFillColorPrimary : FluentColors.SystemFillColorCritical))
            .Gap(12);
    }

    [Example]
    public sealed partial class ResourceExample : Component
    {
        private static readonly string[] Fruits = ["Apple", "Apricot", "Banana", "Blackberry", "Cherry", "Date", "Fig", "Grape", "Kiwi", "Lemon", "Lime", "Mango", "Orange", "Peach", "Pear", "Plum"];

        [State] public partial string Query { get; set; } = "";

        private Resource<string[]> Matches => field ??= Resource.Create(() => Query, async (query, ct) =>
        {
            await Delay(400, ct); // A server's round trip.
            return Fruits.Where(f => f.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        }, debounce: TimeSpan.FromMilliseconds(250));

        protected override Node Build() => Column(
            TextField(() => Query, v => Query = v).Placeholder("Search fruit").AccessibleName("Search").Width(240),
            Row(
                Show(() => Matches.IsLoading, () => ProgressRing().Width(16).Height(16)),
                Text(() => Matches.HasValue ? $"{Matches.Value!.Length} found" : "")).Gap(8).AlignItems(Align.Center),
            Wrap(For(() => Matches.Value ?? [], f => f, f => Text(f).Padding(8, 4).Background(FluentColors.SubtleFillColorSecondary).CornerRadius(4))).Gap(6, 6))
            .Gap(12);
    }

    [Example]
    public sealed partial class AwaitExample : Component
    {
        [State] public partial int Attempt { get; set; }

        protected override Node Build() => Column(
            Await(() => Attempt, async (attempt, ct) =>
                {
                    await Delay(800, ct);
                    if (attempt % 2 == 1)
                        throw new TimeoutException("The request timed out.");
                    return DateTime.Now.ToString("T", CultureInfo.InvariantCulture);
                },
                loading: () => Row(ProgressRing().Width(16).Height(16), Text("Loading…")).Gap(8),
                error: e => Row(Text(e.Message).Color(FluentColors.SystemFillColorCritical), Button("Retry", () => Attempt++)).Gap(8).AlignItems(Align.Center),
                content: time => Row(Text("Loaded at " + time), Button("Load again (fails)", () => Attempt++)).Gap(8).AlignItems(Align.Center)))
            .Gap(12);
    }

    [Example]
    public sealed partial class InboxExample : Component
    {
        [State] public partial int Received { get; set; }
        [State] public partial double Last { get; set; }

        protected override Node Build()
        {
            var inbox = new Inbox<double>(value => { Received++; Last = value; });
            return Column(
                Button("Start 50 readings on a background thread", () => _ = Background.Run(ct =>
                {
                    var random = new Random();
                    for (int i = 0; i < 50 && !ct.IsCancellationRequested; i++)
                    {
                        Pause(20);
                        inbox.Send(random.NextDouble() * 100);
                    }
                })),
                Text(() => $"{Received} readings, the last {Last.ToString("F1", CultureInfo.InvariantCulture)}"),
                ProgressBar(() => Last))
                .Gap(12);
        }
    }
}
