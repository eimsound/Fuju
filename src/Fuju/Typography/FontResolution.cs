using Fuju.Theming;

namespace Fuju.Typography;

/// <summary>Resolves a face for a node of one's own, as text nodes resolve theirs.</summary>
public static class FontResolution
{
    /// <summary>
    /// Resolves a description through a text system, after giving the text system the fonts the application loaded
    /// (<see cref="FontFamily.FromResource"/> and the others), and tells whether its family was found.
    /// </summary>
    /// <param name="textSystem">The text system, such as <see cref="LayoutPass.TextSystem"/>.</param>
    /// <param name="descriptor">The description; <see cref="FontDescriptor.FromStyleName"/> makes one from a family and a style name.</param>
    /// <param name="font">The face: the family's, or the interface font's at the same weight, slant and axes when the text system has no such family.</param>
    /// <returns>
    /// Whether the face belongs to the family asked for (<see cref="ITextSystem.HasFamily"/>): <see langword="true"/>
    /// for a description without a family, <see langword="false"/> when the text system has no such family and resolved
    /// the interface font in its place.
    /// </returns>
    public static bool TryResolveFont(this ITextSystem textSystem, in FontDescriptor descriptor, out FontId font)
    {
        ArgumentNullException.ThrowIfNull(textSystem);
        FontFallback.Ready(textSystem);
        font = textSystem.ResolveFont(descriptor);
        return string.IsNullOrWhiteSpace(descriptor.Family) || textSystem.HasFamily(descriptor.Family);
    }
}
