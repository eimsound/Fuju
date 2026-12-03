using Fuju.Apple.Interop;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors security-scoped bookmarks send.</summary>
public sealed unsafe partial class SignatureTests
{
    [TestMethod]
    public void BookmarkSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        nint url = ObjC.Class("NSURL"u8);
        nint data = ObjC.Class("NSData"u8);
        Check(f, "NSURL", url, "bookmarkDataWithOptions:includingResourceValuesForKeys:relativeToURL:error:", "@@:Q@@^@");
        Check(f, "NSURL", url, "URLByResolvingBookmarkData:options:relativeToURL:bookmarkDataIsStale:error:", "@@:@Q@^B^@", classMethod: true);
        Check(f, "NSURL", url, "startAccessingSecurityScopedResource", "B@:");
        Check(f, "NSData", data, "base64EncodedStringWithOptions:", "@@:Q");
        Check(f, "NSData", data, "initWithBase64EncodedString:options:", "@@:@Q");
        Report(f);
    }
}
