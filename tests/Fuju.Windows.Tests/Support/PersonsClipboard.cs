using System.Runtime.InteropServices;
using Fuju.Windows.Interop;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Support;

/// <summary>
/// The clipboard as the person at the machine left it: read before the tests that write to the system's clipboard, and
/// put back after them. A test class that writes to it calls <see cref="Save"/> in its <c>[ClassInitialize]</c> and
/// <see cref="Restore"/> in its <c>[ClassCleanup]</c>.
/// </summary>
/// <remarks>
/// Every format held in global memory is put back byte for byte, in its order, and an enhanced metafile as a copy.
/// What the system converts from these (<c>CF_BITMAP</c> and <c>CF_PALETTE</c> from <c>CF_DIB</c>, <c>CF_METAFILEPICT</c>
/// from <c>CF_ENHMETAFILE</c>) it converts again. These are not kept:
/// <list type="bullet">
/// <item>The owner. The data belongs to no window afterwards, and what a program had only promised was rendered when it
/// was saved; a format its program failed to render is gone.</item>
/// <item>OLE's reference to a live data object (<c>DataObject</c>), and with it formats offered only as a stream or a
/// storage. The formats in global memory stay.</item>
/// <item>Formats whose handles mean something only to their owner: the owner-drawn, display, private and GDI object
/// ranges.</item>
/// </list>
/// </remarks>
internal sealed unsafe partial class PersonsClipboard
{
    private const uint CfMetafilePict = 3;
    private const uint CfPalette = 9;
    private const uint CfEnhMetafile = 14;
    private const uint CfOwnerDisplay = 0x0080; // Up to CF_DSPENHMETAFILE, 0x008E, the handles are the owner's.
    private const uint CfDspEnhMetafile = 0x008E;
    private const uint CfPrivateFirst = 0x0200; // Followed by the GDI object range, to 0x03FF.
    private const uint CfGdiObjectLast = 0x03FF;

    private readonly List<(uint Format, byte[]? Data, nint Metafile)> _formats = [];

    private PersonsClipboard()
    {
    }

    [LibraryImport("user32")]
    private static partial uint EnumClipboardFormats(uint previous);

    [LibraryImport("gdi32")]
    private static partial nint CopyEnhMetaFileW(nint metafile, char* file);

    [LibraryImport("gdi32")]
    private static partial int DeleteEnhMetaFile(nint metafile);

    /// <summary>Reads the clipboard; fails if it cannot be opened, so that no test overwrites what was not saved.</summary>
    public static PersonsClipboard Save()
    {
        PersonsClipboard saved = new();
        Assert.IsTrue(new Win32Clipboard(0).Open(CancellationToken.None), "OpenClipboard, to save what is on it");
        try
        {
            for (uint format = EnumClipboardFormats(0); format != 0; format = EnumClipboardFormats(format))
                saved.Read(format);
        }
        finally
        {
            User32.CloseClipboard();
        }

        return saved;
    }

    /// <summary>Replaces what the tests left on the clipboard with what was read; once.</summary>
    public void Restore()
    {
        // The clipboard takes data only from a window, which need not outlive it.
        nint window;
        fixed (char* name = "STATIC")
            window = User32.CreateWindowExW(0, name, null, 0, 0, 0, 0, 0, User32.HWND_MESSAGE, 0, 0, null);
        Assert.AreNotEqual(0, window, "a window to own the clipboard");
        List<uint> lost = [];
        try
        {
            Assert.IsTrue(new Win32Clipboard(window).Open(CancellationToken.None), "OpenClipboard, to put back what was on it");
            try
            {
                Assert.AreNotEqual(0, User32.EmptyClipboard());
                foreach ((uint format, byte[]? data, nint metafile) in _formats)
                {
                    if (!Write(format, data, metafile))
                        lost.Add(format);
                }
            }
            finally
            {
                User32.CloseClipboard();
            }
        }
        finally
        {
            User32.DestroyWindow(window);
        }

        Assert.IsEmpty(lost, "formats not put back on the clipboard: " + string.Join(", ", lost));
    }

    private void Read(uint format)
    {
        if (format is User32.CF_BITMAP or CfMetafilePict or CfPalette or (>= CfOwnerDisplay and <= CfDspEnhMetafile)
                or (>= CfPrivateFirst and <= CfGdiObjectLast)
            || NameOf(format) == "DataObject")
            return;
        nint handle = User32.GetClipboardData(format);
        if (handle == 0)
            return;
        if (format == CfEnhMetafile)
        {
            nint copy = CopyEnhMetaFileW(handle, null);
            if (copy != 0)
                _formats.Add((format, null, copy));
            return;
        }

        void* bytes = Kernel32.GlobalLock(handle);
        if (bytes == null)
            return;
        try
        {
            _formats.Add((format, new ReadOnlySpan<byte>(bytes, checked((int)Kernel32.GlobalSize(handle))).ToArray(), 0));
        }
        finally
        {
            Kernel32.GlobalUnlock(handle);
        }
    }

    /// <summary>Gives a format to the clipboard, which then owns its handle; false if the clipboard refuses it.</summary>
    private static bool Write(uint format, byte[]? data, nint metafile)
    {
        if (data is null)
        {
            if (User32.SetClipboardData(format, metafile) != 0)
                return true;
            _ = DeleteEnhMetaFile(metafile);
            return false;
        }

        nint memory = Kernel32.GlobalAlloc(Kernel32.GMEM_MOVEABLE, (nuint)data.Length);
        void* bytes = memory == 0 ? null : Kernel32.GlobalLock(memory);
        if (bytes != null)
        {
            data.CopyTo(new Span<byte>(bytes, data.Length));
            Kernel32.GlobalUnlock(memory);
            if (User32.SetClipboardData(format, memory) != 0)
                return true;
        }

        if (memory != 0)
            Kernel32.GlobalFree(memory);
        return false;
    }

    /// <summary>A registered format's name; empty for the system's own formats.</summary>
    private static string NameOf(uint format)
    {
        char* name = stackalloc char[256];
        return new string(name, 0, Ole.GetClipboardFormatNameW(format, name, 256));
    }
}
