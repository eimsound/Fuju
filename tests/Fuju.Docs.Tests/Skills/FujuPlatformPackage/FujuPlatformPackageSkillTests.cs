using Fuju;
using Fuju.Styling;
using Fuju.Testing;
using static Fuju.UI;

namespace Skills.FujuPlatformPackage.Tests;

/// <summary>
/// The examples of the fuju-platform-package skill (docs/skills/fuju-platform-package): a platform built on Fuju's
/// public API alone, as a package outside the repository is, runs an application into its own paint sink.
/// </summary>
[TestClass]
public sealed class FujuPlatformPackageSkillTests
{
    private static readonly Style s_lit = new Style().Background(Color.Hex(0xFFE08A)), s_plain = new();

    private sealed class HelloApp(Signal<string> name, Signal<bool> lit) : App
    {
        protected override Window MainWindow() => Window("Hello", new Size(320, 200), () =>
            Column(
                Text(() => name.Value.Length == 0 ? "Hello" : $"Hello, {name.Value}"),
                TextField(() => name.Value, value => name.Value = value),
                Stack(Text("Status")).Style(() => lit.Value ? s_lit : s_plain)
            ).Gap(8).Padding(16));
    }

    [TestMethod]
    public void AnApplicationRunsIntoTheSinkOfAPlatformOfItsOwn()
    {
        var name = new Signal<string>("");
        var lit = new Signal<bool>(false);
        var platform = new SinkPlatform(new TestTextSystem());
        // snippet: drive
        Task<int> run = platform.RunAppAsync(new HelloApp(name, lit));
        platform.Turn(TimeSpan.Zero);
        SinkWindow window = platform.Windows[0];
        int first = window.Sink.Written;            // The first frame writes everything.
        CollectionAssert.Contains(window.Sink.Shown(), "text Hello");
        CollectionAssert.Contains(window.Sink.Shown(), "field");

        window.Fields[0].UserTyped("Ada");          // The user types into the system's own field.
        platform.Turn(TimeSpan.FromMilliseconds(16));
        Assert.AreEqual("Ada", name.Value);
        CollectionAssert.Contains(window.Sink.Shown(), "text Hello, Ada");

        name.Value = "Grace";                       // The application's change reaches the field.
        platform.Turn(TimeSpan.FromMilliseconds(32));
        Assert.AreEqual("Grace", window.Fields[0].Text);

        lit.Value = true;                           // A change of one node's paint:
        platform.Turn(TimeSpan.FromMilliseconds(48));
        Assert.IsGreaterThan(0, window.Sink.Kept);     // the nodes around it keep their elements,
        Assert.IsGreaterThan(0, window.Sink.Retained); // the nodes beside it are not painted,
        Assert.IsLessThan(first, window.Sink.Written); // and the frame writes less than the first.
        CollectionAssert.Contains(window.Sink.Shown(), "text Hello, Grace");

        window.Events.OnCloseRequested();           // The last window closes, and the application ends.
        platform.Turn(TimeSpan.FromMilliseconds(64));
        Assert.IsTrue(run.IsCompletedSuccessfully);
        Assert.AreEqual(0, run.Result);
        // endsnippet: drive
    }
}
