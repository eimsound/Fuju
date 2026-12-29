using Fuju.Theming;
using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Styling;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// A button that looks like a link: WinUI's <c>HyperlinkButton</c>, accent-coloured text on a background that
    /// shows only under the pointer, with the pointing-hand cursor.
    /// </summary>
    /// <param name="label">What the link shows, as WinUI's <c>Content</c>: text, or any content with <c>Slot</c>.</param>
    /// <param name="onClick">Called when it is clicked (released over it, or <c>Space</c> or <c>Enter</c>).</param>
    /// <remarks>
    /// <para>
    /// WinUI's <c>NavigateUri</c>, which launches the default handler for a URI, is left to the handler, which can call
    /// <see cref="UriLauncher.Open(Uri)"/>. As WinUI 3 does, the text is not underlined.
    /// </para>
    /// <para>Accessibility: role hyperlink; Invoke pattern; name from the label (its text, or the name given with
    /// other content, else the text inside it).</para>
    /// </remarks>
    public static StackLayout HyperlinkButton(ContentSlot label, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(label);
        return LinkButton(label, onClick);
    }

    private static StackLayout LinkButton(ContentSlot content, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        StackLayout button = Stack(content.ToNode())
            .AlignItems(Align.Center)
            .Style(HyperlinkButtonStyles.Standard)
            .Clickable(onClick)
            .Role(SemanticRole.Link);
        if (!content.IsText)
            button.AccessibleName(content);
        return button;
    }
}
