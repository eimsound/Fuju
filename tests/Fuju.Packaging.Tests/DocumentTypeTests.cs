using System.Xml.Linq;
using Fuju.Build;

namespace Fuju.Packaging.Tests;

/// <summary>
/// The kinds of file an application opens (FujuDocumentType items): the feature switch they turn on, and Apple's
/// declarations of them (Fuju.DocumentTypes.cs), which the macOS bundle's Info.plist and iOS's app manifest take.
/// </summary>
[TestClass]
public sealed class DocumentTypeTests
{
    private static string Src(string path) => Path.Combine(MSBuild.Root, "src", path);

    private const string Markdown = "<FujuDocumentType Include=\"Markdown\" Extensions=\".md;markdown\" MediaTypes=\"text/markdown\" ContentTypes=\"net.daringfireball.markdown\" />";
    private const string Sketch = "<FujuDocumentType Include=\"Sketch &amp; Notes\" Extensions=\"skn\" MediaTypes=\"application/x-sketch\" Role=\"Viewer\" />";

    /// <summary>A project outside the repository that imports the core's build file, and others, as an application's package references do.</summary>
    private static string App(string name, string items, params string[] imports)
    {
        string path = Path.Combine(MSBuild.UniqueDirectory(name), name + ".csproj");
        string text = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType>"
            + "<ApplicationId>com.example.notes</ApplicationId></PropertyGroup><ItemGroup>" + items + "</ItemGroup>"
            + "<Import Project=\"" + Src("Fuju/build/Fuju.targets") + "\" />";
        foreach (string import in imports)
            text += "<Import Project=\"" + Src(import) + "\" />";
        File.WriteAllText(path, text + "</Project>");
        return path;
    }

    private static Dictionary<string, XElement> Dictionary(XElement dict)
    {
        var entries = new Dictionary<string, XElement>();
        List<XElement> children = [.. dict.Elements()];
        for (int i = 0; i + 1 < children.Count; i += 2)
            entries[children[i].Value] = children[i + 1];
        return entries;
    }

    private static List<string> Strings(XElement array) => [.. array.Elements("string").Select(e => e.Value)];

    [TestMethod]
    public void DeclaringADocumentTypeTurnsOnOpeningFilesAndWithoutOneTheSwitchTrimsItAway()
    {
        Evaluation declares = MSBuild.Evaluate(App("Declares", Markdown), null, ["MSBuildProjectName"], ["RuntimeHostConfigurationOption"]);
        CollectionAssert.Contains(declares.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.OpenFiles.IsSupported|true");
        Evaluation none = MSBuild.Evaluate(App("None", ""), null, ["MSBuildProjectName"], ["RuntimeHostConfigurationOption"]);
        CollectionAssert.Contains(none.Items("RuntimeHostConfigurationOption", "Value"), "Fuju.OpenFiles.IsSupported|false");
        CollectionAssert.Contains(none.Items("RuntimeHostConfigurationOption", "Trim"), "Fuju.OpenFiles.IsSupported|true");
    }

    [TestMethod]
    public void MacOSDeclaresContentTypesWhereGivenAndOtherwiseExtensionsAndMediaTypes()
    {
        var kinds = new List<DocumentType>
        {
            new("Markdown", ".md;markdown", "text/markdown", "net.daringfireball.markdown", ""),
            new("Sketch & Notes", "skn", "application/x-sketch", "", "Viewer"),
        };
        XElement plist = XElement.Parse(AppleDocumentTypes.Plist(AppleDocumentTypes.Entries(kinds, ios: false, "com.example.notes")).Split('\n', 3)[2]);
        Dictionary<string, XElement> root = Dictionary(plist.Element("dict")!);
        Assert.IsFalse(root.ContainsKey("UTImportedTypeDeclarations"), "macOS matches extensions itself");
        Assert.IsFalse(root.ContainsKey("LSSupportsOpeningDocumentsInPlace"));
        List<XElement> types = [.. root["CFBundleDocumentTypes"].Elements("dict")];

        Dictionary<string, XElement> markdown = Dictionary(types[0]);
        Assert.AreEqual("Editor", markdown["CFBundleTypeRole"].Value);
        CollectionAssert.AreEqual(new[] { "net.daringfireball.markdown" }, Strings(markdown["LSItemContentTypes"]));
        Assert.IsFalse(markdown.ContainsKey("CFBundleTypeExtensions"), "content types win: macOS ignores the rest beside them");

        Dictionary<string, XElement> sketch = Dictionary(types[1]);
        Assert.AreEqual("Sketch & Notes", sketch["CFBundleTypeName"].Value);
        Assert.AreEqual("Viewer", sketch["CFBundleTypeRole"].Value);
        CollectionAssert.AreEqual(new[] { "skn" }, Strings(sketch["CFBundleTypeExtensions"]));
        CollectionAssert.AreEqual(new[] { "application/x-sketch" }, Strings(sketch["CFBundleTypeMIMETypes"]));
    }

    [TestMethod]
    public void TheIosManifestDeclaresATypeOfItsOwnForAnExtensionAndOpensInPlace()
    {
        string project = App("Ios", Markdown + Sketch, "Fuju.iOS/build/Fuju.iOS.targets");
        MSBuild.Evaluate(project, null, ["MSBuildProjectName"], target: "FujuIosDocumentTypes");
        string written = Directory.GetFiles(Path.GetDirectoryName(project)!, "fuju-document-types.plist", SearchOption.AllDirectories).Single();
        var document = XDocument.Load(written, LoadOptions.None);
        Dictionary<string, XElement> root = Dictionary(document.Root!.Element("dict")!);

        Assert.AreEqual("true", root["LSSupportsOpeningDocumentsInPlace"].Name.LocalName);
        List<XElement> types = [.. root["CFBundleDocumentTypes"].Elements("dict")];
        CollectionAssert.AreEqual(new[] { "net.daringfireball.markdown" }, Strings(Dictionary(types[0])["LSItemContentTypes"]));
        CollectionAssert.AreEqual(new[] { "com.example.notes.sketchnotes" }, Strings(Dictionary(types[1])["LSItemContentTypes"]));

        Dictionary<string, XElement> imported = Dictionary(root["UTImportedTypeDeclarations"].Element("dict")!);
        Assert.AreEqual("com.example.notes.sketchnotes", imported["UTTypeIdentifier"].Value);
        Dictionary<string, XElement> tags = Dictionary(imported["UTTypeTagSpecification"]);
        CollectionAssert.AreEqual(new[] { "skn" }, Strings(tags["public.filename-extension"]));
        CollectionAssert.AreEqual(new[] { "application/x-sketch" }, Strings(tags["public.mime-type"]));
    }

    [TestMethod]
    public void AKindWithNothingToMatchOrAnUnknownRoleStopsTheBuild()
    {
        Assert.IsNotNull(new DocumentType("Nothing", "", "", "", "").Problem(ios: false));
        Assert.IsNotNull(new DocumentType("Markdown", "md", "", "", "Owner").Problem(ios: false));
        Assert.IsNotNull(new DocumentType("Markdown", "", "text/markdown", "", "").Problem(ios: true), "iOS matches no media types");
        Assert.IsNull(new DocumentType("Markdown", "", "text/markdown", "", "").Problem(ios: false));
    }
}
