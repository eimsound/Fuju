namespace Fuju.Icons.Fluent.Tests;

/// <summary>
/// The package's public catalogue, <see cref="FluentIconCatalog"/>: every icon once, by its property's name, in ordinal
/// order, found by name, and drawn as the same path as its property.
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

    [TestMethod]
    public void IconsAreFoundByName()
    {
        Assert.AreEqual(FluentIcons.Add20Regular, FluentIconCatalog.Get("Add20Regular"));
        Assert.IsTrue(FluentIconCatalog.TryGet("TextBold16Regular_ko", out VectorPath? localised));
        Assert.AreEqual(FluentIcons.TextBold16Regular_ko, localised);
        Assert.AreEqual("AccessTime20Filled", FluentIconCatalog.NameAt(FluentIconCatalog.IndexOf("AccessTime20Filled")));
        Assert.AreEqual(0, FluentIconCatalog.IndexOf(FluentIconCatalog.NameAt(0)));
        Assert.AreEqual(FluentIconCatalog.Count - 1, FluentIconCatalog.IndexOf(FluentIconCatalog.NameAt(FluentIconCatalog.Count - 1)));

        Assert.AreEqual(-1, FluentIconCatalog.IndexOf("add20regular"), "names compare ordinally");
        Assert.AreEqual(-1, FluentIconCatalog.IndexOf(""));
        Assert.AreEqual(-1, FluentIconCatalog.IndexOf("Ädd20Regular"));
        Assert.IsFalse(FluentIconCatalog.TryGet("NoSuchIcon", out VectorPath? none));
        Assert.IsNull(none);
        Assert.ThrowsExactly<KeyNotFoundException>(() => FluentIconCatalog.Get("NoSuchIcon"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => FluentIconCatalog.Get(FluentIconCatalog.Count));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => FluentIconCatalog.NameAt(-1));
    }
}
