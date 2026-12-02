namespace Fuju.Tests.ControlPixels;

/// <summary>The built-in controls' glyphs (<see cref="Glyphs"/>), by name, for the renderers' path tests.</summary>
internal static class ControlGlyphs
{
    /// <summary>Each glyph and its name.</summary>
    internal static readonly (string Name, VectorPath Path)[] All =
    [
        ("Checkmark", Glyphs.Checkmark), ("Dash", Glyphs.Dash),
        ("ChevronDown", Glyphs.ChevronDown), ("ChevronUp", Glyphs.ChevronUp),
        ("ChevronStart", Glyphs.ChevronStart), ("ChevronEnd", Glyphs.ChevronEnd),
        ("Close", Glyphs.Close), ("Clear", Glyphs.Clear),
        ("Add", Glyphs.Add), ("More", Glyphs.More),
        ("Search", Glyphs.Search), ("Dot", Glyphs.Dot),
        ("CaretUp", Glyphs.CaretUp), ("CaretDown", Glyphs.CaretDown),
        ("CaretStart", Glyphs.CaretStart), ("CaretEnd", Glyphs.CaretEnd),
        ("Reveal", Glyphs.Reveal),
        ("SortAscending", Glyphs.SortAscending), ("SortDescending", Glyphs.SortDescending),
        ("InfoBadge", Glyphs.InfoBadge), ("SuccessBadge", Glyphs.SuccessBadge),
        ("WarningBadge", Glyphs.WarningBadge), ("ErrorBadge", Glyphs.ErrorBadge),
        ("ToastInfo", Glyphs.ToastInfo), ("ToastSuccess", Glyphs.ToastSuccess),
        ("ToastWarning", Glyphs.ToastWarning), ("ToastError", Glyphs.ToastError),
    ];
}
