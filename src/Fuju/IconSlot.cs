using System.Diagnostics.CodeAnalysis;
using Fuju.Imaging;

namespace Fuju;

/// <summary>
/// What an application puts where a control shows an icon: a vector path, a path that follows state, an image, or any
/// content. As WinUI's <c>IconElement</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Giving one.</b> A <see cref="VectorPath"/> or an <see cref="ImageSource"/> converts by itself. A lambda or a method
/// is given through <c>UI.Slot</c>: <c>Slot(() =&gt; IsOpen ? Glyphs.ChevronDown : Glyphs.ChevronEnd)</c> for a path that
/// follows state, <c>Slot(() =&gt; PersonPicture(...))</c> for content. A <see cref="ContentSlot"/> converts too, so a
/// text can be an icon (an emoji).
/// </para>
/// <para>
/// <b>Showing one.</b> <c>UI.Icon(slot)</c> creates its node, as often as it is shown. The node is
/// <see cref="IconNode.DefaultSize"/> square unless the control sizes it. A path, a text and any content take the
/// inherited foreground; an image keeps its own colours (for one drawn in the foreground, give
/// <c>Slot(() =&gt; Image(source).Monochrome())</c>).
/// </para>
/// <para>
/// <b>Where only a path can be shown</b> (<see cref="Path"/>), any other icon is left out. The system's own menus (the
/// menu bar, a native context menu, a tray icon's menu) show no icons, whatever their kind.
/// </para>
/// <para>An icon is decoration to assistive technologies: the control's label or name says what it means.</para>
/// </remarks>
public sealed class IconSlot
{
    private readonly VectorPath? _path;
    private readonly Func<VectorPath>? _readPath;
    private readonly ImageSource? _image;
    private readonly ContentSlot? _content;

    private IconSlot(VectorPath? path, Func<VectorPath>? readPath, ImageSource? image, ContentSlot? content)
    {
        _path = path;
        _readPath = readPath;
        _image = image;
        _content = content;
    }

    /// <summary>The vector path, tracked if it follows state; <see langword="null"/> for an image or content.</summary>
    public VectorPath? Path => _readPath is { } read ? read() : _path;

    internal Node ToNode()
    {
        if (_readPath is { } read)
            return UI.Icon(read);
        if (_path is { } path)
            return UI.Icon(path);
        if (_image is { } image)
            return UI.Image(image).Width(IconNode.DefaultSize).Height(IconNode.DefaultSize);
        return UI.Stack(_content!.ToNode()).AlignItems(Align.Center).Width(IconNode.DefaultSize).Height(IconNode.DefaultSize);
    }

    /// <summary>A vector icon; <see langword="null"/> stays <see langword="null"/>, for an icon left out.</summary>
    /// <param name="path">The path.</param>
    [return: NotNullIfNotNull(nameof(path))]
    public static implicit operator IconSlot?(VectorPath? path) => path is null ? null : new(path, null, null, null);

    /// <summary>A vector icon whose path follows a tracked function.</summary>
    /// <param name="path">The tracked path.</param>
    [return: NotNullIfNotNull(nameof(path))]
    public static implicit operator IconSlot?(Func<VectorPath>? path) => path is null ? null : new(null, path, null, null);

    /// <summary>An image, in its own colours.</summary>
    /// <param name="image">The image.</param>
    [return: NotNullIfNotNull(nameof(image))]
    public static implicit operator IconSlot?(ImageSource? image) => image is null ? null : new(null, null, image, null);

    /// <summary>Any content, centred in the icon's square.</summary>
    /// <param name="content">Creates the content; called each time it is shown.</param>
    [return: NotNullIfNotNull(nameof(content))]
    public static implicit operator IconSlot?(Func<Node>? content) => content is null ? null : new(null, null, null, content);

    /// <summary>The content of a slot, centred in the icon's square.</summary>
    /// <param name="content">The content; its name is not used.</param>
    [return: NotNullIfNotNull(nameof(content))]
    public static implicit operator IconSlot?(ContentSlot? content) => content is null ? null : new(null, null, null, content);
}
