using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class AwaitTests
{
    private sealed class Profile : Component
    {
        public static readonly List<(int Id, TaskCompletionSource<Person> Result, CancellationToken Token)> Calls = [];

        public int UserId { get => Get(ref field); set => Set(ref field, value); } = 1;

        protected override Node Build() =>
            Column(Await(
                source: () => UserId,
                load: (id, ct) =>
                {
                    var result = new TaskCompletionSource<Person>();
                    Calls.Add((id, result, ct));
                    return result.Task;
                },
                loading: () => Text("Loading"),
                error: e => Text("Failed: " + e.Message),
                content: person => Text(() => person.First + " " + person.Age.ToString(System.Globalization.CultureInfo.InvariantCulture))));
    }

    private static string Shown(Harness ui) => string.Join("|", ui.All<TextNode>().ConvertAll(t => t.Content));

    [TestMethod]
    public void TheSubtreeFollowsLoadingFailureAndContent()
    {
        Profile.Calls.Clear();
        Profile profile = null!;
        using var ui = Harness.Open(() => profile = new Profile());
        Assert.AreEqual("Loading", Shown(ui));
        AwaitNode<Person> node = ui.One<AwaitNode<Person>>();
        Assert.IsTrue(node.Resource.IsLoading);

        var ada = new Person { First = "Ada", Age = 36 };
        Profile.Calls[0].Result.SetResult(ada);
        ui.Pump();
        Assert.AreEqual("Ada 36", Shown(ui));

        ada.Age = 37;
        ui.Settle();
        Assert.AreEqual("Ada 37", Shown(ui), "Bindings inside the content stay live.");
        TextNode contentText = ui.One<TextNode>();

        profile.UserId = 2;
        ui.Settle();
        Assert.AreEqual("Loading", Shown(ui));
        Assert.IsTrue(Profile.Calls[0].Token.IsCancellationRequested || Profile.Calls[0].Result.Task.IsCompleted);
        Assert.AreEqual(0, ada.SubscriptionCount, "The content subtree's bindings were disposed with it.");
        Assert.IsFalse(contentText.IsMounted);

        Profile.Calls[1].Result.SetException(new FormatException("not found"));
        ui.Pump();
        Assert.AreEqual("Failed: not found", Shown(ui));

        node.Resource.Reload();
        ui.Settle();
        Assert.AreEqual("Loading", Shown(ui));
        Profile.Calls[2].Result.SetResult(new Person { First = "Grace", Age = 45 });
        ui.Pump();
        Assert.AreEqual("Grace 45", Shown(ui));
    }

    [TestMethod]
    public void ANewValueRebuildsTheContentEvenWithoutAVisibleLoadingFrame()
    {
        var source = new Signal<int>(1);
        int built = 0;
        using var ui = Harness.Open(() => Column(Await(
            () => source.Value,
            (n, _) => Task.FromResult(n * 10),
            loading: null,
            error: null,
            content: n =>
            {
                built++;
                return Text(n.ToString(System.Globalization.CultureInfo.InvariantCulture));
            })));
        Assert.AreEqual("10", Shown(ui));
        source.Value = 2;
        ui.Settle();
        Assert.AreEqual("20", Shown(ui));
        Assert.AreEqual(2, built);
    }

    [TestMethod]
    public void RemovingTheAwaitCancelsTheLoadAndLeavesNoSubscriptions()
    {
        var shown = new Signal<bool>(true);
        var source = new Signal<int>(1);
        var calls = new List<(TaskCompletionSource<int> Result, CancellationToken Token)>();
        AwaitNode<int>? node = null;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => node = Await(
            () => source.Value,
            (n, ct) =>
            {
                var result = new TaskCompletionSource<int>();
                calls.Add((result, ct));
                return result.Task;
            },
            loading: () => Text("Loading"),
            error: null,
            content: n => Text(() => "Value " + (n + source.Value).ToString(System.Globalization.CultureInfo.InvariantCulture))))));

        calls[0].Result.SetResult(1);
        ui.Pump();
        Assert.AreEqual("Value 2", Shown(ui));
        Assert.AreEqual(1, node!.Resource.Generation);
        source.Value = 5;
        ui.Settle();
        Assert.AreEqual("Loading", Shown(ui));

        shown.Value = false;
        ui.Settle();
        Assert.IsTrue(calls[1].Token.IsCancellationRequested);
        Assert.AreEqual(0, source.SubscriptionCount, "Neither the resource nor any subtree still reads the source.");
        Assert.AreEqual(0, node.Resource.SubscriptionCount, "Nothing reads the resource either.");
        Assert.IsTrue(node.Resource.IsDisposed);

        calls[1].Result.SetResult(7);
        ui.Pump();
        Assert.AreEqual("", Shown(ui));
        Assert.HasCount(2, calls);
    }

    [TestMethod]
    public void ATrackedLoaderAndAnExistingResourceWorkToo()
    {
        var person = new Person { First = "ada" };
        Resource<string>? shared = null;
        using var ui = Harness.Open(() =>
        {
            shared = Resource.Create(ct => Task.FromResult(person.First.ToUpperInvariant()));
            return Column(
                Await(ct => Task.FromResult(person.First.Length), loading: null, error: null, content: n => Text("len " + n.ToString(System.Globalization.CultureInfo.InvariantCulture))),
                Await(shared, loading: null, error: null, content: s => Text(s)));
        });
        Assert.AreEqual("len 3|ADA", Shown(ui));
        person.First = "grace";
        ui.Settle();
        Assert.AreEqual("len 5|GRACE", Shown(ui));
    }
}
