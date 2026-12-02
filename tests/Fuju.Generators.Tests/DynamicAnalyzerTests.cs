using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators.Tests;

/// <summary>FUJU0106, and FUJU0103 inside a <c>Dynamic</c> block.</summary>
[TestClass]
public sealed class DynamicAnalyzerTests
{
    private const string Head = """
        using Fuju;
        using static Fuju.UI;
        public enum Page { Home, Settings }
        public sealed class HomeView : Component { protected override Node Build() => Text("home"); }
        public sealed partial class Screen : Component
        {
            [State] public partial int Count { get; set; }
            [State] public partial Page Page { get; set; }
            [State] public partial string Name { get; set; }
            public bool IsBig => Count > 10;
            public string Plain { get; set; } = "";
            private readonly Node _cached = Text("cached");
            private Node? _lazy;
            private Node Helper() => Text(() => Name);
            protected override Node Build() =>
        """;

    private static string[] Ids(string build)
    {
        (Compilation output, _) = Harness.Generate(Harness.Compile(Head + build + "\n}"));
        ImmutableArray<DiagnosticAnalyzer> analyzers = [new DynamicAnalyzer(), new SnapshotAnalyzer()];
        var withAnalyzers = output.WithAnalyzers(analyzers);
        Diagnostic[] problems = output.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.IsEmpty(problems, string.Join("\n", problems.Select(static p => p.ToString())));
        return withAnalyzers.GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult()
            .OrderBy(static d => d.Location.SourceSpan.Start).Select(static d => d.Id).ToArray();
    }

    private static void Expect(string[] expected, string[] actual) =>
        Assert.AreEqual(string.Join(",", expected), string.Join(",", actual));

    [TestMethod]
    public void ATwoWayChoiceBetweenFixedSubtreesIsReported()
    {
        Expect(["FUJU0106", "FUJU0106", "FUJU0106", "FUJU0106", "FUJU0106"], Ids("""
            Column(
                Dynamic(() => IsBig ? Text("big") : null),
                Dynamic(() => Count > 3 ? Text("many").FontSize(20) : Text("few")),
                Dynamic(() =>
                {
                    if (Count >= 10)
                        return Text("That is plenty");
                    else
                        return null;
                }),
                Dynamic(() =>
                {
                    if (Page == Page.Home)
                        return new HomeView();
                    return Text("other");
                }),
                Dynamic(() => Count == 0 ? null : Text("reset").Clickable(() => Count = 0)));
            """));
    }

    [TestMethod]
    public void BlocksShowCannotReplaceAreNotReported()
    {
        Expect([], Ids("""
            Column(
                // What the brief's examples look like: three or more outcomes.
                Dynamic(() =>
                {
                    if (Count >= 10)
                        return Text("That is plenty");
                    else if (Count < 0)
                        return Text("Below zero");
                    else
                        return null;
                }),
                Dynamic(() => Page switch { Page.Home => new HomeView(), _ => Text("other") }),
                // An outcome that reads state: a Show branch would not follow it.
                Dynamic(() => IsBig ? Text(Name) : null),
                Dynamic(() => IsBig ? Text("n").Visible(Count > 20) : null),
                // An outcome that calls the application's code, which may read state the analyzer cannot see.
                Dynamic(() => IsBig ? Helper() : null),
                // Existing nodes: returned again, they are kept, so nothing is rebuilt.
                Dynamic(() => IsBig ? _cached : null),
                Dynamic(() =>
                {
                    if (Page == Page.Home)
                        return new HomeView();
                    return _cached.Padding(4);
                }),
                // An outcome with a side effect.
                Dynamic(() => IsBig ? (_lazy ??= Text("lazy")) : null),
                // A condition that reads no state: the block runs once.
                Dynamic(() => Plain.Length > 0 ? Text("x") : null),
                // More than one statement.
                Dynamic(() =>
                {
                    int n = Count;
                    return n > 3 ? Text("many") : null;
                }),
                // Not Dynamic.
                Show(() => IsBig, () => Text("big")));
            """));
    }

    [TestMethod]
    public void ASnapshotInTheBlockItselfIsTrackedButOneInANestedLambdaIsNot()
    {
        Expect(["FUJU0103"], Ids("""
            Dynamic(() => Column(
                Text(Count.ToString()),
                Text("x").Visible(IsBig),
                Stack(Text("go")).Clickable(() => Text(Name))));
            """));
    }
}
