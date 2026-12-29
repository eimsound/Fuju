using Fuju.Theming;
using static Fuju.UI;

namespace Gallery;

/// <summary>One page: its title and description, then its content, scrolled together.</summary>
public sealed class PageView(PageInfo page, string? anchor) : Component
{
    /// <summary>The page's own content.</summary>
    public Node Content { get; private set; } = null!;

    /// <inheritdoc/>
    protected override Node Build()
    {
        Content = page.Create();
        return ScrollView(
                Column(
                    Text(page.Title).TextStyle(FluentTextStyles.TitleLarge).Wrap().Heading(1).TestId("page-title"),
                    page.Description is { } description ? Text(description).Wrap().Color(FluentColors.TextFillColorSecondary) : Spacer().Height(0),
                    Content.AlignSelf(Align.Stretch))
                .Gap(12)
                .MaxWidth(GalleryTokens.ContentMaxWidth)
                .AlignItems(Align.Stretch)
                .Padding(36, 28, 36, 36))
            .TestId("page:" + page.Id);
    }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        base.OnMount();
        if (anchor is not null && Find(this, anchor) is { } target)
            Scroller.BringIntoView(target, ScrollAlignment.Start);
    }

    private static Node? Find(Node node, string id)
    {
        if (node.TestIdentifier == id)
            return node;
        foreach (Node child in node.Children)
        {
            if (Find(child, id) is { } found)
                return found;
        }

        return null;
    }
}
