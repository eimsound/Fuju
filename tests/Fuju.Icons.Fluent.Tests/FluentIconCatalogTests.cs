namespace Fuju.Icons.Fluent.Tests;

/// <summary>
/// The package's public catalogue, <see cref="FluentIconCatalog"/>: every icon once, by its property's name, in ordinal
/// order, matching its property.
/// </summary>
[TestClass]
public sealed class FluentIconCatalogTests
{
    [TestMethod]
    public void EveryIconIsListedOnceInOrdinalOrderAndSamplesMatchProperties()
    {
        int count = FluentIconCatalog.Count;
        Assert.IsGreaterThan(20_000, count);

        string? previous = null;
        for (int i = 0; i < count; i++)
        {
            string name = FluentIconCatalog.NameAt(i);
            if (previous is not null)
                Assert.IsLessThan(0, string.CompareOrdinal(previous, name), name);
            previous = name;
            Assert.AreEqual(i, FluentIconCatalog.IndexOf(name), name);
        }

        // Decode and check first, last, and representative icons across styles, view boxes, mirroring, colour and locale.
        Assert.AreSame(FluentIconCatalog.Get(0), FluentIconCatalog.Get(FluentIconCatalog.NameAt(0)));
        Assert.AreSame(FluentIconCatalog.Get(count - 1), FluentIconCatalog.Get(FluentIconCatalog.NameAt(count - 1)));

        foreach (var icon in EveryIconTests.Samples)
        {
            int index = FluentIconCatalog.IndexOf(icon.Name);
            Assert.IsGreaterThanOrEqualTo(0, index, icon.Name);
            VectorPath path = FluentIconCatalog.Get(index);
            VectorPath official = icon.Get();
            Assert.AreEqual(official, path, icon.Name);
            Assert.AreEqual(official.ViewBox, path.ViewBox, icon.Name);
            Assert.AreEqual(official.MirroredWhenRightToLeft, path.MirroredWhenRightToLeft, icon.Name);
            Assert.AreSame(path, FluentIconCatalog.Get(icon.Name), "a path is decoded once and kept");
        }
    }
}
