namespace Fuju.Icons.Fluent.Tests;

/// <summary>
/// The package's public catalogue, <see cref="FluentIconCatalog"/>: every icon once, by its property's name, in ordinal
/// order, found by name, and drawn as the same path as its property.
/// </summary>
[TestClass]
public sealed class FluentIconCatalogTests
{
    [TestMethod]
    public void EveryIconIsListedOnceInOrdinalOrderWithItsPropertysPath()
    {
        int count = FluentIconCatalog.Count;
        Assert.AreEqual(Catalogue.Count, count);
        var expected = new Dictionary<string, Func<VectorPath>>();
        foreach (var icon in Catalogue.All())
            expected.Add(icon.Name, icon.Get);

        string? previous = null;
        for (int i = 0; i < FluentIconCatalog.Count; i++)
        {
            string name = FluentIconCatalog.NameAt(i);
            if (previous is not null)
                Assert.IsLessThan(0, string.CompareOrdinal(previous, name), name);
            previous = name;
            Assert.IsTrue(expected.TryGetValue(name, out Func<VectorPath>? property), name);
            VectorPath path = FluentIconCatalog.Get(i);
            VectorPath official = property();
            Assert.AreEqual(official, path, name);
            Assert.AreEqual(official.ViewBox, path.ViewBox, name);
            Assert.AreEqual(official.MirroredWhenRightToLeft, path.MirroredWhenRightToLeft, name);
            Assert.AreSame(path, FluentIconCatalog.Get(i), "a path is decoded once and kept");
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
