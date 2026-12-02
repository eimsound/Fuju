using Fuju.Windows.Interop;

namespace Fuju.Windows.Tests.Interop;

/// <summary>The C# side of the OLE and shell struct layouts the ABI probe checks (src/Fuju.Windows/Interop/Ole.cs).</summary>
internal static unsafe partial class AbiExpected
{
    private static void AddOleLayouts(Dictionary<string, int> layouts)
    {
        FORMATETC format = default;
        STGMEDIUM medium = default;
        COMDLG_FILTERSPEC filter = default;
        DROPFILES drop = default;
        SHDRAGIMAGE image = default;
        BITMAPINFOHEADER bitmap = default;

        layouts["sizeof_FORMATETC"] = sizeof(FORMATETC);
        layouts["offsetof_FORMATETC_TargetDevice"] = At(&format, &format.TargetDevice);
        layouts["offsetof_FORMATETC_Aspect"] = At(&format, &format.Aspect);
        layouts["offsetof_FORMATETC_Index"] = At(&format, &format.Index);
        layouts["offsetof_FORMATETC_Tymed"] = At(&format, &format.Tymed);
        layouts["sizeof_STGMEDIUM"] = sizeof(STGMEDIUM);
        layouts["offsetof_STGMEDIUM_Handle"] = At(&medium, &medium.Handle);
        layouts["offsetof_STGMEDIUM_UnknownForRelease"] = At(&medium, &medium.UnknownForRelease);
        layouts["sizeof_COMDLG_FILTERSPEC"] = sizeof(COMDLG_FILTERSPEC);
        layouts["offsetof_COMDLG_FILTERSPEC_Spec"] = At(&filter, &filter.Spec);
        layouts["sizeof_DROPFILES"] = sizeof(DROPFILES);
        layouts["offsetof_DROPFILES_Point"] = At(&drop, &drop.Point);
        layouts["offsetof_DROPFILES_Wide"] = At(&drop, &drop.Wide);
        layouts["sizeof_SHDRAGIMAGE"] = sizeof(SHDRAGIMAGE);
        layouts["offsetof_SHDRAGIMAGE_Offset"] = At(&image, &image.Offset);
        layouts["offsetof_SHDRAGIMAGE_Bitmap"] = At(&image, &image.Bitmap);
        layouts["offsetof_SHDRAGIMAGE_ColorKey"] = At(&image, &image.ColorKey);
        layouts["sizeof_BITMAPINFOHEADER"] = sizeof(BITMAPINFOHEADER);
        layouts["offsetof_BITMAPINFOHEADER_BitCount"] = At(&bitmap, &bitmap.BitCount);
        layouts["offsetof_BITMAPINFOHEADER_ClrImportant"] = At(&bitmap, &bitmap.ClrImportant);
    }
}
