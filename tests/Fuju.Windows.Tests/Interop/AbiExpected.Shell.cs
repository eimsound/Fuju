using Fuju.Windows.Interop;

namespace Fuju.Windows.Tests.Interop;

/// <summary>The C# side of the notification area's struct layouts the ABI probe checks (src/Fuju.Windows/Interop/Shell32.cs).</summary>
internal static unsafe partial class AbiExpected
{
    private static void AddShellLayouts(Dictionary<string, int> layouts)
    {
        NOTIFYICONDATAW data = default;
        ICONINFO icon = default;

        layouts["sizeof_NOTIFYICONDATAW"] = sizeof(NOTIFYICONDATAW);
        layouts["offsetof_NOTIFYICONDATAW_Window"] = At(&data, &data.Window);
        layouts["offsetof_NOTIFYICONDATAW_Id"] = At(&data, &data.Id);
        layouts["offsetof_NOTIFYICONDATAW_Flags"] = At(&data, &data.Flags);
        layouts["offsetof_NOTIFYICONDATAW_CallbackMessage"] = At(&data, &data.CallbackMessage);
        layouts["offsetof_NOTIFYICONDATAW_Icon"] = At(&data, &data.Icon);
        layouts["offsetof_NOTIFYICONDATAW_Tip"] = At(&data, data.Tip);
        layouts["offsetof_NOTIFYICONDATAW_State"] = At(&data, &data.State);
        layouts["offsetof_NOTIFYICONDATAW_Info"] = At(&data, data.Info);
        layouts["offsetof_NOTIFYICONDATAW_Version"] = At(&data, &data.Version);
        layouts["offsetof_NOTIFYICONDATAW_InfoTitle"] = At(&data, data.InfoTitle);
        layouts["offsetof_NOTIFYICONDATAW_InfoFlags"] = At(&data, &data.InfoFlags);
        layouts["offsetof_NOTIFYICONDATAW_GuidItem"] = At(&data, &data.GuidItem);
        layouts["offsetof_NOTIFYICONDATAW_BalloonIcon"] = At(&data, &data.BalloonIcon);
        layouts["sizeof_ICONINFO"] = sizeof(ICONINFO);
        layouts["offsetof_ICONINFO_HotspotX"] = At(&icon, &icon.HotspotX);
        layouts["offsetof_ICONINFO_Mask"] = At(&icon, &icon.Mask);
        layouts["offsetof_ICONINFO_Color"] = At(&icon, &icon.Color);
    }
}
