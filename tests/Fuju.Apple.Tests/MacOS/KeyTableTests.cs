using Fuju.Apple.MacOS;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>The virtual-key table of <see cref="MacKeys"/>, which is read on every key event.</summary>
[TestClass]
public sealed class KeyTableTests
{
    [TestMethod]
    public void VirtualKeysMapToPhysicalKeys()
    {
        Assert.AreEqual(KeyCode.KeyA, MacKeys.Code(0x00));
        Assert.AreEqual(KeyCode.Enter, MacKeys.Code(0x24));
        Assert.AreEqual(KeyCode.ArrowUp, MacKeys.Code(0x7E));
        Assert.AreEqual(KeyCode.Unidentified, MacKeys.Code(0x7F));
        Assert.AreEqual(KeyCode.Unidentified, MacKeys.Code(0x80), "past the table");
    }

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
        for (ushort key = 0; key < 0x80; key++)
            sum += (int)MacKeys.Code(key);
        return sum;
    }
}
