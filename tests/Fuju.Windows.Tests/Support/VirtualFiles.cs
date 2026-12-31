using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Windows.Interop;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Support;

/// <summary>A file or folder of a <see cref="VirtualFiles"/>; one without a medium is refused when it is read.</summary>
internal sealed class VirtualFile(string name)
{
    public string Name => name;

    public bool IsFolder { get; init; }

    public byte[] Bytes { get; init; } = [];

    public uint Medium { get; init; }
}

/// <summary>A data object that offers files as contents, as a mail program's does for an attachment.</summary>
internal sealed unsafe partial class VirtualFiles : ComOwner
{
    private static readonly void** s_vtable = CreateVtable();
    private readonly VirtualFile[] _files;
    private readonly ushort _descriptor = OleThread.Register(OleVirtualFiles.DescriptorFormatName);
    private readonly ushort _contents = OleThread.Register(OleVirtualFiles.ContentsFormatName);

    public VirtualFiles(params VirtualFile[] files)
        : base(null)
    {
        _files = files;
        Native = ComObject.Create(s_vtable, this);
    }

    /// <summary>The native object, with one reference that the caller owns.</summary>
    public void* Native { get; }

    public int ContentsRead { get; private set; }

    [LibraryImport("ole32.dll")]
    private static partial int CreateStreamOnHGlobal(nint memory, int deleteOnRelease, void** stream);

    /// <summary>The <c>FILEGROUPDESCRIPTORW</c> of some files.</summary>
    public static byte[] Describe(VirtualFile[] files)
    {
        byte[] list = new byte[sizeof(uint) + (files.Length * OleVirtualFiles.DescriptorSize)];
        BinaryPrimitives.WriteInt32LittleEndian(list, files.Length);
        for (int i = 0; i < files.Length; i++)
        {
            Span<byte> descriptor = list.AsSpan(sizeof(uint) + (i * OleVirtualFiles.DescriptorSize), OleVirtualFiles.DescriptorSize);
            BinaryPrimitives.WriteUInt32LittleEndian(descriptor, OleVirtualFiles.FD_ATTRIBUTES | OleVirtualFiles.FD_FILESIZE);
            BinaryPrimitives.WriteUInt32LittleEndian(descriptor[OleVirtualFiles.AttributesOffset..], files[i].IsFolder ? 0x10u : 0x80u);
            BinaryPrimitives.WriteInt32LittleEndian(descriptor[(OleVirtualFiles.SizeOffset + 4)..], files[i].Bytes.Length);
            MemoryMarshal.AsBytes(files[i].Name.AsSpan()).CopyTo(descriptor[OleVirtualFiles.NameOffset..]);
        }

        return list;
    }

    private static void** CreateVtable()
    {
        void** table = ComObject.CreateVtable(typeof(VirtualFiles), 12);
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[OleSlots.IDataObject_GetData] = (delegate* unmanaged[Stdcall]<void*, FORMATETC*, STGMEDIUM*, int>)&GetData;
        table[OleSlots.IDataObject_QueryGetData] = (delegate* unmanaged[Stdcall]<void*, FORMATETC*, int>)&QueryGetData;
        table[OleSlots.IDataObject_EnumFormatEtc] = (delegate* unmanaged[Stdcall]<void*, uint, void**, int>)&EnumFormatEtc;
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(void* self, Guid* iid, void** result) => ComObject.Answer(self, iid, result, OleIids.IDataObject);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryGetData(void* self, FORMATETC* format)
    {
        VirtualFiles owner = ComObject.Owner<VirtualFiles>(self)!;
        return format->Format == owner._descriptor || format->Format == owner._contents ? 0 : Ole.DV_E_FORMATETC;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int EnumFormatEtc(void* self, uint direction, void** enumerator)
    {
        FORMATETC format = OleDataObject.Describe(ComObject.Owner<VirtualFiles>(self)!._descriptor);
        return Ole.SHCreateStdEnumFmtEtc(1, &format, enumerator);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int GetData(void* self, FORMATETC* format, STGMEDIUM* medium)
    {
        VirtualFiles owner = ComObject.Owner<VirtualFiles>(self)!;
        *medium = default;
        if (format->Format == owner._descriptor)
        {
            medium->Tymed = Ole.TYMED_HGLOBAL;
            medium->Handle = OleThread.Global(Describe(owner._files));
            return 0;
        }

        if (format->Format != owner._contents || (uint)format->Index >= (uint)owner._files.Length)
            return Ole.DV_E_FORMATETC;
        owner.ContentsRead++;
        VirtualFile file = owner._files[format->Index];
        if (file.Medium == 0 || (format->Tymed & file.Medium) == 0)
            return Ole.DV_E_TYMED;
        medium->Tymed = file.Medium;
        void* created = null;
        switch (file.Medium)
        {
            case Ole.TYMED_HGLOBAL:
                medium->Handle = OleThread.Global(file.Bytes, extra: 24);
                return 0;
            case Ole.TYMED_ISTREAM:
            {
                nint memory = OleThread.Global(file.Bytes);
                int hr = CreateStreamOnHGlobal(memory, 1, &created);
                if (hr < 0)
                    return hr;
                // Left at the end, as some sources do.
                ((delegate* unmanaged[Stdcall]<void*, long, uint, ulong*, int>)Com.Slot(created, OleSlots.IStream_Seek))(created, 0, 2, null);
                medium->Handle = (nint)created;
                return 0;
            }

            default:
            {
                // No name: a temporary file of the system's, deleted when it is released.
                int hr = Ole.StgCreateDocfile(null, Ole.STGM_CREATE | Ole.STGM_READWRITE | Ole.STGM_SHARE_EXCLUSIVE | 0x04000000, 0, &created);
                medium->Handle = (nint)created;
                return hr;
            }
        }
    }
}
