namespace Fuju.Platform;

/// <summary>
/// What a window's content needs from the display (<see cref="IPlatformWindow.SetFrameRateHint"/>), from least to most:
/// the choice of a rate the system makes on a display that adapts its refresh rate (ProMotion on iOS, Android's
/// adaptive refresh rate), which picks the lowest rate that fits what moves.
/// </summary>
public enum FrameRateCategory : byte
{
    /// <summary>Nothing moves: the display may slow down as far as it goes.</summary>
    None,

    /// <summary>Only content of a fixed rate moves (a video): it needs that many frames a second, and no more.</summary>
    Content,

    /// <summary>Ordinary animations (a fade, a control's transition): about 60 frames a second.</summary>
    Normal,

    /// <summary>Fast motion: what the user's finger or pointer moves, a scroll, a fling. As many frames as the display gives.</summary>
    High,
}
