using System.Runtime.Loader;

namespace Fuju.Generators.Tests;

[TestClass]
public sealed class StringsGeneratorTests
{
    private static TextFile Table(string language, string json, string component = "") =>
        new($"/Strings/{language}.json", json)
        {
            Metadata = new Dictionary<string, string>
            {
                ["build_metadata.AdditionalFiles.FujuTable"] = "true",
                ["build_metadata.AdditionalFiles.DefaultLanguage"] = "en",
                ["build_metadata.AdditionalFiles.ClassName"] = component.Length == 0 ? "Sample.AppText" : "Sample.Charts",
                ["build_metadata.AdditionalFiles.Component"] = component,
            },
        };

    private static (Compilation Output, GeneratorDriverRunResult Result) Generate(
        Compilation compilation, string keep, params AdditionalText[] files)
    {
        var config = new Dictionary<string, string> { ["build_property._FujuControlLanguages"] = keep };
        GeneratorDriver driver = Harness.Driver(config, new StringsGenerator()).AddAdditionalTexts([.. files]);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output, out _);
        return (output, driver.GetRunResult());
    }

    [TestMethod]
    public void ApplicationAndControlStringsFollowTheSamePreferencesAndAllowPerKeyOverrides()
    {
        const string program = """
            using Fuju;
            using Sample;
            public static class TestApp
            {
                public static string Run()
                {
                    var fr = AppText.For(new UiLocale("fr-CA"));
                    var zh = UiLocale.FromPreferences(["es", "zh-CN"], "fr-FR");
                    var text = AppText.For(zh);
                    var controls = ControlStrings.For(zh);
                    return string.Join("|", text.Greet("Ada", "Lin"), text.Files(0), fr.Greet("Ada", "Lin"),
                        fr.Files(0), fr.Files(3), controls.Paste, controls.Close, controls.PageCount(12),
                        AppText.Save, AppText.For(new UiLocale("fr")).Save, ControlStrings.For(new UiLocale("de")).Paste,
                        ControlStrings.For(new UiLocale("fr")).Paste);
                }
            }
            """;
        var (output, result) = Generate(Harness.Compile(program), "en,fr,zh-CN",
            Table("en", """
                {
                  "Save": "Save",
                  "Greet": {"text":"Hello, {first} {last}", "parameters":{"first":"string","last":"string"}},
                  "Files": {"parameters":{"n":"int"}, "plural":"n", "one":"one file", "other":"{n} files"}
                }
                """),
            Table("fr", """
                {
                  "Greet":"Bonjour {first} {last}",
                  "Files":{"one":"{n} fichier","other":"{n} fichiers"}
                }
                """),
            Table("zh-Hans", """
                {
                  "Save":"保存",
                  "Greet":"{{{last}{first}}}",
                  "Files":{"other":"{n} 个文件"},
                  "Controls.Paste":"粘贴到这里",
                  "Controls.PageCount":"共计 {count} 页"
                }
                """),
            new TextFile("/Unrelated.json", "not a table"));
        Assert.AreEqual(1, result.Diagnostics.Length, string.Join("\n", result.Diagnostics));
        Assert.AreEqual("FUJU0031", result.Diagnostics[0].Id);
        Assert.Contains("Save", result.Diagnostics[0].GetMessage());
        Assert.AreEqual("/Strings/fr.json", result.Diagnostics[0].Location.GetLineSpan().Path);

        // Give the generated application's module initializer its own copy of Fuju.
        var assembly = Harness.Load(output);
        var context = AssemblyLoadContext.GetLoadContext(assembly)!;
        try
        {
            context.LoadFromAssemblyPath(typeof(Node).Assembly.Location);
            object? value = assembly.GetType("TestApp")!.GetMethod("Run")!.Invoke(null, null);
            Assert.AreEqual("{LinAda}|0 个文件|Bonjour Ada Lin|0 fichier|3 fichiers|粘贴到这里|关闭|共计 12 页|Save|Save|Paste|Coller", value);
        }
        finally
        {
            context.Unload();
        }
    }

    [TestMethod]
    public void PublishedComponentSignaturesAndSpecificParentTranslationsAreUsed()
    {
        var (library, libraryResult) = Generate(Harness.Compile([""], name: "Charts"), "",
            Table("en", """{"Samples":{"parameters":{"value":"long"},"text":"{value} samples"}}""", "Example.Charts"));
        Assert.IsEmpty(libraryResult.Diagnostics);
        var compilation = Harness.Compile([""], extraReferences: [Harness.EmitReference(library)]);
        var (output, result) = Generate(compilation, "en,zh-TW",
            Table("en", """{"Title":"Title"}"""),
            Table("zh-Hant", """{"Title":"標題","Example.Charts.Samples":"{value} 個樣本"}"""),
            Table("zh-TW", "{}"));
        Assert.AreEqual(1, result.Diagnostics.Length, string.Join("\n", result.Diagnostics));
        Assert.AreEqual("FUJU0031", result.Diagnostics[0].Id);
        Assert.Contains("zh-Hant", result.Diagnostics[0].GetMessage());
        Harness.EmitReference(output);
        Assert.Contains("\"zh-TW\" =>", Harness.Sources(result)["Sample.AppText.g.cs"]);
    }

    [TestMethod]
    [DataRow("en", """{"Invalid-Key":"x"}""", "member")]
    [DataRow("en", """{"Title":"x","Title":"y"}""", "Duplicate")]
    [DataRow("en", """{"For":"x"}""", "member")]
    [DataRow("en", """{"Greeting":"{missing}"}""", "Unknown parameter")]
    [DataRow("en", """{"Greeting":{"parameters":{"name":"string"},"text":"hello"}}""", "Missing parameter")]
    [DataRow("en", """{"Controls.Misspelled":"y"}""", "Unknown control")]
    [DataRow("en", """{"Controls.PageCount":"x"}""", "Missing parameter")]
    [DataRow("en", """{"Count":{"plural":"n","parameters":{"n":"int"},"one":"one"}}""", "other")]
    [DataRow("en", """{"Greeting":"\u13z2"}""", "hexadecimal")]
    [DataRow("en", """{"Greeting":"a"} trailing""", "Unexpected content")]
    [DataRow("de", """{"Title":"Titel"}""", "en.json")]
    public void InvalidInputNamesTheFileAndTheProblem(string language, string json, string problem)
    {
        var (_, result) = Generate(Harness.Compile(""), "", Table(language, json));
        Assert.AreEqual(1, result.Diagnostics.Length);
        Diagnostic error = result.Diagnostics[0];
        Assert.AreEqual("FUJU0030", error.Id);
        Assert.AreEqual(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains(problem, error.GetMessage());
        Assert.AreEqual($"/Strings/{language}.json", error.Location.GetLineSpan().Path);
    }

    [TestMethod]
    public void ATrimmedLanguageWarnsAndErrorsIdentifyTheOffendingTranslationLine()
    {
        TextFile basis = Table("en", """{"Title":"Title"}""");
        var (_, result) = Generate(Harness.Compile(""), "en,zh-Hans", basis, Table("zh-Hant", """{"Title":"標題"}"""));
        Assert.AreEqual("FUJU0032", result.Diagnostics.Single().Id);

        var (_, invalid) = Generate(Harness.Compile(""), "", basis, Table("de", "{\n  \"Title\":\"{x}\"\n}"));
        Diagnostic error = invalid.Diagnostics.Single();
        Assert.AreEqual("FUJU0030", error.Id);
        Assert.AreEqual(1, error.Location.GetLineSpan().StartLinePosition.Line);
        Assert.AreEqual(2, error.Location.GetLineSpan().StartLinePosition.Character);
    }
}
