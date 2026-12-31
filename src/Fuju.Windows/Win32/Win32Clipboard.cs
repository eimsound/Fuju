using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Windows.Imaging;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>Plain text (<c>CF_UNICODETEXT</c>) and other formats on the Win32 clipboard of the process's window station.</summary>
/// <remarks>
/// <para>
/// The Win32 clipboard is synchronous, so every operation completes before it returns. It is also a single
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
/// <para>
/// Content's other formats are written beside the text in the same opening of the clipboard. <c>text/html</c> is the
/// registered <c>HTML Format</c> (CF_HTML): UTF-8 with the header of byte offsets and the fragment markers, the
/// fragment wrapped in <c>&lt;html&gt;&lt;body&gt;</c> as Chromium and Firefox write it. Any other MIME type is a
/// format registered under the MIME type itself, holding the data as UTF-8 with a terminating null: Windows has no
/// convention for MIME types on the clipboard, and the MIME type is the name another program would look for.
/// </para>
/// <para>
/// Reading a format reads the same names: <c>text/html</c> is the fragment of <c>HTML Format</c>, the UTF-8 between the
/// header's <c>StartFragment</c> and <c>EndFragment</c> byte offsets from the start of the data (the header is ASCII
/// <c>Key:Value</c> lines before the HTML; <c>StartHTML</c> and <c>EndHTML</c> are -1 where no document surrounds the
/// fragment). Where the offsets do not fit the data, the <c>&lt;!--StartFragment--&gt;</c> and
/// <c>&lt;!--EndFragment--&gt;</c> comments, which the format repeats on purpose, mark the fragment; failing both, the
/// HTML after the header is returned. Another MIME type is read from the format registered under it, as UTF-8 up to
/// the first null. Whether a format is there is <c>IsClipboardFormatAvailable</c>, which does not open the clipboard.
/// </para>
/// <para>
/// Files are <c>CF_HDROP</c> with <c>Preferred DropEffect</c> beside it, a <c>DWORD</c> that says copy or move, as
/// Explorer writes Copy and Cut. Files a program offers as contents (<c>FileGroupDescriptorW</c>) need the clipboard's
/// data object, <c>OleGetClipboard</c>, since a clipboard handle cannot ask for one file of the list.
/// </para>
/// </remarks>
internal sealed unsafe class Win32Clipboard : IClipboard
{
    /// <summary>The sum of the sleeps between retries while another process holds the clipboard.</summary>
    internal const int RetryBudgetMilliseconds = 150; // Ours: how long to retry a clipboard another process holds open.

    /// <summary>The registered name of CF_HTML.</summary>
    internal const string HtmlFormatName = "HTML Format";

    /// <summary>The registered name of PNG images on the Windows clipboard.</summary>
    internal const string PngFormatName = "PNG";

    /// <summary>The shell's name for whether files were copied or cut, <c>CFSTR_PREFERREDDROPEFFECT</c>.</summary>
    internal const string DropEffectFormatName = "Preferred DropEffect";

    private const string HtmlStart = "<html>\r\n<body>\r\n<!--StartFragment-->";
    private const string HtmlEnd = "<!--EndFragment-->\r\n</body>\r\n</html>";

    private static ReadOnlySpan<byte> RetryDelays => [0, 2, 4, 8, 16, 32, 40, 48];

    private readonly nint _owner;

    /// <summary>A clipboard opened on behalf of <paramref name="owner"/>, a window of the calling thread.</summary>
    internal Win32Clipboard(nint owner)
    {
        _owner = owner;
    }

    /// <inheritdoc/>
    public bool SupportsCustomFormats => true;

    /// <inheritdoc/>
    public bool SupportsImages => true;

    /// <inheritdoc/>
    public bool SupportsFiles => true;

    /// <inheritdoc/>
    public bool SupportsCutFiles => true;

    /// <inheritdoc/>
    public bool? HasText => User32.IsClipboardFormatAvailable(User32.CF_UNICODETEXT) != 0;

    /// <inheritdoc/>
    public bool? HasImage
    {
        get
        {
            if (User32.IsClipboardFormatAvailable(User32.CF_DIBV5) != 0 ||
                User32.IsClipboardFormatAvailable(User32.CF_DIB) != 0 ||
                User32.IsClipboardFormatAvailable(User32.CF_BITMAP) != 0)
                return true;
            uint png = RegisterFormat(PngFormatName);
            return png != 0 && User32.IsClipboardFormatAvailable(png) != 0;
        }
    }

    /// <inheritdoc/>
    public bool? HasFiles
    {
        get
        {
            if (User32.IsClipboardFormatAvailable(Ole.CF_HDROP) != 0)
                return true;
            uint descriptor = RegisterFormat(OleVirtualFiles.DescriptorFormatName);
            return descriptor != 0 && User32.IsClipboardFormatAvailable(descriptor) != 0;
        }
    }

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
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
    public ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        uint png = RegisterFormat(PngFormatName);
        if (png != 0 && User32.IsClipboardFormatAvailable(png) != 0)
        {
            byte[]? data = ReadBytes(png, cancellationToken);
            if (data is not null)
                return new ValueTask<byte[]?>(data);
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        }

        foreach (uint format in (ReadOnlySpan<uint>)[User32.CF_DIBV5, User32.CF_DIB])
        {
            if (User32.IsClipboardFormatAvailable(format) == 0)
                continue;
            byte[]? data = ReadBytes(format, cancellationToken);
            if (data is null)
            {
                if (cancellationToken.IsCancellationRequested)
                    return ValueTask.FromCanceled<byte[]?>(cancellationToken);
                continue;
            }

            byte[]? converted = DibToPng(data);
            if (converted is not null)
                return new ValueTask<byte[]?>(converted);
        }

        return new ValueTask<byte[]?>((byte[]?)null);
    }

    /// <inheritdoc />
    public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (IsPlainText(mimeType))
            return GetTextAsync(cancellationToken);
        if (IsImageMime(mimeType))
            return ValueTask.FromResult<string?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        bool html = IsHtml(mimeType);
        uint format = RegisterFormat(html ? HtmlFormatName : mimeType);
        if (format == 0 || User32.IsClipboardFormatAvailable(format) == 0)
            return new ValueTask<string?>((string?)null);
        if (!Open(cancellationToken))
        {
            return cancellationToken.IsCancellationRequested
                ? ValueTask.FromCanceled<string?>(cancellationToken)
                : new ValueTask<string?>((string?)null);
        }

        try
        {
            nint memory = User32.GetClipboardData(format);
            if (memory == 0)
                return new ValueTask<string?>((string?)null);
            byte* bytes = (byte*)Kernel32.GlobalLock(memory);
            if (bytes == null)
                return new ValueTask<string?>((string?)null);
            try
            {
                ReadOnlySpan<byte> data = new(bytes, (int)Math.Min(Kernel32.GlobalSize(memory), int.MaxValue));
                int end = data.IndexOf((byte)0);
                if (end >= 0)
                    data = data[..end];
                return new ValueTask<string?>(html ? HtmlFragment(data) : Encoding.UTF8.GetString(data));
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
    public ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        if (IsImageMime(mimeType))
            return new ValueTask<bool>(IsPngMime(mimeType) && HasImage == true);
        uint format = IsPlainText(mimeType) ? User32.CF_UNICODETEXT : RegisterFormat(IsHtml(mimeType) ? HtmlFormatName : mimeType);
        return new ValueTask<bool>(format != 0 && User32.IsClipboardFormatAvailable(format) != 0);
    }

    /// <summary>
    /// The fragment of CF_HTML data (without its terminating null): the bytes between the <c>StartFragment</c> and
    /// <c>EndFragment</c> offsets as UTF-8; where those do not fit, between the fragment comments; failing both, the HTML
    /// after the header.
    /// </summary>
    internal static string HtmlFragment(ReadOnlySpan<byte> data)
    {
        // The header: ASCII lines of "Key:Value" up to the first that is not one, where the HTML starts.
        int startFragment = -1, endFragment = -1, startHtml = -1;
        int at = 0;
        while (at < data.Length)
        {
            int lineEnd = data[at..].IndexOfAny((byte)'\r', (byte)'\n');
            ReadOnlySpan<byte> line = lineEnd < 0 ? data[at..] : data.Slice(at, lineEnd);
            int colon = line.IndexOf((byte)':');
            if (colon <= 0 || line[0] == (byte)'<' || !IsHeaderKey(line[..colon]))
                break;
            ReadOnlySpan<byte> key = line[..colon];
            ReadOnlySpan<byte> value = line[(colon + 1)..].Trim((byte)' ');
            if (System.Buffers.Text.Utf8Parser.TryParse(value, out int number, out int consumed) && consumed == value.Length)
            {
                if (key.SequenceEqual("StartFragment"u8))
                    startFragment = number;
                else if (key.SequenceEqual("EndFragment"u8))
                    endFragment = number;
                else if (key.SequenceEqual("StartHTML"u8))
                    startHtml = number;
            }

            at += line.Length;
            while (at < data.Length && data[at] is (byte)'\r' or (byte)'\n')
                at++;
        }

        if (startFragment >= 0 && startFragment <= endFragment && endFragment <= data.Length)
            return Encoding.UTF8.GetString(data[startFragment..endFragment]);

        // The comments mark the fragment too, deliberately; then the document, or what follows the header.
        int html = startHtml >= at && startHtml <= data.Length ? startHtml : at;
        ReadOnlySpan<byte> rest = data[html..];
        int open = rest.IndexOf("<!--StartFragment-->"u8);
        int close = open < 0 ? -1 : rest.IndexOf("<!--EndFragment-->"u8);
        if (open >= 0 && close >= open + 20)
            return Encoding.UTF8.GetString(rest[(open + 20)..close]);
        return Encoding.UTF8.GetString(rest);
    }

    /// <summary>Whether bytes are a header key: ASCII letters only (<c>Version</c>, <c>StartHTML</c>, <c>SourceURL</c>).</summary>
    private static bool IsHeaderKey(ReadOnlySpan<byte> key)
    {
        foreach (byte b in key)
        {
            if (!char.IsAsciiLetter((char)b))
                return false;
        }

        return true;
    }

    private static bool IsHtml(string mimeType) =>
        mimeType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) && (mimeType.Length == 9 || mimeType[9] is ';' or ' ');

    /// <inheritdoc />
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        nint memory = TextMemory(text);
        if (memory == 0)
            return new ValueTask<bool>(false);
        uint format = User32.CF_UNICODETEXT;
        return new ValueTask<bool>(Write(new ReadOnlySpan<uint>(in format), new Span<nint>(ref memory)));
    }

    /// <inheritdoc />
    public ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)
    {
        if (!ClipboardImage.IsPng(png.Span))
            return new ValueTask<bool>(false);
        byte[] straight;
        int width, height;
        try
        {
            DecodedImage image = new PngDecoder().Decode(png.Span, default, CancellationToken.None);
            width = image.Width;
            height = image.Height;
            straight = ClipboardImage.Unpremultiply(image.Frames[0].Pixels);
        }
        catch (ImageDecodeException)
        {
            return new ValueTask<bool>(false);
        }

        byte[] dibV5 = BuildDibV5(width, height, straight);
        byte[] dib = BuildDib(width, height, straight);
        uint pngFormat = RegisterFormat(PngFormatName);
        int count = pngFormat != 0 ? 3 : 2;
        var formats = new uint[count];
        var memories = new nint[count];
        formats[0] = User32.CF_DIBV5;
        memories[0] = BytesMemory(dibV5);
        formats[1] = User32.CF_DIB;
        memories[1] = BytesMemory(dib);
        if (pngFormat != 0)
        {
            formats[2] = pngFormat;
            memories[2] = BytesMemory(png.Span);
        }

        foreach (nint memory in memories)
        {
            if (memory == 0)
            {
                Free(memories);
                return new ValueTask<bool>(false);
            }
        }

        return new ValueTask<bool>(Write(formats, memories));
    }

    /// <inheritdoc />
    public ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<StorageItem[]?>(cancellationToken);
        if (User32.IsClipboardFormatAvailable(Ole.CF_HDROP) == 0)
            return new ValueTask<StorageItem[]?>(HasFiles == true ? VirtualFiles() : null);
        if (!Open(cancellationToken))
        {
            return cancellationToken.IsCancellationRequested
                ? ValueTask.FromCanceled<StorageItem[]?>(cancellationToken)
                : new ValueTask<StorageItem[]?>((StorageItem[]?)null);
        }

        try
        {
            nint drop = User32.GetClipboardData(Ole.CF_HDROP);
            return new ValueTask<StorageItem[]?>(drop != 0 && OleThread.Files(drop) is { Length: > 0 } files ? files : null);
        }
        finally
        {
            User32.CloseClipboard();
        }
    }

    /// <summary>The files a program offers as contents, written to a temporary folder.</summary>
    private static StorageItem[]? VirtualFiles()
    {
        void* dataObject = null;
        if (!OleThread.TryEnsureInitialized() || Ole.OleGetClipboard(&dataObject) < 0 || dataObject == null)
            return null;
        try
        {
            return OleVirtualFiles.Read(dataObject);
        }
        finally
        {
            Com.Release(dataObject);
        }
    }

    /// <inheritdoc />
    public ValueTask<bool> HasCutFilesAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        uint format = RegisterFormat(DropEffectFormatName);
        if (HasFiles != true || format == 0 || User32.IsClipboardFormatAvailable(format) == 0)
            return new ValueTask<bool>(false);
        byte[]? effect = ReadBytes(format, cancellationToken);
        if (effect is null && cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        // Explorer writes copy and link together for Copy, so a move is the move bit without the copy bit.
        return new ValueTask<bool>(effect is { Length: >= sizeof(uint) }
            && (BinaryPrimitives.ReadUInt32LittleEndian(effect) & (Ole.DROPEFFECT_COPY | Ole.DROPEFFECT_MOVE)) == Ole.DROPEFFECT_MOVE);
    }

    /// <inheritdoc />
    public ValueTask<bool> SetFilesAsync(IReadOnlyList<StorageItem> files, bool cut = false)
    {
        ArgumentNullException.ThrowIfNull(files);
        var paths = new string[files.Count];
        for (int i = 0; i < paths.Length; i++)
        {
            if (files[i].LocalPath is not { Length: > 0 } path)
                return new ValueTask<bool>(false);
            paths[i] = path;
        }

        uint effectFormat = RegisterFormat(DropEffectFormatName);
        if (paths.Length == 0 || effectFormat == 0)
            return new ValueTask<bool>(false);
        Span<byte> effect = stackalloc byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(effect, cut ? Ole.DROPEFFECT_MOVE : Ole.DROPEFFECT_COPY);
        Span<nint> memories = [OleThread.GlobalFiles(paths), BytesMemory(effect)];
        if (memories[0] == 0 || memories[1] == 0)
        {
            Free(memories);
            return new ValueTask<bool>(false);
        }

        return new ValueTask<bool>(Write([Ole.CF_HDROP, effectFormat], memories));
    }

    /// <summary>Reads a format's bytes as they are, without trimming at a null; null when absent or the clipboard was refused.</summary>
    private byte[]? ReadBytes(uint format, CancellationToken cancellationToken)
    {
        if (!Open(cancellationToken))
            return null;
        try
        {
            nint memory = User32.GetClipboardData(format);
            if (memory == 0)
                return null;
            byte* bytes = (byte*)Kernel32.GlobalLock(memory);
            if (bytes == null)
                return null;
            try
            {
                int size = (int)Math.Min(Kernel32.GlobalSize(memory), int.MaxValue);
                return new ReadOnlySpan<byte>(bytes, size).ToArray();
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

    /// <summary>A BITMAPV5HEADER and bottom-up BGRA pixels with straight alpha (CF_DIBV5).</summary>
    internal static byte[] BuildDibV5(int width, int height, ReadOnlySpan<byte> straightRgba)
    {
        const int Header = 124;
        var bytes = new byte[Header + width * height * 4];
        Span<byte> h = bytes.AsSpan(0, Header);
        BinaryPrimitives.WriteUInt32LittleEndian(h, Header);
        BinaryPrimitives.WriteInt32LittleEndian(h[4..], width);
        BinaryPrimitives.WriteInt32LittleEndian(h[8..], height);
        BinaryPrimitives.WriteUInt16LittleEndian(h[12..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(h[14..], 32);
        BinaryPrimitives.WriteUInt32LittleEndian(h[16..], 3); // BI_BITFIELDS
        BinaryPrimitives.WriteUInt32LittleEndian(h[20..], (uint)(width * height * 4));
        BinaryPrimitives.WriteUInt32LittleEndian(h[40..], 0x00FF0000); // red
        BinaryPrimitives.WriteUInt32LittleEndian(h[44..], 0x0000FF00); // green
        BinaryPrimitives.WriteUInt32LittleEndian(h[48..], 0x000000FF); // blue
        BinaryPrimitives.WriteUInt32LittleEndian(h[52..], 0xFF000000); // alpha
        BinaryPrimitives.WriteUInt32LittleEndian(h[56..], 0x73524742); // LCS_sRGB
        WriteBgra(bytes.AsSpan(Header), width, height, straightRgba, keepAlpha: true);
        return bytes;
    }

    /// <summary>A BITMAPINFOHEADER and bottom-up BGRA pixels (CF_DIB), opaque.</summary>
    internal static byte[] BuildDib(int width, int height, ReadOnlySpan<byte> straightRgba)
    {
        const int Header = 40;
        var bytes = new byte[Header + width * height * 4];
        Span<byte> h = bytes.AsSpan(0, Header);
        BinaryPrimitives.WriteUInt32LittleEndian(h, Header);
        BinaryPrimitives.WriteInt32LittleEndian(h[4..], width);
        BinaryPrimitives.WriteInt32LittleEndian(h[8..], height);
        BinaryPrimitives.WriteUInt16LittleEndian(h[12..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(h[14..], 32);
        BinaryPrimitives.WriteUInt32LittleEndian(h[16..], 0); // BI_RGB
        BinaryPrimitives.WriteUInt32LittleEndian(h[20..], (uint)(width * height * 4));
        WriteBgra(bytes.AsSpan(Header), width, height, straightRgba, keepAlpha: false);
        return bytes;
    }

    private static void WriteBgra(Span<byte> destination, int width, int height, ReadOnlySpan<byte> straightRgba, bool keepAlpha)
    {
        int stride = width * 4;
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> source = straightRgba.Slice((height - 1 - y) * stride, stride);
            Span<byte> target = destination.Slice(y * stride, stride);
            for (int x = 0; x < width; x++)
            {
                int s = x * 4, d = x * 4;
                target[d] = source[s + 2];
                target[d + 1] = source[s + 1];
                target[d + 2] = source[s];
                target[d + 3] = keepAlpha ? source[s + 3] : (byte)255;
            }
        }
    }

    /// <summary>Converts a CF_DIB or CF_DIBV5 block (24 or 32 bits, BI_RGB or BI_BITFIELDS) to a PNG; null if it is not one.</summary>
    internal static byte[]? DibToPng(ReadOnlySpan<byte> data)
    {
        if (data.Length < 40)
            return null;
        uint headerSize = BinaryPrimitives.ReadUInt32LittleEndian(data);
        if (headerSize < 40 || headerSize > (uint)data.Length)
            return null;
        int width = BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
        int height = BinaryPrimitives.ReadInt32LittleEndian(data[8..]);
        ushort bitCount = BinaryPrimitives.ReadUInt16LittleEndian(data[14..]);
        uint compression = BinaryPrimitives.ReadUInt32LittleEndian(data[16..]);
        if (width <= 0 || height == 0 || width > 1 << 16 || Math.Abs((long)height) > 1 << 16 || (long)width * Math.Abs((long)height) > 1L << 28)
            return null;
        bool topDown = height < 0;
        int rows = Math.Abs(height);
        uint redMask = 0, greenMask = 0, blueMask = 0, alphaMask = 0;
        int paletteOffset = (int)headerSize;
        int pixelOffset;
        if (compression == 0)
        {
            if (bitCount is not (8 or 24 or 32))
                return null;
            if (bitCount == 8)
            {
                uint colors = data.Length >= 36 ? BinaryPrimitives.ReadUInt32LittleEndian(data[32..]) : 0;
                int count = colors == 0 ? 256 : (int)Math.Min(colors, 256);
                pixelOffset = paletteOffset + count * 4;
            }
            else
            {
                pixelOffset = paletteOffset;
            }
        }
        else if (compression == 3)
        {
            if (bitCount is not (16 or 32) || data.Length < 52)
                return null;
            redMask = BinaryPrimitives.ReadUInt32LittleEndian(data[40..]);
            greenMask = BinaryPrimitives.ReadUInt32LittleEndian(data[44..]);
            blueMask = BinaryPrimitives.ReadUInt32LittleEndian(data[48..]);
            if (headerSize >= 56 && data.Length >= 56)
                alphaMask = BinaryPrimitives.ReadUInt32LittleEndian(data[52..]);
            pixelOffset = headerSize >= 52 ? (int)headerSize : (int)headerSize + 12;
        }
        else
        {
            return null;
        }

        int stride = bitCount switch
        {
            8 => (width + 3) & ~3,
            16 => (width * 2 + 3) & ~3,
            24 => (width * 3 + 3) & ~3,
            _ => width * 4,
        };
        if (pixelOffset < 0 || (long)pixelOffset + (long)stride * rows > data.Length)
            return null;
        var rgba = new byte[width * rows * 4];
        for (int y = 0; y < rows; y++)
        {
            int sourceRow = topDown ? y : rows - 1 - y;
            ReadOnlySpan<byte> row = data.Slice(pixelOffset + sourceRow * stride, stride);
            int d = y * width * 4;
            for (int x = 0; x < width; x++)
            {
                byte r, g, b, a = 255;
                if (bitCount == 8)
                {
                    int p = paletteOffset + row[x] * 4;
                    if (p + 2 >= data.Length)
                        return null;
                    b = data[p];
                    g = data[p + 1];
                    r = data[p + 2];
                }
                else if (bitCount == 24)
                {
                    int s = x * 3;
                    b = row[s];
                    g = row[s + 1];
                    r = row[s + 2];
                }
                else if (bitCount == 32)
                {
                    uint pixel = BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(x * 4));
                    if (compression == 0)
                    {
                        b = (byte)pixel;
                        g = (byte)(pixel >> 8);
                        r = (byte)(pixel >> 16);
                    }
                    else
                    {
                        r = Channel(pixel, redMask);
                        g = Channel(pixel, greenMask);
                        b = Channel(pixel, blueMask);
                        a = alphaMask != 0 ? Channel(pixel, alphaMask) : (byte)255;
                    }
                }
                else
                {
                    uint pixel = BinaryPrimitives.ReadUInt16LittleEndian(row.Slice(x * 2));
                    r = Channel(pixel, redMask);
                    g = Channel(pixel, greenMask);
                    b = Channel(pixel, blueMask);
                    a = alphaMask != 0 ? Channel(pixel, alphaMask) : (byte)255;
                }

                rgba[d++] = r;
                rgba[d++] = g;
                rgba[d++] = b;
                rgba[d++] = a;
            }
        }

        return ClipboardImage.EncodePng(width, rows, rgba);
    }

    private static byte Channel(uint pixel, uint mask)
    {
        if (mask == 0)
            return 0;
        int shift = BitOperations.TrailingZeroCount(mask);
        int bits = BitOperations.PopCount(mask);
        if (bits >= 32)
            return (byte)(pixel >> shift);
        ulong value = (pixel & mask) >> shift;
        ulong max = (1UL << bits) - 1;
        return (byte)((value * 255 + max / 2) / max);
    }

    private static bool IsImageMime(string mimeType) =>
        mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

    private static bool IsPngMime(string mimeType) =>
        string.Equals(mimeType, "image/png", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(mimeType, "image/x-png", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.FormatCount == 0)
            return SetTextAsync(content.Text);

        var formats = new uint[content.FormatCount + 1];
        var memories = new nint[formats.Length];
        int count = 0;
        formats[count] = User32.CF_UNICODETEXT;
        memories[count++] = TextMemory(content.Text);
        for (int i = 0; i < content.FormatCount; i++)
        {
            string mimeType = content.GetMimeType(i);
            if (IsPlainText(mimeType))
                continue; // The content's text is the plain text.
            bool html = string.Equals(mimeType, "text/html", StringComparison.OrdinalIgnoreCase);
            uint format = RegisterFormat(html ? HtmlFormatName : mimeType);
            if (format == 0)
            {
                Free(memories.AsSpan(0, count));
                return new ValueTask<bool>(false);
            }
            formats[count] = format;
            memories[count++] = BytesMemory(html ? HtmlClipboardFormat(content.GetData(i)) : Utf8WithNull(content.GetData(i)));
        }

        foreach (nint memory in memories.AsSpan(0, count))
        {
            if (memory == 0)
            {
                Free(memories.AsSpan(0, count));
                return new ValueTask<bool>(false);
            }
        }

        return new ValueTask<bool>(Write(formats.AsSpan(0, count), memories.AsSpan(0, count)));
    }

    /// <summary>
    /// CF_HTML for an HTML fragment: the header with the byte offsets of the document and of the fragment, then the
    /// fragment wrapped in a document between the fragment comments, as UTF-8 with a terminating null that no offset counts.
    /// </summary>
    internal static byte[] HtmlClipboardFormat(string fragment)
    {
        const int HeaderLength = 105; // The header below, its four offsets ten digits each.
        int startFragment = HeaderLength + HtmlStart.Length;
        int endFragment = startFragment + Encoding.UTF8.GetByteCount(fragment);
        int endHtml = endFragment + HtmlEnd.Length;
        string header = string.Create(CultureInfo.InvariantCulture,
            $"Version:0.9\r\nStartHTML:{HeaderLength:D10}\r\nEndHTML:{endHtml:D10}\r\nStartFragment:{startFragment:D10}\r\nEndFragment:{endFragment:D10}\r\n");
        Debug.Assert(header.Length == HeaderLength);
        byte[] bytes = new byte[endHtml + 1];
        int at = Encoding.ASCII.GetBytes(header, bytes);
        at += Encoding.ASCII.GetBytes(HtmlStart, bytes.AsSpan(at));
        at += Encoding.UTF8.GetBytes(fragment, bytes.AsSpan(at));
        Encoding.ASCII.GetBytes(HtmlEnd, bytes.AsSpan(at));
        return bytes;
    }

    private static byte[] Utf8WithNull(string text)
    {
        byte[] bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
        Encoding.UTF8.GetBytes(text, bytes);
        return bytes;
    }

    /// <summary>The number of the format registered under a name, registering it the first time; 0 if registration failed.</summary>
    private static uint RegisterFormat(string name)
    {
        fixed (char* chars = name)
            return Ole.RegisterClipboardFormatW(chars);
    }

    /// <summary>Whether a MIME type is <c>text/plain</c>, with or without parameters.</summary>
    private static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase)
        && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

    /// <summary>Movable global memory holding UTF-16 text with a terminating null; 0 if it could not be allocated.</summary>
    private static nint TextMemory(string text)
    {
        nuint bytes = (nuint)(text.Length + 1) * sizeof(char);
        nint memory = Kernel32.GlobalAlloc(Kernel32.GMEM_MOVEABLE, bytes);
        if (memory == 0)
            return 0;
        char* destination = (char*)Kernel32.GlobalLock(memory);
        if (destination == null)
        {
            Kernel32.GlobalFree(memory);
            return 0;
        }

        text.AsSpan().CopyTo(new Span<char>(destination, text.Length));
        destination[text.Length] = '\0';
        Kernel32.GlobalUnlock(memory);
        return memory;
    }

    /// <summary>Movable global memory holding bytes; 0 if it could not be allocated.</summary>
    private static nint BytesMemory(ReadOnlySpan<byte> data)
    {
        nint memory = Kernel32.GlobalAlloc(Kernel32.GMEM_MOVEABLE, (nuint)data.Length);
        if (memory == 0)
            return 0;
        byte* destination = (byte*)Kernel32.GlobalLock(memory);
        if (destination == null)
        {
            Kernel32.GlobalFree(memory);
            return 0;
        }

        data.CopyTo(new Span<byte>(destination, data.Length));
        Kernel32.GlobalUnlock(memory);
        return memory;
    }

    /// <summary>
    /// Empties the clipboard and puts each memory block on it under its format. The clipboard takes the blocks it
    /// accepted; the others are freed.
    /// </summary>
    private bool Write(ReadOnlySpan<uint> formats, Span<nint> memories)
    {
        if (!Open(default))
        {
            Free(memories);
            return false;
        }

        bool written;
        try
        {
            // EmptyClipboard makes the owner window the clipboard's owner; SetClipboardData then takes the memory.
            written = User32.EmptyClipboard() != 0;
            for (int i = 0; i < formats.Length && written; i++)
            {
                written = User32.SetClipboardData(formats[i], memories[i]) != 0;
                if (written)
                    memories[i] = 0;
            }
        }
        finally
        {
            User32.CloseClipboard();
        }

        Free(memories);
        return written;
    }

    private static void Free(Span<nint> memories)
    {
        foreach (nint memory in memories)
        {
            if (memory != 0)
                Kernel32.GlobalFree(memory);
        }
    }

    /// <summary>
    /// Opens the clipboard, retrying while another process holds it; false if it is still held after the retries or
    /// the token was cancelled.
    /// </summary>
    internal bool Open(CancellationToken cancellationToken)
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
                return true;
        }

        return false;
    }
}
