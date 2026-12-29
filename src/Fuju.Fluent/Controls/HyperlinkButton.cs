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
    /// <param name="label">The text.</param>
    /// <param name="onClick">Called when it is clicked (released over it, or <c>Space</c> or <c>Enter</c>).</param>
    /// <remarks>
    /// <para>
    /// WinUI's <c>NavigateUri</c>, which launches the default handler for a URI, is left to the handler, which can call
    /// <see cref="UriLauncher.Open(Uri)"/>. As WinUI 3 does, the text is not underlined.
    /// </para>
    /// <para>Accessibility: role hyperlink; Invoke pattern; name from the label.</para>
    /// </remarks>
    public static StackLayout HyperlinkButton(string label, Action onClick)
    {
        return LinkButton(Text(label), onClick);
    }

    /// <summary>A hyperlink button with text that follows the state it reads.</summary>
    /// <param name="label">Reads the text; tracked.</param>
    /// <param name="onClick">Called when it is clicked.</param>
    /// <remarks><inheritdoc cref="HyperlinkButton(string, Action)" path="/remarks"/></remarks>
    public static StackLayout HyperlinkButton(Func<string> label, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(label);
        return LinkButton(Text(label), onClick);
    }

    /// <summary>A hyperlink button showing any content, such as text and an icon.</summary>
    /// <param name="content">What the button shows, as WinUI's <c>Content</c>.</param>
    /// <param name="onClick">Called when it is clicked.</param>
    /// <remarks>
    /// The link's name is the text inside <paramref name="content"/>; give content without text a name with
    /// <c>.AccessibleName</c>. Text and icons take the link's foreground. Otherwise as
    /// <see cref="HyperlinkButton(string, Action)"/>.
    /// </remarks>
    public static StackLayout HyperlinkButton(Node content, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(content);
        return LinkButton(content, onClick);
    }

    private static StackLayout LinkButton(Node content, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return Stack(content)
            .AlignItems(Align.Center)
            .Style(HyperlinkButtonStyles.Standard)
            .Clickable(onClick)
            .Role(SemanticRole.Link);
    }
}
