using System.Runtime.InteropServices;

namespace Fuju.Imaging.Svg;

/// <summary>
/// resvg's C API (native/include/resvg/resvg.h, resvg 0.50.0) in Fuju's native library. Only the functions the
/// rasteriser calls; under Native AOT the linker keeps resvg only in applications that reach them.
/// </summary>
internal static unsafe partial class Resvg
{
    private const string Library = "fuju_native";

    public const int Ok = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct Transform
    {
        public float A, B, C, D, E, F;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SizeF
    {
        public float Width, Height;
    }

    [LibraryImport(Library, EntryPoint = "resvg_options_create")]
    public static partial nint OptionsCreate();

    [LibraryImport(Library, EntryPoint = "resvg_options_destroy")]
    public static partial void OptionsDestroy(nint options);

    [LibraryImport(Library, EntryPoint = "resvg_options_load_font_data")]
    public static partial void OptionsLoadFontData(nint options, byte* data, nuint length);

    [LibraryImport(Library, EntryPoint = "resvg_options_load_system_fonts")]
    public static partial void OptionsLoadSystemFonts(nint options);

    [LibraryImport(Library, EntryPoint = "resvg_options_set_font_family")]
    public static partial void OptionsSetFontFamily(nint options, byte* family);

    [LibraryImport(Library, EntryPoint = "resvg_options_set_sans_serif_family")]
    public static partial void OptionsSetSansSerifFamily(nint options, byte* family);

    [LibraryImport(Library, EntryPoint = "resvg_options_set_serif_family")]
    public static partial void OptionsSetSerifFamily(nint options, byte* family);

    [LibraryImport(Library, EntryPoint = "resvg_options_set_monospace_family")]
    public static partial void OptionsSetMonospaceFamily(nint options, byte* family);

    [LibraryImport(Library, EntryPoint = "resvg_parse_tree_from_data")]
    public static partial int ParseTreeFromData(byte* data, nuint length, nint options, nint* tree);

    [LibraryImport(Library, EntryPoint = "resvg_get_image_size")]
    public static partial SizeF GetImageSize(nint tree);

    [LibraryImport(Library, EntryPoint = "resvg_render")]
    public static partial void Render(nint tree, Transform transform, uint width, uint height, byte* pixmap);

    [LibraryImport(Library, EntryPoint = "resvg_tree_destroy")]
    public static partial void TreeDestroy(nint tree);
}
