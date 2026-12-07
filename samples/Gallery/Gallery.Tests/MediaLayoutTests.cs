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
            ui.Expect("icons-count").HasText(FluentIconCatalog.Count + " icons");
            Assert.IsGreaterThan(21800, FluentIconCatalog.Count);

            Scroller.BringIntoView(ui.FindByTestId("icons-browser"), ScrollAlignment.Start);
            ui.RunUntilIdle();
            ui.Type("icons-filter", "mail 48 filled");
            int count = int.Parse(ui.FindByTestId<TextNode>("icons-count").Content.Split(' ')[0], CultureInfo.InvariantCulture);
            Assert.IsGreaterThan(0, count);
            Assert.IsLessThan(100, count);

            Node first = ui.Within("icons-list").FindAll(n => n.TestIdentifier is null && n is StackLayout && n.Children.Length == 1 && n.Children[0] is IconNode)[0];
            ui.Click(first);
            ui.Expect("icons-selected").ContainsText("Mail").ContainsText("48Filled");
            string name = ui.FindByTestId<TextNode>("icons-selected").Content;
            Assert.IsNotEmpty(ui.FindAllContainingText("Icon(FluentIcons." + name + ")"));
        }
    }
}
