// Prints, from the Windows SDK headers, what the hand-written C# bindings of Fuju.Windows assume: the
// vtable slot of every COM method, the interface identifiers, the constants and the struct layouts.
// Built and run by Interop/AbiProbe.targets; Interop/AbiTests.cs compares the output with the C# side.
//
// abi_generated.inc is written from the C# sources at build time (one CHECK_SLOT, CHECK_IID or
// CHECK_CONST per C# constant), so every constant the C# code declares is checked. The struct section
// below is hand-written; AbiTests.cs holds the matching C# table and fails if either side lists a
// struct or field the other does not.
//
// Slots are found without knowing anything about the headers' layout: each method is called through a
// member function pointer on a fake object whose vtable entry N is a function that records N. On x64
// there is one calling convention and the caller cleans up the stack, so the recording function can
// ignore the arguments it is called with.
#define NOMINMAX
#include <windows.h>
#include <imm.h>
#include <dwmapi.h>
#include <psapi.h>
#include <d3d11.h>
#include <d3d11_1.h>
#include <d3d11shader.h>
#include <dxgi1_3.h>
#include <dcomp.h>
#include <shellscalingapi.h>
#include <dwrite_3.h>
#include <d2d1_3.h>
#include <shobjidl.h>
#include <shlobj.h>
#include <shellapi.h>
#include <wincodec.h>
#include <propidl.h>
#include <d2d1effects.h>
#include <windows.foundation.h>
#include <windows.ui.composition.h>
#include <windows.ui.composition.interop.h>
#include <windows.graphics.effects.interop.h>
#include <windows.data.xml.dom.h>
#include <windows.ui.notifications.h>
#include <notificationactivationcallback.h>
#include <array>
#include <cstddef>
#include <cstdio>
#include <type_traits>
#include <utility>

static int g_slot = -1;
template <int N> static void Record() { g_slot = N; }

template <std::size_t... I>
static std::array<void*, sizeof...(I)> MakeTable(std::index_sequence<I...>) { return { reinterpret_cast<void*>(&Record<(int)I>)... }; }
static std::array<void*, 256> g_table = MakeTable(std::make_index_sequence<256>{});
struct Fake { void** vtbl; };
static Fake g_fake = { g_table.data() };

template <class T> static T Make()
{
    static std::remove_cv_t<std::remove_reference_t<T>> value{};
    return value;
}

template <class C, class R, class... A>
static int SlotOf(R (STDMETHODCALLTYPE C::*method)(A...))
{
    g_slot = -1;
    C* object = reinterpret_cast<C*>(&g_fake);
    (object->*method)(Make<A>()...);
    return g_slot;
}

static void PrintIid(const char* name, const GUID& g)
{
    std::printf("iid_%s %08lx-%04x-%04x-%02x%02x-%02x%02x%02x%02x%02x%02x\n", name, g.Data1, g.Data2, g.Data3,
        g.Data4[0], g.Data4[1], g.Data4[2], g.Data4[3], g.Data4[4], g.Data4[5], g.Data4[6], g.Data4[7]);
}

#define CHECK_SLOT(I, M) std::printf("slot_%s_%s %d\n", #I, #M, SlotOf(&I::M))
// An overloaded method: the result and argument types, from the C# constant's "// overload" comment, select it.
#define CHECK_SLOT_OVERLOAD(I, M, R, ...) std::printf("slot_%s_%s %d\n", #I, #M, SlotOf(static_cast<R (STDMETHODCALLTYPE I::*)(__VA_ARGS__)>(&I::M)))
// A class identifier the headers declare only as a CLSID_ constant, not as a coclass with a uuid, is checked through
// a tag type whose Uuid specialisation returns that constant (below the macros).
template <class T> static GUID Uuid() { return __uuidof(T); }
#define CHECK_IID(I) PrintIid(#I, Uuid<I>())
#define CHECK_GUID(G) PrintIid(#G, G)
#define CHECK_CONST(N) std::printf("const_%s %lld\n", #N, (long long)(N))
#define SIZE(T) std::printf("sizeof_%s %d\n", #T, (int)sizeof(T))
#define OFFSET(T, F, NAME) std::printf("offsetof_%s_%s %d\n", #T, NAME, (int)offsetof(T, F))

#pragma comment(lib, "uuid.lib")
#pragma comment(lib, "dxguid.lib")

// The runtime interfaces of the popup material (src/Fuju.Windows/Interop/Composition.cs), by their unqualified names.
using namespace ABI::Windows::Foundation;
using namespace ABI::Windows::UI::Composition;
using namespace ABI::Windows::UI::Composition::Desktop;
using namespace ABI::Windows::Graphics::Effects;
// The toast notifications (src/Fuju.Windows/Interop/Notifications.cs). The C# side names the generic
// IVectorView<ToastNotification> that GetHistoryWithId returns IToastNotificationVectorView.
using namespace ABI::Windows::UI::Notifications;
using namespace ABI::Windows::Data::Xml::Dom;
typedef __FIVectorView_1_Windows__CUI__CNotifications__CToastNotification IToastNotificationVectorView;
struct DragDropHelper;
template <> GUID Uuid<DragDropHelper>() { return CLSID_DragDropHelper; }

int main()
{
#include "abi_generated.inc"

    // Win32 (src/Fuju.Windows/Interop/User32.cs).
    SIZE(POINT);
    SIZE(RECT);
    SIZE(WNDCLASSEXW);
    OFFSET(WNDCLASSEXW, lpfnWndProc, "WndProc");
    OFFSET(WNDCLASSEXW, hInstance, "Instance");
    OFFSET(WNDCLASSEXW, hCursor, "Cursor");
    OFFSET(WNDCLASSEXW, lpszClassName, "ClassName");
    OFFSET(WNDCLASSEXW, hIconSm, "SmallIcon");
    SIZE(MSG);
    OFFSET(MSG, message, "Message");
    OFFSET(MSG, lParam, "LParam");
    OFFSET(MSG, pt, "Point");
    SIZE(TRACKMOUSEEVENT);
    OFFSET(TRACKMOUSEEVENT, hwndTrack, "Window");
    OFFSET(TRACKMOUSEEVENT, dwHoverTime, "HoverTime");
    SIZE(MONITORINFO);
    OFFSET(MONITORINFO, rcWork, "Work");
    OFFSET(MONITORINFO, dwFlags, "Flags");
    SIZE(PAINTSTRUCT);
    OFFSET(PAINTSTRUCT, rcPaint, "Paint");
    OFFSET(PAINTSTRUCT, rgbReserved, "Reserved");
    OFFSET(CREATESTRUCTW, lpCreateParams, "CreateParams");
    SIZE(MENUITEMINFOW);
    OFFSET(MENUITEMINFOW, fMask, "Mask");
    OFFSET(MENUITEMINFOW, fType, "Type");
    OFFSET(MENUITEMINFOW, fState, "State");
    OFFSET(MENUITEMINFOW, wID, "Id");
    OFFSET(MENUITEMINFOW, hSubMenu, "SubMenu");
    OFFSET(MENUITEMINFOW, dwItemData, "ItemData");
    OFFSET(MENUITEMINFOW, dwTypeData, "TypeData");
    OFFSET(MENUITEMINFOW, cch, "Length");
    OFFSET(MENUITEMINFOW, hbmpItem, "ItemBitmap");
    SIZE(RTL_OSVERSIONINFOW);
    OFFSET(RTL_OSVERSIONINFOW, dwBuildNumber, "BuildNumber");
    OFFSET(RTL_OSVERSIONINFOW, szCSDVersion, "CSDVersion");
    SIZE(INPUT_MESSAGE_SOURCE);
    OFFSET(INPUT_MESSAGE_SOURCE, originId, "OriginId");
    SIZE(MINMAXINFO);
    OFFSET(MINMAXINFO, ptMinTrackSize, "MinTrackSize");
    OFFSET(MINMAXINFO, ptMaxTrackSize, "MaxTrackSize");
    SIZE(WINDOWPLACEMENT);
    OFFSET(WINDOWPLACEMENT, showCmd, "ShowCmd");
    OFFSET(WINDOWPLACEMENT, rcNormalPosition, "NormalPosition");
    SIZE(NCCALCSIZE_PARAMS);
    OFFSET(NCCALCSIZE_PARAMS, lppos, "Position");
    SIZE(MARGINS);
    OFFSET(MARGINS, cyTopHeight, "Top");
    SIZE(HIGHCONTRASTW);
    OFFSET(HIGHCONTRASTW, dwFlags, "Flags");
    OFFSET(HIGHCONTRASTW, lpszDefaultScheme, "DefaultScheme");

    // IMM32 (src/Fuju.Windows/Interop/Imm32.cs).
    SIZE(COMPOSITIONFORM);
    OFFSET(COMPOSITIONFORM, ptCurrentPos, "CurrentPos");
    OFFSET(COMPOSITIONFORM, rcArea, "Area");
    SIZE(CANDIDATEFORM);
    OFFSET(CANDIDATEFORM, dwStyle, "Style");
    OFFSET(CANDIDATEFORM, ptCurrentPos, "CurrentPos");
    OFFSET(CANDIDATEFORM, rcArea, "Area");
    SIZE(IMECHARPOSITION);
    OFFSET(IMECHARPOSITION, pt, "Point");
    OFFSET(IMECHARPOSITION, cLineHeight, "LineHeight");
    OFFSET(IMECHARPOSITION, rcDocument, "Document");

    // DirectWrite and the GDI structs the text system reads (src/Fuju.Windows/Typography/Interop/DWriteTypes.cs).
    SIZE(D2D1_POINT_2F);
    SIZE(DWRITE_GLYPH_OFFSET);
    OFFSET(DWRITE_GLYPH_OFFSET, ascenderOffset, "AscenderOffset");
    SIZE(DWRITE_GLYPH_RUN);
    OFFSET(DWRITE_GLYPH_RUN, fontEmSize, "FontEmSize");
    OFFSET(DWRITE_GLYPH_RUN, glyphCount, "GlyphCount");
    OFFSET(DWRITE_GLYPH_RUN, glyphIndices, "GlyphIndices");
    OFFSET(DWRITE_GLYPH_RUN, glyphAdvances, "GlyphAdvances");
    OFFSET(DWRITE_GLYPH_RUN, glyphOffsets, "GlyphOffsets");
    OFFSET(DWRITE_GLYPH_RUN, isSideways, "IsSideways");
    OFFSET(DWRITE_GLYPH_RUN, bidiLevel, "BidiLevel");
    SIZE(DWRITE_GLYPH_RUN_DESCRIPTION);
    OFFSET(DWRITE_GLYPH_RUN_DESCRIPTION, string, "String");
    OFFSET(DWRITE_GLYPH_RUN_DESCRIPTION, stringLength, "StringLength");
    OFFSET(DWRITE_GLYPH_RUN_DESCRIPTION, clusterMap, "ClusterMap");
    OFFSET(DWRITE_GLYPH_RUN_DESCRIPTION, textPosition, "TextPosition");
    SIZE(DWRITE_FONT_METRICS);
    OFFSET(DWRITE_FONT_METRICS, ascent, "Ascent");
    OFFSET(DWRITE_FONT_METRICS, descent, "Descent");
    OFFSET(DWRITE_FONT_METRICS, lineGap, "LineGap");
    OFFSET(DWRITE_FONT_METRICS, capHeight, "CapHeight");
    OFFSET(DWRITE_FONT_METRICS, xHeight, "XHeight");
    OFFSET(DWRITE_FONT_METRICS, strikethroughThickness, "StrikethroughThickness");
    SIZE(DWRITE_GLYPH_METRICS);
    OFFSET(DWRITE_GLYPH_METRICS, advanceWidth, "AdvanceWidth");
    OFFSET(DWRITE_GLYPH_METRICS, rightSideBearing, "RightSideBearing");
    OFFSET(DWRITE_GLYPH_METRICS, verticalOriginY, "VerticalOriginY");
    SIZE(DWRITE_MATRIX);
    OFFSET(DWRITE_MATRIX, dx, "Dx");
    SIZE(DWRITE_PAINT_ELEMENT);
    SIZE(DWRITE_COLOR_GLYPH_RUN1);
    OFFSET(DWRITE_COLOR_GLYPH_RUN1, paletteIndex, "PaletteIndex");
    OFFSET(DWRITE_COLOR_GLYPH_RUN1, glyphImageFormat, "GlyphImageFormat");
    SIZE(D2D1_RENDER_TARGET_PROPERTIES);
    OFFSET(D2D1_RENDER_TARGET_PROPERTIES, dpiX, "DpiX");
    OFFSET(D2D1_RENDER_TARGET_PROPERTIES, minLevel, "MinLevel");
    SIZE(D2D1_COLOR_F);
    SIZE(D2D_RECT_F);
    SIZE(DWRITE_TEXT_RANGE);
    OFFSET(DWRITE_TEXT_RANGE, length, "Length");
    SIZE(DWRITE_TEXT_METRICS);
    OFFSET(DWRITE_TEXT_METRICS, widthIncludingTrailingWhitespace, "WidthIncludingTrailingWhitespace");
    OFFSET(DWRITE_TEXT_METRICS, lineCount, "LineCount");
    SIZE(LOGFONTW);
    OFFSET(LOGFONTW, lfFaceName, "FaceName");
    SIZE(NONCLIENTMETRICSW);
    OFFSET(NONCLIENTMETRICSW, lfMessageFont, "MessageFont");
    OFFSET(NONCLIENTMETRICSW, iPaddedBorderWidth, "PaddedBorderWidth");

    // Used by the tests (tests/Fuju.Windows.Tests/Typography/TextTestSupport.cs).
    SIZE(PROCESS_MEMORY_COUNTERS_EX);
    OFFSET(PROCESS_MEMORY_COUNTERS_EX, PagefileUsage, "PagefileUsage");
    OFFSET(PROCESS_MEMORY_COUNTERS_EX, PrivateUsage, "PrivateUsage");

    // DXGI and Direct3D 11 (src/Fuju.Windows/Direct3D/D3D11Types.cs).
    SIZE(DXGI_SAMPLE_DESC);
    SIZE(DXGI_ADAPTER_DESC1);
    OFFSET(DXGI_ADAPTER_DESC1, VendorId, "VendorId");
    OFFSET(DXGI_ADAPTER_DESC1, DedicatedVideoMemory, "DedicatedVideoMemory");
    OFFSET(DXGI_ADAPTER_DESC1, AdapterLuid, "AdapterLuid");
    OFFSET(DXGI_ADAPTER_DESC1, Flags, "Flags");
    SIZE(DXGI_SWAP_CHAIN_DESC1);
    OFFSET(DXGI_SWAP_CHAIN_DESC1, SampleDesc, "SampleDesc");
    OFFSET(DXGI_SWAP_CHAIN_DESC1, BufferUsage, "BufferUsage");
    OFFSET(DXGI_SWAP_CHAIN_DESC1, Flags, "Flags");
    SIZE(DXGI_FRAME_STATISTICS);
    OFFSET(DXGI_FRAME_STATISTICS, SyncQPCTime, "SyncQPCTime");
    SIZE(D3D11_BUFFER_DESC);
    OFFSET(D3D11_BUFFER_DESC, StructureByteStride, "StructureByteStride");
    SIZE(D3D11_SUBRESOURCE_DATA);
    OFFSET(D3D11_SUBRESOURCE_DATA, SysMemPitch, "SysMemPitch");
    SIZE(D3D11_TEXTURE2D_DESC);
    OFFSET(D3D11_TEXTURE2D_DESC, SampleDesc, "SampleDesc");
    OFFSET(D3D11_TEXTURE2D_DESC, Usage, "Usage");
    OFFSET(D3D11_TEXTURE2D_DESC, MiscFlags, "MiscFlags");
    SIZE(D3D11_SHADER_RESOURCE_VIEW_DESC);
    OFFSET(D3D11_SHADER_RESOURCE_VIEW_DESC, Buffer.FirstElement, "BufferFirstElement");
    OFFSET(D3D11_SHADER_RESOURCE_VIEW_DESC, Buffer.NumElements, "BufferNumElements");
    SIZE(D3D11_INPUT_ELEMENT_DESC);
    OFFSET(D3D11_INPUT_ELEMENT_DESC, SemanticIndex, "SemanticIndex");
    OFFSET(D3D11_INPUT_ELEMENT_DESC, InputSlotClass, "InputSlotClass");
    OFFSET(D3D11_INPUT_ELEMENT_DESC, InstanceDataStepRate, "InstanceDataStepRate");
    SIZE(D3D11_RENDER_TARGET_BLEND_DESC);
    OFFSET(D3D11_RENDER_TARGET_BLEND_DESC, RenderTargetWriteMask, "RenderTargetWriteMask");
    SIZE(D3D11_BLEND_DESC);
    OFFSET(D3D11_BLEND_DESC, RenderTarget, "RenderTarget");
    SIZE(D3D11_RASTERIZER_DESC);
    OFFSET(D3D11_RASTERIZER_DESC, DepthBiasClamp, "DepthBiasClamp");
    OFFSET(D3D11_RASTERIZER_DESC, AntialiasedLineEnable, "AntialiasedLineEnable");
    SIZE(D3D11_VIEWPORT);
    SIZE(D3D11_MAPPED_SUBRESOURCE);
    OFFSET(D3D11_MAPPED_SUBRESOURCE, RowPitch, "RowPitch");
    SIZE(D3D11_BOX);

    // WIC (src/Fuju.Windows/Interop/Wic.cs).
    SIZE(PROPVARIANT);
    OFFSET(PROPVARIANT, vt, "Vt");
    OFFSET(PROPVARIANT, uiVal, "Value");
    OFFSET(PROPVARIANT, caub.cElems, "VectorCount");
    OFFSET(PROPVARIANT, caub.pElems, "VectorElements");
    SIZE(WICRect);
    OFFSET(WICRect, Height, "Height");
    SIZE(D3D11_SAMPLER_DESC);
    OFFSET(D3D11_SAMPLER_DESC, ComparisonFunc, "ComparisonFunc");
    OFFSET(D3D11_SAMPLER_DESC, BorderColor, "BorderColor");
    OFFSET(D3D11_SAMPLER_DESC, MaxLOD, "MaxLOD");

    // Shader reflection, used by the tests (tests/Fuju.Windows.Tests/Interop/ShaderReflection.cs).
    SIZE(D3D11_SHADER_BUFFER_DESC);
    OFFSET(D3D11_SHADER_BUFFER_DESC, Size, "Size");
    SIZE(D3D11_SHADER_VARIABLE_DESC);
    OFFSET(D3D11_SHADER_VARIABLE_DESC, DefaultValue, "DefaultValue");
    OFFSET(D3D11_SHADER_VARIABLE_DESC, SamplerSize, "SamplerSize");
    SIZE(D3D11_SHADER_TYPE_DESC);
    OFFSET(D3D11_SHADER_TYPE_DESC, Offset, "Offset");
    OFFSET(D3D11_SHADER_TYPE_DESC, Name, "Name");
    SIZE(D3D11_SHADER_INPUT_BIND_DESC);
    OFFSET(D3D11_SHADER_INPUT_BIND_DESC, BindPoint, "BindPoint");
    OFFSET(D3D11_SHADER_INPUT_BIND_DESC, NumSamples, "NumSamples");

    // OLE drag and drop and the file dialogs (src/Fuju.Windows/Interop/Ole.cs).
    SIZE(FORMATETC);
    OFFSET(FORMATETC, ptd, "TargetDevice");
    OFFSET(FORMATETC, dwAspect, "Aspect");
    OFFSET(FORMATETC, lindex, "Index");
    OFFSET(FORMATETC, tymed, "Tymed");
    SIZE(STGMEDIUM);
    OFFSET(STGMEDIUM, hGlobal, "Handle");
    OFFSET(STGMEDIUM, pUnkForRelease, "UnknownForRelease");
    SIZE(COMDLG_FILTERSPEC);
    OFFSET(COMDLG_FILTERSPEC, pszSpec, "Spec");
    SIZE(DROPFILES);
    OFFSET(DROPFILES, pt, "Point");
    OFFSET(DROPFILES, fWide, "Wide");
    SIZE(SHDRAGIMAGE);
    OFFSET(SHDRAGIMAGE, ptOffset, "Offset");
    OFFSET(SHDRAGIMAGE, hbmpDragImage, "Bitmap");
    OFFSET(SHDRAGIMAGE, crColorKey, "ColorKey");
    SIZE(BITMAPINFOHEADER);
    OFFSET(BITMAPINFOHEADER, biBitCount, "BitCount");
    OFFSET(BITMAPINFOHEADER, biClrImportant, "ClrImportant");

    // The notification area (src/Fuju.Windows/Interop/Shell32.cs).
    SIZE(NOTIFYICONDATAW);
    OFFSET(NOTIFYICONDATAW, hWnd, "Window");
    OFFSET(NOTIFYICONDATAW, uID, "Id");
    OFFSET(NOTIFYICONDATAW, uFlags, "Flags");
    OFFSET(NOTIFYICONDATAW, uCallbackMessage, "CallbackMessage");
    OFFSET(NOTIFYICONDATAW, hIcon, "Icon");
    OFFSET(NOTIFYICONDATAW, szTip, "Tip");
    OFFSET(NOTIFYICONDATAW, dwState, "State");
    OFFSET(NOTIFYICONDATAW, szInfo, "Info");
    OFFSET(NOTIFYICONDATAW, uVersion, "Version");
    OFFSET(NOTIFYICONDATAW, szInfoTitle, "InfoTitle");
    OFFSET(NOTIFYICONDATAW, dwInfoFlags, "InfoFlags");
    OFFSET(NOTIFYICONDATAW, guidItem, "GuidItem");
    OFFSET(NOTIFYICONDATAW, hBalloonIcon, "BalloonIcon");
    SIZE(ICONINFO);
    OFFSET(ICONINFO, xHotspot, "HotspotX");
    OFFSET(ICONINFO, hbmMask, "Mask");
    OFFSET(ICONINFO, hbmColor, "Color");
    return 0;
}
