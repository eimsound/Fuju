// An application file: outside the Fuju namespace, with implicit usings (System, System.IO, System.Linq,
// System.Collections.Generic, System.Net.Http, System.Threading, System.Threading.Tasks) and every public namespace
// of Fuju and Fuju.Testing imported. If a public Fuju type took the name of a type in one of the implicit
// namespaces, the simple names below would be ambiguous (CS0104) and this file would not compile; FUJU0300 reports
// such a type where it is declared.
using Fuju;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace SomeApplication.Tests;

[TestClass]
public sealed class ApplicationNamespaceTests
{
    [TestMethod]
    public void AnApplicationFileThatImportsFujuNamesTheBaseLibrarysTypesPlainly()
    {
        string file = Path.Combine("assets", "logo.png");
        Assert.AreEqual("logo.png", Path.GetFileName(file));

        VectorPath tick = VectorPath.Parse("M4 8 L7 11 L12 5");
        Assert.IsFalse(tick.IsEmpty);

        using var timer = new Timer(static _ => { });
        Task done = Task.CompletedTask;
        Action nothing = static () => { };
        Range all = Range.All;
        Index last = ^1;
        List<int> list = [1, 2, 3];
        Assert.AreEqual(3, list[last]);
        Assert.AreEqual(3, list.ToArray()[all].Length);
        Assert.IsTrue(done.IsCompleted);
        nothing();
        Assert.AreEqual("GET", HttpMethod.Get.Method);

        // UI.Image beside Fuju.Testing.Image, the type of a captured frame.
        using var ui = UITest.Mount(() => Column(Text("A"), Icon(tick), Image(Path.Combine("assets", "missing.png"))));
        Assert.AreEqual("A", ui.FindByText("A").Content);
    }
}
