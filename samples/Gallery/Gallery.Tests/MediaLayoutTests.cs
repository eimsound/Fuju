using System.Globalization;
using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>Behaviour of the icon browser page.</summary>
[TestClass]
public sealed class MediaLayoutTests
{
    private static (UITest Ui, AppState State) Open(string page)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    [TestMethod]
    public void TheIconBrowserListsEveryIconFiltersAndShowsTheChosenOne()
    {
        (UITest ui, _) = Open("icons");
        using (ui)
        {
            Assert.AreEqual(FluentIconCatalog.Count + " icons", ui.FindByTestId<TextNode>("icons-count").Content);
            Assert.IsGreaterThan(21800, FluentIconCatalog.Count);

            Scroller.BringIntoView(ui.FindByTestId("icons-browser"), ScrollAlignment.Start);
            ui.RunUntilIdle();
            ui.Type(ui.FindByTestId("icons-filter"), "mail 48 filled");
            ui.RunUntilIdle();
            int count = int.Parse(ui.FindByTestId<TextNode>("icons-count").Content.Split(' ')[0], CultureInfo.InvariantCulture);
            Assert.IsGreaterThan(0, count);
            Assert.IsLessThan(100, count);

            Node first = ui.FindAll(n => n.TestIdentifier is null && n is StackLayout && IsInside(n, ui.FindByTestId("icons-list")) && n.Children.Length == 1 && n.Children[0] is IconNode)[0];
            ui.Click(first);
            ui.RunUntilIdle();
            string name = ui.FindByTestId<TextNode>("icons-selected").Content;
            StringAssert.Contains(name, "Mail");
            StringAssert.Contains(name, "48Filled");
            Assert.IsNotEmpty(ui.FindAllContainingText("Icon(FluentIcons." + name + ")"));
        }
    }

    private static bool IsInside(Node node, Node ancestor)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n == ancestor)
                return true;
        }

        return false;
    }
}
