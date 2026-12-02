using Fuju.Linux.Typography.Interop;

namespace Fuju.Linux.Tests.Interop;

// The HarfRust bindings of the text system (src/Fuju.Linux/Typography/Interop/HarfRust.cs) against the hr_* section of
// abi_probe.c, which includes native/include/harfrust/hr.h.
public sealed unsafe partial class AbiTests
{
    static partial void HarfRustDeclarations(Table t)
    {
        {
            HrGlyphInfo v = default;
            t.Size<HrGlyphInfo>("hr_glyph_info_t");
            t.Offset("hr_glyph_info_t_cluster", &v, &v.Cluster);
        }

        {
            HrGlyphPosition v = default;
            t.Size<HrGlyphPosition>("hr_glyph_position_t");
            t.Offset("hr_glyph_position_t_x_offset", &v, &v.XOffset);
            t.Offset("hr_glyph_position_t_y_offset", &v, &v.YOffset);
        }

        {
            HrVariation v = default;
            t.Size<HrVariation>("hr_variation_t");
            t.Offset("hr_variation_t_value", &v, &v.Value);
        }

        {
            HrAxisInfo v = default;
            t.Size<HrAxisInfo>("hr_ot_var_axis_info_t");
            t.Offset("hr_ot_var_axis_info_t_tag", &v, &v.Tag);
            t.Offset("hr_ot_var_axis_info_t_min_value", &v, &v.MinValue);
            t.Offset("hr_ot_var_axis_info_t_max_value", &v, &v.MaxValue);
        }

        t.Const("HR_MEMORY_MODE_READONLY", HarfRust.HR_MEMORY_MODE_READONLY);
        t.Const("HR_DIRECTION_LTR", HarfRust.HR_DIRECTION_LTR);
        t.Const("HR_DIRECTION_RTL", HarfRust.HR_DIRECTION_RTL);
        t.Const("HR_BUFFER_FLAG_BOT", HarfRust.HR_BUFFER_FLAG_BOT);
        t.Const("HR_BUFFER_FLAG_EOT", HarfRust.HR_BUFFER_FLAG_EOT);
        t.Const("HR_BUFFER_CLUSTER_LEVEL_MONOTONE_GRAPHEMES", HarfRust.HR_BUFFER_CLUSTER_LEVEL_MONOTONE_GRAPHEMES);

        // Colour glyphs (hr-paint.h).
        {
            HrGlyphExtents v = default;
            t.Size<HrGlyphExtents>("hr_glyph_extents_t");
            t.Offset("hr_glyph_extents_t_y_bearing", &v, &v.YBearing);
            t.Offset("hr_glyph_extents_t_height", &v, &v.Height);
        }

        {
            HrColorStop v = default;
            t.Size<HrColorStop>("hr_color_stop_t");
            t.Offset("hr_color_stop_t_is_foreground", &v, &v.IsForeground);
            t.Offset("hr_color_stop_t_color", &v, &v.Color);
        }

        t.Size<HrColorLine>("hr_color_line_t");
        t.Const("HR_PAINT_IMAGE_FORMAT_PNG", HarfRust.HR_PAINT_IMAGE_FORMAT_PNG);
        t.Const("HR_PAINT_IMAGE_FORMAT_SVG", HarfRust.HR_PAINT_IMAGE_FORMAT_SVG);
        t.Const("HR_PAINT_IMAGE_FORMAT_BGRA", HarfRust.HR_PAINT_IMAGE_FORMAT_BGRA);
        t.Const("HR_PAINT_EXTEND_PAD", HarfRust.HR_PAINT_EXTEND_PAD);
        t.Const("HR_PAINT_EXTEND_REPEAT", HarfRust.HR_PAINT_EXTEND_REPEAT);
        t.Const("HR_PAINT_EXTEND_REFLECT", HarfRust.HR_PAINT_EXTEND_REFLECT);
        // The composite modes, by the numbers Compositing.Composite switches on.
        t.Const("HR_PAINT_COMPOSITE_MODE_SRC_OVER", 3);
        t.Const("HR_PAINT_COMPOSITE_MODE_PLUS", 12);
        t.Const("HR_PAINT_COMPOSITE_MODE_SCREEN", 13);
        t.Const("HR_PAINT_COMPOSITE_MODE_MULTIPLY", 23);
        t.Const("HR_PAINT_COMPOSITE_MODE_HSL_HUE", 24);
        t.Const("HR_PAINT_COMPOSITE_MODE_HSL_LUMINOSITY", 27);
    }
}
