using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>
/// The Windows Runtime functions used by this assembly (<c>combase</c>, <c>CoreMessaging</c>): activation, strings and a
/// dispatcher queue on the UI thread, for <c>Windows.UI.Composition</c>. No projection: interfaces are called through
/// their vtables, as the COM interfaces elsewhere in this assembly are.
/// </summary>
internal static unsafe partial class WinRT
{
    [LibraryImport(Libraries.Combase)]
    internal static partial int RoActivateInstance(nint activatableClassId, void** instance);

    [LibraryImport(Libraries.Combase)]
    internal static partial int RoGetActivationFactory(nint activatableClassId, Guid* iid, void** factory);

    [LibraryImport(Libraries.Combase)]
    internal static partial int WindowsCreateString(char* source, uint length, nint* result);

    [LibraryImport(Libraries.Combase)]
    internal static partial int WindowsDeleteString(nint value);

    [LibraryImport(Libraries.Combase)]
    internal static partial char* WindowsGetStringRawBuffer(nint value, uint* length);

    /// <summary>The characters of an <c>HSTRING</c>, which stays the caller's; empty for null.</summary>
    internal static string ToManaged(nint value)
    {
        uint length;
        char* chars = WindowsGetStringRawBuffer(value, &length);
        return chars == null ? "" : new string(chars, 0, (int)length);
    }

    /// <summary><c>DispatcherQueueOptions</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct DispatcherQueueOptions
    {
        public uint Size;
        public int ThreadType;      // DQTYPE_THREAD_CURRENT = 2
        public int ApartmentType;   // DQTAT_COM_NONE = 0
    }

    [LibraryImport(Libraries.CoreMessaging)]
    internal static partial int CreateDispatcherQueueController(DispatcherQueueOptions options, void** controller);

    /// <summary>An <c>HSTRING</c> that the caller deletes with <see cref="WindowsDeleteString"/>.</summary>
    internal static nint String(string value)
    {
        nint result = 0;
        fixed (char* chars = value)
            Com.Check(WindowsCreateString(chars, (uint)value.Length, &result), "WindowsCreateString");
        return result;
    }

    /// <summary>Activates a runtime class by name and queries the instance for <paramref name="iid"/>.</summary>
    internal static void* Activate(string className, in Guid iid)
    {
        nint name = String(className);
        void* instance = null;
        try
        {
            Com.Check(RoActivateInstance(name, &instance), "RoActivateInstance(" + className + ")");
        }
        finally
        {
            WindowsDeleteString(name);
        }

        void* result = Com.Query(instance, iid);
        Com.Release(instance);
        if (result == null)
            Com.Fail(unchecked((int)0x80004002), "QueryInterface on " + className);
        return result;
    }

    /// <summary>The activation factory (or statics) of a runtime class, as <paramref name="iid"/>.</summary>
    internal static void* Factory(string className, in Guid iid)
    {
        nint name = String(className);
        void* factory = null;
        Guid copy = iid;
        try
        {
            Com.Check(RoGetActivationFactory(name, &copy, &factory), "RoGetActivationFactory(" + className + ")");
        }
        finally
        {
            WindowsDeleteString(name);
        }

        return factory;
    }
}
