using Fuju.Linux.X11.Interop;

namespace Fuju.Linux.Tests.Interop;

// The X11 bindings (src/Fuju.Linux/X11/Interop) against the xcb_* section of abi_probe.c.
public sealed unsafe partial class AbiTests
{
    static partial void X11Declarations(Table t)
    {
        {
            XcbGenericEvent v = default;
            t.Size<XcbGenericEvent>("xcb_generic_event");
            t.Offset("xcb_generic_event_sequence", &v, &v.Sequence);
            t.Offset("xcb_generic_event_full_sequence", &v, &v.FullSequence);
        }
        {
            XcbGeGenericEvent v = default;
            t.Size<XcbGeGenericEvent>("xcb_ge_generic_event");
            t.Offset("xcb_ge_generic_event_extension", &v, &v.Extension);
            t.Offset("xcb_ge_generic_event_length", &v, &v.Length);
            t.Offset("xcb_ge_generic_event_event_type", &v, &v.EventType);
            t.Offset("xcb_ge_generic_event_full_sequence", &v, &v.FullSequence);
        }
        {
            XcbKeyPressEvent v = default;
            t.Size<XcbKeyPressEvent>("xcb_key_press_event");
            t.Offset("xcb_key_press_event_detail", &v, &v.Detail);
            t.Offset("xcb_key_press_event_time", &v, &v.Time);
            t.Offset("xcb_key_press_event_root", &v, &v.Root);
            t.Offset("xcb_key_press_event_event", &v, &v.Event);
            t.Offset("xcb_key_press_event_child", &v, &v.Child);
            t.Offset("xcb_key_press_event_root_x", &v, &v.RootX);
            t.Offset("xcb_key_press_event_event_x", &v, &v.EventX);
            t.Offset("xcb_key_press_event_event_y", &v, &v.EventY);
            t.Offset("xcb_key_press_event_state", &v, &v.State);
            t.Offset("xcb_key_press_event_same_screen", &v, &v.SameScreen);
        }
        {
            XcbFocusInEvent v = default;
            t.Size<XcbFocusInEvent>("xcb_focus_in_event");
            t.Offset("xcb_focus_in_event_detail", &v, &v.Detail);
            t.Offset("xcb_focus_in_event_event", &v, &v.Event);
            t.Offset("xcb_focus_in_event_mode", &v, &v.Mode);
        }
        {
            XcbConfigureNotifyEvent v = default;
            t.Size<XcbConfigureNotifyEvent>("xcb_configure_notify_event");
            t.Offset("xcb_configure_notify_event_event", &v, &v.Event);
            t.Offset("xcb_configure_notify_event_window", &v, &v.Window);
            t.Offset("xcb_configure_notify_event_x", &v, &v.X);
            t.Offset("xcb_configure_notify_event_y", &v, &v.Y);
            t.Offset("xcb_configure_notify_event_width", &v, &v.Width);
            t.Offset("xcb_configure_notify_event_height", &v, &v.Height);
            t.Offset("xcb_configure_notify_event_override_redirect", &v, &v.OverrideRedirect);
        }
        {
            XcbClientMessageEvent v = default;
            t.Size<XcbClientMessageEvent>("xcb_client_message_event");
            t.Offset("xcb_client_message_event_format", &v, &v.Format);
            t.Offset("xcb_client_message_event_window", &v, &v.Window);
            t.Offset("xcb_client_message_event_type", &v, &v.Type);
            t.Offset("xcb_client_message_event_data", &v, v.Data32);
        }
        {
            XcbPropertyNotifyEvent v = default;
            t.Size<XcbPropertyNotifyEvent>("xcb_property_notify_event");
            t.Offset("xcb_property_notify_event_window", &v, &v.Window);
            t.Offset("xcb_property_notify_event_atom", &v, &v.Atom);
            t.Offset("xcb_property_notify_event_time", &v, &v.Time);
            t.Offset("xcb_property_notify_event_state", &v, &v.State);
        }
        {
            XcbSelectionRequestEvent v = default;
            t.Size<XcbSelectionRequestEvent>("xcb_selection_request_event");
            t.Offset("xcb_selection_request_event_time", &v, &v.Time);
            t.Offset("xcb_selection_request_event_owner", &v, &v.Owner);
            t.Offset("xcb_selection_request_event_requestor", &v, &v.Requestor);
            t.Offset("xcb_selection_request_event_selection", &v, &v.Selection);
            t.Offset("xcb_selection_request_event_target", &v, &v.Target);
            t.Offset("xcb_selection_request_event_property", &v, &v.Property);
        }
        {
            XcbSelectionNotifyEvent v = default;
            t.Size<XcbSelectionNotifyEvent>("xcb_selection_notify_event");
            t.Offset("xcb_selection_notify_event_time", &v, &v.Time);
            t.Offset("xcb_selection_notify_event_requestor", &v, &v.Requestor);
            t.Offset("xcb_selection_notify_event_selection", &v, &v.Selection);
            t.Offset("xcb_selection_notify_event_target", &v, &v.Target);
            t.Offset("xcb_selection_notify_event_property", &v, &v.Property);
        }
        {
            XcbSelectionClearEvent v = default;
            t.Size<XcbSelectionClearEvent>("xcb_selection_clear_event");
            t.Offset("xcb_selection_clear_event_time", &v, &v.Time);
            t.Offset("xcb_selection_clear_event_owner", &v, &v.Owner);
            t.Offset("xcb_selection_clear_event_selection", &v, &v.Selection);
        }
        {
            XcbScreen v = default;
            t.Size<XcbScreen>("xcb_screen");
            t.Offset("xcb_screen_default_colormap", &v, &v.DefaultColormap);
            t.Offset("xcb_screen_white_pixel", &v, &v.WhitePixel);
            t.Offset("xcb_screen_black_pixel", &v, &v.BlackPixel);
            t.Offset("xcb_screen_width_in_pixels", &v, &v.WidthInPixels);
            t.Offset("xcb_screen_height_in_pixels", &v, &v.HeightInPixels);
            t.Offset("xcb_screen_root_visual", &v, &v.RootVisual);
            t.Offset("xcb_screen_root_depth", &v, &v.RootDepth);
        }
        {
            XcbScreenIterator v = default;
            t.Size<XcbScreenIterator>("xcb_screen_iterator");
            t.Offset("xcb_screen_iterator_rem", &v, &v.Rem);
            t.Offset("xcb_screen_iterator_index", &v, &v.Index);
        }
        {
            XcbQueryExtensionReply v = default;
            t.Size<XcbQueryExtensionReply>("xcb_query_extension_reply");
            t.Offset("xcb_query_extension_reply_present", &v, &v.Present);
            t.Offset("xcb_query_extension_reply_major_opcode", &v, &v.MajorOpcode);
            t.Offset("xcb_query_extension_reply_first_event", &v, &v.FirstEvent);
            t.Offset("xcb_query_extension_reply_first_error", &v, &v.FirstError);
        }
        {
            XcbInternAtomReply v = default;
            t.Size<XcbInternAtomReply>("xcb_intern_atom_reply");
            t.Offset("xcb_intern_atom_reply_atom", &v, &v.Atom);
        }
        {
            XcbGetSelectionOwnerReply v = default;
            t.Size<XcbGetSelectionOwnerReply>("xcb_get_selection_owner_reply");
            t.Offset("xcb_get_selection_owner_reply_owner", &v, &v.Owner);
        }
        {
            XcbGetPropertyReply v = default;
            t.Size<XcbGetPropertyReply>("xcb_get_property_reply");
            t.Offset("xcb_get_property_reply_format", &v, &v.Format);
            t.Offset("xcb_get_property_reply_type", &v, &v.Type);
            t.Offset("xcb_get_property_reply_bytes_after", &v, &v.BytesAfter);
            t.Offset("xcb_get_property_reply_value_len", &v, &v.ValueLength);
        }
        {
            XcbGenericError v = default;
            t.Size<XcbGenericError>("xcb_generic_error");
            t.Offset("xcb_generic_error_error_code", &v, &v.ErrorCode);
            t.Offset("xcb_generic_error_resource_id", &v, &v.ResourceId);
            t.Offset("xcb_generic_error_minor_code", &v, &v.MinorCode);
            t.Offset("xcb_generic_error_major_code", &v, &v.MajorCode);
        }
        {
            XcbSyncInt64 v = default;
            t.Size<XcbSyncInt64>("xcb_sync_int64");
            t.Offset("xcb_sync_int64_lo", &v, &v.Lo);
        }
        {
            XiDeviceEvent v = default;
            t.Size<XiDeviceEvent>("xcb_input_button_press_event");
            t.Offset("xcb_input_button_press_event_event_type", &v, &v.EventType);
            t.Offset("xcb_input_button_press_event_deviceid", &v, &v.DeviceId);
            t.Offset("xcb_input_button_press_event_time", &v, &v.Time);
            t.Offset("xcb_input_button_press_event_detail", &v, &v.Detail);
            t.Offset("xcb_input_button_press_event_root", &v, &v.Root);
            t.Offset("xcb_input_button_press_event_event", &v, &v.Event);
            t.Offset("xcb_input_button_press_event_child", &v, &v.Child);
            t.Offset("xcb_input_button_press_event_full_sequence", &v, &v.FullSequence);
            t.Offset("xcb_input_button_press_event_root_x", &v, &v.RootX);
            t.Offset("xcb_input_button_press_event_root_y", &v, &v.RootY);
            t.Offset("xcb_input_button_press_event_event_x", &v, &v.EventX);
            t.Offset("xcb_input_button_press_event_event_y", &v, &v.EventY);
            t.Offset("xcb_input_button_press_event_buttons_len", &v, &v.ButtonsLen);
            t.Offset("xcb_input_button_press_event_valuators_len", &v, &v.ValuatorsLen);
            t.Offset("xcb_input_button_press_event_sourceid", &v, &v.SourceId);
            t.Offset("xcb_input_button_press_event_flags", &v, &v.Flags);
            t.Offset("xcb_input_button_press_event_mods.base", &v, &v.ModsBase);
            t.Offset("xcb_input_button_press_event_mods.effective", &v, &v.ModsEffective);
        }
        {
            XiEnterEvent v = default;
            t.Size<XiEnterEvent>("xcb_input_enter_event");
            t.Offset("xcb_input_enter_event_event_type", &v, &v.EventType);
            t.Offset("xcb_input_enter_event_deviceid", &v, &v.DeviceId);
            t.Offset("xcb_input_enter_event_time", &v, &v.Time);
            t.Offset("xcb_input_enter_event_sourceid", &v, &v.SourceId);
            t.Offset("xcb_input_enter_event_mode", &v, &v.Mode);
            t.Offset("xcb_input_enter_event_detail", &v, &v.Detail);
            t.Offset("xcb_input_enter_event_event", &v, &v.Event);
            t.Offset("xcb_input_enter_event_event_x", &v, &v.EventX);
            t.Offset("xcb_input_enter_event_event_y", &v, &v.EventY);
        }
        {
            XiDeviceChangedEvent v = default;
            t.Size<XiDeviceChangedEvent>("xcb_input_device_changed_event");
            t.Offset("xcb_input_device_changed_event_event_type", &v, &v.EventType);
            t.Offset("xcb_input_device_changed_event_deviceid", &v, &v.DeviceId);
            t.Offset("xcb_input_device_changed_event_num_classes", &v, &v.NumClasses);
            t.Offset("xcb_input_device_changed_event_sourceid", &v, &v.SourceId);
            t.Offset("xcb_input_device_changed_event_reason", &v, &v.Reason);
        }
        {
            XiEventMask v = default;
            t.Size<XiEventMask>("xcb_input_event_mask");
            t.Offset("xcb_input_event_mask_mask_len", &v, &v.MaskLen);
        }
        {
            XiFp3232 v = default;
            t.Size<XiFp3232>("xcb_input_fp3232");
            t.Offset("xcb_input_fp3232_frac", &v, &v.Frac);
        }
        {
            XiDeviceInfo v = default;
            t.Size<XiDeviceInfo>("xcb_input_xi_device_info");
            t.Offset("xcb_input_xi_device_info_type", &v, &v.Type);
            t.Offset("xcb_input_xi_device_info_attachment", &v, &v.Attachment);
            t.Offset("xcb_input_xi_device_info_num_classes", &v, &v.NumClasses);
            t.Offset("xcb_input_xi_device_info_name_len", &v, &v.NameLen);
            t.Offset("xcb_input_xi_device_info_enabled", &v, &v.Enabled);
        }
        {
            XiDeviceClass v = default;
            t.Size<XiDeviceClass>("xcb_input_device_class");
            t.Offset("xcb_input_device_class_len", &v, &v.Len);
            t.Offset("xcb_input_device_class_sourceid", &v, &v.SourceId);
        }
        {
            XiValuatorClass v = default;
            t.Size<XiValuatorClass>("xcb_input_valuator_class");
            t.Offset("xcb_input_valuator_class_number", &v, &v.Number);
            t.Offset("xcb_input_valuator_class_label", &v, &v.Label);
            t.Offset("xcb_input_valuator_class_min", &v, &v.Min);
            t.Offset("xcb_input_valuator_class_max", &v, &v.Max);
            t.Offset("xcb_input_valuator_class_value", &v, &v.Value);
            t.Offset("xcb_input_valuator_class_resolution", &v, &v.Resolution);
            t.Offset("xcb_input_valuator_class_mode", &v, &v.Mode);
        }
        {
            XiScrollClass v = default;
            t.Size<XiScrollClass>("xcb_input_scroll_class");
            t.Offset("xcb_input_scroll_class_number", &v, &v.Number);
            t.Offset("xcb_input_scroll_class_scroll_type", &v, &v.ScrollType);
            t.Offset("xcb_input_scroll_class_flags", &v, &v.Flags);
            t.Offset("xcb_input_scroll_class_increment", &v, &v.Increment);
        }
        {
            XkbStateNotifyEvent v = default;
            t.Size<XkbStateNotifyEvent>("xcb_xkb_state_notify_event");
            t.Offset("xcb_xkb_state_notify_event_xkbType", &v, &v.XkbType);
            t.Offset("xcb_xkb_state_notify_event_time", &v, &v.Time);
            t.Offset("xcb_xkb_state_notify_event_deviceID", &v, &v.DeviceId);
            t.Offset("xcb_xkb_state_notify_event_mods", &v, &v.Mods);
            t.Offset("xcb_xkb_state_notify_event_baseMods", &v, &v.BaseMods);
            t.Offset("xcb_xkb_state_notify_event_latchedMods", &v, &v.LatchedMods);
            t.Offset("xcb_xkb_state_notify_event_lockedMods", &v, &v.LockedMods);
            t.Offset("xcb_xkb_state_notify_event_group", &v, &v.Group);
            t.Offset("xcb_xkb_state_notify_event_baseGroup", &v, &v.BaseGroup);
            t.Offset("xcb_xkb_state_notify_event_latchedGroup", &v, &v.LatchedGroup);
            t.Offset("xcb_xkb_state_notify_event_lockedGroup", &v, &v.LockedGroup);
        }
        {
            PresentCompleteNotifyEvent v = default;
            t.Size<PresentCompleteNotifyEvent>("xcb_present_complete_notify_event");
            t.Offset("xcb_present_complete_notify_event_event_type", &v, &v.EventType);
            t.Offset("xcb_present_complete_notify_event_kind", &v, &v.Kind);
            t.Offset("xcb_present_complete_notify_event_mode", &v, &v.Mode);
            t.Offset("xcb_present_complete_notify_event_event", &v, &v.Event);
            t.Offset("xcb_present_complete_notify_event_window", &v, &v.Window);
            t.Offset("xcb_present_complete_notify_event_serial", &v, &v.Serial);
            t.Offset("xcb_present_complete_notify_event_ust", &v, &v.Ust);
            t.Offset("xcb_present_complete_notify_event_full_sequence", &v, &v.FullSequence);
            t.Offset("xcb_present_complete_notify_event_msc", &v, &v.Msc);
        }
        {
            XiQueryDeviceReply v = default;
            t.Size<XiQueryDeviceReply>("xcb_input_xi_query_device_reply");
            t.Offset("xcb_input_xi_query_device_reply_num_infos", &v, &v.NumInfos);
        }
        t.Const("XCB_KEY_PRESS", (long)Xcb.KeyPress);
        t.Const("XCB_KEY_RELEASE", (long)Xcb.KeyRelease);
        t.Const("XCB_FOCUS_IN", (long)Xcb.FocusIn);
        t.Const("XCB_FOCUS_OUT", (long)Xcb.FocusOut);
        t.Const("XCB_EXPOSE", (long)Xcb.Expose);
        t.Const("XCB_DESTROY_NOTIFY", (long)Xcb.DestroyNotify);
        t.Const("XCB_UNMAP_NOTIFY", (long)Xcb.UnmapNotify);
        t.Const("XCB_MAP_NOTIFY", (long)Xcb.MapNotify);
        t.Const("XCB_CONFIGURE_NOTIFY", (long)Xcb.ConfigureNotify);
        t.Const("XCB_PROPERTY_NOTIFY", (long)Xcb.PropertyNotify);
        t.Const("XCB_SELECTION_CLEAR", (long)Xcb.SelectionClear);
        t.Const("XCB_SELECTION_REQUEST", (long)Xcb.SelectionRequest);
        t.Const("XCB_SELECTION_NOTIFY", (long)Xcb.SelectionNotify);
        t.Const("XCB_CLIENT_MESSAGE", (long)Xcb.ClientMessage);
        t.Const("XCB_MAPPING_NOTIFY", (long)Xcb.MappingNotify);
        t.Const("XCB_GE_GENERIC", (long)Xcb.GeGeneric);
        t.Const("XCB_EVENT_MASK_KEY_PRESS", (long)Xcb.EventMaskKeyPress);
        t.Const("XCB_EVENT_MASK_KEY_RELEASE", (long)Xcb.EventMaskKeyRelease);
        t.Const("XCB_EVENT_MASK_EXPOSURE", (long)Xcb.EventMaskExposure);
        t.Const("XCB_EVENT_MASK_STRUCTURE_NOTIFY", (long)Xcb.EventMaskStructureNotify);
        t.Const("XCB_EVENT_MASK_SUBSTRUCTURE_NOTIFY", (long)Xcb.EventMaskSubstructureNotify);
        t.Const("XCB_EVENT_MASK_SUBSTRUCTURE_REDIRECT", (long)Xcb.EventMaskSubstructureRedirect);
        t.Const("XCB_EVENT_MASK_FOCUS_CHANGE", (long)Xcb.EventMaskFocusChange);
        t.Const("XCB_EVENT_MASK_PROPERTY_CHANGE", (long)Xcb.EventMaskPropertyChange);
        t.Const("XCB_CW_BACK_PIXMAP", (long)Xcb.CwBackPixmap);
        t.Const("XCB_CW_BIT_GRAVITY", (long)Xcb.CwBitGravity);
        t.Const("XCB_CW_EVENT_MASK", (long)Xcb.CwEventMask);
        t.Const("XCB_CW_CURSOR", (long)Xcb.CwCursor);
        t.Const("XCB_CONFIG_WINDOW_WIDTH", (long)Xcb.ConfigWindowWidth);
        t.Const("XCB_CONFIG_WINDOW_HEIGHT", (long)Xcb.ConfigWindowHeight);
        t.Const("XCB_WINDOW_CLASS_INPUT_OUTPUT", (long)Xcb.WindowClassInputOutput);
        t.Const("XCB_WINDOW_CLASS_INPUT_ONLY", (long)Xcb.WindowClassInputOnly);
        t.Const("XCB_PROP_MODE_REPLACE", (long)Xcb.PropModeReplace);
        t.Const("XCB_PROP_MODE_APPEND", (long)Xcb.PropModeAppend);
        t.Const("XCB_ATOM_NONE", (long)Xcb.AtomNone);
        t.Const("XCB_GET_PROPERTY_TYPE_ANY", (long)Xcb.AtomAny);
        t.Const("XCB_ATOM_ATOM", (long)Xcb.AtomAtom);
        t.Const("XCB_ATOM_CARDINAL", (long)Xcb.AtomCardinal);
        t.Const("XCB_ATOM_STRING", (long)Xcb.AtomString);
        t.Const("XCB_ATOM_WINDOW", (long)Xcb.AtomWindow);
        t.Const("XCB_ATOM_WM_NAME", (long)Xcb.AtomWmName);
        t.Const("XCB_ATOM_WM_CLASS", (long)Xcb.AtomWmClass);
        t.Const("XCB_ATOM_WM_HINTS", (long)Xcb.AtomWmHints);
        t.Const("XCB_CURRENT_TIME", (long)Xcb.TimeCurrentTime);
        t.Const("XCB_PROPERTY_NEW_VALUE", (long)Xcb.PropertyNewValue);
        t.Const("XCB_PROPERTY_DELETE", (long)Xcb.PropertyDelete);
        t.Const("XCB_NOTIFY_MODE_NORMAL", (long)Xcb.NotifyModeNormal);
        t.Const("XCB_NOTIFY_MODE_WHILE_GRABBED", (long)Xcb.NotifyModeWhileGrabbed);
        t.Const("XCB_NOTIFY_DETAIL_POINTER", (long)Xcb.NotifyDetailPointer);
        t.Const("XCB_NOTIFY_DETAIL_INFERIOR", (long)Xcb.NotifyDetailInferior);
        t.Const("XCB_INPUT_FOCUS_PARENT", (long)Xcb.InputFocusParent);
        t.Const("XCBOwnsEventQueue", (long)Xcb.XcbOwnsEventQueue);
        t.Const("XCB_INPUT_DEVICE_ALL", (long)XcbExt.XiAllDevices);
        t.Const("XCB_INPUT_DEVICE_ALL_MASTER", (long)XcbExt.XiAllMasterDevices);
        t.Const("XCB_INPUT_DEVICE_CHANGED", (long)XcbExt.XiDeviceChanged);
        t.Const("XCB_INPUT_BUTTON_PRESS", (long)XcbExt.XiButtonPress);
        t.Const("XCB_INPUT_BUTTON_RELEASE", (long)XcbExt.XiButtonRelease);
        t.Const("XCB_INPUT_MOTION", (long)XcbExt.XiMotion);
        t.Const("XCB_INPUT_ENTER", (long)XcbExt.XiEnter);
        t.Const("XCB_INPUT_LEAVE", (long)XcbExt.XiLeave);
        t.Const("XCB_INPUT_TOUCH_BEGIN", (long)XcbExt.XiTouchBegin);
        t.Const("XCB_INPUT_TOUCH_UPDATE", (long)XcbExt.XiTouchUpdate);
        t.Const("XCB_INPUT_TOUCH_END", (long)XcbExt.XiTouchEnd);
        t.Const("XCB_INPUT_POINTER_EVENT_FLAGS_POINTER_EMULATED", (long)XcbExt.XiPointerEmulated);
        t.Const("XCB_INPUT_DEVICE_CLASS_TYPE_VALUATOR", (long)XcbExt.XiClassValuator);
        t.Const("XCB_INPUT_DEVICE_CLASS_TYPE_SCROLL", (long)XcbExt.XiClassScroll);
        t.Const("XCB_INPUT_SCROLL_TYPE_VERTICAL", (long)XcbExt.XiScrollTypeVertical);
        t.Const("XCB_INPUT_SCROLL_TYPE_HORIZONTAL", (long)XcbExt.XiScrollTypeHorizontal);
        t.Const("XCB_INPUT_NOTIFY_MODE_NORMAL", (long)XcbExt.XiNotifyNormal);
        t.Const("XCB_INPUT_NOTIFY_MODE_UNGRAB", (long)XcbExt.XiNotifyUngrab);
        t.Const("XCB_XKB_NEW_KEYBOARD_NOTIFY", (long)XcbExt.XkbNewKeyboardNotify);
        t.Const("XCB_XKB_MAP_NOTIFY", (long)XcbExt.XkbMapNotify);
        t.Const("XCB_XKB_STATE_NOTIFY", (long)XcbExt.XkbStateNotify);
        t.Const("XCB_XKB_EVENT_TYPE_NEW_KEYBOARD_NOTIFY", (long)XcbExt.XkbEventNewKeyboardNotify);
        t.Const("XCB_XKB_EVENT_TYPE_MAP_NOTIFY", (long)XcbExt.XkbEventMapNotify);
        t.Const("XCB_XKB_EVENT_TYPE_STATE_NOTIFY", (long)XcbExt.XkbEventStateNotify);
        t.Const("XCB_XKB_ID_USE_CORE_KBD", (long)XcbExt.XkbIdUseCoreKbd);
        t.Const("XCB_XKB_PER_CLIENT_FLAG_DETECTABLE_AUTO_REPEAT", (long)XcbExt.XkbPerClientDetectableAutoRepeat);
        t.Const("XCB_PRESENT_COMPLETE_NOTIFY", (long)XcbExt.PresentCompleteNotify);
        t.Const("XCB_PRESENT_EVENT_MASK_COMPLETE_NOTIFY", (long)XcbExt.PresentEventMaskCompleteNotify);
        t.Const("XCB_PRESENT_COMPLETE_KIND_NOTIFY_MSC", (long)XcbExt.PresentCompleteKindNotifyMsc);
        DragDropDeclarations(t);
    }

    private static void DragDropDeclarations(Table t)
    {
        {
            XcbQueryTreeReply v = default;
            t.Size<XcbQueryTreeReply>("xcb_query_tree_reply");
            t.Offset("xcb_query_tree_reply_root", &v, &v.Root);
            t.Offset("xcb_query_tree_reply_parent", &v, &v.Parent);
            t.Offset("xcb_query_tree_reply_children_len", &v, &v.ChildrenLength);
        }
        {
            XcbGetGeometryReply v = default;
            t.Size<XcbGetGeometryReply>("xcb_get_geometry_reply");
            t.Offset("xcb_get_geometry_reply_depth", &v, &v.Depth);
            t.Offset("xcb_get_geometry_reply_x", &v, &v.X);
            t.Offset("xcb_get_geometry_reply_y", &v, &v.Y);
            t.Offset("xcb_get_geometry_reply_width", &v, &v.Width);
            t.Offset("xcb_get_geometry_reply_height", &v, &v.Height);
            t.Offset("xcb_get_geometry_reply_border_width", &v, &v.BorderWidth);
        }
        {
            XcbGetWindowAttributesReply v = default;
            t.Size<XcbGetWindowAttributesReply>("xcb_get_window_attributes_reply");
            t.Offset("xcb_get_window_attributes_reply__class", &v, &v.Class);
            t.Offset("xcb_get_window_attributes_reply_map_state", &v, &v.MapState);
            t.Offset("xcb_get_window_attributes_reply_override_redirect", &v, &v.OverrideRedirect);
        }
        {
            XcbGetAtomNameReply v = default;
            t.Size<XcbGetAtomNameReply>("xcb_get_atom_name_reply");
            t.Offset("xcb_get_atom_name_reply_name_len", &v, &v.NameLength);
        }
        {
            XcbQueryPointerReply v = default;
            t.Size<XcbQueryPointerReply>("xcb_query_pointer_reply");
            t.Offset("xcb_query_pointer_reply_root_x", &v, &v.RootX);
            t.Offset("xcb_query_pointer_reply_root_y", &v, &v.RootY);
            t.Offset("xcb_query_pointer_reply_mask", &v, &v.Mask);
        }
        {
            XcbGrabReply v = default;
            t.Size<XcbGrabReply>("xcb_grab_keyboard_reply");
            t.Offset("xcb_grab_keyboard_reply_status", &v, &v.Status);
        }
        {
            XiGrabDeviceReply v = default;
            t.Size<XiGrabDeviceReply>("xcb_input_xi_grab_device_reply");
            t.Offset("xcb_input_xi_grab_device_reply_status", &v, &v.Status);
        }
        {
            XcbTranslateCoordinatesReply v = default;
            t.Size<XcbTranslateCoordinatesReply>("xcb_translate_coordinates_reply");
            t.Offset("xcb_translate_coordinates_reply_child", &v, &v.Child);
            t.Offset("xcb_translate_coordinates_reply_dst_x", &v, &v.DstX);
            t.Offset("xcb_translate_coordinates_reply_dst_y", &v, &v.DstY);
        }
        t.Const("XCB_MAP_STATE_VIEWABLE", XcbDragDrop.MapStateViewable);
        t.Const("XCB_GRAB_MODE_ASYNC", XcbDragDrop.GrabModeAsync);
        t.Const("XCB_IMAGE_FORMAT_Z_PIXMAP", XcbDragDrop.ImageFormatZPixmap);
        t.Const("XCB_BUTTON_MASK_1", XcbDragDrop.Button1Mask);
        t.Const("XCB_MOD_MASK_SHIFT", XcbDragDrop.ShiftMask);
        t.Const("XCB_MOD_MASK_CONTROL", XcbDragDrop.ControlMask);
        t.Const("XCB_MOD_MASK_1", XcbDragDrop.Mod1Mask);
        t.Const("XCB_MOD_MASK_4", XcbDragDrop.Mod4Mask);
        t.Const("XCB_INPUT_GRAB_MODE_22_ASYNC", XcbDragDrop.GrabModeAsync);
    }
}
