using Fuju.Apple.Interop;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors the text system sends to font descriptors.</summary>
public sealed unsafe partial class SignatureTests
{
    [TestMethod]
    public void FontDescriptorSelectorsMatchTheHeaders()
    {
        UIFramework.EnsureLoaded();
        List<string> f = [];
        Check(f, "NSFontDescriptor", ObjC.Class("NSFontDescriptor"u8), "fontDescriptorWithDesign:", "@@:@");
        Report(f);
    }
}
