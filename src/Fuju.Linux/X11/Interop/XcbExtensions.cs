using System.Runtime.InteropServices;

namespace Fuju.Linux.X11.Interop;

/// <summary>
/// xcb_input_button_press_event_t: the layout of XInput 2 device events (motion, buttons, touch). The button mask,
/// valuator mask and valuator values follow it in XCB's copy of the event.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 84)]
internal struct XiDeviceEvent
{
    [FieldOffset(8)] public ushort EventType;
    [FieldOffset(10)] public ushort DeviceId;
    [FieldOffset(12)] public uint Time;
    [FieldOffset(16)] public uint Detail;
    [FieldOffset(20)] public uint Root;
    [FieldOffset(24)] public uint Event;
    [FieldOffset(28)] public uint Child;
    [FieldOffset(32)] public uint FullSequence;
    [FieldOffset(36)] public int RootX;
    [FieldOffset(40)] public int RootY;
    [FieldOffset(44)] public int EventX;
    [FieldOffset(48)] public int EventY;
    [FieldOffset(52)] public ushort ButtonsLen;
    [FieldOffset(54)] public ushort ValuatorsLen;
    [FieldOffset(56)] public ushort SourceId;
    [FieldOffset(60)] public uint Flags;
    [FieldOffset(64)] public uint ModsBase;
    [FieldOffset(76)] public uint ModsEffective;
}

/// <summary>xcb_input_enter_event_t (also leave).</summary>
[StructLayout(LayoutKind.Explicit, Size = 76)]
internal struct XiEnterEvent
{
    [FieldOffset(8)] public ushort EventType;
    [FieldOffset(10)] public ushort DeviceId;
    [FieldOffset(12)] public uint Time;
    [FieldOffset(16)] public ushort SourceId;
    [FieldOffset(18)] public byte Mode;
    [FieldOffset(19)] public byte Detail;
    [FieldOffset(24)] public uint Event;
    [FieldOffset(44)] public int EventX;
    [FieldOffset(48)] public int EventY;
}

/// <summary>xcb_input_device_changed_event_t (the fields used).</summary>
[StructLayout(LayoutKind.Explicit, Size = 36)]
internal struct XiDeviceChangedEvent
{
    [FieldOffset(8)] public ushort EventType;
    [FieldOffset(10)] public ushort DeviceId;
    [FieldOffset(16)] public ushort NumClasses;
    [FieldOffset(18)] public ushort SourceId;
    [FieldOffset(20)] public byte Reason;
}

/// <summary>xcb_input_event_mask_t; its <see cref="MaskLen"/> mask words follow it.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct XiEventMask
{
    public ushort DeviceId;
    public ushort MaskLen;
}

/// <summary>xcb_input_xi_query_device_reply_t; its device infos follow it.</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct XiQueryDeviceReply
{
    [FieldOffset(8)] public ushort NumInfos;
}

/// <summary>xcb_input_fp3232_t.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct XiFp3232
{
    public int Integral;
    public uint Frac;

    public readonly double Value => Integral + Frac / 4294967296.0;
}

/// <summary>xcb_input_xi_device_info_t (its name and classes follow).</summary>
[StructLayout(LayoutKind.Explicit, Size = 12)]
internal struct XiDeviceInfo
{
    [FieldOffset(0)] public ushort DeviceId;
    [FieldOffset(2)] public ushort Type;
    [FieldOffset(4)] public ushort Attachment;
    [FieldOffset(6)] public ushort NumClasses;
    [FieldOffset(8)] public ushort NameLen;
    [FieldOffset(10)] public byte Enabled;
}

/// <summary>xcb_input_device_class_t: the header of every device class.</summary>
[StructLayout(LayoutKind.Explicit, Size = 6)]
internal struct XiDeviceClass
{
    [FieldOffset(0)] public ushort Type;
    [FieldOffset(2)] public ushort Len;
    [FieldOffset(4)] public ushort SourceId;
}

/// <summary>xcb_input_valuator_class_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 44)]
internal struct XiValuatorClass
{
    [FieldOffset(0)] public ushort Type;
    [FieldOffset(2)] public ushort Len;
    [FieldOffset(4)] public ushort SourceId;
    [FieldOffset(6)] public ushort Number;
    [FieldOffset(8)] public uint Label;
    [FieldOffset(12)] public XiFp3232 Min;
    [FieldOffset(20)] public XiFp3232 Max;
    [FieldOffset(28)] public XiFp3232 Value;
    [FieldOffset(36)] public uint Resolution;
    [FieldOffset(40)] public byte Mode;
}

/// <summary>xcb_input_scroll_class_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct XiScrollClass
{
    [FieldOffset(0)] public ushort Type;
    [FieldOffset(2)] public ushort Len;
    [FieldOffset(4)] public ushort SourceId;
    [FieldOffset(6)] public ushort Number;
    [FieldOffset(8)] public ushort ScrollType;
    [FieldOffset(12)] public uint Flags;
    [FieldOffset(16)] public XiFp3232 Increment;
}

/// <summary>xcb_input_touch_class_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 8)]
internal struct XiTouchClass
{
    [FieldOffset(0)] public ushort Type;
    [FieldOffset(2)] public ushort Len;
    [FieldOffset(4)] public ushort SourceId;
    [FieldOffset(6)] public byte Mode;
    [FieldOffset(7)] public byte NumTouches;
}

/// <summary>xcb_input_xi_get_property_reply_t; the items follow it.</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct XiGetPropertyReply
{
    [FieldOffset(8)] public uint Type;
    [FieldOffset(12)] public uint BytesAfter;
    [FieldOffset(16)] public uint NumItems;
    [FieldOffset(20)] public byte Format;
}

/// <summary>xcb_xkb_state_notify_event_t (the fields used).</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct XkbStateNotifyEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(1)] public byte XkbType;
    [FieldOffset(4)] public uint Time;
    [FieldOffset(8)] public byte DeviceId;
    [FieldOffset(9)] public byte Mods;
    [FieldOffset(10)] public byte BaseMods;
    [FieldOffset(11)] public byte LatchedMods;
    [FieldOffset(12)] public byte LockedMods;
    [FieldOffset(13)] public byte Group;
    [FieldOffset(14)] public short BaseGroup;
    [FieldOffset(16)] public short LatchedGroup;
    [FieldOffset(18)] public byte LockedGroup;
}

/// <summary>xcb_present_complete_notify_event_t (the fields used).</summary>
[StructLayout(LayoutKind.Explicit, Size = 44)]
internal struct PresentCompleteNotifyEvent
{
    [FieldOffset(8)] public ushort EventType;
    [FieldOffset(10)] public byte Kind;
    [FieldOffset(11)] public byte Mode;
    [FieldOffset(12)] public uint Event;
    [FieldOffset(16)] public uint Window;
    [FieldOffset(20)] public uint Serial;
    [FieldOffset(24)] public ulong Ust;
    [FieldOffset(32)] public uint FullSequence;
    [FieldOffset(36)] public ulong Msc;
}

/// <summary>Constants of XInput 2, XKB, XSync and Present.</summary>
internal static class XcbExt
{
    public const ushort XiAllDevices = 0;
    public const ushort XiAllMasterDevices = 1;

    public const ushort XiDeviceChanged = 1;
    public const ushort XiButtonPress = 4;
    public const ushort XiButtonRelease = 5;
    public const ushort XiMotion = 6;
    public const ushort XiEnter = 7;
    public const ushort XiLeave = 8;
    public const ushort XiTouchBegin = 18;
    public const ushort XiTouchUpdate = 19;
    public const ushort XiTouchEnd = 20;

    public const uint XiPointerEmulated = 0x10000;
    public const ushort XiClassValuator = 2;
    public const ushort XiClassScroll = 3;
    public const ushort XiClassTouch = 8;
    public const ushort XiClassGesture = 9;
    public const byte XiTouchModeDependent = 2;
    public const ushort XiScrollTypeVertical = 1;
    public const ushort XiScrollTypeHorizontal = 2;
    public const byte XiNotifyNormal = 0;
    public const byte XiNotifyUngrab = 2;

    public const byte XkbNewKeyboardNotify = 0;
    public const byte XkbMapNotify = 1;
    public const byte XkbStateNotify = 2;
    public const ushort XkbEventNewKeyboardNotify = 1;
    public const ushort XkbEventMapNotify = 2;
    public const ushort XkbEventStateNotify = 4;
    public const ushort XkbIdUseCoreKbd = 0x100;
    public const uint XkbPerClientDetectableAutoRepeat = 1;

    public const ushort PresentCompleteNotify = 1;
    public const uint PresentEventMaskCompleteNotify = 2;
    public const byte PresentCompleteKindNotifyMsc = 1;
}
