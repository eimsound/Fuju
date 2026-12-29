using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class AwaitTests
{
    private sealed class Profile : Component
    {
        public List<TaskCompletionSource<Person>> Calls { get; } = [];

        public int UserId { get => Get(ref field); set => Set(ref field, value); } = 1;

        protected override Node Build() =>
            Column(Await(
                source: () => UserId,
                load: (_, _) =>
                {
                    var result = new TaskCompletionSource<Person>();
                    Calls.Add(result);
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
        Profile profile = null!;
        using var ui = Harness.Open(() => profile = new Profile());
        Assert.AreEqual("Loading", Shown(ui));
        AwaitNode<Person> node = ui.One<AwaitNode<Person>>();
        Assert.IsTrue(node.Resource.IsLoading);

        var ada = new Person { First = "Ada", Age = 36 };
        profile.Calls[0].SetResult(ada);
        ui.Pump();
        Assert.AreEqual("Ada 36", Shown(ui));

        ada.Age = 37;
        ui.Settle();
        Assert.AreEqual("Ada 37", Shown(ui), "Bindings inside the content stay live.");
        TextNode contentText = ui.One<TextNode>();

        profile.UserId = 2;
        ui.Settle();
        Assert.AreEqual("Loading", Shown(ui));
        Assert.AreEqual(0, ada.SubscriptionCount, "The content subtree's bindings were disposed with it.");
        Assert.IsFalse(contentText.IsMounted);

        profile.Calls[1].SetException(new FormatException("not found"));
        ui.Pump();
        Assert.AreEqual("Failed: not found", Shown(ui));

        node.Resource.Reload();
        ui.Settle();
        Assert.AreEqual("Loading", Shown(ui));
        profile.Calls[2].SetResult(new Person { First = "Grace", Age = 45 });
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
    public void ContentKeptWhileReloadingGivesWayOnlyToAnotherResult()
    {
        var calls = new List<TaskCompletionSource<string>>();
        int built = 0;
        AwaitNode<string> node = null!;
        using var ui = Harness.Open(() => Column(node = Await(
            _ =>
            {
                calls.Add(new TaskCompletionSource<string>());
                return calls[^1].Task;
            },
            loading: () => Text("Loading"),
            error: e => Text("Failed"),
            content: value =>
            {
                built++;
                return Text(value);
            }).KeepContentWhileReloading()));
        Assert.AreEqual("Loading", Shown(ui), "nothing to keep yet");
        calls[0].SetResult("one");
        ui.Pump();
        TextNode shown = ui.One<TextNode>();

        node.Resource.Reload();
        ui.Settle();
        Assert.IsTrue(node.Resource.IsLoading);
        Assert.AreSame(shown, ui.One<TextNode>(), "kept while loading");
        calls[1].SetResult("one");
        ui.Pump();
        Assert.AreSame(shown, ui.One<TextNode>(), "and for an equal value");

        node.Resource.Reload();
        ui.Settle();
        calls[2].SetResult("two");
        ui.Pump();
        Assert.AreEqual("two", Shown(ui));
        Assert.AreEqual(2, built);

        node.Resource.Reload();
        ui.Settle();
        calls[3].SetException(new FormatException());
        ui.Pump();
        Assert.AreEqual("Failed", Shown(ui));
        node.Resource.Reload();
        ui.Settle();
        Assert.AreEqual("Loading", Shown(ui), "an error is not kept");
    }
}
