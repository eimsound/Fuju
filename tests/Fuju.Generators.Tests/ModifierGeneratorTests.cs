using System.Reflection;

namespace Fuju.Generators.Tests;

[TestClass]
public sealed class ModifierGeneratorTests
{
    [TestMethod]
    public void GeneratesFunctionAndSignalFormsWithTheDocumentation()
    {
        var (output, result) = Harness.Generate(Harness.Compile("""
            using Fuju;
            namespace Styles;
            /// <summary>Modifiers of this application.</summary>
            public static partial class Look
            {
                /// <summary>Sets the width of an accent bar.</summary>
                /// <param name="node">The node.</param>
                /// <param name="width">The width, in logical pixels.</param>
                [Modifier]
                public static T Accent<T>(this T node, float width)
                    where T : Node
                {
                    node.FixedWidth = width;
                    return node;
                }
            }
            """));

        string source = Harness.Sources(result)["Styles.Look.File0.Modifiers.g.cs"];
        StringAssert.Contains(source, "Accent<T>(this T node, global::System.Func<float> width) where T : global::Fuju.Node");
        StringAssert.Contains(source, "Accent<T>(this T node, global::Fuju.Signal<float> width) where T : global::Fuju.Node");
        StringAssert.Contains(source, "tracked function");
        StringAssert.Contains(source, "<see cref=\"global::Fuju.Signal{T}\"");
        foreach (string comment in new[] { "<summary>Sets the width of an accent bar.</summary>",
            "<param name=\"node\">The node.</param>", "<param name=\"width\">The width, in logical pixels.</param>" })
            Assert.AreEqual(2, source.Split(comment).Length - 1, comment);
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void FixedLeadingValuesAreCapturedAndExistingRemarksExtended()
    {
        var (output, result) = Harness.Generate(Harness.Compile("""
            using Fuju;
            public static partial class Look
            {
                /// <summary>Sets a border.</summary>
                /// <remarks>Drawn inside the node.</remarks>
                [Modifier]
                internal static TextNode Outline(this TextNode node, float width, Color color)
                {
                    node.BorderWidths = new Insets(width);
                    node.BorderColor = color;
                    return node;
                }
            }
            """));

        string source = Harness.Sources(result)["Look.File0.Modifiers.g.cs"];
        StringAssert.Contains(source, "/// <remarks>Drawn inside the node.<para>This form takes a tracked function:");
        StringAssert.Contains(source, "internal static global::Fuju.TextNode Outline(this global::Fuju.TextNode node, float width, global::System.Func<global::Fuju.Color> color)\n");
        StringAssert.Contains(source, "global::Fuju.PropertyBinding.Start<global::Fuju.Color>(node, color, (__node, __value) => Outline((global::Fuju.TextNode)__node, width, __value));");
        Harness.AssertCompiles(output);
    }

    [TestMethod]
    public void GeneratedFormsBindTheNode()
    {
        var (output, _) = Harness.Generate(Harness.Compile("""
            using Fuju;
            public static partial class Look
            {
                [Modifier]
                public static TextNode Caption(this TextNode node, string text)
                {
                    node.Content = text;
                    return node;
                }
            }

            public sealed partial class Model : Observable
            {
                [State] public partial int Count { get; set; }
            }

            public static class Probe
            {
                public static string[] Run()
                {
                    var model = new Model();
                    var signal = new Signal<string>("a");
                    var tracked = new TextNode().Caption(() => "n" + model.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    var followed = new TextNode().Caption(signal);
                    string before = tracked.Content + "," + followed.Content;
                    model.Count = 3;
                    signal.Value = "b";
                    Reactive.Flush();
                    return [before, tracked.Content + "," + followed.Content];
                }
            }
            """));

        var probe = Harness.Load(output).GetType("Probe")!;
        var texts = (string[])probe.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;
        CollectionAssert.AreEqual(new[] { "n0,a", "n3,b" }, texts);
    }

    [TestMethod]
    public void AnEnumValuedModifierAlsoGetsAConditionFormThatCreatesNoDelegateOverTheEnum()
    {
        var (output, result) = Harness.Generate(Harness.Compile("""
            using Fuju;
            public enum Tone : byte { Calm, Loud }
            public static partial class Look
            {
                /// <summary>Sets a tone.</summary>
                /// <param name="node">The node.</param>
                /// <param name="tone">The tone.</param>
                [Modifier]
                public static TextNode Tone(this TextNode node, Tone tone)
                {
                    node.Content = tone == global::Tone.Loud ? "LOUD" : "calm";
                    return node;
                }
            }

            public static class Probe
            {
                public static string[] Run()
                {
                    var loud = new Signal<bool>(false);
                    var text = new TextNode().Tone(() => loud.Value, global::Tone.Loud, global::Tone.Calm);
                    string before = text.Content;
                    loud.Value = true;
                    Reactive.Flush();
                    return [before, text.Content];
                }
            }
            """));

        string source = Harness.Sources(result)["Look.File0.Modifiers.g.cs"];
        StringAssert.Contains(source, "public static global::Fuju.TextNode Tone(this global::Fuju.TextNode node, global::System.Func<bool> when, global::Tone tone, global::Tone otherwise)\n");
        StringAssert.Contains(source, "byte __on = (byte)tone, __off = (byte)otherwise;");
        StringAssert.Contains(source, "global::Fuju.PropertyBinding.Start<bool>(node, when, (__node, __value) => Tone((global::Fuju.TextNode)__node, (global::Tone)(__value ? __on : __off)));");
        StringAssert.Contains(source, "/// <param name=\"when\">The tracked condition.</param>");
        StringAssert.Contains(source, "/// <param name=\"otherwise\">The value while the condition does not hold.</param>");
        Harness.AssertCompiles(output);

        var probe = Harness.Load(output).GetType("Probe")!;
        var texts = (string[])probe.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;
        CollectionAssert.AreEqual(new[] { "calm", "LOUD" }, texts);
    }

    [TestMethod]
    public void HandWrittenFormsAreKeptAndReported()
    {
        string source = """
            using System;
            using Fuju;
            public static partial class Look
            {
                [Modifier]
                public static TextNode Caption(this TextNode node, string text) { node.Content = text; return node; }

                public static TextNode Caption(this TextNode node, Func<string> text) => node;
            }
            """;
        var (output, result) = Harness.Generate(Harness.Compile(source));
        string generated = Harness.Sources(result)["Look.File0.Modifiers.g.cs"];
        Assert.IsFalse(generated.Contains("Func<", StringComparison.Ordinal));
        StringAssert.Contains(generated, "global::Fuju.Signal<string> text");
        Harness.AssertCompiles(output);
        CollectionAssert.AreEqual(new[] { "FUJU0022" }, Harness.Ids(Harness.Analyze(source)));
    }

    [TestMethod]
    public void InvalidMethodsAreReportedAndNotGenerated()
    {
        string source = """
            using Fuju;
            public static partial class Look
            {
                [Modifier] public static TextNode A(TextNode node, string text) => node;
                [Modifier] public static TextNode B(this TextNode node) => node;
                [Modifier] public static Node C(this TextNode node, string text) => node;
                [Modifier] public static TextNode D(this TextNode node, ref string text) => node;
                [Modifier] public static TextNode E(this TextNode node, System.Func<string> text) => node;
                [Modifier] private static TextNode F(this TextNode node, string text) => node;
            }

            public static class Closed
            {
                [Modifier] public static TextNode G(this TextNode node, string text) => node;
            }
            """;
        var (_, result) = Harness.Generate(Harness.Compile(source));
        Assert.AreEqual(0, Harness.Sources(result).Count);
        CollectionAssert.AreEqual(
            new[] { "FUJU0020", "FUJU0020", "FUJU0020", "FUJU0020", "FUJU0020", "FUJU0020", "FUJU0021" },
            Harness.Ids(Harness.Analyze(source)));
    }
}
