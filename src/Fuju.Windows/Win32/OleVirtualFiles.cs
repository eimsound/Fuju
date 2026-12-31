using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The files a data object holds as contents instead of paths: an attachment dragged out of a mail program, a file inside
/// an archive, a file on a phone. They are written to a temporary folder when the drop reads them
/// (<see cref="DroppedFiles"/>).
/// </summary>
/// <remarks>
/// <c>FileGroupDescriptorW</c> (<c>CFSTR_FILEDESCRIPTORW</c>) lists them: a count and a <c>FILEDESCRIPTORW</c> for each,
/// whose name may be a relative path, with the folders as entries of their own. <c>FileContents</c>
/// (<c>CFSTR_FILECONTENTS</c>) with the entry's position as the <c>FORMATETC</c>'s index is the contents, in the form the
/// source chooses: a stream, global memory, or a storage (a mail message), which is saved as a compound file. The calls
/// are made in the drop, on the thread the data object belongs to, so they take as long as the source does. A file whose
/// contents the source does not give is left out.
/// </remarks>
internal static unsafe class OleVirtualFiles
{
    internal const string DescriptorFormatName = "FileGroupDescriptorW";
    internal const string ContentsFormatName = "FileContents";

    // FILEDESCRIPTORW.
    internal const int DescriptorSize = 592;
    internal const int AttributesOffset = 36;
    internal const int SizeOffset = 64;
    internal const int NameOffset = 72;
    internal const int NameLength = 260;
    internal const uint FD_ATTRIBUTES = 0x00000004;
    internal const uint FD_FILESIZE = 0x00000040;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;

    /// <summary>One entry of the list.</summary>
    internal sealed class Entry(string name, bool isFolder, long size)
    {
        public string Name => name;

        public bool IsFolder => isFolder;

        /// <summary>The file's length in bytes; -1 when the source does not say.</summary>
        public long Size => size;
    }

    /// <summary>Whether the data object holds files as contents.</summary>
    public static bool AreOffered(void* dataObject) => OleDragData.Offers(dataObject, OleThread.Register(DescriptorFormatName));

    /// <summary>Writes the files to a temporary folder; the files and folders at its top, or null when there are none.</summary>
    public static StorageItem[]? Read(void* dataObject)
    {
        FORMATETC request = OleDataObject.Describe(OleThread.Register(DescriptorFormatName));
        STGMEDIUM medium = default;
        if (GetData(dataObject, &request, &medium) < 0)
            return null;
        byte[]? list;
        try
        {
            list = medium.Tymed == Ole.TYMED_HGLOBAL && medium.Handle != 0 ? OleThread.Bytes(medium.Handle) : null;
        }
        finally
        {
            Ole.ReleaseStgMedium(&medium);
        }

        Entry[] entries = list is null ? [] : Parse(list);
        if (entries.Length == 0)
            return null;

        string folder = DroppedFiles.NewFolder();
        ushort contents = OleThread.Register(ContentsFormatName);
        var tops = new List<string>();
        for (int i = 0; i < entries.Length; i++)
        {
            string? top = null;
            try
            {
                Entry entry = entries[i];
                if (entry.IsFolder)
                {
                    DroppedFiles.PathFor(folder, entry.Name + "\\_", out top); // Makes the folder.
                }
                else
                {
                    string path = DroppedFiles.PathFor(folder, entry.Name, out top);
                    if (!Save(dataObject, contents, i, entry.Size, path))
                    {
                        File.Delete(path);
                        continue;
                    }

                    DroppedFiles.Take(path);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue; // This one cannot be written: the others are still there.
            }

            if (!tops.Contains(top))
                tops.Add(top);
        }

        if (tops.Count == 0)
            return null;
        var items = new StorageItem[tops.Count];
        for (int i = 0; i < items.Length; i++)
            items[i] = StorageItem.FromPath(tops[i]);
        return items;
    }

    /// <summary>The entries of a <c>FILEGROUPDESCRIPTORW</c>; as many as the block holds, whatever its count says.</summary>
    internal static Entry[] Parse(ReadOnlySpan<byte> list)
    {
        if (list.Length < sizeof(uint))
            return [];
        uint count = Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(list), (uint)((list.Length - sizeof(uint)) / DescriptorSize));
        var entries = new Entry[count];
        for (int i = 0; i < entries.Length; i++)
        {
            ReadOnlySpan<byte> descriptor = list.Slice(sizeof(uint) + (i * DescriptorSize), DescriptorSize);
            uint flags = BinaryPrimitives.ReadUInt32LittleEndian(descriptor);
            bool isFolder = (flags & FD_ATTRIBUTES) != 0
                && (BinaryPrimitives.ReadUInt32LittleEndian(descriptor[AttributesOffset..]) & FILE_ATTRIBUTE_DIRECTORY) != 0;
            long size = (flags & FD_FILESIZE) == 0 ? -1
                : ((long)BinaryPrimitives.ReadUInt32LittleEndian(descriptor[SizeOffset..]) << 32) | BinaryPrimitives.ReadUInt32LittleEndian(descriptor[(SizeOffset + 4)..]);
            ReadOnlySpan<char> name = MemoryMarshal.Cast<byte, char>(descriptor.Slice(NameOffset, NameLength * sizeof(char)));
            int end = name.IndexOf('\0');
            entries[i] = new Entry(new string(end < 0 ? name : name[..end]), isFolder, size);
        }

        return entries;
    }

    private static int GetData(void* dataObject, FORMATETC* request, STGMEDIUM* medium) =>
        ((delegate* unmanaged[Stdcall]<void*, FORMATETC*, STGMEDIUM*, int>)Com.Slot(dataObject, OleSlots.IDataObject_GetData))(dataObject, request, medium);

    /// <summary>Saves one file's contents; false when the source gives none.</summary>
    private static bool Save(void* dataObject, ushort format, int index, long size, string path)
    {
        FORMATETC request = OleDataObject.Describe(format);
        request.Index = index;
        request.Tymed = Ole.TYMED_ISTREAM | Ole.TYMED_HGLOBAL | Ole.TYMED_ISTORAGE;
        STGMEDIUM medium = default;
        if (GetData(dataObject, &request, &medium) < 0)
            return false;
        try
        {
            if (medium.Handle == 0)
                return false;
            switch (medium.Tymed)
            {
                case Ole.TYMED_ISTREAM:
                    return SaveStream((void*)medium.Handle, path);
                case Ole.TYMED_HGLOBAL:
                {
                    if (OleThread.Bytes(medium.Handle) is not { } bytes)
                        return false;
                    // The block may be larger than what was asked for when it was allocated.
                    int length = size >= 0 && size < bytes.Length ? (int)size : bytes.Length;
                    using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                    file.Write(bytes, 0, length);
                    return true;
                }

                case Ole.TYMED_ISTORAGE:
                    return SaveStorage((void*)medium.Handle, path);
                default:
                    return false;
            }
        }
        finally
        {
            Ole.ReleaseStgMedium(&medium);
        }
    }

    private static bool SaveStream(void* stream, string path)
    {
        // Some sources leave the position at the end; one that cannot seek is at the start.
        ((delegate* unmanaged[Stdcall]<void*, long, uint, ulong*, int>)Com.Slot(stream, OleSlots.IStream_Seek))(stream, 0, Ole.STREAM_SEEK_SET, null);
        var read = (delegate* unmanaged[Stdcall]<void*, void*, uint, uint*, int>)Com.Slot(stream, OleSlots.ISequentialStream_Read);
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        byte[] buffer = new byte[64 * 1024];
        while (true)
        {
            uint count = 0;
            int hr;
            fixed (byte* p = buffer)
                hr = read(stream, p, (uint)buffer.Length, &count);
            if (hr < 0)
                return false; // Cut short: no file rather than part of one.
            if (count == 0)
                return true;
            file.Write(buffer, 0, (int)Math.Min(count, (uint)buffer.Length));
        }
    }

    private static bool SaveStorage(void* source, string path)
    {
        void* target = null;
        int hr;
        fixed (char* name = path)
            hr = Ole.StgCreateDocfile(name, Ole.STGM_CREATE | Ole.STGM_READWRITE | Ole.STGM_SHARE_EXCLUSIVE, 0, &target);
        if (hr < 0 || target == null)
            return false;
        try
        {
            hr = ((delegate* unmanaged[Stdcall]<void*, uint, Guid*, char**, void*, int>)Com.Slot(source, OleSlots.IStorage_CopyTo))(source, 0, null, null, target);
            if (hr >= 0)
                hr = ((delegate* unmanaged[Stdcall]<void*, uint, int>)Com.Slot(target, OleSlots.IStorage_Commit))(target, 0);
        }
        finally
        {
            Com.Release(target); // Closes the file.
        }

        return hr >= 0;
    }
}
