using Fuju;
using Fuju.Animation;
using static Fuju.UI;

namespace TextGuide;

// snippet: reveal
public sealed class StreamedAnswer : Component
{
    private static readonly TextEffect Appear =
        TextEffects.FadeAndRise(Motion.Milliseconds(250, Easing.FastOutSlowIn), distance: 6, stagger: TimeSpan.FromMilliseconds(10));

    private TextNode _answer = null!;

    protected override Node Build() => _answer = Text("").Wrap().Selectable().TestId("answer");

    // Called with each piece of the answer as it arrives.
    public void Append(string piece)
    {
        int start = _answer.Content.Length;
        _answer.Content += piece;
        _answer.Reveal(start, _answer.Content.Length, Appear);
    }
}
// endsnippet: reveal

public static class Staggers
{
    // snippet: reveal-units
    // Each word fades in and rises, 60 ms after the word before it.
    public static readonly TextEffect WordByWord =
        TextEffects.FadeAndRise(Motion.Milliseconds(300, Easing.FastOutSlowIn), distance: 6, stagger: TimeSpan.FromMilliseconds(60), unit: TextEffectUnit.Word);

    // Each line fades in 150 ms after the line above it.
    public static readonly TextEffect LineByLine =
        TextEffects.Fade(Motion.Milliseconds(400), stagger: TimeSpan.FromMilliseconds(150), unit: TextEffectUnit.Line);
    // endsnippet: reveal-units
}

// snippet: custom-effect
// Each cluster drops into place from half its size above, shrinking from 1.4 times its size, one after another.
public sealed class DropIn : TextEffect
{
    private static readonly TimeSpan Each = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(20);

    public override TimeSpan GetDuration(in TextEffectCounts counts) => Each + (Stagger * Math.Max(0, counts.Clusters - 1));

    public override void Apply(in TextEffectContext context, ref TextEffectState state)
    {
        TimeSpan mine = context.Elapsed - (Stagger * context.Index);
        float t = Easing.FastOutSlowIn.Evaluate((float)(mine / Each));
        state.Opacity = t;
        state.Scale = 1.4f - (0.4f * t);
        state.Translation = new Point(0, -0.5f * context.FontSize * (1 - t));
    }
}
// endsnippet: custom-effect
