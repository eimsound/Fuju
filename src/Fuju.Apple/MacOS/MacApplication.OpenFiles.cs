using System.Diagnostics.CodeAnalysis;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>Files the system asks the application to open (<c>application:openURLs:</c>); see <see cref="IPlatformOpenRequests"/>.</summary>
internal sealed partial class MacApplication
{
    private const string OpenFilesSwitch = "Fuju.OpenFiles.IsSupported";

    /// <summary>
    /// Whether the application declares document types (the feature switch <c>Fuju.OpenFiles.IsSupported</c>, true where
    /// it is not set): only then does the application delegate implement <c>application:openURLs:</c>.
    /// </summary>
    [FeatureSwitchDefinition(OpenFilesSwitch)]
    internal static bool OpensFiles => !AppContext.TryGetSwitch(OpenFilesSwitch, out bool on) || on;

    /// <summary>The requests, held until the core observes them.</summary>
    internal OpenRequestQueue OpenRequests { get; } = new();

    /// <summary>
    /// <c>application:openURLs:</c>: the Finder, <c>open</c> or the Dock asks the application to open files, at launch
    /// (before <c>applicationDidFinishLaunching:</c> or after it) or while it runs. The file URLs among them become items.
    /// </summary>
    internal void OnOpenUrls(nint urls)
    {
        nuint count = urls == 0 ? 0 : Msg.UInt(urls, MacDesktop.Sel.Count);
        List<StorageItem>? items = null;
        for (nuint i = 0; i < count; i++)
        {
            nint url = Msg.Id(urls, MacDesktop.Sel.ObjectAtIndex, i);
            if (url != 0 && Msg.Bool(url, OpenSel.IsFileUrl) != 0 && MacDesktop.PathOfUrl(url) is { Length: > 0 } path)
                (items ??= []).Add(StorageItem.FromPath(path));
        }

        if (items is not null)
            OpenRequests.Deliver([.. items]);
    }

    private static class OpenSel
    {
        internal static readonly nint IsFileUrl = ObjC.Sel("isFileURL"u8);
    }
}
