using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Tests.Support;

/// <summary>Runs test code on a single-threaded apartment of its own, as OLE needs; the <c>[STAThread]</c> of the tests.</summary>
internal static class StaThread
{
    public static void Run(Action body, int timeoutSeconds = 60)
    {
        ExceptionDispatchInfo? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                body();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }
        })
        {
            IsBackground = true,
            Name = "Test STA thread",
        };
        if (OperatingSystem.IsWindows())
            thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(timeoutSeconds)))
            Assert.Fail("The STA thread did not finish within " + timeoutSeconds + " s.");
        failure?.Throw();
    }
}

/// <summary>Asynchronous drop handlers, outside the unsafe test classes (an async lambda may not be written in an unsafe context).</summary>
internal static class DropHandlers
{
    public static Func<Fuju.Input.DropEventArgs, Task> ReadFiles(Action<FileItem[]?> store) => async e => store(await e.Data.GetFilesAsync());
}

/// <summary>OLE and shell functions only the tests use.</summary>
internal static unsafe partial class OleTesting
{
    /// <summary><c>BHID_DataObject</c>: asks a shell item for the data object Explorer would drag.</summary>
    public static readonly Guid BhidDataObject = new(0xb8c0bd9f, 0xed24, 0x455c, 0x83, 0xe6, 0xd5, 0x39, 0x0c, 0x4f, 0xe8, 0xc4);

    public const int DRAGDROP_E_ALREADYREGISTERED = unchecked((int)0x80040101);

    [LibraryImport("ole32")]
    public static partial int OleSetClipboard(void* dataObject);

    [LibraryImport("ole32")]
    public static partial int OleGetClipboard(void** dataObject);

    [LibraryImport("ole32")]
    public static partial int OleFlushClipboard();

    [LibraryImport("ole32")]
    public static partial int OleIsCurrentClipboard(void* dataObject);

    /// <summary>The data object the shell gives for a file, as Explorer drags it; the caller releases it.</summary>
    public static void* ShellDataObject(string path)
    {
        Guid itemIid = OleIids.IShellItem;
        void* item = null;
        fixed (char* p = path)
            Com.Check(Ole.SHCreateItemFromParsingName(p, null, &itemIid, &item), "SHCreateItemFromParsingName");
        try
        {
            Guid handler = BhidDataObject, dataIid = OleIids.IDataObject;
            void* data = null;
            Com.Check(((delegate* unmanaged[Stdcall]<void*, void*, Guid*, Guid*, void**, int>)Com.Slot(item, OleSlots.IShellItem_BindToHandler))(
                item, null, &handler, &dataIid, &data), "IShellItem::BindToHandler(BHID_DataObject)");
            return data;
        }
        finally
        {
            Com.Release(item);
        }
    }
}

/// <summary>A drag source with counted providers, standing in for the core's.</summary>
internal sealed class TestDragSource : IPlatformDragSource
{
    public static readonly DataFormat Card = DataFormat.Custom("com.example.fuju-test.card");
    public static readonly DataFormat LocalOnly = DataFormat.Custom("com.example.fuju-test.local");

    public int Provided { get; private set; }

    public DragEffects? EndedWith { get; private set; }

    public string[] Paths { get; init; } = [@"C:\Windows\win.ini"];

    public DataFormat[] Formats => [Card, LocalOnly, DataFormat.Files, DataFormat.Url, DataFormat.Text];

    public DragEffects AllowedEffects => DragEffects.Copy | DragEffects.Move;

    public bool IsExportable(DataFormat format) => format != LocalOnly;

    public object? Provide(DataFormat format)
    {
        Provided++;
        return format.Kind switch
        {
            DataFormatKind.Text => "héllo, 世界",
            DataFormatKind.Url => "https://example.com/fuju",
            DataFormatKind.Files => Paths,
            _ when format == Card => new byte[] { 1, 2, 3, 250 },
            _ => null,
        };
    }

    public void Ended(DragEffects effect) => EndedWith = effect;
}

/// <summary>The core's side of a drop target, recording what OLE's calls became.</summary>
internal sealed class RecordingDropEvents : IDropEvents
{
    public List<string> Calls { get; } = [];

    public IPlatformDragData? Data { get; private set; }

    public Point Position { get; private set; }

    public DragEffects Allowed { get; private set; }

    public KeyModifiers Modifiers { get; private set; }

    public DragEffects Answer { get; set; } = DragEffects.Copy;

    public DragEffects DragEnter(IPlatformDragData data, Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Calls.Add("enter");
        Data = data;
        Record(position, allowed, modifiers);
        return Answer & allowed;
    }

    public DragEffects DragOver(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Calls.Add("over");
        Record(position, allowed, modifiers);
        return Answer & allowed;
    }

    public void DragLeave() => Calls.Add("leave");

    public DragEffects Drop(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Calls.Add("drop");
        Record(position, allowed, modifiers);
        return Answer & allowed;
    }

    private void Record(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Position = position;
        Allowed = allowed;
        Modifiers = modifiers;
    }
}
