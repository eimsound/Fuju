using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>
/// The vtable slots of the OLE and shell interfaces that drag and drop and the file dialogs call or implement.
/// </summary>
/// <remarks>
/// Named <c>Interface_Method</c> after the interface that declares the method, with the Windows SDK headers'
/// slots, like every other binding here. The <c>IUnknown</c> slots are in <see cref="Com"/>.
/// </remarks>
internal static class OleSlots
{
    // IFileOpenDialog / IFileSaveDialog : IFileDialog : IModalWindow : IUnknown.
    public const int IModalWindow_Show = 3;
    public const int IFileDialog_SetFileTypes = 4;
    public const int IFileDialog_SetFileTypeIndex = 5;
    public const int IFileDialog_GetFileTypeIndex = 6;
    public const int IFileDialog_SetOptions = 9;
    public const int IFileDialog_GetOptions = 10;
    public const int IFileDialog_SetFolder = 12;
    public const int IFileDialog_GetFolder = 13;
    public const int IFileDialog_SetFileName = 15;
    public const int IFileDialog_GetFileName = 16;
    public const int IFileDialog_SetTitle = 17;
    public const int IFileDialog_GetResult = 20;
    public const int IFileDialog_SetDefaultExtension = 22;
    public const int IFileDialog_Close = 23;
    public const int IFileOpenDialog_GetResults = 27;

    public const int IOleWindow_GetWindow = 3;

    public const int IShellItem_BindToHandler = 3;
    public const int IShellItem_GetDisplayName = 5;
    public const int IShellItemArray_GetCount = 7;
    public const int IShellItemArray_GetItemAt = 8;

    // Implemented here (IDataObject, IDropTarget, IDropSource) and called on other objects.
    public const int IDataObject_GetData = 3;
    public const int IDataObject_GetDataHere = 4;
    public const int IDataObject_QueryGetData = 5;
    public const int IDataObject_GetCanonicalFormatEtc = 6;
    public const int IDataObject_SetData = 7;
    public const int IDataObject_EnumFormatEtc = 8;
    public const int IDataObject_DAdvise = 9;
    public const int IDataObject_DUnadvise = 10;
    public const int IDataObject_EnumDAdvise = 11;

    public const int IEnumFORMATETC_Next = 3;

    // IStream : ISequentialStream : IUnknown.
    public const int ISequentialStream_Read = 3;
    public const int IStream_Seek = 5;

    public const int IStorage_CopyTo = 7;
    public const int IStorage_Commit = 9;

    public const int IDropTarget_DragEnter = 3;
    public const int IDropTarget_DragOver = 4;
    public const int IDropTarget_DragLeave = 5;
    public const int IDropTarget_Drop = 6;

    public const int IDropSource_QueryContinueDrag = 3;
    public const int IDropSource_GiveFeedback = 4;

    public const int IDragSourceHelper_InitializeFromBitmap = 3;

    public const int IDropTargetHelper_DragEnter = 3;
    public const int IDropTargetHelper_DragLeave = 4;
    public const int IDropTargetHelper_DragOver = 5;
    public const int IDropTargetHelper_Drop = 6;
}

/// <summary>Interface and class identifiers of the OLE and shell objects used here.</summary>
internal static class OleIids
{
    // The text system's Iids.IUnknown.
    public static Guid IUnknown => new(0x00000000, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid IDataObject = new(0x0000010e, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid IDropTarget = new(0x00000122, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid IDropSource = new(0x00000121, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid IEnumFORMATETC = new(0x00000103, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid IFileOpenDialog = new(0xd57c7288, 0xd4ad, 0x4768, 0xbe, 0x02, 0x9d, 0x96, 0x95, 0x32, 0xd9, 0x60);
    public static readonly Guid IFileSaveDialog = new(0x84bccd23, 0x5fde, 0x4cdb, 0xae, 0xa4, 0xaf, 0x64, 0xb8, 0x3d, 0x78, 0xab);
    public static readonly Guid IOleWindow = new(0x00000114, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid IShellItem = new(0x43826d1e, 0xe718, 0x42ee, 0xbc, 0x55, 0xa1, 0xe2, 0x61, 0xc3, 0x7b, 0xfe);
    public static readonly Guid IDragSourceHelper = new(0xde5bf786, 0x477a, 0x11d2, 0x83, 0x9d, 0x00, 0xc0, 0x4f, 0xd9, 0x18, 0xd0);
    public static readonly Guid IDropTargetHelper = new(0x4657278b, 0x411b, 0x11d2, 0x83, 0x9a, 0x00, 0xc0, 0x4f, 0xd9, 0x18, 0xd0);

    // Classes, named after their C++ coclass declarations.
    public static readonly Guid FileOpenDialog = new(0xdc1c5a9c, 0xe88a, 0x4dde, 0xa5, 0xa1, 0x60, 0xf8, 0x2a, 0x20, 0xae, 0xf7);
    public static readonly Guid FileSaveDialog = new(0xc0b4e2f3, 0xba21, 0x4773, 0x8d, 0xba, 0x33, 0x5e, 0xc9, 0x46, 0xeb, 0x8b);
    public static readonly Guid DragDropHelper = new(0x4657278a, 0x411b, 0x11d2, 0x83, 0x9a, 0x00, 0xc0, 0x4f, 0xd9, 0x18, 0xd0);
}

/// <summary><c>FORMATETC</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct FORMATETC
{
    public ushort Format;
    public void* TargetDevice;
    public uint Aspect;
    public int Index;
    public uint Tymed;
}

/// <summary><c>STGMEDIUM</c>: the medium and its union: the memory handle of <c>TYMED_HGLOBAL</c>, the interface of <c>TYMED_ISTREAM</c> and <c>TYMED_ISTORAGE</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct STGMEDIUM
{
    public uint Tymed;
    public nint Handle;
    public void* UnknownForRelease;
}

/// <summary><c>COMDLG_FILTERSPEC</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct COMDLG_FILTERSPEC
{
    public char* Name;
    public char* Spec;
}

/// <summary><c>DROPFILES</c>, the header of a <c>CF_HDROP</c> block.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DROPFILES
{
    public uint Files;
    public POINT Point;
    public int NonClient;
    public int Wide;
}

/// <summary><c>SHDRAGIMAGE</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SHDRAGIMAGE
{
    public int Width;
    public int Height;
    public POINT Offset;
    public nint Bitmap;
    public uint ColorKey;
}

/// <summary><c>BITMAPINFOHEADER</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BITMAPINFOHEADER
{
    public uint Size;
    public int Width;
    public int Height;
    public ushort Planes;
    public ushort BitCount;
    public uint Compression;
    public uint SizeImage;
    public int XPelsPerMeter;
    public int YPelsPerMeter;
    public uint ClrUsed;
    public uint ClrImportant;
}

/// <summary>
/// OLE, the shell and GDI as drag and drop and the file dialogs use them: constants and imports. Nothing here runs
/// unless an application uses one of those features.
/// </summary>
internal static unsafe partial class Ole
{
    internal const int S_FALSE = 1;
    internal const int E_NOTIMPL = unchecked((int)0x80004001);
    internal const int E_NOINTERFACE = unchecked((int)0x80004002);
    internal const int E_POINTER = unchecked((int)0x80004003);
    internal const int E_FAIL = unchecked((int)0x80004005);
    internal const int E_UNEXPECTED = unchecked((int)0x8000FFFF);
    internal const int E_OUTOFMEMORY = unchecked((int)0x8007000E);
    internal const int E_INVALIDARG = unchecked((int)0x80070057);
    internal const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);
    internal const int OLE_E_ADVISENOTSUPPORTED = unchecked((int)0x80040003);
    internal const int DV_E_FORMATETC = unchecked((int)0x80040064);
    internal const int DV_E_TYMED = unchecked((int)0x80040069);
    internal const int DATA_S_SAMEFORMATETC = 0x00040130;
    internal const int DRAGDROP_S_DROP = 0x00040100;
    internal const int DRAGDROP_S_CANCEL = 0x00040101;
    internal const int DRAGDROP_S_USEDEFAULTCURSORS = 0x00040102;
    internal const int ERROR_CANCELLED = 1223;

    /// <summary><c>HRESULT_FROM_WIN32(ERROR_CANCELLED)</c>: what a file dialog's <c>Show</c> returns when the user cancels.</summary>
    internal static int HResultCancelled => unchecked((int)0x80070000) | ERROR_CANCELLED;

    internal const uint DROPEFFECT_NONE = 0;
    internal const uint DROPEFFECT_COPY = 1;
    internal const uint DROPEFFECT_MOVE = 2;
    internal const uint DROPEFFECT_LINK = 4;

    internal const uint MK_LBUTTON = 0x0001;
    internal const int VK_LBUTTON = 0x01;
    internal const uint MK_ALT = 0x0020;

    internal const ushort CF_HDROP = 15;
    internal const uint TYMED_HGLOBAL = 1;
    internal const uint TYMED_ISTREAM = 4;
    internal const uint TYMED_ISTORAGE = 8;
    internal const uint STREAM_SEEK_SET = 0;
    internal const uint STGM_READWRITE = 0x00000002;
    internal const uint STGM_SHARE_EXCLUSIVE = 0x00000010;
    internal const uint STGM_CREATE = 0x00001000;
    internal const uint DVASPECT_CONTENT = 1;
    internal const uint DATADIR_GET = 1;
    internal const uint CLSCTX_INPROC_SERVER = 1;
    internal const uint GMEM_ZEROINIT = 0x0040;

    internal const uint FOS_OVERWRITEPROMPT = 0x00000002;
    internal const uint FOS_NOCHANGEDIR = 0x00000008;
    internal const uint FOS_PICKFOLDERS = 0x00000020;
    internal const uint FOS_FORCEFILESYSTEM = 0x00000040;
    internal const uint FOS_ALLOWMULTISELECT = 0x00000200;
    internal const uint FOS_PATHMUSTEXIST = 0x00000800;
    internal const uint FOS_FILEMUSTEXIST = 0x00001000;
    internal const int SIGDN_FILESYSPATH = unchecked((int)0x80058000);

    internal const int SM_CXDRAG = 68;
    internal const int SM_CYDRAG = 69;
    internal const uint BI_RGB = 0;
    internal const uint DIB_RGB_COLORS = 0;

    /// <summary>The shell's name for a UTF-16 URL on the clipboard and in drags, <c>CFSTR_INETURLW</c>.</summary>
    internal const string UrlFormatName = "UniformResourceLocatorW";

    [LibraryImport(Libraries.Ole32)]
    internal static partial int OleInitialize(void* reserved);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int OleGetClipboard(void** dataObject);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int CoGetApartmentType(int* type, int* qualifier);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int RegisterDragDrop(nint window, void* dropTarget);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int RevokeDragDrop(nint window);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int DoDragDrop(void* dataObject, void* dropSource, uint okEffects, uint* effect);

    [LibraryImport(Libraries.Ole32)]
    internal static partial void ReleaseStgMedium(STGMEDIUM* medium);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int StgCreateDocfile(char* name, uint mode, uint reserved, void** storage);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int CoCreateInstance(Guid* classId, void* outer, uint context, Guid* iid, void** result);

    [LibraryImport(Libraries.Ole32)]
    internal static partial void CoTaskMemFree(void* memory);

    [LibraryImport(Libraries.Shell32)]
    internal static partial int SHCreateItemFromParsingName(char* path, void* bindContext, Guid* iid, void** item);

    [LibraryImport(Libraries.Shell32)]
    internal static partial int SHCreateStdEnumFmtEtc(uint count, FORMATETC* formats, void** enumerator);

    [LibraryImport(Libraries.Shell32)]
    internal static partial uint DragQueryFileW(nint drop, uint index, char* file, uint length);

    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial uint RegisterClipboardFormatW(char* name);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetClipboardFormatNameW(uint format, char* name, int length);

    [LibraryImport(Libraries.Gdi32)]
    internal static partial nint CreateDIBSection(nint dc, BITMAPINFOHEADER* info, uint usage, void** bits, nint section, uint offset);

    [LibraryImport(Libraries.Gdi32)]
    internal static partial int DeleteObject(nint obj);

    /// <summary>Calls a COM method that takes nothing.</summary>
    internal static int Call(void* obj, int slot) =>
        ((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(obj, slot))(obj);
}
