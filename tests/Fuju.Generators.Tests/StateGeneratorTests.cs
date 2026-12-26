using System.Reflection;

namespace Fuju.Generators.Tests;

[TestClass]
public sealed class StateGeneratorTests
{
    [TestMethod]
    public void ComparesEnumsWithoutTheGenericSet()
    {
        var (output, result) = Harness.Generate(Harness.Compile("""
            using Fuju;
            namespace App;
            public enum Filter : byte { All, Open, Done }
            public sealed partial class Todo : Observable
            {
                [State] public partial Filter Shown { get; set; }

                [State] public partial Filter? Saved { get; private set; }
            }
            """));

        Dictionary<string, string> sources = Harness.Sources(result);
        const string setter = "set { VerifyAccess(); if (field != value) { field = value; Changed(ref field); } }";
        StringAssert.Contains(sources["App.Todo.Shown.State.g.cs"], setter);
        StringAssert.Contains(sources["App.Todo.Saved.State.g.cs"], "private " + setter);
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void KeepsModifiersAccessorAccessibilityAndNesting()
    {
        var (output, result) = Harness.Generate(Harness.Compile("""
            using Fuju;
            namespace App.Models;
            public partial class Outer<TKey>
            {
                public partial class Inner<TItem> : Observable
                {
                    [State] protected internal virtual partial TItem? Selected { get; private set; }

                    [State] public required partial string Name { get; set; }
                }
            }
            """));

        Dictionary<string, string> sources = Harness.Sources(result);
        string selected = sources["App.Models.Outer_TKey_.Inner_TItem_.Selected.State.g.cs"];
        StringAssert.Contains(selected, "protected internal virtual partial TItem? Selected");
        StringAssert.Contains(selected, "private set => Set(ref field, value);");
        StringAssert.Contains(sources["App.Models.Outer_TKey_.Inner_TItem_.Name.State.g.cs"], "public required partial string Name");
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void FollowsTheDeclarationsNullableContextAndNamespace()
    {
        var (output, result) = Harness.Generate(Harness.Compile("""
            #nullable disable
            public partial class Legacy : Fuju.Observable
            {
                [Fuju.State] public partial string Title { get; set; }
            }
            """));

        string source = Harness.Sources(result)["Legacy.Title.State.g.cs"];
        StringAssert.Contains(source, "#nullable disable");
        Assert.IsFalse(source.Contains("namespace", StringComparison.Ordinal));
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void GeneratedPropertiesTrackAndNotifyLikeHandWrittenOnes()
    {
        var (output, _) = Harness.Generate(Harness.Compile("""
            using Fuju;
            public sealed partial class Model : Observable
            {
                [State] public partial int Count { get; set; }
                [State] public partial string Label { get; set; } = "";
                public int Manual { get => Get(ref field); set => Set(ref field, value); }
            }

            public static class Probe
            {
                public static int[] Run()
                {
                    var model = new Model();
                    int countRuns = 0, labelRuns = 0;
                    Effect.Start(() => { _ = model.Count; countRuns++; });
                    Effect.Start(() => { _ = model.Label; labelRuns++; });
                    model.Count = 1;
                    Reactive.Flush();
                    model.Count = 1;   // unchanged: nothing runs
                    model.Label = "a"; // a different property: only its reader runs
                    Reactive.Flush();
                    model.Manual = 5;  // not read by either effect
                    Reactive.Flush();
                    return [countRuns, labelRuns, model.Count];
                }
            }
            """));

        var probe = Harness.Load(output).GetType("Probe")!;
        var runs = (int[])probe.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;
        CollectionAssert.AreEqual(new[] { 2, 2, 1 }, runs);
    }

    [TestMethod]
    public void InitializersGiveTheStartingValueAndScheduleNothing()
    {
        // A [State] property takes an initializer because the generated part uses 'field'; this also lets a
        // component with a primary constructor start its state from a parameter.
        var (output, _) = Harness.Generate(Harness.Compile("""
            using Fuju;
            public enum Mode { Off, On, Auto }
            public sealed partial class Panel(string title) : Observable
            {
                [State] public partial string Status { get; set; } = "Not saved";
                [State] public partial string Title { get; set; } = title;
                [State] public partial Mode Mode { get; set; } = Mode.Auto;
                [State] public partial int? Limit { get; set; } = 3;
            }

            public static class Probe
            {
                public static object[] Run()
                {
                    var panel = new Panel("Report");
                    int runs = 0;
                    Effect.Start(() => { _ = panel.Status; _ = panel.Mode; runs++; });
                    Reactive.Flush();
                    int before = runs;
                    panel.Mode = Mode.Auto; // unchanged from the initializer: nothing runs
                    Reactive.Flush();
                    int unchanged = runs;
                    panel.Mode = Mode.On;
                    Reactive.Flush();
                    return [panel.Status, panel.Title, panel.Limit ?? -1, before, unchanged, runs];
                }
            }
            """));
        Harness.AssertCompiles(output);

        var probe = Harness.Load(output).GetType("Probe")!;
        var values = (object[])probe.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;
        CollectionAssert.AreEqual(new object[] { "Not saved", "Report", 3, 1, 1, 2 }, values);
    }

    [TestMethod]
    public void InvalidDeclarationsAreReportedAndNotImplemented()
    {
        string source = """
            using Fuju;
            public partial class NotState
            {
                [State] public partial int A { get; set; }
            }

            public partial class Model : Observable
            {
                [State] public int B { get; set; }
                [State] public static partial int C { get; set; }
                [State] public partial int D { get; init; }
                [State] public partial int E { get; }
                [State] public partial int F { get; set; }
                public partial int F { get => 0; set { } }
            }

            public class Plain
            {
                public partial class Nested : Observable
                {
                    [State] public partial int G { get; set; }
                }
            }
            """;
        var (_, result) = Harness.Generate(Harness.Compile(source));
        Assert.AreEqual(0, Harness.Sources(result).Count, string.Join(", ", Harness.Sources(result).Keys));

        string[] ids = Harness.Ids(Harness.Analyze(source));
        CollectionAssert.AreEqual(new[] { "FUJU0002", "FUJU0001", "FUJU0003", "FUJU0004", "FUJU0004", "FUJU0006", "FUJU0005" }, ids);
    }
}
