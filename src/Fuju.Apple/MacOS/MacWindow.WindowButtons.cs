using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>The traffic lights of a custom title bar moved by <see cref="WindowOptions.WindowButtonsOffset"/>.</summary>
/// <remarks>
/// <para>
/// The three buttons live in AppKit's title bar view, inside its title bar container at the top of the window. Their
/// default places are read once, before they are first moved, as distances from the edge they sit at (the left, the
/// right in a right-to-left title bar layout, <c>windowTitlebarLayoutDirection</c>) and from the top of the window. Each
/// button is then put at its default place moved by the offset, so their spacing stays, and the container is made taller
/// by the vertical offset so that the moved buttons stay inside it and keep receiving clicks.
/// </para>
/// <para>
/// AppKit lays the title bar out again, and puts the buttons back, when the window is resized, leaves full screen or
/// changes its title or appearance. <see cref="KeepButtons"/> runs after each of those (and before the controls' rectangle is
/// read) and moves them again when they are not where they belong. In full screen the buttons are AppKit's, in the
/// menu bar's drop-down title bar, and are left alone.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacWindow
{
    private ButtonsPart? _buttons; // Created only for a window whose buttons are moved.

    private static class ButtonsSel
    {
        internal static readonly nint Superview = ObjC.Sel("superview"u8);
        internal static readonly nint SetFrame = ObjC.Sel("setFrame:"u8);
        internal static readonly nint SetFrameOrigin = ObjC.Sel("setFrameOrigin:"u8);
        internal static readonly nint ConvertRectFromView = ObjC.Sel("convertRect:fromView:"u8);
        internal static readonly nint IsFlipped = ObjC.Sel("isFlipped"u8);
        internal static readonly nint TitlebarLayoutDirection = ObjC.Sel("windowTitlebarLayoutDirection"u8);
    }

    void IWindowFeatureTarget.UseWindowButtonsOffset(Point offset) => SetWindowButtonsOffset(offset);

    /// <inheritdoc />
    public void SetWindowButtonsOffset(Point offset)
    {
        if (_closed || _popupOwner is not null || _options.TitleBar != TitleBarStyle.Custom)
            return;
        _buttons ??= new MovedButtons(this);
        _buttons.Move(offset);
    }

    /// <summary>Puts moved buttons back where they belong, after AppKit may have laid the title bar out again.</summary>
    private void KeepButtons() => _buttons?.Keep();

    private abstract class ButtonsPart
    {
        /// <summary>The offset the buttons are at now: zero until they are first placed, and in full screen.</summary>
        public abstract Point Applied { get; }

        public abstract void Move(Point offset);

        public abstract void Keep();
    }

    private sealed class MovedButtons(MacWindow window) : ButtonsPart
    {
        private Point _offset;
        private bool _measured;
        private bool _atRight;
        private double _containerHeight;
        private readonly double[] _fromEdge = new double[3];
        private readonly double[] _fromTop = new double[3];

        public override Point Applied => _measured && window.ReadState() != WindowState.FullScreen ? _offset : default;

        public override void Move(Point offset)
        {
            _offset = offset;
            Keep();
        }

        public override void Keep()
        {
            if (window._closed || window._window == 0 || window.ReadState() == WindowState.FullScreen)
                return;
            nint close = Msg.Id(window._window, FeatureSel.StandardWindowButton, CloseButton);
            nint titlebar = close == 0 ? 0 : Msg.Id(close, ButtonsSel.Superview);
            nint container = titlebar == 0 ? 0 : Msg.Id(titlebar, ButtonsSel.Superview);
            if (container == 0)
                return;
            CGSize size = Msg.Rect(window._window, FeatureSel.Frame).Size;
            if (!_measured && !Measure(container, size))
                return;

            // Where the close button belongs; nothing to do while it is there.
            CGRect closeFrame = window.ButtonFrame(CloseButton);
            CGRect wanted = Place(0, closeFrame.Size, size);
            if (Math.Abs(closeFrame.Origin.X - wanted.Origin.X) < 0.5 && Math.Abs(closeFrame.Origin.Y - wanted.Origin.Y) < 0.5 &&
                Math.Abs(ContainerFrameInWindow(container).Size.Height - ContainerHeight) < 0.5)
                return;

            // The container first, keeping its top edge at the window's: the buttons are placed inside it.
            CGRect frame = Msg.Rect(container, FeatureSel.Frame);
            double height = ContainerHeight;
            nint parent = Msg.Id(container, ButtonsSel.Superview);
            bool flipped = parent != 0 && Msg.Bool(parent, ButtonsSel.IsFlipped) != 0;
            double y = flipped ? frame.Origin.Y : frame.Origin.Y + frame.Size.Height - height;
            Msg.Void(container, ButtonsSel.SetFrame, new CGRect(frame.Origin.X, y, frame.Size.Width, height));

            for (nuint kind = CloseButton; kind <= ZoomButton; kind++)
            {
                nint button = Msg.Id(window._window, FeatureSel.StandardWindowButton, kind);
                if (button == 0)
                    continue;
                nint superview = Msg.Id(button, ButtonsSel.Superview);
                CGRect own = Msg.Rect(button, FeatureSel.Frame);
                CGRect inWindow = Place((int)kind, own.Size, size);
                CGRect inSuperview = Msg.Rect(superview, ButtonsSel.ConvertRectFromView, inWindow, 0);
                Msg.Void(button, ButtonsSel.SetFrameOrigin, inSuperview.Origin);
            }
        }

        /// <summary>The container's height: its default, taller by the vertical offset.</summary>
        private double ContainerHeight => _containerHeight + Math.Max(0, _offset.Y);

        /// <summary>Button <paramref name="index"/>'s frame in window coordinates (bottom-left origin) at its default place moved by the offset.</summary>
        private CGRect Place(int index, CGSize button, CGSize window)
        {
            double inward = _fromEdge[index] + _offset.X;
            double x = _atRight ? window.Width - inward - button.Width : inward;
            double y = window.Height - (_fromTop[index] + _offset.Y) - button.Height;
            return new CGRect(x, y, button.Width, button.Height);
        }

        private static CGRect ContainerFrameInWindow(nint container)
        {
            CGRect frame = Msg.Rect(container, FeatureSel.Frame);
            return Msg.Rect(container, AppKit.Sel.ConvertRectToView, new CGRect(0, 0, frame.Size.Width, frame.Size.Height), 0);
        }

        /// <summary>Reads where AppKit puts the buttons, before they are first moved.</summary>
        private bool Measure(nint container, CGSize size)
        {
            _atRight = Msg.Int(window._window, ButtonsSel.TitlebarLayoutDirection) == 1; // NSUserInterfaceLayoutDirectionRightToLeft
            for (nuint kind = CloseButton; kind <= ZoomButton; kind++)
            {
                CGRect frame = window.ButtonFrame(kind);
                if (frame.Size.Width <= 0)
                    return false; // Not laid out yet.
                _fromEdge[(int)kind] = _atRight ? size.Width - (frame.Origin.X + frame.Size.Width) : frame.Origin.X;
                _fromTop[(int)kind] = size.Height - (frame.Origin.Y + frame.Size.Height);
            }

            _containerHeight = ContainerFrameInWindow(container).Size.Height;
            _measured = true;
            return true;
        }
    }
}
