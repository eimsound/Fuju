using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>OLE on the UI thread: initialised on first use by drag and drop or a file dialog, never before.</summary>
internal static unsafe class OleThread
{
    [ThreadStatic]
    private static bool t_initialized;

    /// <summary>Initialises OLE on the calling thread if it has not been; throws if the thread is a multithreaded apartment.</summary>
    /// <remarks>
    /// OLE drag and drop and the shell's dialogs need a single-threaded apartment. The .NET runtime makes every thread a
    /// multithreaded apartment unless told otherwise, so the entry point that the <c>[Main]</c> generator emits for
    /// Windows carries <c>[STAThread]</c>, and a thread started by hand must be set to <see cref="ApartmentState.STA"/>
    /// before it starts. OLE stays initialised until the thread ends.
    /// </remarks>
    public static void EnsureInitialized()
    {
        if (t_initialized)
            return;
        int hr = Ole.OleInitialize(null);
        if (hr == Ole.RPC_E_CHANGED_MODE)
        {
            throw new InvalidOperationException(
                "Drag and drop and the file dialogs need the UI thread to be a single-threaded COM apartment, but it is a multithreaded one. " +
                "Mark Main with [STAThread] (the [Main] generator does), or start the UI thread with ApartmentState.STA.");
        }

        Com.Check(hr, "OleInitialize");
        t_initialized = true;
    }

    /// <summary>
    /// Initialises OLE on the calling thread if it has not been, and returns whether it is: false on a thread that is a
    /// multithreaded apartment, for what can do without (a touchpad's gestures).
    /// </summary>
    public static bool TryEnsureInitialized()
    {
        if (t_initialized)
            return true;
        if (Ole.OleInitialize(null) < 0)
            return false;
        t_initialized = true;
        return true;
    }

    /// <summary>A clipboard format's number: a predefined one, or the format registered for a name (registered on first use).</summary>
    public static ushort FormatOf(DataFormat format) => format.Kind switch
    {
        DataFormatKind.Text => (ushort)User32.CF_UNICODETEXT,
        DataFormatKind.Files => Ole.CF_HDROP,
        DataFormatKind.Url => Register(Ole.UrlFormatName),
        _ => Register(format.Name!),
    };

    /// <summary>
    /// The number of a registered clipboard format, registering it the first time. Not cached: the system answers
    /// from its atom table, and a dictionary over a value type would be code of its own in every application.
    /// </summary>
    public static ushort Register(string name)
    {
        uint registered;
        fixed (char* chars = name)
            registered = Ole.RegisterClipboardFormatW(chars);
        if (registered == 0)
            throw new InvalidOperationException("RegisterClipboardFormatW failed for '" + name + "' with error " + Marshal.GetLastPInvokeError().ToString() + ".");
        return (ushort)registered;
    }

    /// <summary>The name of a registered clipboard format, or null for a predefined one.</summary>
    public static string? NameOf(ushort format)
    {
        if (format < 0xC000)
            return null;
        char* buffer = stackalloc char[256];
        int length = Ole.GetClipboardFormatNameW(format, buffer, 256);
        return length > 0 ? new string(buffer, 0, length) : null;
    }

    /// <summary>The OLE effects of a set of drag effects; they have the same bits.</summary>
    public static uint ToOle(DragEffects effects) => (uint)effects & (Ole.DROPEFFECT_COPY | Ole.DROPEFFECT_MOVE | Ole.DROPEFFECT_LINK);

    public static DragEffects FromOle(uint effects) => (DragEffects)(effects & (Ole.DROPEFFECT_COPY | Ole.DROPEFFECT_MOVE | Ole.DROPEFFECT_LINK));

    /// <summary>The modifier keys of an OLE key state.</summary>
    public static KeyModifiers ModifiersOf(uint keyState)
    {
        KeyModifiers modifiers = Win32Keys.Modifiers() & ~(KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt);
        if ((keyState & (uint)User32.MK_SHIFT) != 0)
            modifiers |= KeyModifiers.Shift;
        if ((keyState & (uint)User32.MK_CONTROL) != 0)
            modifiers |= KeyModifiers.Control;
        if ((keyState & Ole.MK_ALT) != 0)
            modifiers |= KeyModifiers.Alt;
        return modifiers;
    }

    /// <summary>
    /// The shell's rule for modifier keys during a drag: <c>Ctrl</c>+<c>Shift</c> or <c>Alt</c> links, <c>Ctrl</c>
    /// copies, <c>Shift</c> moves; without them, whatever the source allows. A key asking for an effect the source does
    /// not allow leaves none, as in Explorer.
    /// </summary>
    public static DragEffects Narrow(DragEffects allowed, uint keyState)
    {
        bool control = (keyState & (uint)User32.MK_CONTROL) != 0;
        bool shift = (keyState & (uint)User32.MK_SHIFT) != 0;
        bool alt = (keyState & Ole.MK_ALT) != 0;
        DragEffects wanted = (control && shift) || alt ? DragEffects.Link : control ? DragEffects.Copy : shift ? DragEffects.Move : allowed;
        return allowed & wanted;
    }

    // ---- HGLOBAL ----

    /// <summary>A movable global memory block holding a copy of some bytes, plus <paramref name="extra"/> zero bytes; 0 on failure.</summary>
    public static nint Global(ReadOnlySpan<byte> bytes, int extra = 0)
    {
        nint memory = Kernel32.GlobalAlloc(Kernel32.GMEM_MOVEABLE | Ole.GMEM_ZEROINIT, (nuint)(bytes.Length + extra));
        if (memory == 0)
            return 0;
        byte* p = (byte*)Kernel32.GlobalLock(memory);
        if (p == null)
        {
            Kernel32.GlobalFree(memory);
            return 0;
        }

        bytes.CopyTo(new Span<byte>(p, bytes.Length));
        Kernel32.GlobalUnlock(memory);
        return memory;
    }

    /// <summary>UTF-16 text with a terminating null.</summary>
    public static nint GlobalText(string text) => Global(MemoryMarshal.AsBytes(text.AsSpan()), sizeof(char));

    /// <summary>A <c>CF_HDROP</c> block: a <c>DROPFILES</c> header and the paths in UTF-16, each ending in a null, then one more.</summary>
    public static nint GlobalFiles(string[] paths)
    {
        int chars = 1;
        foreach (string path in paths)
            chars += path.Length + 1;
        nuint bytes = (nuint)(sizeof(DROPFILES) + chars * sizeof(char));
        nint memory = Kernel32.GlobalAlloc(Kernel32.GMEM_MOVEABLE | Ole.GMEM_ZEROINIT, bytes);
        if (memory == 0)
            return 0;
        byte* p = (byte*)Kernel32.GlobalLock(memory);
        if (p == null)
        {
            Kernel32.GlobalFree(memory);
            return 0;
        }

        var header = (DROPFILES*)p;
        header->Files = (uint)sizeof(DROPFILES);
        header->Wide = 1;
        char* text = (char*)(p + sizeof(DROPFILES));
        foreach (string path in paths)
        {
            path.AsSpan().CopyTo(new Span<char>(text, path.Length));
            text += path.Length + 1; // The null is already there.
        }

        Kernel32.GlobalUnlock(memory);
        return memory;
    }

    /// <summary>A copy of a global memory block, or 0.</summary>
    public static nint Duplicate(nint memory)
    {
        nuint size = Kernel32.GlobalSize(memory);
        byte* source = (byte*)Kernel32.GlobalLock(memory);
        if (source == null)
            return 0;
        try
        {
            return Global(new ReadOnlySpan<byte>(source, (int)Math.Min(size, int.MaxValue)));
        }
        finally
        {
            Kernel32.GlobalUnlock(memory);
        }
    }

    /// <summary>The contents of a global memory block. The size the system reports may exceed what its writer put in.</summary>
    public static byte[]? Bytes(nint memory)
    {
        nuint size = Kernel32.GlobalSize(memory);
        byte* p = (byte*)Kernel32.GlobalLock(memory);
        if (p == null)
            return null;
        try
        {
            return new ReadOnlySpan<byte>(p, (int)Math.Min(size, int.MaxValue)).ToArray();
        }
        finally
        {
            Kernel32.GlobalUnlock(memory);
        }
    }

    /// <summary>UTF-16 text up to its first null or the end of the block.</summary>
    public static string? Text(nint memory)
    {
        nuint size = Kernel32.GlobalSize(memory);
        char* p = (char*)Kernel32.GlobalLock(memory);
        if (p == null)
            return null;
        try
        {
            ReadOnlySpan<char> chars = new(p, (int)Math.Min(size / sizeof(char), int.MaxValue));
            int end = chars.IndexOf('\0');
            return new string(end < 0 ? chars : chars[..end]);
        }
        finally
        {
            Kernel32.GlobalUnlock(memory);
        }
    }

    /// <summary>The paths of a <c>CF_HDROP</c> block.</summary>
    public static StorageItem[] Files(nint drop)
    {
        uint count = Ole.DragQueryFileW(drop, 0xFFFFFFFF, null, 0);
        var items = new List<StorageItem>((int)count);
        for (uint i = 0; i < count; i++)
        {
            uint length = Ole.DragQueryFileW(drop, i, null, 0);
            if (length == 0)
                continue;
            char[] buffer = new char[length + 1];
            fixed (char* chars = buffer)
            {
                uint copied = Ole.DragQueryFileW(drop, i, chars, length + 1);
                if (copied > 0)
                    items.Add(StorageItem.FromPath(new string(chars, 0, (int)copied)));
            }
        }

        return [.. items];
    }

    /// <summary>A 32-bit top-down DIB section with the image's pixels as premultiplied BGRA, for <c>SHDRAGIMAGE</c>; 0 on failure.</summary>
    public static nint Bitmap(in DragImage image)
    {
        int width = image.Size.Width, height = image.Size.Height;
        var header = new BITMAPINFOHEADER
        {
            Size = (uint)sizeof(BITMAPINFOHEADER),
            Width = width,
            Height = -height,
            Planes = 1,
            BitCount = 32,
            Compression = Ole.BI_RGB,
        };
        void* bits;
        nint bitmap = Ole.CreateDIBSection(0, &header, Ole.DIB_RGB_COLORS, &bits, 0, 0);
        if (bitmap == 0 || bits == null)
            return 0;
        ReadOnlySpan<byte> rgba = image.Pixels;
        var bgra = new Span<byte>(bits, width * height * 4);
        for (int i = 0; i + 3 < rgba.Length && i + 3 < bgra.Length; i += 4)
        {
            bgra[i] = rgba[i + 2];
            bgra[i + 1] = rgba[i + 1];
            bgra[i + 2] = rgba[i];
            bgra[i + 3] = rgba[i + 3];
        }

        return bitmap;
    }
}

/// <summary>
/// The <c>IDataObject</c> of a drag this process started: its formats are those of the core's
/// <see cref="IPlatformDragSource"/>, rendered into global memory when a target asks for them, plus any a helper stores
/// with <c>SetData</c> (the drag image manager stores the picture and its window there).
/// </summary>
/// <remarks>
/// <para>
/// Only <c>TYMED_HGLOBAL</c> is offered and accepted. Text is <c>CF_UNICODETEXT</c>, a URL the shell's
/// <c>UniformResourceLocatorW</c>, files <c>CF_HDROP</c> with wide paths, a custom format the clipboard format registered
/// under its name holding exactly the serialiser's bytes. Custom formats without a serialiser are not offered: they
/// exist only within the process, where the drop target reads the source directly.
/// </para>
/// <para>
/// A drop target in this process recognises the object by its method table (<see cref="TryGetSource"/>) and never
/// calls <c>GetData</c>.
/// </para>
/// </remarks>
internal sealed unsafe class OleDataObject : ComOwner
{
    private const int MethodCount = 12;
    private static readonly void** s_vtable = CreateVtable();

    private readonly IPlatformDragSource _source;
    private readonly DataFormat[] _offered;
    private readonly ushort[] _offeredIds;
    private readonly object?[] _provided;
    private readonly bool[] _done;
    // What helpers stored with SetData: formats and memory blocks, in arrays (a list of a tuple would be code of its own).
    private FORMATETC[] _storedFormats = [];
    private nint[] _storedMemory = [];
    private int _storedCount;

    private OleDataObject(IPlatformDragSource source, WindowsPlatform? platform)
        : base(platform)
    {
        _source = source;
        DataFormat[] formats = source.Formats;
        var offered = new DataFormat[formats.Length];
        int count = 0;
        foreach (DataFormat format in formats)
        {
            if (source.IsExportable(format))
                offered[count++] = format;
        }

        _offered = offered.AsSpan(0, count).ToArray();
        _offeredIds = new ushort[_offered.Length];
        for (int i = 0; i < _offered.Length; i++)
            _offeredIds[i] = OleThread.FormatOf(_offered[i]);
        _provided = new object?[_offered.Length];
        _done = new bool[_offered.Length];
    }

    /// <summary>The native object, with one reference that the caller owns.</summary>
    public void* Native { get; private set; }

    /// <summary>Creates the native data object of a drag.</summary>
    public static OleDataObject Create(IPlatformDragSource source, WindowsPlatform? platform)
    {
        var owner = new OleDataObject(source, platform);
        owner.Native = ComObject.Create(s_vtable, owner);
        return owner;
    }

    /// <summary>The source of a data object created here, or null for anybody else's.</summary>
    public static IPlatformDragSource? TryGetSource(void* dataObject) =>
        ComObject.Is(dataObject, s_vtable) ? ComObject.Owner<OleDataObject>(dataObject)?._source : null;

    /// <summary>The clipboard formats offered, for tests.</summary>
    internal ReadOnlySpan<ushort> OfferedFormats => _offeredIds;

    public override void OnFinalRelease()
    {
        for (int i = 0; i < _storedCount; i++)
            Kernel32.GlobalFree(_storedMemory[i]);
        _storedCount = 0;
        Native = null;
    }

    private static void** CreateVtable()
    {
        void** table = ComObject.CreateVtable(typeof(OleDataObject), MethodCount);
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[OleSlots.IDataObject_GetData] = (delegate* unmanaged[Stdcall]<void*, FORMATETC*, STGMEDIUM*, int>)&GetData;
        table[OleSlots.IDataObject_GetDataHere] = (delegate* unmanaged[Stdcall]<void*, FORMATETC*, STGMEDIUM*, int>)&GetDataHere;
        table[OleSlots.IDataObject_QueryGetData] = (delegate* unmanaged[Stdcall]<void*, FORMATETC*, int>)&QueryGetData;
        table[OleSlots.IDataObject_GetCanonicalFormatEtc] = (delegate* unmanaged[Stdcall]<void*, FORMATETC*, FORMATETC*, int>)&GetCanonicalFormatEtc;
        table[OleSlots.IDataObject_SetData] = (delegate* unmanaged[Stdcall]<void*, FORMATETC*, STGMEDIUM*, int, int>)&SetData;
        table[OleSlots.IDataObject_EnumFormatEtc] = (delegate* unmanaged[Stdcall]<void*, uint, void**, int>)&EnumFormatEtc;
        table[OleSlots.IDataObject_DAdvise] = (delegate* unmanaged[Stdcall]<void*, FORMATETC*, uint, void*, uint*, int>)&DAdvise;
        table[OleSlots.IDataObject_DUnadvise] = (delegate* unmanaged[Stdcall]<void*, uint, int>)&DUnadvise;
        table[OleSlots.IDataObject_EnumDAdvise] = (delegate* unmanaged[Stdcall]<void*, void**, int>)&EnumDAdvise;
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int QueryInterface(void* self, Guid* iid, void** result) => ComObject.Answer(self, iid, result, OleIids.IDataObject);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetData(void* self, FORMATETC* format, STGMEDIUM* medium)
    {
        OleDataObject? owner = ComObject.Owner<OleDataObject>(self);
        if (owner is null)
            return Ole.E_UNEXPECTED;
        try
        {
            return owner.Get(format, medium);
        }
        catch (Exception e)
        {
            owner.Report(e);
            return Ole.E_UNEXPECTED;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetDataHere(void* self, FORMATETC* format, STGMEDIUM* medium) => Ole.E_NOTIMPL;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int QueryGetData(void* self, FORMATETC* format)
    {
        OleDataObject? owner = ComObject.Owner<OleDataObject>(self);
        if (owner is null)
            return Ole.E_UNEXPECTED;
        if (format == null)
            return Ole.E_INVALIDARG;
        if ((format->Tymed & Ole.TYMED_HGLOBAL) == 0)
            return Ole.DV_E_TYMED;
        return owner.IndexOf(format->Format) >= 0 || owner.StoredIndex(format->Format) >= 0 ? 0 : Ole.DV_E_FORMATETC;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetCanonicalFormatEtc(void* self, FORMATETC* format, FORMATETC* result)
    {
        if (result == null)
            return Ole.E_INVALIDARG;
        if (format != null)
            *result = *format;
        result->TargetDevice = null;
        return Ole.DATA_S_SAMEFORMATETC;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int SetData(void* self, FORMATETC* format, STGMEDIUM* medium, int release)
    {
        OleDataObject? owner = ComObject.Owner<OleDataObject>(self);
        if (owner is null)
            return Ole.E_UNEXPECTED;
        if (format == null || medium == null)
            return Ole.E_INVALIDARG;
        try
        {
            return owner.Store(format, medium, release != 0);
        }
        catch (Exception e)
        {
            owner.Report(e);
            return Ole.E_UNEXPECTED;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int EnumFormatEtc(void* self, uint direction, void** enumerator)
    {
        OleDataObject? owner = ComObject.Owner<OleDataObject>(self);
        if (owner is null)
            return Ole.E_UNEXPECTED;
        if (enumerator == null)
            return Ole.E_INVALIDARG;
        *enumerator = null;
        if (direction != Ole.DATADIR_GET)
            return Ole.E_NOTIMPL;
        try
        {
            int count = owner._offeredIds.Length + owner._storedCount;
            FORMATETC* formats = stackalloc FORMATETC[Math.Max(1, count)];
            for (int i = 0; i < owner._offeredIds.Length; i++)
                formats[i] = Describe(owner._offeredIds[i]);
            for (int i = 0; i < owner._storedCount; i++)
                formats[owner._offeredIds.Length + i] = owner._storedFormats[i];
            return Ole.SHCreateStdEnumFmtEtc((uint)count, formats, enumerator);
        }
        catch (Exception e)
        {
            owner.Report(e);
            return Ole.E_UNEXPECTED;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int DAdvise(void* self, FORMATETC* format, uint flags, void* sink, uint* connection) => Ole.OLE_E_ADVISENOTSUPPORTED;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int DUnadvise(void* self, uint connection) => Ole.OLE_E_ADVISENOTSUPPORTED;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int EnumDAdvise(void* self, void** enumerator)
    {
        if (enumerator != null)
            *enumerator = null;
        return Ole.OLE_E_ADVISENOTSUPPORTED;
    }

    internal static FORMATETC Describe(ushort format) =>
        new() { Format = format, Aspect = Ole.DVASPECT_CONTENT, Index = -1, Tymed = Ole.TYMED_HGLOBAL };

    private int IndexOf(ushort format)
    {
        for (int i = 0; i < _offeredIds.Length; i++)
        {
            if (_offeredIds[i] == format)
                return i;
        }

        return -1;
    }

    private int StoredIndex(ushort format)
    {
        for (int i = 0; i < _storedCount; i++)
        {
            if (_storedFormats[i].Format == format)
                return i;
        }

        return -1;
    }

    private int Get(FORMATETC* format, STGMEDIUM* medium)
    {
        if (format == null || medium == null)
            return Ole.E_INVALIDARG;
        *medium = default;
        if ((format->Tymed & Ole.TYMED_HGLOBAL) == 0)
            return Ole.DV_E_TYMED;

        nint memory;
        int stored = StoredIndex(format->Format);
        if (stored >= 0)
        {
            memory = OleThread.Duplicate(_storedMemory[stored]);
        }
        else
        {
            int index = IndexOf(format->Format);
            if (index < 0)
                return Ole.DV_E_FORMATETC;
            if (!_done[index])
            {
                _provided[index] = _source.Provide(_offered[index]);
                _done[index] = true;
            }

            memory = _provided[index] switch
            {
                string text => OleThread.GlobalText(text),
                string[] paths => OleThread.GlobalFiles(paths),
                byte[] bytes => OleThread.Global(bytes),
                _ => -1,
            };
            if (memory == -1)
                return Ole.DV_E_FORMATETC; // The provider had nothing.
        }

        if (memory == 0)
            return Ole.E_OUTOFMEMORY;
        medium->Tymed = Ole.TYMED_HGLOBAL;
        medium->Handle = memory;
        medium->UnknownForRelease = null;
        return 0;
    }

    private int Store(FORMATETC* format, STGMEDIUM* medium, bool release)
    {
        if (medium->Tymed != Ole.TYMED_HGLOBAL || medium->Handle == 0)
            return Ole.DV_E_TYMED;
        nint memory = release ? medium->Handle : OleThread.Duplicate(medium->Handle);
        if (memory == 0)
            return Ole.E_OUTOFMEMORY;
        if (release && medium->UnknownForRelease != null)
            Com.Release(medium->UnknownForRelease);

        FORMATETC entry = *format;
        entry.TargetDevice = null;
        entry.Tymed = Ole.TYMED_HGLOBAL;
        int existing = StoredIndex(format->Format);
        if (existing >= 0)
        {
            Kernel32.GlobalFree(_storedMemory[existing]);
            _storedFormats[existing] = entry;
            _storedMemory[existing] = memory;
        }
        else
        {
            if (_storedCount == _storedFormats.Length)
            {
                int capacity = Math.Max(8, _storedCount * 2);
                var grownFormats = new FORMATETC[capacity];
                var grownMemory = new nint[capacity];
                _storedFormats.AsSpan(0, _storedCount).CopyTo(grownFormats);
                _storedMemory.AsSpan(0, _storedCount).CopyTo(grownMemory);
                _storedFormats = grownFormats;
                _storedMemory = grownMemory;
            }

            _storedFormats[_storedCount] = entry;
            _storedMemory[_storedCount++] = memory;
        }

        return 0;
    }
}

/// <summary>
/// The <c>IDropSource</c> of every drag this process starts: the drag drops when the primary button is released and
/// is cancelled by <c>Esc</c>; the system draws its own cursors. It has no state, so one object with a fixed count serves.
/// </summary>
internal static unsafe class OleDropSource
{
    private const int MethodCount = 5;
    private static readonly void** s_vtable = CreateVtable();
    private static readonly void* s_instance = CreateInstance();

    /// <summary>The object; it is never freed.</summary>
    public static void* Instance => s_instance;

    private static void* CreateInstance()
    {
        void** obj = (void**)NativeMemory.Alloc((nuint)sizeof(void*));
        *obj = s_vtable;
        return obj;
    }

    private static void** CreateVtable()
    {
        void** table = (void**)System.Runtime.CompilerServices.RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(OleDropSource), MethodCount * sizeof(void*));
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[Com.IUnknown_AddRef] = (delegate* unmanaged[Stdcall]<void*, uint>)&AddRef;
        table[Com.IUnknown_Release] = (delegate* unmanaged[Stdcall]<void*, uint>)&Release;
        table[OleSlots.IDropSource_QueryContinueDrag] = (delegate* unmanaged[Stdcall]<void*, int, uint, int>)&QueryContinueDrag;
        table[OleSlots.IDropSource_GiveFeedback] = (delegate* unmanaged[Stdcall]<void*, uint, int>)&GiveFeedback;
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int QueryInterface(void* self, Guid* iid, void** result)
    {
        if (*iid == OleIids.IUnknown || *iid == OleIids.IDropSource)
        {
            *result = self;
            return 0;
        }

        *result = null;
        return Ole.E_NOINTERFACE;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static uint AddRef(void* self) => 2;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static uint Release(void* self) => 1;

    /// <summary>The decision <c>QueryContinueDrag</c> makes, for tests.</summary>
    internal static int Decide(bool escapePressed, uint keyState) =>
        escapePressed ? Ole.DRAGDROP_S_CANCEL : (keyState & Ole.MK_LBUTTON) == 0 ? Ole.DRAGDROP_S_DROP : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int QueryContinueDrag(void* self, int escapePressed, uint keyState) => Decide(escapePressed != 0, keyState);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GiveFeedback(void* self, uint effect) => Ole.DRAGDROP_S_USEDEFAULTCURSORS;
}

/// <summary>
/// The data of a drag over a window, read from its <c>IDataObject</c>: a reference is held until the core disposes
/// it. Formats are found when the drag enters; reads are synchronous <c>GetData</c> calls, so their tasks complete at
/// once. Files are paths (<c>CF_HDROP</c>) or, where the source has none, contents (<see cref="OleVirtualFiles"/>). A drag this process started reports its source and is never read through OLE.
/// </summary>
internal sealed unsafe class OleDragData : IPlatformDragData
{
    private void* _dataObject;

    public OleDragData(void* dataObject)
    {
        _dataObject = dataObject;
        Com.AddRef(dataObject);
        LocalSource = OleDataObject.TryGetSource(dataObject);
        Formats = LocalSource is null ? ReadFormats(dataObject) : LocalSource.Formats;
    }

    /// <summary>The <c>IDataObject</c>, while it is held.</summary>
    public void* DataObject => _dataObject;

    public DataFormat[] Formats { get; }

    public IPlatformDragSource? LocalSource { get; }

    public ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<object?>(cancellationToken);
        ObjectDisposedException.ThrowIf(_dataObject == null, this);
        return new ValueTask<object?>(Read(_dataObject, format));
    }

    public void Dispose()
    {
        void* obj = _dataObject;
        _dataObject = null;
        Com.Release(obj);
    }

    /// <summary>Reads one format from any <c>IDataObject</c>: text, a URL, files or a custom format's bytes; null if absent.</summary>
    internal static object? Read(void* dataObject, DataFormat format)
    {
        object? read = ReadMemory(dataObject, format);
        if (format.Kind == DataFormatKind.Files && read is not StorageItem[] { Length: > 0 })
            return OleVirtualFiles.AreOffered(dataObject) ? OleVirtualFiles.Read(dataObject) : null;
        return read;
    }

    private static object? ReadMemory(void* dataObject, DataFormat format)
    {
        FORMATETC request = OleDataObject.Describe(OleThread.FormatOf(format));
        STGMEDIUM medium;
        int hr = ((delegate* unmanaged[Stdcall]<void*, FORMATETC*, STGMEDIUM*, int>)Com.Slot(dataObject, OleSlots.IDataObject_GetData))(
            dataObject, &request, &medium);
        if (hr < 0)
            return null;
        try
        {
            if (medium.Tymed != Ole.TYMED_HGLOBAL || medium.Handle == 0)
                return null;
            return format.Kind switch
            {
                DataFormatKind.Text or DataFormatKind.Url => OleThread.Text(medium.Handle),
                DataFormatKind.Files => OleThread.Files(medium.Handle),
                _ => OleThread.Bytes(medium.Handle),
            };
        }
        finally
        {
            Ole.ReleaseStgMedium(&medium);
        }
    }

    /// <summary>
    /// The formats of any <c>IDataObject</c>: text, URL and files where their clipboard formats are offered as global
    /// memory, then every other registered format offered so, by name.
    /// </summary>
    internal static DataFormat[] ReadFormats(void* dataObject)
    {
        // An array that grows, rather than List<DataFormat>, whose instantiation over a struct would be code of its own.
        var formats = new DataFormat[8];
        int count = 0;
        ushort url = OleThread.FormatOf(DataFormat.Url);
        if (Offers(dataObject, Ole.CF_HDROP) || OleVirtualFiles.AreOffered(dataObject))
            formats[count++] = DataFormat.Files;
        if (Offers(dataObject, url))
            formats[count++] = DataFormat.Url;
        if (Offers(dataObject, (ushort)User32.CF_UNICODETEXT))
            formats[count++] = DataFormat.Text;

        void* enumerator = null;
        int hr = ((delegate* unmanaged[Stdcall]<void*, uint, void**, int>)Com.Slot(dataObject, OleSlots.IDataObject_EnumFormatEtc))(
            dataObject, Ole.DATADIR_GET, &enumerator);
        if (hr >= 0 && enumerator != null)
        {
            try
            {
                FORMATETC format;
                uint fetched;
                var next = (delegate* unmanaged[Stdcall]<void*, uint, FORMATETC*, uint*, int>)Com.Slot(enumerator, OleSlots.IEnumFORMATETC_Next);
                while (next(enumerator, 1, &format, &fetched) == 0 && fetched == 1)
                {
                    if (format.TargetDevice != null)
                        Ole.CoTaskMemFree(format.TargetDevice);
                    if ((format.Tymed & Ole.TYMED_HGLOBAL) == 0 || format.Format == url)
                        continue;
                    if (OleThread.NameOf(format.Format) is not { } name || name == "UniformResourceLocator")
                        continue;
                    DataFormat custom = DataFormat.Custom(name);
                    if (formats.AsSpan(0, count).Contains(custom))
                        continue;
                    if (count == formats.Length)
                    {
                        var grown = new DataFormat[count * 2];
                        formats.AsSpan(0, count).CopyTo(grown);
                        formats = grown;
                    }

                    formats[count++] = custom;
                }
            }
            finally
            {
                Com.Release(enumerator);
            }
        }

        return formats.AsSpan(0, count).ToArray();
    }

    /// <summary>Whether a data object offers a clipboard format as global memory.</summary>
    internal static bool Offers(void* dataObject, ushort format)
    {
        FORMATETC request = OleDataObject.Describe(format);
        return ((delegate* unmanaged[Stdcall]<void*, FORMATETC*, int>)Com.Slot(dataObject, OleSlots.IDataObject_QueryGetData))(dataObject, &request) == 0;
    }
}

/// <summary>
/// A window's <c>IDropTarget</c>: turns OLE's drag calls into the core's <see cref="IDropEvents"/>, with positions in
/// the window's logical pixels and the shell's modifier rule applied to the allowed effects, and forwards them to the
/// shell's drop target helper so that the drag image shows over the window.
/// </summary>
internal sealed unsafe class OleDropTarget : ComOwner
{
    private const int MethodCount = 7;
    private static readonly void** s_vtable = CreateVtable();
    private static void* s_helper;
    private static bool s_helperTried;

    private readonly Win32Window? _window;
    private readonly IDropEvents _events;
    private bool _dragging;
    private DragEffects _allowed;

    private OleDropTarget(Win32Window? window, WindowsPlatform? platform, IDropEvents events)
        : base(platform)
    {
        _window = window;
        _events = events;
    }

    /// <summary>The native object, with one reference that the caller owns.</summary>
    public void* Native { get; private set; }

    /// <summary>The drop target of a window.</summary>
    public static OleDropTarget Create(Win32Window window, IDropEvents events) => Create(window, window.Platform, events);

    /// <summary>A drop target; without a window (tests in session 0), positions are passed on in screen pixels.</summary>
    internal static OleDropTarget Create(Win32Window? window, WindowsPlatform? platform, IDropEvents events)
    {
        var owner = new OleDropTarget(window, platform, events);
        owner.Native = ComObject.Create(s_vtable, owner);
        return owner;
    }

    private nint NativeWindow => _window?.NativeWindow ?? 0;

    public override void OnFinalRelease() => Native = null;

    private static void** CreateVtable()
    {
        void** table = ComObject.CreateVtable(typeof(OleDropTarget), MethodCount);
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[OleSlots.IDropTarget_DragEnter] = (delegate* unmanaged[Stdcall]<void*, void*, uint, POINT, uint*, int>)&DragEnter;
        table[OleSlots.IDropTarget_DragOver] = (delegate* unmanaged[Stdcall]<void*, uint, POINT, uint*, int>)&DragOver;
        table[OleSlots.IDropTarget_DragLeave] = (delegate* unmanaged[Stdcall]<void*, int>)&DragLeave;
        table[OleSlots.IDropTarget_Drop] = (delegate* unmanaged[Stdcall]<void*, void*, uint, POINT, uint*, int>)&Drop;
        return table;
    }

    /// <summary>The shell's drop target helper, created once per process; null if the shell offers none.</summary>
    private static void* Helper
    {
        get
        {
            if (!s_helperTried)
            {
                s_helperTried = true;
                Guid clsid = OleIids.DragDropHelper, iid = OleIids.IDropTargetHelper;
                void* helper = null;
                if (Ole.CoCreateInstance(&clsid, null, Ole.CLSCTX_INPROC_SERVER, &iid, &helper) >= 0)
                    s_helper = helper;
            }

            return s_helper;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int QueryInterface(void* self, Guid* iid, void** result) => ComObject.Answer(self, iid, result, OleIids.IDropTarget);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int DragEnter(void* self, void* dataObject, uint keyState, POINT point, uint* effect) =>
        ComObject.Owner<OleDropTarget>(self) is { } owner ? owner.Enter(dataObject, keyState, point, effect) : Ole.E_UNEXPECTED;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int DragOver(void* self, uint keyState, POINT point, uint* effect) =>
        ComObject.Owner<OleDropTarget>(self) is { } owner ? owner.Over(keyState, point, effect) : Ole.E_UNEXPECTED;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int DragLeave(void* self) =>
        ComObject.Owner<OleDropTarget>(self) is { } owner ? owner.Leave() : Ole.E_UNEXPECTED;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int Drop(void* self, void* dataObject, uint keyState, POINT point, uint* effect) =>
        ComObject.Owner<OleDropTarget>(self) is { } owner ? owner.Dropped(dataObject, keyState, point, effect) : Ole.E_UNEXPECTED;

    // The four calls, also called directly by tests with real data objects.

    internal int Enter(void* dataObject, uint keyState, POINT point, uint* effect)
    {
        uint allowedOle = effect != null ? *effect : 0;
        uint answer = Ole.DROPEFFECT_NONE;
        try
        {
            // The data belongs to the core from DragEnter on: it disposes it, also when a new drag starts without a leave.
            _dragging = false;
            if (dataObject == null)
                return Ole.E_INVALIDARG;
            _allowed = OleThread.FromOle(allowedOle);
            var data = new OleDragData(dataObject);
            _dragging = true;
            answer = OleThread.ToOle(_events.DragEnter(data, Position(point), OleThread.Narrow(_allowed, keyState), OleThread.ModifiersOf(keyState)));
            return 0;
        }
        catch (Exception e)
        {
            Report(e);
            return Ole.E_UNEXPECTED;
        }
        finally
        {
            if (effect != null)
                *effect = answer;
            void* helper = NativeWindow != 0 ? Helper : null;
            if (helper != null && dataObject != null)
            {
                POINT screen = point;
                ((delegate* unmanaged[Stdcall]<void*, nint, void*, POINT*, uint, int>)Com.Slot(helper, OleSlots.IDropTargetHelper_DragEnter))(
                    helper, NativeWindow, dataObject, &screen, answer);
            }
        }
    }

    internal int Over(uint keyState, POINT point, uint* effect)
    {
        uint answer = Ole.DROPEFFECT_NONE;
        try
        {
            if (effect != null)
                _allowed = OleThread.FromOle(*effect);
            if (_dragging)
                answer = OleThread.ToOle(_events.DragOver(Position(point), OleThread.Narrow(_allowed, keyState), OleThread.ModifiersOf(keyState)));
            return 0;
        }
        catch (Exception e)
        {
            Report(e);
            return Ole.E_UNEXPECTED;
        }
        finally
        {
            if (effect != null)
                *effect = answer;
            void* helper = NativeWindow != 0 ? Helper : null;
            if (helper != null)
            {
                POINT screen = point;
                ((delegate* unmanaged[Stdcall]<void*, POINT*, uint, int>)Com.Slot(helper, OleSlots.IDropTargetHelper_DragOver))(helper, &screen, answer);
            }
        }
    }

    internal int Leave()
    {
        try
        {
            if (_dragging)
            {
                _dragging = false;
                _events.DragLeave();
            }

            return 0;
        }
        catch (Exception e)
        {
            Report(e);
            return Ole.E_UNEXPECTED;
        }
        finally
        {
            void* helper = NativeWindow != 0 ? Helper : null;
            if (helper != null)
                Ole.Call(helper, OleSlots.IDropTargetHelper_DragLeave);
        }
    }

    internal int Dropped(void* dataObject, uint keyState, POINT point, uint* effect)
    {
        uint answer = Ole.DROPEFFECT_NONE;
        try
        {
            if (effect != null)
                _allowed = OleThread.FromOle(*effect);
            if (_dragging)
            {
                _dragging = false; // The core disposes the data when the drop handler has finished.
                answer = OleThread.ToOle(_events.Drop(Position(point), OleThread.Narrow(_allowed, keyState), OleThread.ModifiersOf(keyState)));
            }

            return 0;
        }
        catch (Exception e)
        {
            Report(e);
            return Ole.E_UNEXPECTED;
        }
        finally
        {
            if (effect != null)
                *effect = answer;
            void* helper = NativeWindow != 0 ? Helper : null;
            if (helper != null && dataObject != null)
            {
                POINT screen = point;
                ((delegate* unmanaged[Stdcall]<void*, void*, POINT*, uint, int>)Com.Slot(helper, OleSlots.IDropTargetHelper_Drop))(
                    helper, dataObject, &screen, answer);
            }
        }
    }

    /// <summary>A screen position in device pixels, in the window's logical pixels.</summary>
    private Point Position(POINT screen)
    {
        nint window = NativeWindow;
        if (window == 0)
            return new Point(screen.X, screen.Y);
        User32.ScreenToClient(window, &screen);
        float scale = _window!.Scale;
        return new Point(screen.X / scale, screen.Y / scale);
    }
}
