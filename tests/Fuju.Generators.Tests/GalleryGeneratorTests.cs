using System.Reflection;
using Gallery.Generators;
using Microsoft.CodeAnalysis.CSharp;

namespace Fuju.Generators.Tests;

/// <summary>
/// Tests <see cref="GalleryGenerator"/>'s <c>[Example]</c> extraction and formatting via the shared snippet rules:
/// attribute removal, indentation dedenting, marker stripping, blank-line trimming, determinism and incrementality.
/// </summary>
[TestClass]
public sealed class GalleryGeneratorTests
{
    private const string GalleryStubs = """
        namespace Gallery
        {
            public enum PageGroup { Overview }
            public sealed record PageInfo(
                string Id,
                string Title,
                PageGroup Group,
                string? Description,
                string? Keywords,
                System.Func<object>? Icon,
                System.Func<object> Create);

            [System.AttributeUsage(System.AttributeTargets.Class, Inherited = false)]
            public sealed class ExampleAttribute : System.Attribute { }

            public interface IExample
            {
                static abstract string SourceCode { get; }
            }
        }
        """;

    private static (Compilation Output, Dictionary<string, string> Sources, Assembly Assembly) GenerateAndLoad(string source)
    {
        Compilation compilation = Harness.Compile(GalleryStubs, source);
        var (output, result) = Harness.Generate(compilation, properties: null, new GalleryGenerator());
        Diagnostic[] problems = Harness.CompilerProblems(output);
        Assert.AreEqual(0, problems.Length, string.Join("\n", problems));
        return (output, Harness.Sources(result), Harness.Load(output));
    }

    private static string ReadSourceCode(Assembly assembly, string fullTypeName)
    {
        Type? type = assembly.GetType(fullTypeName);
        Assert.IsNotNull(type, "Type not found: " + fullTypeName);
        PropertyInfo? property = type.GetProperty("SourceCode", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(property, "SourceCode property not found on " + fullTypeName);
        return (string)property.GetValue(null)!;
    }

    [TestMethod]
    public void StandardExampleExtractsDedentedSourceWithoutExampleAttribute()
    {
        const string source = """
            namespace Demo;

            public sealed partial class ButtonsPage
            {
                [Gallery.Example]
                public sealed partial class Kinds
                {
                    public int Clicks { get; set; }

                    public string Describe() => $"Clicks: {Clicks}";
                }
            }
            """;

        (_, Dictionary<string, string> sources, Assembly assembly) = GenerateAndLoad(source);

        string expected = """
            public sealed partial class Kinds
            {
                public int Clicks { get; set; }

                public string Describe() => $"Clicks: {Clicks}";
            }
            """.ReplaceLineEndings("\n");

        Assert.IsTrue(sources.ContainsKey("Demo.ButtonsPage.Kinds.Example.g.cs"));
        Assert.AreEqual(expected, ReadSourceCode(assembly, "Demo.ButtonsPage+Kinds"));
    }

    [TestMethod]
    public void SameLineExampleAttributePreservesDeclarationIndentation()
    {
        const string source = """
            namespace Demo;

            public sealed partial class SamplePage
            {
                [Gallery.Example] public sealed partial class InlineExample
                {
                    public int Value => 1;
                }
            }
            """;

        (_, _, Assembly assembly) = GenerateAndLoad(source);

        string expected = """
            public sealed partial class InlineExample
            {
                public int Value => 1;
            }
            """.ReplaceLineEndings("\n");

        Assert.AreEqual(expected, ReadSourceCode(assembly, "Demo.SamplePage+InlineExample"));
    }

    [TestMethod]
    public void CombinedAttributeListRemovesOnlyExampleAndKeepsOtherAttributes()
    {
        const string source = """
            namespace Demo;

            using Gallery;
            using System;

            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            public sealed class TagAttribute(string name) : Attribute
            {
                public string Name { get; } = name;
            }

            public sealed partial class AttributePage
            {
                [Example, Tag("first")]
                public sealed partial class FirstInList
                {
                    public int A => 1;
                }

                [Tag("second"), ExampleAttribute]
                public sealed partial class LastInList
                {
                    public int B => 2;
                }

                [Tag("before"), Gallery.Example, Tag("after")]
                public sealed partial class MiddleInList
                {
                    public int C => 3;
                }
            }
            """;

        (_, _, Assembly assembly) = GenerateAndLoad(source);

        Assert.AreEqual("""
            [Tag("first")]
            public sealed partial class FirstInList
            {
                public int A => 1;
            }
            """.ReplaceLineEndings("\n"), ReadSourceCode(assembly, "Demo.AttributePage+FirstInList"));

        Assert.AreEqual("""
            [Tag("second")]
            public sealed partial class LastInList
            {
                public int B => 2;
            }
            """.ReplaceLineEndings("\n"), ReadSourceCode(assembly, "Demo.AttributePage+LastInList"));

        Assert.AreEqual("""
            [Tag("before"), Tag("after")]
            public sealed partial class MiddleInList
            {
                public int C => 3;
            }
            """.ReplaceLineEndings("\n"), ReadSourceCode(assembly, "Demo.AttributePage+MiddleInList"));
    }

    [TestMethod]
    public void ExampleWithEmbeddedSnippetMarkersStripsMarkersAndDedentsWithSharedRules()
    {
        const string source = """
            namespace Demo;

            public sealed partial class SharedPage
            {
                [Gallery.Example]

                public sealed partial class SharedExample
                {
            // snippet: inner-part
                    public int First => 1;
                    // endsnippet: inner-part
                    public int Second => 2;
                }
            }
            """;

        (_, _, Assembly assembly) = GenerateAndLoad(source);

        string expected = """
            public sealed partial class SharedExample
            {
                public int First => 1;
                public int Second => 2;
            }
            """.ReplaceLineEndings("\n");

        Assert.AreEqual(expected, ReadSourceCode(assembly, "Demo.SharedPage+SharedExample"));
    }

    [TestMethod]
    public void TabIndentedAndCrLfExampleIsNormalisedAndDedented()
    {
        string source =
            "namespace Demo;\r\n\r\n" +
            "public sealed partial class TabPage\r\n{\r\n" +
            "\t[Gallery.Example]\r\n" +
            "\tpublic sealed partial class TabExample   \r\n" +
            "\t{\r\n" +
            "\t\tpublic int X => 42;\t\r\n" +
            "\t}\r\n" +
            "}\r\n";

        (_, _, Assembly assembly) = GenerateAndLoad(source);

        string expected =
            "public sealed partial class TabExample\n" +
            "{\n" +
            "\tpublic int X => 42;\n" +
            "}";

        Assert.AreEqual(expected, ReadSourceCode(assembly, "Demo.TabPage+TabExample"));
    }

    [TestMethod]
    public void EditingAnUnrelatedExampleKeepsUnchangedExamplesCached()
    {
        const string pageOne = """
            namespace Demo;

            public sealed partial class PageOne
            {
                [Gallery.Example]
                public sealed partial class CardOne
                {
                    public int Value => 1;
                }
            }
            """;
        const string pageTwo = """
            namespace Demo;

            public sealed partial class PageTwo
            {
                [Gallery.Example]
                public sealed partial class CardTwo
                {
                    public int Value => 2;
                }
            }
            """;

        Compilation compilation = Harness.Compile(GalleryStubs, pageOne, pageTwo);
        GeneratorDriver driver = Harness.Driver(properties: null, new GalleryGenerator());
        driver = driver.RunGenerators(compilation);

        SyntaxTree oldPageOne = compilation.SyntaxTrees.ElementAt(1);
        Compilation updated = compilation.ReplaceSyntaxTree(
            oldPageOne,
            CSharpSyntaxTree.ParseText(pageOne.Replace("=> 1;", "=> 10;", StringComparison.Ordinal), Harness.ParseOptions, oldPageOne.FilePath));

        GeneratorDriverRunResult result = driver.RunGenerators(updated).GetRunResult();
        IncrementalStepRunReason[] reasons = result.Results.Single()
            .TrackedSteps[GalleryGenerator.ExampleModelStep]
            .SelectMany(static s => s.Outputs)
            .Select(static o => o.Reason)
            .ToArray();

        Assert.AreEqual(2, reasons.Length);
        Assert.AreEqual(1, reasons.Count(static r => r == IncrementalStepRunReason.Modified));
        Assert.AreEqual(1, reasons.Count(static r => r is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged));
    }
}
