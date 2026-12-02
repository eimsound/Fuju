using System.Collections.Immutable;

namespace Fuju.Generators.Tests;

[TestClass]
public sealed class AnalyzerTests
{
    private static string[] Ids(string source, IReadOnlyDictionary<string, string>? properties = null, ImmutableArray<AdditionalText> files = default) =>
        Harness.Ids(Harness.Analyze([source], properties, files));

    private static void Expect(string[] expected, string[] actual) =>
        Assert.AreEqual(string.Join(",", expected), string.Join(",", actual));

    // ---- FUJU0100 ----

    [TestMethod]
    public void DelegateMemberNamedLikeAModifierIsReported()
    {
        // A delegate-typed member is invocable, so 'card.Padding(16)' would invoke it instead of the modifier.
        Expect(new[] { "FUJU0100", "FUJU0100" }, Ids("""
            public sealed class Card : Fuju.Component
            {
                public System.Action<float>? Padding { get; set; }
                public System.Func<bool>? Visible;
                public System.Action? OnPadding { get; set; }
                protected override Fuju.Node Build() => Fuju.UI.Text("card");
            }
            """));
    }

    [TestMethod]
    public void OrdinaryPropertiesNamedLikeModifiersAreNotReported()
    {
        // Lookup for an invocation drops members that cannot be invoked, so the modifier is still found.
        Expect([], Ids("""
            public sealed partial class Card : Fuju.Component
            {
                public float Padding { get; set; }
                [Fuju.State] public partial double Width { get; set; } = 3;
                [Fuju.State] public partial bool Expanded { get; set; }
                protected override Fuju.Node Build() => Fuju.UI.Text("card");
            }

            public static class Look
            {
                // TextNode.Content is a string property: '.Content("x")' still calls this.
                public static Fuju.TextNode Content(this Fuju.TextNode node, string text) => node;
            }
            """));
    }

    [TestMethod]
    public void AStatePropertyNamedLikeAModifierLeavesTheModifierCallable()
    {
        var (output, _) = Harness.Generate(Harness.Compile("""
            using Fuju;
            using static Fuju.UI;
            public sealed partial class Panel : Component
            {
                [State] public partial double Width { get; set; } = 120;
                [State] public partial float Opacity { get; set; } = 0.5f;
                [State] public partial bool Expanded { get; set; }
                protected override Node Build() => Text("panel").Width(() => (float)Width).Opacity(() => Opacity);
            }

            public static class Use
            {
                public static Node Make() => new Panel().Width(240).Opacity(0.5f).Padding(4);
            }
            """));
        Assert.AreEqual(0, Harness.CompilerProblems(output).Length, string.Join("\n", Harness.CompilerProblems(output)));
    }

    [TestMethod]
    public void PropertiesOfOtherTypesAreNotReported()
    {
        Expect([], Ids("""
            public sealed class Settings { public System.Action? Padding { get; set; } }
            public sealed class Card : Fuju.Component { public float Inset { get; set; } protected override Fuju.Node Build() => Fuju.UI.Text("card"); }
            """));
    }

    // ---- FUJU0101 / FUJU0102 ----

    [TestMethod]
    public void AccessorsThatAreNotThePairAreReported()
    {
        Expect(new[] { "FUJU0101", "FUJU0101" }, Ids("""
            public sealed class Model : Fuju.Observable
            {
                public int A { get => Get(ref field); set => field = value; }
                public int B { get => field; set => Set(ref field, value); }
                public int C { get => Get(ref field); set => Set(ref field, value); }
                public int D { get => Get(ref field); }
                public int E { get; set; }
            }
            """));
    }

    [TestMethod]
    public void FieldsThatAreNotThePropertysOwnAreReported()
    {
        Expect(new[] { "FUJU0102", "FUJU0102", "FUJU0102" }, Ids("""
            public sealed class Model : Fuju.Observable
            {
                private static int s_shared;
                private int _a;
                private int _b;
                private Model? _other;

                public int Static { get => Get(ref s_shared); set => Set(ref s_shared, value); }
                public int Mixed { get => Get(ref _a); set => Set(ref _b, value); }
                public int Foreign { get => Get(ref _other!._a); set => Set(ref _other!._a, value); }
                public int Own { get => Get(ref _b); set => Set(ref _b, value); }
            }
            """));
    }

    [TestMethod]
    public void CanonicalAndGeneratedPropertiesAreNotReported()
    {
        Expect([], Ids("""
            public sealed partial class Model : Fuju.Observable
            {
                private string _title = "";
                public int Count { get => Get(ref field); set => Set(ref field, value); }
                public string Title { get => Get(ref _title); set => Set(ref _title, value); }
                [Fuju.State] public partial bool Done { get; set; }
            }
            """));
    }

    // ---- FUJU0103 ----

    private const string CounterHead = """
        using Fuju;
        using static Fuju.UI;
        public sealed partial class Counter : Component
        {
            [State] public partial int Count { get; set; }
            [State] public partial float Size { get; set; }
            public bool IsBig => Count > 10;
            public string Plain { get; set; } = "";
        """;

    [TestMethod]
    public void SnapshotsOfStateWhereAFunctionIsTakenAreReported()
    {
        string[] ids = Ids(CounterHead + """
                protected override Node Build() =>
                    Column(
                        Text($"Clicked {Count} times"),
                        Text(Count.ToString()).Width(Size),
                        Text("x").Visible(IsBig));
            }
            """);
        Expect(new[] { "FUJU0103", "FUJU0103", "FUJU0103", "FUJU0103" }, ids);
    }

    [TestMethod]
    public void TrackedFunctionsAndPlainValuesAreNotReported()
    {
        Expect([], Ids(CounterHead + """
                protected override Node Build() =>
                    Column(
                        Text(() => $"Clicked {Count} times"),
                        Text(Plain).Width(() => Size),
                        Button($"Add {Count}", () => Count++),
                        Text("x").Visible(() => IsBig));
            }
            """));
    }

    [TestMethod]
    public void SnapshotMessageSaysWhatToDo()
    {
        Diagnostic diagnostic = Harness.Analyze(CounterHead + """
                protected override Node Build() => Text($"Clicked {Count} times");
            }
            """).Single();
        Assert.AreEqual(
            "This argument reads state ('Count') once, so 'content' will not follow it; 'Text' has a form that takes a function: pass '() => …' instead",
            diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    // ---- FUJU0104 / FUJU0105 ----

    [TestMethod]
    public void BuildDecidingFromStateIsReported()
    {
        string[] ids = Ids(CounterHead + """
                public StateList<string> Items { get; } = new();

                protected override Node Build()
                {
                    var column = Column();
                    if (Count > 3)
                        column.Add(Text("many"));
                    foreach (string item in Items)
                        column.Add(Text(item));
                    column.Add(IsBig ? Text("big") : Text("small"));
                    return column;
                }
            }
            """);
        Expect(new[] { "FUJU0104", "FUJU0104", "FUJU0104" }, ids);
    }

    [TestMethod]
    public void AOneTimeReadInUntrackedIsNotReported()
    {
        // The documented way to say that Build takes a value once on purpose.
        Expect([], Ids(CounterHead + """
                protected override Node Build()
                {
                    float start = Reactive.Untracked(() => IsBig ? 240f : 48f);
                    return Text("pane").Width(start);
                }
            }
            """));
    }

    // ---- FUJU0108 ----

    [TestMethod]
    public void CleanupThatEnclosesAnAwaitInAComponentIsReported()
    {
        Expect(new[] { "FUJU0108", "FUJU0108", "FUJU0108" }, Ids("""
            using System;
            using System.IO;
            using System.Threading.Tasks;
            using Fuju;
            using static Fuju.UI;
            public sealed partial class Saver : Component
            {
                [State] public partial bool Busy { get; set; }

                protected override Node Build() => Button("Save", async () =>
                {
                    Busy = true;
                    try { await Task.Delay(100); }
                    finally { Busy = false; }
                });

                private async Task Copy(Stream from)
                {
                    using (var to = new MemoryStream())
                        await from.CopyToAsync(to);
                    using var other = new MemoryStream();
                    await from.CopyToAsync(other);
                }
            }
            """));
    }

    [TestMethod]
    public void CleanupWithoutAnAwaitOrOutsideComponentsIsNotReported()
    {
        Expect([], Ids("""
            using System;
            using System.IO;
            using System.Threading.Tasks;
            using Fuju;
            using static Fuju.UI;
            public sealed partial class Saver : Component
            {
                protected override Node Build() => Button("Save", async ct =>
                {
                    try { Console.WriteLine(); } finally { Console.WriteLine(); }
                    await Background.Run(async c => { try { await Task.Delay(1, c); } finally { Console.WriteLine(); } });
                    try { Func<Task> later = async () => await Task.Delay(1); } finally { Console.WriteLine(); }
                });
            }

            public sealed class Service
            {
                public async Task Run() { try { await Task.Delay(1); } finally { Console.WriteLine(); } }
            }
            """));
    }

    [TestMethod]
    public void BuildWritingStateIsReported()
    {
        string[] ids = Ids(CounterHead + """
                protected override Node Build()
                {
                    Count = 0;
                    Plain = "fine";
                    return Button("+", () => Count++);
                }
            }
            """);
        Expect(new[] { "FUJU0105" }, ids);
    }

    [TestMethod]
    public void TrackedFormsAndOtherMethodsAreNotReported()
    {
        Expect([], Ids(CounterHead + """
                protected override Node Build() =>
                    Column(
                        Show(() => Count > 3, () => Text("many")),
                        Button("reset", () => { if (Count > 0) Count = 0; }));

                public void Reset()
                {
                    if (Count > 0)
                        Count = 0;
                }
            }
            """));
    }

    // ---- FUJU0107 ----

    [TestMethod]
    public void ATransitionOfAPropertyThatCannotAnimateIsReported()
    {
        string[] ids = Ids("""
            using Fuju;
            using Fuju.Animation;
            using Fuju.Styling;
            internal static class Looks
            {
                public static Node Make(Node node, StyleProperties chosen)
                {
                    node.Transition(StyleProperties.FontSize, Motion.Milliseconds(100));
                    node.Transition(StyleProperties.Background | StyleProperties.BackgroundSizing, Motion.Milliseconds(100));
                    new Style().Transition(StyleProperties.Text, Motion.Milliseconds(100));
                    node.Transition(StyleProperties.Paint, Motion.Milliseconds(100));
                    node.Transition(StyleProperties.Shadow | StyleProperties.Colors, Motion.Milliseconds(100));
                    node.Transition(chosen, Motion.Milliseconds(100));
                    return node;
                }
            }
            """);
        Assert.AreEqual(3, ids.Count(static id => id == "FUJU0107"), string.Join(",", ids));
    }

    // ---- FUJU0400 ----

    private const string DesignValues = """
        using System;
        using Fuju;
        using Fuju.Animation;
        internal static class Looks
        {
            private static readonly Motion Fade = Motion.Milliseconds(167);
            private static readonly Motion Slide = Motion.Milliseconds(250, Easing.FastOutSlowIn); // Source: WinUI, a storyboard.
            /// <summary>Ours: nothing publishes this curve.</summary>
            private static readonly Easing Curve = Easing.CubicBezier(0.3f, 0, 0.7f, 1);
            private static readonly Color Tint = Color.Rgb(1, 2, 3);
            private const int OpenDelayMilliseconds = 400;
            // Source: WinUI's DEFAULT_SPI_GETMOUSEHOVERTIME.
            private const int HoverTimeMilliseconds = 400;
            private const int Columns = 4;
            private static readonly Motion Token = Motion.Milliseconds(Columns);

            public static long Wait() => 500 * TimeSpan.TicksPerMillisecond;

            public static TimeSpan Later(double ms) => TimeSpan.FromMilliseconds(ms);

            public static TimeSpan Soon() => TimeSpan.FromSeconds(2); // Ours: long enough to notice.
        }
        """;

    [TestMethod]
    public void LiteralDurationsEasingsAndColoursInTheFrameworkNeedASourceOrOursComment()
    {
        // Wherever the file is: the framework's assemblies are checked as a whole.
        string[] ids = Ids(DesignValues, Framework);
        Assert.AreEqual(4, ids.Count(static id => id == "FUJU0400"), string.Join(",", ids));
    }

    [TestMethod]
    public void EveryColourFactoryIsCheckedButAComputedColourIsNot()
    {
        string[] ids = Ids("""
            using Fuju;
            internal static class Colours
            {
                private static readonly Color A = Color.Rgb(1, 2, 3);
                private static readonly Color B = Color.Rgba(1, 2, 3, 4);
                private static readonly Color C = Color.Hex(0x102030);
                private static readonly Color D = new Color(0.1f, 0.2f, 0.3f, 1);
                private static readonly Color E = Color.Hex(0x102030); // Source: somewhere.
                public static Color Gray(float v) => new(v, v, v, 1);
                public static Color Bytes(byte r) => Color.Rgb(r, r, 0);
            }
            """, Framework);
        Assert.AreEqual(4, ids.Count(static id => id == "FUJU0400"), string.Join(",", ids));
    }

    [TestMethod]
    public void DesignValuesOutsideTheFrameworkAreNotChecked()
    {
        Assert.IsFalse(Ids(DesignValues).Contains("FUJU0400"), "an application's own code");
    }

    // ---- FUJU0200 / FUJU0201 / FUJU0202 ----

    private static readonly Dictionary<string, string> Framework = new() { ["build_property.FujuFrameworkAssembly"] = "true" };

    private const string Bloat = """
        using System.Runtime.InteropServices;
        public readonly record struct Pair(int A, int B);
        public static partial class Native
        {
            public static int[] Tail(int[] values) => values[1..];
            public static System.Span<int> TailSpan(int[] values) => values.AsSpan()[1..];

            [LibraryImport("/usr/lib/libSystem.B.dylib")]
            public static partial int getpid();

            [LibraryImport("libz")]
            public static partial int zlibVersion();

            [DllImport("libc")]
            public static extern int getppid();
        }
        """;

    [TestMethod]
    public void NativeAotBloatIsReportedInFrameworkAssemblies()
    {
        var targets = new TextFile("/src/Fuju.Native/build/Fuju.Native.targets", """
            <Project><ItemGroup><DirectPInvoke Include="/usr/lib/libSystem.B.dylib" /></ItemGroup></Project>
            """);
        Expect(
            new[] { "FUJU0200", "FUJU0201", "FUJU0202", "FUJU0202" },
            Ids(Bloat, Framework, [targets]));
    }

    [TestMethod]
    public void WithoutATargetsFileEveryImportIsLazy()
    {
        Assert.AreEqual(3, Ids(Bloat, Framework).Count(static id => id == "FUJU0202"));
    }

    [TestMethod]
    public void ApplicationsAreNotChecked()
    {
        Expect([], Ids(Bloat));
        Expect([], Ids(Traps));
    }

    // ---- FUJU0203 / FUJU0204 / FUJU0205 / FUJU0206 ----

    private const string Traps = """
        using System;
        using System.Collections.Generic;
        public enum Kind : byte { A, B }
        public struct Holder { public string Name; public int Index; }
        public sealed class Owner : Fuju.Observable
        {
            private Kind _kind;
            private byte _stored;
            private int _count;

            public void Run(List<(string Name, int Index)> items, List<(int, int)> numbers, string text)
            {
                items.Sort(static (a, b) => a.Index.CompareTo(b.Index));            // FUJU0203
                numbers.Sort(static (a, b) => a.Item1.CompareTo(b.Item1));          // value types only: fine
                string.Create(2, (text, 1), static (span, s) => span.Fill(s.text[0])); // FUJU0203
                string.Create(2, new Holder(), static (span, s) => span.Fill('a'));  // a named struct: fine
                Func<Kind> kind = () => Kind.A;                                      // FUJU0205
                Action<TimeSpan> wait = static t => { };                             // FUJU0205
                Func<int> number = () => 1;                                          // fine
                Set(ref _kind, Kind.B);                                              // FUJU0204
                Set(ref _stored, (byte)Kind.B);                                      // fine
                Set(ref _count, 2);                                                  // fine
                bool same = EqualityComparer<Kind>.Default.Equals(_kind, Kind.A);    // FUJU0204
                var byKind = new Dictionary<Kind, int>();                            // FUJU0204
                bool has = new List<Kind>().Contains(Kind.A);                        // FUJU0204
                var signal = new Fuju.Signal<Kind>(Kind.A);                          // FUJU0204
                int hash = HashCode.Combine(_kind, 1);                               // FUJU0204
                int direct = _kind.GetHashCode();                                    // FUJU0204
                object boxed = _kind;                                                // FUJU0204
                int stored = HashCode.Combine((byte)_kind, 1);                       // fine
                ArgumentOutOfRangeException.ThrowIfLessThan(TimeSpan.Zero, TimeSpan.Zero); // FUJU0206
                ArgumentOutOfRangeException.ThrowIfNegative(_count);                 // fine
                ArgumentOutOfRangeException.ThrowIfNegative(1.5f);                   // fine
            }

            public void Watch(Func<Kind> kind) { }                                   // FUJU0205: the caller creates it
            internal void WatchInside(Func<Kind> kind) { }                           // not visible outside: fine
        }
        """;

    [TestMethod]
    public void SizeTrapsAreReportedInFrameworkAssemblies()
    {
        Expect(
            ["FUJU0203", "FUJU0203", "FUJU0205", "FUJU0205", "FUJU0204", "FUJU0204", "FUJU0204", "FUJU0204", "FUJU0204", "FUJU0204", "FUJU0204", "FUJU0204", "FUJU0206", "FUJU0205"],
            Ids(Traps, Framework));
    }

    // ---- FUJU0300 ----

    private const string Clashes = """
        namespace Fuju
        {
            public sealed class Path { }                        // System.IO.Path
            public sealed class Timer { }                       // System.Threading.Timer
            public delegate void Action();                      // System.Action
            public readonly struct Range { }                    // System.Range
            public sealed class Task<T> { }                     // System.Threading.Tasks.Task<TResult>
            public sealed class Lookup<TKey, TElement> { }      // System.Linq.Lookup<TKey, TElement>
            public sealed class HttpMethod { }                  // System.Net.Http.HttpMethod
            public sealed class Comparer { }                    // only Comparer<T> exists: another arity
            internal sealed class Index { }                     // not public
            public sealed class VectorPath { public sealed class Path { } } // nested
            public sealed class Directory2 { }
        }
        """;

    [TestMethod]
    public void APublicTypeNamedLikeAnImplicitlyImportedOneIsReported()
    {
        Diagnostic[] found = Harness.Analyze([Clashes], Framework).Where(static d => d.Id == "FUJU0300").ToArray();
        CollectionAssert.AreEqual(
            new[] { "Fuju.Path", "Fuju.Timer", "Fuju.Action", "Fuju.Range", "Fuju.Task<T>", "Fuju.Lookup<TKey, TElement>", "Fuju.HttpMethod" },
            found.Select(static d => d.GetMessage(System.Globalization.CultureInfo.InvariantCulture).Split('\'')[1]).ToArray());
    }

    [TestMethod]
    public void ApplicationTypesAreNotCheckedForClashes()
    {
        Assert.IsFalse(Ids(Clashes).Contains("FUJU0300"));
    }

    // ---- FUJU0301 ----

    [TestMethod]
    public void TwoOfFujusPublicTypesWithOneNameAreReported()
    {
        const string source = """
            namespace Fuju.Graphics { public struct Glow { } public struct Pair<T> { } internal struct Hidden { } }
            namespace Fuju.Theming { public struct Glow { } public struct Pair { } internal struct Hidden { } }
            namespace Other { public struct Glow { } } // a framework assembly's type outside Fuju clashes too
            """;
        Diagnostic[] found = Harness.Analyze([source], Framework).Where(static d => d.Id == "FUJU0301").ToArray();
        Assert.AreEqual(
            "Fuju.Graphics.Glow,Fuju.Theming.Glow,Other.Glow",
            string.Join(",", found.Select(static d => d.GetMessage(System.Globalization.CultureInfo.InvariantCulture).Split('\'')[1])));
    }
}
