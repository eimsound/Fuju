using Fuju.Apple.Typography;

namespace Fuju.Apple.Tests.Typography;

[TestClass]
public sealed partial class RobustnessTests
{
    private const int RTLD_NOLOAD = 0x10;

    [System.Runtime.InteropServices.LibraryImport(Fuju.Apple.Interop.Libraries.System, StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf8)]
    private static partial nint dlopen(string path, int mode);

    /// <summary>
    /// Core Text fonts created while AppKit is not loaded poison the font cache AppKit shares with it, and
    /// the next window AppKit builds aborts the process. On the JIT runtime nothing else loads AppKit before
    /// the first window, so the text system loads it itself. (Run before any window test, as the end-to-end
    /// tests are, the suite aborted without this.)
    /// </summary>
    [TestMethod]
    public void CreatingTheTextSystemLoadsAppKitFirst()
    {
        using var text = new CoreTextSystem();
        Assert.AreNotEqual(0, dlopen(Fuju.Apple.Interop.Libraries.AppKit, RTLD_NOLOAD), "AppKit is loaded");
    }
}
