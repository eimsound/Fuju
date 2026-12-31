using Fuju.Editing;
using Fuju.Platform;

namespace Fuju.Input;

/// <summary>What a paste handler takes from the clipboard; see <see cref="InputModifiers.OnPaste{T}"/>.</summary>
[Flags]
public enum PasteKinds : byte
{
    /// <summary>Plain text, with or without other formats beside it.</summary>
    Text = 1,

    /// <summary>An image.</summary>
    Image = 2,

    /// <summary>Files and folders.</summary>
    Files = 4,
}

/// <summary>
/// A paste the user asked for, on its way from the focused node up through its ancestors, before a text box takes the
/// clipboard's text. Set <see cref="Handled"/> to take the paste over.
/// </summary>
/// <remarks>
/// Each paste has an object of its own, which stays valid after the handler returned: a handler that has to wait for the
/// clipboard sets <see cref="Handled"/> first and calls <see cref="Continue"/> if the content turns out not to be its own.
/// </remarks>
public sealed class PasteEventArgs
{
    private readonly WindowHost _host;
    private readonly Func<bool>? _paste;
    private bool _continued;

    internal PasteEventArgs(WindowHost host, Node target, IClipboard clipboard, Func<bool>? paste)
    {
        _host = host;
        _paste = paste;
        Target = target;
        Clipboard = clipboard;
    }

    /// <summary>The window the paste was made in.</summary>
    public AppWindow Window => _host.AppWindow;

    /// <summary>The node the paste was made in: the focused one, a text box usually.</summary>
    public Node Target { get; }

    /// <summary>The clipboard to read. A browser gives a page the files of a paste only if they are asked for before the handler returns or first awaits.</summary>
    public IClipboard Clipboard { get; }

    /// <summary>Set it to take the paste over: no further handler sees it and the text box pastes nothing by itself.</summary>
    public bool Handled { get; set; }

    /// <summary>
    /// Makes the paste a handler took over after all, as if none had: the text box inserts the clipboard's text where its
    /// caret is now. For a handler that found, after waiting for the clipboard, that the content is not for it. It works
    /// once.
    /// </summary>
    /// <returns>Whether the node pasted; <see langword="false"/> when it takes no text or is no longer there.</returns>
    public bool Continue()
    {
        if (_continued || _paste is null)
            return false;
        _continued = true;
        if (_host.IsClosed || !Target.IsMounted || Target.Host != _host || !Target.IsEffectivelyEnabled)
            return false;
        using WindowHost.HandlingScope handling = _host.Handle();
        return _paste();
    }

    /// <summary>What the paste does when no handler takes it.</summary>
    internal bool PasteUnhandled()
    {
        if (_continued)
            return true; // The handler had it made already.
        _continued = true;
        return Target.IsMounted && _paste!();
    }
}

/// <summary>
/// Brings pastes to the handlers of the nodes they are made in. Installed by the first <c>.OnPaste(...)</c>, so that an
/// application without one carries none of it.
/// </summary>
internal abstract class PasteRouting
{
    /// <summary>The routing, once any node asked for pastes.</summary>
    internal static PasteRouting? Installed;

    /// <summary>
    /// Pastes in a node: its handlers and its ancestors' first, then, if none took it, <paramref name="paste"/>.
    /// </summary>
    /// <param name="host">The node's window.</param>
    /// <param name="target">The node.</param>
    /// <param name="paste">What the node does itself; <see langword="null"/> when it takes no text.</param>
    /// <returns>Whether anything took the paste; where the node takes no text, whether a handler heard of it.</returns>
    public abstract bool Paste(WindowHost host, Node target, Func<bool>? paste);

    /// <summary>Whether a handler of the node or its ancestors would hear of a paste of what the clipboard has now.</summary>
    public abstract bool Takes(Node target, IClipboard clipboard);

    /// <summary>Whether the node or an ancestor has a handler for pastes, whatever is on the clipboard.</summary>
    public abstract bool Hears(Node target);

    /// <summary>A key press nothing on the focused node's path handled: the paste key pastes where no text box has the focus.</summary>
    /// <returns>Whether it was a paste a handler heard of.</returns>
    public abstract bool OnKey(WindowHost host, in KeyEvent keyEvent, Node target);
}

/// <summary>A node's handler for pastes, and what it takes.</summary>
internal sealed class PasteHandler(Action<PasteEventArgs> handler, PasteKinds kinds)
{
    public Action<PasteEventArgs> Handler { get; } = handler;

    /// <summary>The handler added after this one.</summary>
    public PasteHandler? Next { get; set; }

    /// <summary>Whether the clipboard may have what the handler takes: a system that cannot tell without reading does not say no.</summary>
    public bool Takes(IClipboard clipboard) =>
        ((kinds & PasteKinds.Text) != 0 && clipboard.HasText != false) ||
        ((kinds & PasteKinds.Image) != 0 && clipboard.SupportsImages && clipboard.HasImage != false) ||
        ((kinds & PasteKinds.Files) != 0 && clipboard.SupportsFiles && clipboard.HasFiles != false);
}

/// <summary>The one implementation of <see cref="PasteRouting"/>.</summary>
internal sealed class PasteRequests : PasteRouting
{
    public static void Install() => Installed ??= new PasteRequests();

    public override bool Paste(WindowHost host, Node target, Func<bool>? paste)
    {
        if (host.Clipboard is not { } clipboard)
            return paste?.Invoke() ?? false;
        PasteEventArgs? args = null;
        for (Node? node = target; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled)
                continue;
            for (PasteHandler? handler = HandlerOf(node); handler is not null; handler = handler.Next)
            {
                if (!handler.Takes(clipboard))
                    continue;
                Handlers.Invoke(node, handler.Handler, args ??= new PasteEventArgs(host, target, clipboard, paste));
                if (args.Handled)
                    return true;
            }

            if (!node.IsMounted)
                break; // A handler removed it.
        }

        if (args is null)
            return paste?.Invoke() ?? false;
        return paste is null || args.PasteUnhandled();
    }

    public override bool Takes(Node target, IClipboard clipboard)
    {
        for (Node? node = target; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled)
                continue;
            for (PasteHandler? handler = HandlerOf(node); handler is not null; handler = handler.Next)
            {
                if (handler.Takes(clipboard))
                    return true;
            }
        }

        return false;
    }

    public override bool Hears(Node target)
    {
        for (Node? node = target; node is not null; node = node.Parent)
        {
            if (HandlerOf(node) is not null)
                return true;
        }

        return false;
    }

    public override bool OnKey(WindowHost host, in KeyEvent keyEvent, Node target) =>
        TextKeyBindings.For(host.EditingConvention).TryMatch(keyEvent, out TextKeyBinding binding) &&
        binding.Command == TextCommand.Paste && Paste(host, target, null);

    private static PasteHandler? HandlerOf(Node node) => node.InteractionState?.Input?.Paste;
}
