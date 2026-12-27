using Fuju.Platform;

namespace Fuju;

/// <summary>The outcome of <see cref="SelectionArea.CopyAsync"/>.</summary>
public readonly struct SelectionCopyResult : IEquatable<SelectionCopyResult>
{
    private readonly byte _value;

    private SelectionCopyResult(byte value) => _value = value;

    /// <summary>Nothing was selected or the selection supplied no content.</summary>
    public static SelectionCopyResult NoSelection => default;

    /// <summary>The area has no window or the platform provides no clipboard.</summary>
    public static SelectionCopyResult NoClipboard => new(1);

    /// <summary>The clipboard refused the write or the write failed.</summary>
    public static SelectionCopyResult WriteFailed => new(2);

    /// <summary>The platform reported a successful write.</summary>
    public static SelectionCopyResult Copied => new(3);

    /// <inheritdoc/>
    public bool Equals(SelectionCopyResult other) => _value == other._value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SelectionCopyResult other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _value;

    /// <summary>Whether two results are the same.</summary>
    public static bool operator ==(SelectionCopyResult left, SelectionCopyResult right) => left.Equals(right);

    /// <summary>Whether two results differ.</summary>
    public static bool operator !=(SelectionCopyResult left, SelectionCopyResult right) => !left.Equals(right);
}

public sealed partial class SelectionArea
{
    /// <summary>Puts the selection on the clipboard, with the formats participants and containers supplied.</summary>
    /// <remarks>A selection with no text or other formats leaves the clipboard unchanged.</remarks>
    /// <returns>
    /// Whether there was a selection with content and a clipboard. Use <see cref="CopyAsync"/> for the result of the
    /// write.
    /// </returns>
    public bool Copy()
    {
        if (!HasSelection || _node.Host?.Clipboard is not { } clipboard || CopyContent() is not { } content)
            return false;
        ValueTask<SelectionCopyResult> write = WriteAsync(clipboard, content);
        if (!write.IsCompletedSuccessfully)
        {
            Task task = write.AsTask();
            UIDispatcher.WhenDone(task, null, static state =>
            {
                if (AsyncErrors.FailureOf((Task)state!, default) is { } error)
                    AsyncErrors.Report(error);
            }, task);
        }
        return true;
    }

    /// <summary>Copies the current selection and waits for the platform's answer.</summary>
    /// <remarks>
    /// Call directly from an input handler. The text and other formats are collected and the write starts before
    /// this method returns, while the browser still recognises the user gesture. Completion leaves the selection
    /// alone, including a selection made while the write was pending. A selection with no text or other formats
    /// leaves the clipboard unchanged and gives <see cref="SelectionCopyResult.NoSelection"/>.
    /// </remarks>
    /// <returns>The result of the write, or why no write was attempted.</returns>
    public ValueTask<SelectionCopyResult> CopyAsync()
    {
        if (!HasSelection)
            return new(SelectionCopyResult.NoSelection);
        if (_node.Host?.Clipboard is not { } clipboard)
            return new(SelectionCopyResult.NoClipboard);
        if (CopyContent() is not { } content)
            return new(SelectionCopyResult.NoSelection);
        return WriteAsync(clipboard, content);
    }

    private ClipboardContent? CopyContent()
    {
        var content = new SelectionContent();
        GetContent(content);
        return content.IsEmpty ? null : content.ToClipboard();
    }

    private static async ValueTask<SelectionCopyResult> WriteAsync(IClipboard clipboard, ClipboardContent content)
    {
        var previous = ClipboardContent.CaptureLocalCopy?.Invoke(clipboard);
        try
        {
            if (!await clipboard.SetContentAsync(content))
                return SelectionCopyResult.WriteFailed;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            return SelectionCopyResult.WriteFailed;
        }

        previous?.Forget(clipboard);
        return SelectionCopyResult.Copied;
    }
}
