using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>Plain text (<c>CF_UNICODETEXT</c>) on the Win32 clipboard of the process's window station.</summary>
/// <remarks>
/// <para>
/// The Win32 clipboard is synchronous, so both operations complete before they return. It is also a single
/// lock shared by every process in the session: <c>OpenClipboard</c> fails while another process has it open,
/// which clipboard managers and remote-desktop clients do briefly and often. Opening is therefore retried eight
/// times, with short sleeps on the UI thread that add up to <see cref="RetryBudgetMilliseconds"/> (more by the
/// system timer's granularity), before the operation reports that access was refused. A read checks its cancellation token between attempts.
/// </para>
/// <para>
/// The clipboard is opened for the platform's message window, which becomes the owner of what is written
/// (opening it without a window would make <c>SetClipboardData</c> fail). Text is written as UTF-16 with a
/// terminating null; Windows synthesises the ANSI and OEM text formats from it for other programs. A read
/// stops at the first null or at the end of the memory block, whichever comes first, so text another program
/// wrote without a terminator is still read safely.
/// </para>
/// </remarks>
internal sealed unsafe class Win32Clipboard : IClipboard
{
    /// <summary>The sum of the sleeps between retries while another process holds the clipboard.</summary>
    internal const int RetryBudgetMilliseconds = 150; // Ours: how long to retry a clipboard another process holds open.

    private static ReadOnlySpan<byte> RetryDelays => [0, 2, 4, 8, 16, 32, 40, 48];

    private readonly nint _owner;

    /// <summary>A clipboard opened on behalf of <paramref name="owner"/>, a window of the calling thread.</summary>
    internal Win32Clipboard(nint owner)
    {
        _owner = owner;
    }

    /// <summary>How many attempts the last operation needed to open the clipboard, for tests; 0 if it gave up or never tried.</summary>
    internal int LastAttempts { get; private set; }

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        LastAttempts = 0;
        if (User32.IsClipboardFormatAvailable(User32.CF_UNICODETEXT) == 0)
            return new ValueTask<string?>((string?)null);
        if (!Open(cancellationToken))
        {
            return cancellationToken.IsCancellationRequested
                ? ValueTask.FromCanceled<string?>(cancellationToken)
                : new ValueTask<string?>((string?)null);
        }

        try
        {
            nint memory = User32.GetClipboardData(User32.CF_UNICODETEXT);
            if (memory == 0)
                return new ValueTask<string?>((string?)null);
            char* text = (char*)Kernel32.GlobalLock(memory);
            if (text == null)
                return new ValueTask<string?>((string?)null);
            try
            {
                int capacity = (int)Math.Min(Kernel32.GlobalSize(memory) / sizeof(char), int.MaxValue);
                ReadOnlySpan<char> contents = new(text, capacity);
                int end = contents.IndexOf('\0');
                return new ValueTask<string?>(new string(end < 0 ? contents : contents[..end]));
            }
            finally
            {
                Kernel32.GlobalUnlock(memory);
            }
        }
        finally
        {
            User32.CloseClipboard();
        }
    }

    /// <inheritdoc />
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        LastAttempts = 0;
        nuint bytes = (nuint)(text.Length + 1) * sizeof(char);
        nint memory = Kernel32.GlobalAlloc(Kernel32.GMEM_MOVEABLE, bytes);
        if (memory == 0)
            return new ValueTask<bool>(false);
        char* destination = (char*)Kernel32.GlobalLock(memory);
        if (destination == null)
        {
            Kernel32.GlobalFree(memory);
            return new ValueTask<bool>(false);
        }

        text.AsSpan().CopyTo(new Span<char>(destination, text.Length));
        destination[text.Length] = '\0';
        Kernel32.GlobalUnlock(memory);

        if (!Open(default))
        {
            Kernel32.GlobalFree(memory);
            return new ValueTask<bool>(false);
        }

        bool written;
        try
        {
            // EmptyClipboard makes the owner window the clipboard's owner; SetClipboardData then takes the memory.
            written = User32.EmptyClipboard() != 0 && User32.SetClipboardData(User32.CF_UNICODETEXT, memory) != 0;
        }
        finally
        {
            User32.CloseClipboard();
        }

        if (!written)
            Kernel32.GlobalFree(memory);
        return new ValueTask<bool>(written);
    }

    /// <summary>Opens the clipboard, retrying while another process holds it.</summary>
    private bool Open(CancellationToken cancellationToken)
    {
        ReadOnlySpan<byte> delays = RetryDelays;
        for (int attempt = 0; attempt < delays.Length; attempt++)
        {
            if (attempt > 0)
            {
                if (cancellationToken.IsCancellationRequested)
                    return false;
                Kernel32.Sleep(delays[attempt]);
            }

            if (User32.OpenClipboard(_owner) != 0)
            {
                LastAttempts = attempt + 1;
                return true;
            }
        }

        return false;
    }
}
