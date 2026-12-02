using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Typography;
using Fuju.Windows.Typography;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Tests.Interop;

/// <summary>The C# side of the struct layouts the ABI probe checks.</summary>
internal static unsafe partial class AbiExpected
{
    private static int At(void* owner, void* field) => (int)((byte*)field - (byte*)owner);

    /// <summary>Sizes and offsets of the hand-written structs, keyed like the probe's output.</summary>
    internal static Dictionary<string, int> Layouts()
    {
        WNDCLASSEXW wc = default;
        MSG msg = default;
        TRACKMOUSEEVENT track = default;
        MONITORINFO monitor = default;
        PAINTSTRUCT paint = default;
        DXGI_ADAPTER_DESC1 adapter = default;
        DXGI_SWAP_CHAIN_DESC1 swap = default;
        DXGI_FRAME_STATISTICS stats = default;
        D3D11_BUFFER_DESC buffer = default;
        D3D11_SUBRESOURCE_DATA data = default;
        D3D11_TEXTURE2D_DESC texture = default;
        D3D11_SHADER_RESOURCE_VIEW_DESC srv = default;
        D3D11_INPUT_ELEMENT_DESC element = default;
        D3D11_RENDER_TARGET_BLEND_DESC rtBlend = default;
        D3D11_BLEND_DESC blend = default;
        D3D11_RASTERIZER_DESC raster = default;
        D3D11_SAMPLER_DESC sampler = default;
        D3D11_MAPPED_SUBRESOURCE mapped = default;
        D3D11_SHADER_BUFFER_DESC bufferDesc = default;
        D3D11_SHADER_VARIABLE_DESC variable = default;
        D3D11_SHADER_TYPE_DESC type = default;
        D3D11_SHADER_INPUT_BIND_DESC bind = default;
        INPUT_MESSAGE_SOURCE source = default;
        HIGHCONTRASTW contrast = default;
        MINMAXINFO minmax = default;
        WINDOWPLACEMENT placement = default;
        NCCALCSIZE_PARAMS calc = default;
        Dwmapi.MARGINS margins = default;
        COMPOSITIONFORM composition = default;
        CANDIDATEFORM candidate = default;
        IMECHARPOSITION charPosition = default;
        DWRITE_GLYPH_OFFSET glyphOffset = default;
        DWRITE_GLYPH_RUN run = default;
        DWRITE_GLYPH_RUN_DESCRIPTION description = default;
        DWRITE_FONT_METRICS fontMetrics = default;
        DWRITE_GLYPH_METRICS glyphMetrics = default;
        DWRITE_MATRIX matrix = default;
        DWRITE_TEXT_RANGE range = default;
        D2D1_RENDER_TARGET_PROPERTIES targetProperties = default;
        DWRITE_COLOR_GLYPH_RUN1 colorRun = default;
        DWRITE_TEXT_METRICS textMetrics = default;
        LOGFONTW logFont = default;
        NONCLIENTMETRICSW nonClient = default;
        ProcessMemory.ProcessMemoryCountersEx counters = default;
        PROPVARIANT variant = default;
        WICRect wicRect = default;
        MENUITEMINFOW menuItem = default;
        RTL_OSVERSIONINFOW version = default;

        Dictionary<string, int> layouts = new()
        {
            ["sizeof_INPUT_MESSAGE_SOURCE"] = sizeof(INPUT_MESSAGE_SOURCE),
            ["offsetof_INPUT_MESSAGE_SOURCE_OriginId"] = At(&source, &source.OriginId),
            ["sizeof_MINMAXINFO"] = sizeof(MINMAXINFO),
            ["offsetof_MINMAXINFO_MinTrackSize"] = At(&minmax, &minmax.MinTrackSize),
            ["offsetof_MINMAXINFO_MaxTrackSize"] = At(&minmax, &minmax.MaxTrackSize),
            ["sizeof_WINDOWPLACEMENT"] = sizeof(WINDOWPLACEMENT),
            ["offsetof_WINDOWPLACEMENT_ShowCmd"] = At(&placement, &placement.ShowCmd),
            ["offsetof_WINDOWPLACEMENT_NormalPosition"] = At(&placement, &placement.NormalPosition),
            ["sizeof_NCCALCSIZE_PARAMS"] = sizeof(NCCALCSIZE_PARAMS),
            ["offsetof_NCCALCSIZE_PARAMS_Position"] = At(&calc, &calc.Position),
            ["sizeof_MARGINS"] = sizeof(Dwmapi.MARGINS),
            ["offsetof_MARGINS_Top"] = At(&margins, &margins.Top),
            ["sizeof_HIGHCONTRASTW"] = sizeof(HIGHCONTRASTW),
            ["offsetof_HIGHCONTRASTW_Flags"] = At(&contrast, &contrast.Flags),
            ["offsetof_HIGHCONTRASTW_DefaultScheme"] = At(&contrast, &contrast.DefaultScheme),
            ["sizeof_COMPOSITIONFORM"] = sizeof(COMPOSITIONFORM),
            ["offsetof_COMPOSITIONFORM_CurrentPos"] = At(&composition, &composition.CurrentPos),
            ["offsetof_COMPOSITIONFORM_Area"] = At(&composition, &composition.Area),
            ["sizeof_CANDIDATEFORM"] = sizeof(CANDIDATEFORM),
            ["offsetof_CANDIDATEFORM_Style"] = At(&candidate, &candidate.Style),
            ["offsetof_CANDIDATEFORM_CurrentPos"] = At(&candidate, &candidate.CurrentPos),
            ["offsetof_CANDIDATEFORM_Area"] = At(&candidate, &candidate.Area),
            ["sizeof_IMECHARPOSITION"] = sizeof(IMECHARPOSITION),
            ["offsetof_IMECHARPOSITION_Point"] = At(&charPosition, &charPosition.Point),
            ["offsetof_IMECHARPOSITION_LineHeight"] = At(&charPosition, &charPosition.LineHeight),
            ["offsetof_IMECHARPOSITION_Document"] = At(&charPosition, &charPosition.Document),

            ["sizeof_D2D1_POINT_2F"] = sizeof(D2D1_POINT_2F),
            ["sizeof_DWRITE_GLYPH_OFFSET"] = sizeof(DWRITE_GLYPH_OFFSET),
            ["offsetof_DWRITE_GLYPH_OFFSET_AscenderOffset"] = At(&glyphOffset, &glyphOffset.AscenderOffset),
            ["sizeof_DWRITE_GLYPH_RUN"] = sizeof(DWRITE_GLYPH_RUN),
            ["offsetof_DWRITE_GLYPH_RUN_FontEmSize"] = At(&run, &run.FontEmSize),
            ["offsetof_DWRITE_GLYPH_RUN_GlyphCount"] = At(&run, &run.GlyphCount),
            ["offsetof_DWRITE_GLYPH_RUN_GlyphIndices"] = At(&run, &run.GlyphIndices),
            ["offsetof_DWRITE_GLYPH_RUN_GlyphAdvances"] = At(&run, &run.GlyphAdvances),
            ["offsetof_DWRITE_GLYPH_RUN_GlyphOffsets"] = At(&run, &run.GlyphOffsets),
            ["offsetof_DWRITE_GLYPH_RUN_IsSideways"] = At(&run, &run.IsSideways),
            ["offsetof_DWRITE_GLYPH_RUN_BidiLevel"] = At(&run, &run.BidiLevel),
            ["sizeof_DWRITE_GLYPH_RUN_DESCRIPTION"] = sizeof(DWRITE_GLYPH_RUN_DESCRIPTION),
            ["offsetof_DWRITE_GLYPH_RUN_DESCRIPTION_String"] = At(&description, &description.String),
            ["offsetof_DWRITE_GLYPH_RUN_DESCRIPTION_StringLength"] = At(&description, &description.StringLength),
            ["offsetof_DWRITE_GLYPH_RUN_DESCRIPTION_ClusterMap"] = At(&description, &description.ClusterMap),
            ["offsetof_DWRITE_GLYPH_RUN_DESCRIPTION_TextPosition"] = At(&description, &description.TextPosition),
            ["sizeof_DWRITE_FONT_METRICS"] = sizeof(DWRITE_FONT_METRICS),
            ["offsetof_DWRITE_FONT_METRICS_Ascent"] = At(&fontMetrics, &fontMetrics.Ascent),
            ["offsetof_DWRITE_FONT_METRICS_Descent"] = At(&fontMetrics, &fontMetrics.Descent),
            ["offsetof_DWRITE_FONT_METRICS_LineGap"] = At(&fontMetrics, &fontMetrics.LineGap),
            ["offsetof_DWRITE_FONT_METRICS_CapHeight"] = At(&fontMetrics, &fontMetrics.CapHeight),
            ["offsetof_DWRITE_FONT_METRICS_XHeight"] = At(&fontMetrics, &fontMetrics.XHeight),
            ["offsetof_DWRITE_FONT_METRICS_StrikethroughThickness"] = At(&fontMetrics, &fontMetrics.StrikethroughThickness),
            ["sizeof_DWRITE_GLYPH_METRICS"] = sizeof(DWRITE_GLYPH_METRICS),
            ["offsetof_DWRITE_GLYPH_METRICS_AdvanceWidth"] = At(&glyphMetrics, &glyphMetrics.AdvanceWidth),
            ["offsetof_DWRITE_GLYPH_METRICS_RightSideBearing"] = At(&glyphMetrics, &glyphMetrics.RightSideBearing),
            ["offsetof_DWRITE_GLYPH_METRICS_VerticalOriginY"] = At(&glyphMetrics, &glyphMetrics.VerticalOriginY),
            ["sizeof_DWRITE_MATRIX"] = sizeof(DWRITE_MATRIX),
            ["offsetof_DWRITE_MATRIX_Dx"] = At(&matrix, &matrix.Dx),
            ["sizeof_DWRITE_PAINT_ELEMENT"] = AbiSizes.DWRITE_PAINT_ELEMENT,
            ["sizeof_DWRITE_COLOR_GLYPH_RUN1"] = sizeof(DWRITE_COLOR_GLYPH_RUN1),
            ["offsetof_DWRITE_COLOR_GLYPH_RUN1_PaletteIndex"] = At(&colorRun, &colorRun.PaletteIndex),
            ["offsetof_DWRITE_COLOR_GLYPH_RUN1_GlyphImageFormat"] = At(&colorRun, &colorRun.GlyphImageFormat),
            ["sizeof_D2D1_RENDER_TARGET_PROPERTIES"] = sizeof(D2D1_RENDER_TARGET_PROPERTIES),
            ["offsetof_D2D1_RENDER_TARGET_PROPERTIES_DpiX"] = At(&targetProperties, &targetProperties.DpiX),
            ["offsetof_D2D1_RENDER_TARGET_PROPERTIES_MinLevel"] = At(&targetProperties, &targetProperties.MinLevel),
            ["sizeof_D2D1_COLOR_F"] = sizeof(D2D1_COLOR_F),
            ["sizeof_D2D_RECT_F"] = sizeof(D2D_RECT_F),
            ["sizeof_DWRITE_TEXT_RANGE"] = sizeof(DWRITE_TEXT_RANGE),
            ["offsetof_DWRITE_TEXT_RANGE_Length"] = At(&range, &range.Length),
            ["sizeof_DWRITE_TEXT_METRICS"] = sizeof(DWRITE_TEXT_METRICS),
            ["offsetof_DWRITE_TEXT_METRICS_WidthIncludingTrailingWhitespace"] = At(&textMetrics, &textMetrics.WidthIncludingTrailingWhitespace),
            ["offsetof_DWRITE_TEXT_METRICS_LineCount"] = At(&textMetrics, &textMetrics.LineCount),
            ["sizeof_LOGFONTW"] = sizeof(LOGFONTW),
            ["offsetof_LOGFONTW_FaceName"] = At(&logFont, logFont.FaceName),
            ["sizeof_NONCLIENTMETRICSW"] = sizeof(NONCLIENTMETRICSW),
            ["offsetof_NONCLIENTMETRICSW_MessageFont"] = At(&nonClient, &nonClient.MessageFont),
            ["offsetof_NONCLIENTMETRICSW_PaddedBorderWidth"] = At(&nonClient, &nonClient.PaddedBorderWidth),
            ["sizeof_PROCESS_MEMORY_COUNTERS_EX"] = sizeof(ProcessMemory.ProcessMemoryCountersEx),
            ["offsetof_PROCESS_MEMORY_COUNTERS_EX_PagefileUsage"] = At(&counters, &counters.PagefileUsage),
            ["offsetof_PROCESS_MEMORY_COUNTERS_EX_PrivateUsage"] = At(&counters, &counters.PrivateUsage),

            ["sizeof_PROPVARIANT"] = sizeof(PROPVARIANT),
            ["offsetof_PROPVARIANT_Vt"] = At(&variant, &variant.Vt),
            ["offsetof_PROPVARIANT_Value"] = At(&variant, &variant.Value),
            ["offsetof_PROPVARIANT_VectorCount"] = At(&variant, &variant.Value),
            ["offsetof_PROPVARIANT_VectorElements"] = At(&variant, &variant.Value2),
            ["sizeof_WICRect"] = sizeof(WICRect),
            ["offsetof_WICRect_Height"] = At(&wicRect, &wicRect.Height),

            ["sizeof_POINT"] = sizeof(POINT),
            ["sizeof_RECT"] = sizeof(RECT),
            ["sizeof_WNDCLASSEXW"] = sizeof(WNDCLASSEXW),
            ["offsetof_WNDCLASSEXW_WndProc"] = At(&wc, &wc.WndProc),
            ["offsetof_WNDCLASSEXW_Instance"] = At(&wc, &wc.Instance),
            ["offsetof_WNDCLASSEXW_Cursor"] = At(&wc, &wc.Cursor),
            ["offsetof_WNDCLASSEXW_ClassName"] = At(&wc, &wc.ClassName),
            ["offsetof_WNDCLASSEXW_SmallIcon"] = At(&wc, &wc.SmallIcon),
            ["sizeof_MSG"] = sizeof(MSG),
            ["offsetof_MSG_Message"] = At(&msg, &msg.Message),
            ["offsetof_MSG_LParam"] = At(&msg, &msg.LParam),
            ["offsetof_MSG_Point"] = At(&msg, &msg.Point),
            ["sizeof_TRACKMOUSEEVENT"] = sizeof(TRACKMOUSEEVENT),
            ["offsetof_TRACKMOUSEEVENT_Window"] = At(&track, &track.Window),
            ["offsetof_TRACKMOUSEEVENT_HoverTime"] = At(&track, &track.HoverTime),
            ["sizeof_MONITORINFO"] = sizeof(MONITORINFO),
            ["offsetof_MONITORINFO_Work"] = At(&monitor, &monitor.Work),
            ["offsetof_MONITORINFO_Flags"] = At(&monitor, &monitor.Flags),
            ["sizeof_PAINTSTRUCT"] = sizeof(PAINTSTRUCT),
            ["offsetof_PAINTSTRUCT_Paint"] = At(&paint, &paint.Paint),
            ["offsetof_PAINTSTRUCT_Reserved"] = At(&paint, &paint.Reserved[0]),
            ["sizeof_MENUITEMINFOW"] = sizeof(MENUITEMINFOW),
            ["offsetof_MENUITEMINFOW_Mask"] = At(&menuItem, &menuItem.Mask),
            ["offsetof_MENUITEMINFOW_Type"] = At(&menuItem, &menuItem.Type),
            ["offsetof_MENUITEMINFOW_State"] = At(&menuItem, &menuItem.State),
            ["offsetof_MENUITEMINFOW_Id"] = At(&menuItem, &menuItem.Id),
            ["offsetof_MENUITEMINFOW_SubMenu"] = At(&menuItem, &menuItem.SubMenu),
            ["offsetof_MENUITEMINFOW_ItemData"] = At(&menuItem, &menuItem.ItemData),
            ["offsetof_MENUITEMINFOW_TypeData"] = At(&menuItem, &menuItem.TypeData),
            ["offsetof_MENUITEMINFOW_Length"] = At(&menuItem, &menuItem.Length),
            ["offsetof_MENUITEMINFOW_ItemBitmap"] = At(&menuItem, &menuItem.ItemBitmap),
            ["sizeof_RTL_OSVERSIONINFOW"] = sizeof(RTL_OSVERSIONINFOW),
            ["offsetof_RTL_OSVERSIONINFOW_BuildNumber"] = At(&version, &version.BuildNumber),
            ["offsetof_RTL_OSVERSIONINFOW_CSDVersion"] = At(&version, version.CSDVersion),
            // WindowClass reads lpCreateParams as the first pointer of CREATESTRUCTW.
            ["offsetof_CREATESTRUCTW_CreateParams"] = 0,

            ["sizeof_DXGI_SAMPLE_DESC"] = sizeof(DXGI_SAMPLE_DESC),
            ["sizeof_DXGI_ADAPTER_DESC1"] = sizeof(DXGI_ADAPTER_DESC1),
            ["offsetof_DXGI_ADAPTER_DESC1_VendorId"] = At(&adapter, &adapter.VendorId),
            ["offsetof_DXGI_ADAPTER_DESC1_DedicatedVideoMemory"] = At(&adapter, &adapter.DedicatedVideoMemory),
            ["offsetof_DXGI_ADAPTER_DESC1_AdapterLuid"] = At(&adapter, &adapter.AdapterLuidLow),
            ["offsetof_DXGI_ADAPTER_DESC1_Flags"] = At(&adapter, &adapter.Flags),
            ["sizeof_DXGI_SWAP_CHAIN_DESC1"] = sizeof(DXGI_SWAP_CHAIN_DESC1),
            ["offsetof_DXGI_SWAP_CHAIN_DESC1_SampleDesc"] = At(&swap, &swap.SampleDesc),
            ["offsetof_DXGI_SWAP_CHAIN_DESC1_BufferUsage"] = At(&swap, &swap.BufferUsage),
            ["offsetof_DXGI_SWAP_CHAIN_DESC1_Flags"] = At(&swap, &swap.Flags),
            ["sizeof_DXGI_FRAME_STATISTICS"] = sizeof(DXGI_FRAME_STATISTICS),
            ["offsetof_DXGI_FRAME_STATISTICS_SyncQPCTime"] = At(&stats, &stats.SyncQPCTime),
            ["sizeof_D3D11_BUFFER_DESC"] = sizeof(D3D11_BUFFER_DESC),
            ["offsetof_D3D11_BUFFER_DESC_StructureByteStride"] = At(&buffer, &buffer.StructureByteStride),
            ["sizeof_D3D11_SUBRESOURCE_DATA"] = sizeof(D3D11_SUBRESOURCE_DATA),
            ["offsetof_D3D11_SUBRESOURCE_DATA_SysMemPitch"] = At(&data, &data.SysMemPitch),
            ["sizeof_D3D11_TEXTURE2D_DESC"] = sizeof(D3D11_TEXTURE2D_DESC),
            ["offsetof_D3D11_TEXTURE2D_DESC_SampleDesc"] = At(&texture, &texture.SampleDesc),
            ["offsetof_D3D11_TEXTURE2D_DESC_Usage"] = At(&texture, &texture.Usage),
            ["offsetof_D3D11_TEXTURE2D_DESC_MiscFlags"] = At(&texture, &texture.MiscFlags),
            ["sizeof_D3D11_SHADER_RESOURCE_VIEW_DESC"] = sizeof(D3D11_SHADER_RESOURCE_VIEW_DESC),
            ["offsetof_D3D11_SHADER_RESOURCE_VIEW_DESC_BufferFirstElement"] = At(&srv, &srv.BufferFirstElement),
            ["offsetof_D3D11_SHADER_RESOURCE_VIEW_DESC_BufferNumElements"] = At(&srv, &srv.BufferNumElements),
            ["sizeof_D3D11_INPUT_ELEMENT_DESC"] = sizeof(D3D11_INPUT_ELEMENT_DESC),
            ["offsetof_D3D11_INPUT_ELEMENT_DESC_SemanticIndex"] = At(&element, &element.SemanticIndex),
            ["offsetof_D3D11_INPUT_ELEMENT_DESC_InputSlotClass"] = At(&element, &element.InputSlotClass),
            ["offsetof_D3D11_INPUT_ELEMENT_DESC_InstanceDataStepRate"] = At(&element, &element.InstanceDataStepRate),
            ["sizeof_D3D11_RENDER_TARGET_BLEND_DESC"] = sizeof(D3D11_RENDER_TARGET_BLEND_DESC),
            ["offsetof_D3D11_RENDER_TARGET_BLEND_DESC_RenderTargetWriteMask"] = At(&rtBlend, &rtBlend.RenderTargetWriteMask),
            ["sizeof_D3D11_BLEND_DESC"] = sizeof(D3D11_BLEND_DESC),
            ["offsetof_D3D11_BLEND_DESC_RenderTarget"] = At(&blend, &blend.RenderTarget),
            ["sizeof_D3D11_RASTERIZER_DESC"] = sizeof(D3D11_RASTERIZER_DESC),
            ["offsetof_D3D11_RASTERIZER_DESC_DepthBiasClamp"] = At(&raster, &raster.DepthBiasClamp),
            ["offsetof_D3D11_RASTERIZER_DESC_AntialiasedLineEnable"] = At(&raster, &raster.AntialiasedLineEnable),
            ["sizeof_D3D11_VIEWPORT"] = sizeof(D3D11_VIEWPORT),
            ["sizeof_D3D11_MAPPED_SUBRESOURCE"] = sizeof(D3D11_MAPPED_SUBRESOURCE),
            ["offsetof_D3D11_MAPPED_SUBRESOURCE_RowPitch"] = At(&mapped, &mapped.RowPitch),
            ["sizeof_D3D11_BOX"] = sizeof(D3D11_BOX),
            ["sizeof_D3D11_SAMPLER_DESC"] = sizeof(D3D11_SAMPLER_DESC),
            ["offsetof_D3D11_SAMPLER_DESC_ComparisonFunc"] = At(&sampler, &sampler.ComparisonFunc),
            ["offsetof_D3D11_SAMPLER_DESC_BorderColor"] = At(&sampler, sampler.BorderColor),
            ["offsetof_D3D11_SAMPLER_DESC_MaxLOD"] = At(&sampler, &sampler.MaxLOD),

            ["sizeof_D3D11_SHADER_BUFFER_DESC"] = sizeof(D3D11_SHADER_BUFFER_DESC),
            ["offsetof_D3D11_SHADER_BUFFER_DESC_Size"] = At(&bufferDesc, &bufferDesc.Size),
            ["sizeof_D3D11_SHADER_VARIABLE_DESC"] = sizeof(D3D11_SHADER_VARIABLE_DESC),
            ["offsetof_D3D11_SHADER_VARIABLE_DESC_DefaultValue"] = At(&variable, &variable.DefaultValue),
            ["offsetof_D3D11_SHADER_VARIABLE_DESC_SamplerSize"] = At(&variable, &variable.SamplerSize),
            ["sizeof_D3D11_SHADER_TYPE_DESC"] = sizeof(D3D11_SHADER_TYPE_DESC),
            ["offsetof_D3D11_SHADER_TYPE_DESC_Offset"] = At(&type, &type.Offset),
            ["offsetof_D3D11_SHADER_TYPE_DESC_Name"] = At(&type, &type.Name),
            ["sizeof_D3D11_SHADER_INPUT_BIND_DESC"] = sizeof(D3D11_SHADER_INPUT_BIND_DESC),
            ["offsetof_D3D11_SHADER_INPUT_BIND_DESC_BindPoint"] = At(&bind, &bind.BindPoint),
            ["offsetof_D3D11_SHADER_INPUT_BIND_DESC_NumSamples"] = At(&bind, &bind.NumSamples),
        };
        AddOleLayouts(layouts);
        AddShellLayouts(layouts);
        return layouts;
    }
}

/// <summary>
/// Every vtable slot, interface identifier, constant and struct layout written by hand in
/// <c>Fuju.Windows</c> (and in these tests' shader reflection bindings) agrees with the Windows SDK
/// headers, as a C++ probe compiled from them at build time reports.
/// </summary>
[TestClass]
public sealed class AbiTests
{
    public TestContext TestContext { get; set; } = null!;

    private static Dictionary<string, string> HeaderValues()
    {
        Dictionary<string, string> values = [];
        foreach (string line in AbiHeaders.Lines)
        {
            int space = line.IndexOf(' ');
            values[line[..space]] = line[(space + 1)..];
        }
        return values;
    }

    [TestMethod]
    public void SlotsInterfaceIdsAndConstantsMatchTheHeaders()
    {
        if (!AbiHeaders.Available)
            Assert.Inconclusive("The ABI probe was not built (FujuSkipAbiProbe=true): MSVC and the Windows SDK are needed.");

        Dictionary<string, string> headers = HeaderValues();
        List<string> mismatches = [];
        int slots = 0, iids = 0, constants = 0;
        foreach ((string key, string value) in AbiExpected.Generated)
        {
            if (!headers.TryGetValue(key, out string? header))
                mismatches.Add(key + ": not printed by the probe");
            else if (!string.Equals(header, value, StringComparison.OrdinalIgnoreCase))
                mismatches.Add(key + ": C# " + value + ", headers " + header);
            if (key.StartsWith("slot_", StringComparison.Ordinal))
                slots++;
            else if (key.StartsWith("iid_", StringComparison.Ordinal))
                iids++;
            else
                constants++;
        }
        TestContext.WriteLine("Compared " + slots + " vtable slots, " + iids + " interface ids and " + constants + " constants with the SDK headers.");
        Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
        Assert.IsTrue(slots >= 100 && iids >= 13 && constants >= 200, "the generated table covers the bindings");
    }

    [TestMethod]
    public void StructLayoutsMatchTheHeaders()
    {
        if (!AbiHeaders.Available)
            Assert.Inconclusive("The ABI probe was not built (FujuSkipAbiProbe=true): MSVC and the Windows SDK are needed.");

        Dictionary<string, string> headers = HeaderValues();
        Dictionary<string, int> layouts = AbiExpected.Layouts();
        List<string> mismatches = [];
        foreach ((string key, int value) in layouts)
        {
            if (!headers.TryGetValue(key, out string? header))
                mismatches.Add(key + ": not printed by the probe");
            else if (header != value.ToString())
                mismatches.Add(key + ": C# " + value + ", headers " + header);
        }
        foreach (string key in headers.Keys)
        {
            if ((key.StartsWith("sizeof_", StringComparison.Ordinal) || key.StartsWith("offsetof_", StringComparison.Ordinal)) && !layouts.ContainsKey(key))
                mismatches.Add(key + ": printed by the probe but not checked on the C# side");
        }
        TestContext.WriteLine("Compared " + layouts.Count + " struct sizes and offsets with the SDK headers.");
        Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
    }
}
