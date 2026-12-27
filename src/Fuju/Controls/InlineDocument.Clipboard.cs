using System.Runtime.CompilerServices;
using Fuju.Platform;

namespace Fuju;

public sealed partial class InlineDocument
{
    // Only the source document owns the fragment. A clipboard can outlive every editor and
    // document, so it has only a weak link with which to invalidate the previous copy.
    private const string CopyFormat = "application/x-fuju-inline-fragment";
    private static readonly ConditionalWeakTable<IClipboard, WeakReference<LocalCopy>> s_copies = new();
    private LocalCopy? _copy;

    private sealed class LocalCopy(InlineFragment fragment) : ClipboardContent.ILocalCopy
    {
        public string Marker { get; } = Guid.NewGuid().ToString("N");
        public InlineFragment? Fragment { get; set; } = fragment;
        public bool Written { get; set; }

        public void Forget(IClipboard clipboard)
        {
            if (CurrentCopy(clipboard) != this)
                return;
            Fragment = null;
            s_copies.Remove(clipboard);
        }
    }

    private void ClearClipboard() => _copy = null;

    private static LocalCopy? CurrentCopy(IClipboard clipboard) =>
        s_copies.TryGetValue(clipboard, out var source) && source.TryGetTarget(out var copy) ? copy : null;

    internal async ValueTask CopyAsync(IClipboard clipboard, int start, int end)
    {
        int first = FirstOccurrence(start);
        if (first == Occurrences.Count || Occurrences[first].Index >= end)
        {
            await clipboard.SetTextAsync(GetText(start, end));
            return;
        }

        InlineFragment fragment = GetFragment(start, end);
        string text = fragment.ToPlainText();
        if (!clipboard.SupportsCustomFormats)
        {
            await clipboard.SetTextAsync(text);
            return;
        }

        var copy = new LocalCopy(fragment);
        _copy = copy;
        ClipboardContent.CaptureLocalCopy ??= CurrentCopy;
        s_copies.AddOrUpdate(clipboard, new WeakReference<LocalCopy>(copy));
        var content = new ClipboardContent(text);
        content.Set(CopyFormat, copy.Marker);
        try
        {
            copy.Written = await clipboard.SetContentAsync(content);
        }
        finally
        {
            if (!copy.Written)
                copy.Fragment = null;
        }
    }

    internal async ValueTask<(string? Text, InlineFragment? Fragment)> ReadPasteAsync(IClipboard clipboard)
    {
        // Snapshot the association before the first read. A different copy made while
        // waiting might have the same text and refer to a different person.
        LocalCopy? copy = _copy;
        string? text = await clipboard.GetTextAsync();
        if (text is not { Length: > 0 } || !clipboard.SupportsCustomFormats || copy != _copy
            || copy is not { Written: true, Fragment: not null }
            || CurrentCopy(clipboard) != copy)
            return (text, null);
        string? marker = await clipboard.GetFormatAsync(CopyFormat);
        if (_copy == copy && marker == copy.Marker && copy.Fragment is { } fragment && fragment.ToPlainText() == text)
            return (text, fragment);
        return (text, null);
    }
}
