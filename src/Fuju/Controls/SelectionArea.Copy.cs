using Fuju.Platform;

namespace Fuju;

/// <summary>The outcome of <see cref="SelectionArea.CopyAsync"/>.</summary>
public enum SelectionCopyResult : byte
{
    /// <summary>Nothing was selected.</summary>
    NoSelection,

    /// <summary>The area has no window or the platform provides no clipboard.</summary>
    NoClipboard,

    /// <summary>The clipboard refused the write or the write failed.</summary>
    WriteFailed,

    /// <summary>The platform reported that it accepted the content.</summary>
    Copied,
}

public sealed partial class SelectionArea
{
    /// <summary>Puts the selection on the clipboard, with the formats participants and containers supplied.</summary>
    /// <returns>Whether there was a selection and a clipboard. Use <see cref="CopyAsync"/> for the result of the write.</returns>
    public bool Copy()
    {
        if (!HasSelection || _node.Host?.Clipboard is not { } clipboard)
            return false;
        _ = clipboard.SetContentAsync(CopyContent(clipboard));
        return true;
    }

    /// <summary>Copies the current selection and waits for the platform's answer.</summary>
    /// <remarks>
    /// Call directly from an input handler. The text and other formats are collected and the write starts before
    /// this method returns, while the browser still recognises the user gesture. Completion leaves the selection
    /// alone, including a selection made while the write was pending.
    /// </remarks>
    /// <returns>The result of the write, or why no write was attempted.</returns>
    public ValueTask<SelectionCopyResult> CopyAsync()
    {
        if (!HasSelection)
            return new(SelectionCopyResult.NoSelection);
        if (_node.Host?.Clipboard is not { } clipboard)
            return new(SelectionCopyResult.NoClipboard);
        return WriteAsync(clipboard, CopyContent(clipboard));
    }

    private ClipboardContent CopyContent(IClipboard clipboard)
    {
        var content = new SelectionContent();
        GetContent(content);
        ClipboardContent.ForgetLocalCopy?.Invoke(clipboard);
        return content.ToClipboard();
    }

    private static async ValueTask<SelectionCopyResult> WriteAsync(IClipboard clipboard, ClipboardContent content)
    {
        try
        {
            return await clipboard.SetContentAsync(content).ConfigureAwait(false)
                ? SelectionCopyResult.Copied
                : SelectionCopyResult.WriteFailed;
        }
        catch (Exception)
        {
            return SelectionCopyResult.WriteFailed;
        }
    }
}
