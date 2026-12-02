namespace Fuju.Tests.Layout;

[TestClass]
public sealed class ExtentIndexTests
{
    private static ExtentIndex Create(int count)
    {
        var index = new ExtentIndex();
        int[] sources = new int[count];
        Array.Fill(sources, -1);
        index.Remap(count, sources);
        return index;
    }

    [TestMethod]
    public void PrefixesMixMeasuredExtentsEstimatesAndGaps()
    {
        ExtentIndex index = Create(10);
        index.Set(2, 50);
        index.Set(5, 5);
        Assert.AreEqual(2, index.MeasuredCount);
        Assert.AreEqual(55, index.MeasuredTotal);

        // Estimate 20, gap 1: items 0 and 1 are estimated, item 2 measured.
        Assert.AreEqual(0, index.Prefix(0, 20, 1));
        Assert.AreEqual(42, index.Prefix(2, 20, 1));
        Assert.AreEqual(93, index.Prefix(3, 20, 1));
        Assert.AreEqual((55 + (8 * 20)) + 10, index.Prefix(10, 20, 1));

        index.Set(2, 10);
        Assert.AreEqual(53, index.Prefix(3, 20, 1), "Measuring again replaces the extent.");
        Assert.AreEqual(2, index.MeasuredCount);
    }

    [TestMethod]
    public void FindReturnsTheItemContainingAnOffset()
    {
        ExtentIndex index = Create(1000);
        for (int i = 0; i < 1000; i += 2)
            index.Set(i, 10);

        // Even items 10, odd items estimated at 30: pairs of 40.
        Assert.AreEqual(0, index.Find(0, 30, 0));
        Assert.AreEqual(0, index.Find(9.9, 30, 0));
        Assert.AreEqual(1, index.Find(10, 30, 0));
        Assert.AreEqual(2, index.Find(40, 30, 0));
        Assert.AreEqual(501, index.Find((250 * 40) + 15, 30, 0));
        Assert.AreEqual(999, index.Find(1e9, 30, 0), "Past the end: the last item.");
        for (int i = 0; i < 1000; i++)
        {
            double start = index.Prefix(i, 30, 0);
            Assert.AreEqual(i, index.Find(start, 30, 0));
        }
    }

    [TestMethod]
    public void RemapCarriesExtentsToTheirNewIndices()
    {
        ExtentIndex index = Create(4);
        index.Set(0, 1);
        index.Set(1, 2);
        index.Set(3, 4);
        index.Remap(5, [3, -1, 0, 1, -1]);
        Assert.AreEqual(4, index[0]);
        Assert.IsTrue(float.IsNaN(index[1]));
        Assert.AreEqual(1, index[2]);
        Assert.AreEqual(2, index[3]);
        Assert.AreEqual(3, index.MeasuredCount);
        Assert.AreEqual(7, index.MeasuredTotal);
        Assert.AreEqual(4 + 100 + 1 + 2, index.Prefix(4, 100, 0));
    }
}
