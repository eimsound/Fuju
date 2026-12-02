using Fuju.Apple.Interop;

namespace Fuju.Apple.Tests.Support;

/// <summary>
/// The test host's user defaults domain, which the settings and the remembered frames are written to: the main
/// bundle's identifier, else the process's name (<c>dotnet</c> when <c>dotnet</c> runs the test assembly). macOS keeps
/// a domain's file, <c>~/Library/Preferences/&lt;domain&gt;.plist</c>, once something was written to it, even after
/// every value is removed again; a test that writes there uses <see cref="Track"/>, so that a file the test created is
/// deleted once it holds nothing.
/// </summary>
internal sealed class UserDefaultsDomain : IDisposable
{
    private static readonly nint SelStandardUserDefaults = ObjC.Sel("standardUserDefaults"u8);
    private static readonly nint SelPersistentDomainForName = ObjC.Sel("persistentDomainForName:"u8);
    private static readonly nint SelRemovePersistentDomainForName = ObjC.Sel("removePersistentDomainForName:"u8);
    private static readonly nint SelSynchronize = ObjC.Sel("synchronize"u8);
    private static readonly nint SelCount = ObjC.Sel("count"u8);
    private static readonly nint SelMainBundle = ObjC.Sel("mainBundle"u8);
    private static readonly nint SelBundleIdentifier = ObjC.Sel("bundleIdentifier"u8);
    private static readonly nint SelProcessInfo = ObjC.Sel("processInfo"u8);
    private static readonly nint SelProcessName = ObjC.Sel("processName"u8);

    private readonly bool _existed;

    private UserDefaultsDomain()
    {
        _existed = File.Exists(FilePath);
    }

    /// <summary>The domain's name.</summary>
    public static string Name
    {
        get
        {
            using var pool = ObjC.AutoreleasePool();
            string? identifier = Foundation.ToManaged(Msg.Id(Msg.Id(ObjC.Class("NSBundle"u8), SelMainBundle), SelBundleIdentifier));
            return !string.IsNullOrEmpty(identifier)
                ? identifier
                : Foundation.ToManaged(Msg.Id(Msg.Id(ObjC.Class("NSProcessInfo"u8), SelProcessInfo), SelProcessName)) ?? "";
        }
    }

    /// <summary>The domain's file.</summary>
    public static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Preferences", Name + ".plist");

    /// <summary>Notes whether the domain's file exists before a test writes to the domain.</summary>
    public static UserDefaultsDomain Track() => new();

    /// <summary>Deletes the domain's file if the test created it and the domain holds nothing now.</summary>
    public void Dispose()
    {
        if (_existed)
            return;
        using var pool = ObjC.AutoreleasePool();
        nint defaults = Msg.Id(ObjC.Class("NSUserDefaults"u8), SelStandardUserDefaults);
        nint name = Foundation.NewString(Name);
        try
        {
            nint domain = Msg.Id(defaults, SelPersistentDomainForName, name);
            if (domain != 0 && Msg.UInt(domain, SelCount) != 0)
                return;
            Msg.Void(defaults, SelRemovePersistentDomainForName, name);
            Msg.Bool(defaults, SelSynchronize); // Written to the file before it is deleted, not after.
        }
        finally
        {
            ObjC.Release(name);
        }

        File.Delete(FilePath);
    }
}
