using Fuju.Animation;
using Fuju.Platform;

namespace Fuju;

// A finger scrolls the text inside the box, as it scrolls a scroll view: a text area's lines up and down, a one-line
// box's text sideways, flinging on when the finger lifts moving. What the box cannot scroll further goes to the
// containers around it.
public sealed partial class TextEditorNode : ITouchScrollable
{
    private Scroller.TouchFling _fling;
    private FlingAnimator? _flingAnimator;

    Node ITouchScrollable.TouchScrollNode => this;

    private float MaxScrollX => Math.Max(0, _editor.Layout.AlignWidth + CaretWidth - _contentSize.Width);

    private double MaxScrollY => _editor.IsMultiline ? Math.Max(0, _editor.Layout.TotalHeight - _contentSize.Height) : 0;

    bool ITouchScrollable.CanScrollTouch(float scrollDx, float scrollDy, bool requirePrimaryAxis)
    {
        // A text area scrolls along its lines' column, a one-line box along its line.
        if (requirePrimaryAxis && (_editor.IsMultiline ? MathF.Abs(scrollDy) < MathF.Abs(scrollDx) : MathF.Abs(scrollDx) < MathF.Abs(scrollDy)))
            return false;
        return (scrollDx > 0 && _scrollX < MaxScrollX - 0.5f) || (scrollDx < 0 && _scrollX > 0.5f) ||
               (scrollDy > 0 && _scrollY < MaxScrollY - 0.5) || (scrollDy < 0 && _scrollY > 0.5);
    }

    void ITouchScrollable.ApplyTouchDrag(float scrollDx, float scrollDy)
    {
        StopFling();
        ScrollByFinger(scrollDx, scrollDy);
    }

    void ITouchScrollable.StartTouchFling(float velocityX, float velocityY)
    {
        StopFling();
        if (Host is not { IsShowing: true } host || host.Clock.ReducesMotion)
            return;
        _fling.Start(velocityX, _editor.IsMultiline ? velocityY : 0, host.Clock.Now.Ticks);
        if (_fling.Active)
            host.Clock.Add(_flingAnimator ??= new FlingAnimator(this));
    }

    void ITouchScrollable.StopTouchAnimation() => StopFling();

    private void StopFling()
    {
        if (!_fling.Active)
            return;
        _fling.Stop();
        if (_flingAnimator is not null)
            Host?.Clock.Remove(_flingAnimator);
    }

    /// <summary>Scrolls by a finger's step; false once it can go no further that way.</summary>
    private bool ScrollByFinger(float dx, float dy)
    {
        float x = Math.Clamp(_scrollX + dx, 0, MaxScrollX);
        double y = Math.Clamp(_scrollY + dy, 0, MaxScrollY);
        if (x == _scrollX && y == _scrollY)
            return false;
        bool vertical = y != _scrollY;
        ScrollTo(x, y);
        if (vertical)
            _verticalBar?.ShowIndicator();
        return true;
    }

    /// <summary>Advances the fling each frame, until it slows to a stop or reaches an end.</summary>
    private sealed class FlingAnimator(TextEditorNode owner) : IAnimator, IFrameRateHint
    {
        FrameRateCategory IFrameRateHint.FrameRateCategory => FrameRateCategory.High;

        float IFrameRateHint.FramesPerSecond => 0;

        bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
        {
            bool running = owner._fling.Advance(now, reduceMotion, out System.Numerics.Vector2 step);
            if (!owner.ScrollByFinger(step.X, step.Y) && (step.X != 0 || step.Y != 0))
            {
                owner._fling.Stop();
                return false;
            }

            return running;
        }
    }
}
