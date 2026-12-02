using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The "Text size" accessibility setting (Settings, Accessibility, Text size) for <see cref="Platform.SystemAppearance.TextScale"/>:
/// <c>Windows.UI.ViewManagement.UISettings.TextScaleFactor</c>, 1 to 2.25, and its <c>TextScaleFactorChanged</c> event.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the Windows Runtime class.</b> Microsoft documents the setting only through <c>UISettings</c>
/// (learn.microsoft.com/uwp/api/windows.ui.viewmanagement.uisettings.textscalefactor: "Gets the value of the system
/// text size setting. The value ranges from 1 to 2.25"). The registry value behind it
/// (<c>HKCU\Software\Microsoft\Accessibility</c>, <c>TextScaleFactor</c>) and any <c>WM_SETTINGCHANGE</c> for it are
/// undocumented, and the text-scaling guide (learn.microsoft.com/windows/apps/develop/input/text-scaling) tells
/// frameworks to "handle the TextScaleFactorChanged UISettings system event". WinUI 3 does the same
/// (<c>dxaml/xcp/dxaml/lib/JupiterWindow.cpp</c>, <c>CJupiterWindow::RegisterUISettingsEvents</c>: <c>ActivateInstance</c>
/// of <c>UISettings</c>, <c>As&lt;IUISettings2&gt;</c>, <c>add_TextScaleFactorChanged</c>; <c>GetFontScale</c> reads
/// <c>get_TextScaleFactor</c>), and re-reads it on theme changes too.
/// </para>
/// <para>
/// <b>Calls.</b> The class is activated once, on the UI thread, with <c>RoActivateInstance</c> and queried for
/// <c>IUISettings2</c> ({BAD82401-2721-44F9-BB91-2BB228BE442F}): slot 6 <c>get_TextScaleFactor(double*)</c>, slot 7
/// <c>add_TextScaleFactorChanged(TypedEventHandler&lt;UISettings, object&gt;*, EventRegistrationToken*)</c>, slot 8
/// <c>remove_TextScaleFactorChanged</c>. The handler is a native object made here (<see cref="ComObject"/>):
/// <c>IUnknown</c>, the delegate interface ({2DBDBA9D-20DA-519D-9078-09F835BC5BC7}) and <c>IAgileObject</c>, as WRL's
/// <c>Callback</c> makes it. The event is raised on a thread of the system's choosing (Microsoft's sample marshals it to
/// the UI thread), so the handler only posts a re-read of the settings to the UI thread
/// (<see cref="WindowsPlatform.Post"/>), which reports a change as every other appearance change is reported.
/// </para>
/// <para>
/// <b>How WinUI applies it</b> (microsoft-ui-xaml at 8b908ce, <c>dxaml/xcp/core/text/common/TextFormatting.cpp</c>,
/// <c>GetScaledFontSize</c>): to font sizes only, along <c>s + max(18 - e ln s, 0) (f - 1)</c> with <c>s</c> at least 1,
/// so that large text grows less (14 px at 1.5: 19.4; 46 px: 49.8; 751 px and more: not at all). An explicit line
/// height is not scaled (<c>TextBlock.cpp</c>); icons are not (<c>SymbolIcon</c> and <c>FontIcon</c> turn it off for
/// their glyph); control heights are not (<c>TextControlThemeMinHeight</c> stays), and controls grow only with their
/// text. The core multiplies font sizes and absolute line heights by the factor as reported, as it does on Linux.
/// </para>
/// <para>Where the class cannot be activated (a system without it), the scale is not reported (0).</para>
/// </remarks>
internal static unsafe class Win32TextScale
{
    private const int IUISettings2_GetTextScaleFactor = 6;
    private const int IUISettings2_AddTextScaleFactorChanged = 7;
    private const int IUISettings2_RemoveTextScaleFactorChanged = 8;
    private const int Handler_Invoke = 3;

    private static Guid IUISettings2 => new(0xBAD82401, 0x2721, 0x44F9, 0xBB, 0x91, 0x2B, 0xB2, 0x28, 0xBE, 0x44, 0x2F);

    /// <summary><c>TypedEventHandler&lt;UISettings, IInspectable&gt;</c>.</summary>
    private static Guid HandlerIid => new(0x2DBDBA9D, 0x20DA, 0x519D, 0x90, 0x78, 0x09, 0xF8, 0x35, 0xBC, 0x5B, 0xC7);

    private static Guid IAgileObject => new(0x94EA2B94, 0xE9CC, 0x49E0, 0xC0, 0xFF, 0xEE, 0x64, 0xCA, 0x8F, 0x5B, 0x90);

    private static void* s_settings;
    private static bool s_activated;
    private static void** s_vtable;
    private static void* s_handler;
    private static long s_token;
    private static WindowsPlatform? s_observer;

    /// <summary>The factor, or 0 where it cannot be read.</summary>
    internal static float Read()
    {
        void* settings = Settings();
        if (settings == null)
            return 0;
        double factor = 0;
        int hr = ((delegate* unmanaged[Stdcall]<void*, double*, int>)Com.Slot(settings, IUISettings2_GetTextScaleFactor))(settings, &factor);
        return hr >= 0 && double.IsFinite(factor) && factor > 0 ? (float)factor : 0;
    }

    /// <summary>
    /// Starts or stops posting a re-read of the settings to <paramref name="platform"/> when the setting changes. One
    /// platform observes at a time (there is one per UI thread, and one UI thread in an application); a second one
    /// takes over.
    /// </summary>
    internal static void Observe(WindowsPlatform platform, bool observe)
    {
        void* settings = Settings();
        if (settings == null)
            return;
        if (s_handler != null && (!observe || s_observer != platform))
        {
            if (!observe && s_observer != platform)
                return;
            ((delegate* unmanaged[Stdcall]<void*, long, int>)Com.Slot(settings, IUISettings2_RemoveTextScaleFactorChanged))(settings, s_token);
            Com.Release(ref s_handler);
            s_observer = null;
        }

        if (observe && s_handler == null)
        {
            s_vtable = s_vtable != null ? s_vtable : CreateVtable();
            void* handler = ComObject.Create(s_vtable, new Handler(platform));
            long token = 0;
            int hr = ((delegate* unmanaged[Stdcall]<void*, void*, long*, int>)Com.Slot(settings, IUISettings2_AddTextScaleFactorChanged))(settings, handler, &token);
            if (hr < 0)
            {
                Com.Release(handler);
                return;
            }

            s_handler = handler;
            s_token = token;
            s_observer = platform;
        }
    }

    /// <summary>Calls the registered handler as the system does when the setting changes, for tests.</summary>
    internal static bool RaiseForTest()
    {
        void* handler = s_handler;
        if (handler == null)
            return false;
        return ((delegate* unmanaged[Stdcall]<void*, void*, void*, int>)Com.Slot(handler, Handler_Invoke))(handler, null, null) >= 0;
    }

    private static void* Settings()
    {
        if (s_activated)
            return s_settings;
        s_activated = true;
        try
        {
            s_settings = WinRT.Activate("Windows.UI.ViewManagement.UISettings", IUISettings2);
        }
        catch (COMException)
        {
            s_settings = null;
        }

        return s_settings;
    }

    private static void** CreateVtable()
    {
        void** table = ComObject.CreateVtable(typeof(Handler), 4);
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[Handler_Invoke] = (delegate* unmanaged[Stdcall]<void*, void*, void*, int>)&Invoke;
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(void* self, Guid* iid, void** result)
    {
        if (result != null && iid != null && *iid == IAgileObject)
            return ComObject.Answer(self, iid, result, IAgileObject);
        return ComObject.Answer(self, iid, result, HandlerIid);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Invoke(void* self, void* sender, void* args)
    {
        Handler? owner = ComObject.Owner<Handler>(self);
        if (owner is null)
            return Ole.E_UNEXPECTED;
        try
        {
            owner.Platform!.Post(owner.Changed);
            return 0;
        }
        catch (Exception e)
        {
            owner.Report(e);
            return Ole.E_UNEXPECTED;
        }
    }

    private sealed class Handler(WindowsPlatform platform) : ComOwner(platform)
    {
        /// <summary>The re-read posted to the UI thread; one delegate for the handler's life.</summary>
        public readonly Action Changed = platform.OnSystemSettingsChanged;
    }
}
