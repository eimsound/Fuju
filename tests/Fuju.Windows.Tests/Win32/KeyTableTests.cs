using Fuju.Platform;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>The scan-code table of <see cref="Win32Keys"/>, which is read on every key message. Runs in session 0.</summary>
[TestClass]
public sealed class KeyTableTests
{
    /// <summary>
    /// A table of a wider element type than bytes compiles to <c>RuntimeHelpers.CreateSpan</c>, which the
    /// unoptimised JIT (Debug builds, Hot Reload) calls on every read, allocating each time.
    /// </summary>
    [TestMethod]
    public void LookingUpAKeyAllocatesNothing()
    {
        int sum = Lookup();
        long before = GC.GetAllocatedBytesForCurrentThread();
        sum += Lookup();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreNotEqual(0, sum);
    }

    private static int Lookup()
    {
        int sum = 0;
        for (int scanCode = 0; scanCode < 0x80; scanCode++)
            sum += (int)Win32Keys.Code(0x41, scanCode);
        return sum;
    }
}
