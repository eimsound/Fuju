using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors opening a URI sends.</summary>
public sealed unsafe partial class SignatureTests
{
    [TestMethod]
    public void UriLauncherSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        AppKit.EnsureLoaded();
        nint workspace = ObjC.Class("NSWorkspace"u8);

        Check(f, "NSWorkspace", workspace, "sharedWorkspace", "@@:", classMethod: true);
        Check(f, "NSWorkspace", workspace, "URLForApplicationToOpenURL:", "@@:@");
        Check(f, "NSWorkspace", workspace, "openURL:", "B@:@");
        Check(f, "NSURL", ObjC.Class("NSURL"u8), "URLWithString:", "@@:@", classMethod: true);
        Report(f);
    }
}
