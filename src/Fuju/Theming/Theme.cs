using System.Numerics;
using Fuju.Animation;

namespace Fuju.Theming;

/// <summary>
/// One set of token values: colours, border brushes, lengths, the type ramp, motion and elevation. Nodes refer to
/// tokens, never to a theme's values, and resolve them when they paint (or, for text metrics, when they are laid
/// out), so changing the theme of a window or a subtree repaints it without rebuilding anything; it lays out
/// again only if a length or the type ramp differs.
/// </summary>
/// <remarks>
/// <para>
/// A theme is immutable. Every token, the core's own (<see cref="ThemeColors"/>) and a design system's, carries its
/// value in each variant from where it is defined, so <see cref="Light"/>, <see cref="Dark"/> and
/// <see cref="HighContrast"/> show every design as its tokens define it; <see cref="Create"/> makes one for another accent
/// colour or another set of high-contrast colours. An application changes tokens with
/// <see cref="With(Action{ThemeBuilder})"/>, which returns a new theme, and installs themes for its windows through
/// <see cref="AppTheme"/> or for a subtree with the <c>.Theme(...)</c> modifier.
/// </para>
/// <para>
/// Reading a token is an array access. Creating a theme computes the value of every token defined so far once; a token
/// defined later is added to the theme's arrays the first time it is read. Creating one is not something to do per frame.
/// </para>
/// </remarks>
public sealed class Theme
{
    private static int s_ids;
    private static Theme? s_light;
    private static Theme? s_dark;
    private static Theme? s_highContrast;

    private readonly ThemeOverrides? _overrides; // The application's changes, carried to the themes made from this one.
    private readonly ThemeOverrides? _effective; // The design's values for this variant with the application's changes over them.
    private Color[] _colors;
    private Stroke[] _strokes;
    private float[] _metrics;
    private TextStyle[] _textStyles;
    private Motion[] _motions;
    private Elevation[] _elevations;
    private object?[]? _generic;
    private Theme?[]? _variants;
    private Theme? _lastAccented;
    private Theme? _blendFrom;
    private Theme? _blendTo;
    private float _blendT;

    /// <summary>A number of its own, for what compares themes by identity cheaply (ScenePaintTarget.NoteEntry).</summary>
    internal readonly int Id = Interlocked.Increment(ref s_ids);

    private Theme(ThemeVariant variant, AccentPalette palette, HighContrastColors highContrast, ThemeOverrides? overrides)
    {
        Variant = variant;
        AccentPalette = palette;
        HighContrastColors = highContrast;
        _overrides = overrides;
        _effective = ThemeOverrides.Combine(AppTheme.Design.TokensFor(variant), overrides);
        overrides = _effective;

        _colors = new Color[CustomTokens.ColorCount + 1];
        BuildColors(overrides);
        _strokes = new Stroke[CustomTokens.StrokeCount + 1];
        BuildStrokes();

        _metrics = new float[CustomTokens.MetricCount + 1];
        for (int i = 1; i < _metrics.Length; i++)
            _metrics[i] = CustomTokens.Metric(i, variant);

        _textStyles = new TextStyle[CustomTokens.TextStyleCount + 1];
        for (int i = 0; i < _textStyles.Length; i++)
            _textStyles[i] = CustomTokens.TextStyle(i, variant);

        _motions = new Motion[CustomTokens.MotionCount + 1];
        for (int i = 1; i < _motions.Length; i++)
            _motions[i] = CustomTokens.Motion(i, variant);

        _elevations = new Elevation[CustomTokens.ElevationCount + 1];
        BuildElevations();

        if (overrides is not null)
        {
            overrides.ApplyMetrics(ref _metrics);
            overrides.ApplyTextStyles(ref _textStyles);
            overrides.ApplyMotions(ref _motions);
            _generic = overrides.Generic();
        }
    }

    private Theme(Theme template)
    {
        Variant = template.Variant;
        AccentPalette = template.AccentPalette;
        HighContrastColors = template.HighContrastColors;
        _colors = new Color[Math.Max(template._colors.Length, CustomTokens.ColorCount + 1)];
        _strokes = new Stroke[Math.Max(template._strokes.Length, CustomTokens.StrokeCount + 1)];
        _metrics = template._metrics;
        _textStyles = template._textStyles;
        _motions = template._motions;
        _elevations = new Elevation[Math.Max(template._elevations.Length, CustomTokens.ElevationCount + 1)];
        _generic = template._generic;
        _blendFrom = template;
        _blendTo = template;
        _blendT = 1;
    }

    internal static Theme CreateBlendBuffer(Theme template) => new(template);

    /// <summary>Forgets the built-in themes, for a change of <see cref="AppTheme.Design"/>.</summary>
    internal static void ForgetBuiltIn() => s_light = s_dark = s_highContrast = null;

    /// <summary>The light theme with Windows' default accent.</summary>
    public static Theme Light => s_light ??= new Theme(ThemeVariant.Light, AccentPalette.Default, HighContrastColors.Default, null) { IsBuiltIn = true };

    /// <summary>The dark theme with Windows' default accent.</summary>
    public static Theme Dark => s_dark ??= new Theme(ThemeVariant.Dark, AccentPalette.Default, HighContrastColors.Default, null) { IsBuiltIn = true };

    /// <summary>The high-contrast theme with Windows 11's default high-contrast colours.</summary>
    public static Theme HighContrast => s_highContrast ??= new Theme(ThemeVariant.HighContrast, AccentPalette.Default, HighContrastColors.Default, null) { IsBuiltIn = true };

    /// <summary>Whether it is a design's own theme for its variant, as <see cref="Light"/>, <see cref="Dark"/> and <see cref="HighContrast"/> give it.</summary>
    internal bool IsBuiltIn { get; private init; }

    /// <summary>Which variant this theme is.</summary>
    public ThemeVariant Variant { get; private set; }

    /// <summary>The accent colour: <see cref="AccentPalette"/>'s base shade.</summary>
    public Color Accent => AccentPalette.Accent;

    /// <summary>The accent shades the accent tokens take (see <see cref="Theming.AccentPalette"/>).</summary>
    public AccentPalette AccentPalette { get; private set; }

    /// <summary>The system colours a high-contrast theme takes.</summary>
    public HighContrastColors HighContrastColors { get; private set; }

    /// <summary>Whether this is a dark theme (high contrast counts as dark when its window colour is).</summary>
    public bool IsDark => Variant == ThemeVariant.Dark ||
        (Variant == ThemeVariant.HighContrast && HighContrastColors.Window.R + HighContrastColors.Window.G + HighContrastColors.Window.B < 1.5f);

    /// <summary>A theme of a variant, an accent colour and, for high contrast, a set of system colours.</summary>
    public static Theme Create(ThemeVariant variant, Color? accent = null, HighContrastColors? highContrast = null) =>
        new(variant, accent is { } a ? AccentPalette.Derive(a) : AccentPalette.Default, highContrast ?? HighContrastColors.Default, null);

    /// <summary>Resolves a colour token; transparent for <c>default(ColorToken)</c>.</summary>
    public Color Get(ColorToken token)
    {
        int id = token.Id;
        Color[] colors = _colors;
        if ((uint)id < (uint)colors.Length)
            return colors[id];
        if (_blendFrom is not null && _blendTo is not null)
            return LerpColor(_blendFrom.Get(token), _blendTo.Get(token), _blendT);
        if (id <= 0 || id > CustomTokens.ColorCount)
            return default;

        // Defined after this theme was built: take in every token defined since.
        _colors = new Color[CustomTokens.ColorCount + 1];
        BuildColors(_effective);
        return _colors[id];
    }

    /// <summary>Resolves a stroke token.</summary>
    public Stroke Get(StrokeToken token)
    {
        int id = token.Id;
        if ((uint)id < (uint)_strokes.Length)
            return _strokes[id];
        if (_blendFrom is not null && _blendTo is not null)
            return LerpStroke(_blendFrom.Get(token), _blendTo.Get(token), _blendT);
        if (id <= 0 || id > CustomTokens.StrokeCount)
            return default;
        _strokes = new Stroke[CustomTokens.StrokeCount + 1];
        BuildStrokes();
        return _strokes[id];
    }

    /// <summary>Resolves a metric token; zero for <c>default(MetricToken)</c>.</summary>
    public float Get(MetricToken token)
    {
        int id = token.Id;
        return (uint)id < (uint)_metrics.Length ? _metrics[id] : CustomTokens.Metric(id, Variant);
    }

    /// <summary>Resolves a text style token.</summary>
    public TextStyle Get(TextStyleToken token)
    {
        int id = token.Id;
        return (uint)id < (uint)_textStyles.Length ? _textStyles[id] : CustomTokens.TextStyle(id, Variant);
    }

    /// <summary>Resolves a motion token.</summary>
    public Motion Get(MotionToken token)
    {
        int id = token.Id;
        return (uint)id < (uint)_motions.Length ? _motions[id] : CustomTokens.Motion(id, Variant);
    }

    /// <summary>Resolves an elevation token.</summary>
    public Elevation Get(ElevationToken token)
    {
        int id = token.Id;
        if ((uint)id < (uint)_elevations.Length)
            return _elevations[id];
        if (_blendFrom is not null && _blendTo is not null)
            return LerpElevation(_blendFrom.Get(token), _blendTo.Get(token), _blendT);
        if (id <= 0 || id > CustomTokens.ElevationCount)
            return default;
        _elevations = new Elevation[CustomTokens.ElevationCount + 1];
        BuildElevations();
        return _elevations[id];
    }

    /// <summary>Resolves an application token of any type.</summary>
    public T Get<T>(ThemeToken<T> token)
    {
        ArgumentNullException.ThrowIfNull(token);
        object?[]? generic = _generic;
        if (generic is not null && token.Id < generic.Length && generic[token.Id] is T value)
            return value;
        return token.DefaultFor(Variant);
    }

    /// <summary>Returns a theme with some tokens changed. Changes to global colours carry through to the tokens that alias them.</summary>
    /// <param name="change">Sets the tokens: <c>b =&gt; b.Set(ThemeColors.Foreground, ...)</c>.</param>
    public Theme With(Action<ThemeBuilder> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (_blendFrom is not null && _blendTo is not null)
        {
            Theme from = _blendFrom.With(change);
            Theme to = _blendTo.With(change);
            Theme blended = new(to);
            blended.UpdateBlend(from, to, _blendT);
            return blended;
        }

        var builder = new ThemeBuilder(_overrides);
        change(builder);
        return new Theme(Variant, AccentPalette, HighContrastColors, builder.Build());
    }

    /// <summary>
    /// Returns this theme with a different accent colour, whose shades are derived from it
    /// (<see cref="AccentPalette.Derive"/>), keeping every change made with <see cref="With"/>. The same accent returns
    /// this theme.
    /// </summary>
    public Theme WithAccent(Color accent) =>
        accent.WithAlpha(1) == Accent ? this : WithAccent(AccentPalette.Derive(accent));

    /// <summary>
    /// Returns this theme with another accent palette, such as the system's
    /// (<see cref="Platform.SystemAppearance.AccentPalette"/>), keeping every change made with <see cref="With"/>. The
    /// last result is kept, so asking again for the same palette costs nothing.
    /// </summary>
    public Theme WithAccent(AccentPalette palette)
    {
        if (_blendFrom is not null && _blendTo is not null)
        {
            Theme from = _blendFrom.WithAccent(palette);
            Theme to = _blendTo.WithAccent(palette);
            Theme blended = new(to);
            blended.UpdateBlend(from, to, _blendT);
            return blended;
        }

        if (palette == AccentPalette)
            return this;
        if (_lastAccented is { } last && last.AccentPalette == palette)
            return last;
        return _lastAccented = new Theme(Variant, palette, HighContrastColors, _overrides);
    }

    /// <summary>
    /// Returns this theme in another variant, keeping its accent and every change made with <see cref="With"/>:
    /// what a subtree forced to dark or light gets. The result is cached.
    /// </summary>
    public Theme WithVariant(ThemeVariant variant)
    {
        if (_blendTo is not null)
            return _blendTo.WithVariant(variant);
        if (variant == Variant)
            return this;
        _variants ??= new Theme?[3];
        return _variants[(int)variant] ??= new Theme(variant, AccentPalette, HighContrastColors, _overrides);
    }

    internal void UpdateBlend(Theme from, Theme to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        _blendFrom = from;
        _blendTo = to;
        _blendT = t;
        Variant = to.Variant;
        AccentPalette = to.AccentPalette;
        HighContrastColors = to.HighContrastColors;
        _metrics = to._metrics;
        _textStyles = to._textStyles;
        _motions = to._motions;
        _generic = to._generic;

        if (_colors.Length < CustomTokens.ColorCount + 1)
            _colors = new Color[CustomTokens.ColorCount + 1];
        for (int i = 1; i < _colors.Length; i++)
            _colors[i] = LerpColor(from.Get(new ColorToken(i)), to.Get(new ColorToken(i)), t);

        if (_strokes.Length < CustomTokens.StrokeCount + 1)
            _strokes = new Stroke[CustomTokens.StrokeCount + 1];
        for (int i = 1; i < _strokes.Length; i++)
            _strokes[i] = LerpStroke(from.Get(new StrokeToken(i)), to.Get(new StrokeToken(i)), t);

        if (_elevations.Length < CustomTokens.ElevationCount + 1)
            _elevations = new Elevation[CustomTokens.ElevationCount + 1];
        for (int i = 1; i < _elevations.Length; i++)
            _elevations[i] = LerpElevation(from.Get(new ElevationToken(i)), to.Get(new ElevationToken(i)), t);
    }

    internal void CopyFrom(Theme source)
    {
        Variant = source.Variant;
        AccentPalette = source.AccentPalette;
        HighContrastColors = source.HighContrastColors;
        _metrics = source._metrics;
        _textStyles = source._textStyles;
        _motions = source._motions;
        _generic = source._generic;
        _blendFrom = null;
        _blendTo = null;
        _blendT = 1;

        if (_colors.Length != source._colors.Length)
            _colors = new Color[source._colors.Length];
        if (_strokes.Length != source._strokes.Length)
            _strokes = new Stroke[source._strokes.Length];
        if (_elevations.Length != source._elevations.Length)
            _elevations = new Elevation[source._elevations.Length];
        Array.Copy(source._colors, _colors, source._colors.Length);
        Array.Copy(source._strokes, _strokes, source._strokes.Length);
        Array.Copy(source._elevations, _elevations, source._elevations.Length);
    }

    internal static Color LerpColor(Color a, Color b, float t)
    {
        if (t <= 0)
            return a;
        if (t >= 1 || a == b)
            return b;
        return ColorVectors.FromPremultiplied(Vector4.Lerp(ColorVectors.ToPremultiplied(a), ColorVectors.ToPremultiplied(b), t));
    }

    private static Stroke LerpStroke(Stroke a, Stroke b, float t)
    {
        if (t <= 0)
            return a;
        if (t >= 1 || a == b)
            return b;
        Color main = LerpColor(a.Main, b.Main, t);
        if (a.Edge == b.Edge)
            return new Stroke(main, LerpColor(a.EdgeColor, b.EdgeColor, t), b.Edge);
        if (a.Edge == StrokeEdge.None)
            return new Stroke(main, LerpColor(main, b.EdgeColor, t), b.Edge);
        if (b.Edge == StrokeEdge.None)
            return new Stroke(main, LerpColor(a.EdgeColor, main, t), a.Edge);
        return t < 0.5f
            ? new Stroke(main, LerpColor(a.EdgeColor, main, t * 2f), a.Edge)
            : new Stroke(main, LerpColor(main, b.EdgeColor, (t - 0.5f) * 2f), b.Edge);
    }

    private static Elevation LerpElevation(Elevation a, Elevation b, float t) =>
        new(LerpShadow(a.Ambient, b.Ambient, t), LerpShadow(a.Directional, b.Directional, t));

    private static Shadow LerpShadow(Shadow a, Shadow b, float t)
    {
        if (t <= 0)
            return a;
        if (t >= 1 || a == b)
            return b;
        if (!a.IsVisible && !b.IsVisible)
            return default;
        if (!a.IsVisible)
            return new Shadow(b.OffsetY, b.Blur, LerpColor(default, b.Color, t));
        if (!b.IsVisible)
            return new Shadow(a.OffsetY, a.Blur, LerpColor(a.Color, default, t));
        return new Shadow(a.OffsetY + (b.OffsetY - a.OffsetY) * t, a.Blur + (b.Blur - a.Blur) * t, LerpColor(a.Color, b.Color, t));
    }

    /// <summary>Returns this high-contrast theme with other system colours.</summary>
    public Theme WithHighContrastColors(HighContrastColors colors) =>
        colors == HighContrastColors ? this : new Theme(Variant, AccentPalette, colors, _overrides);

    /// <summary>Whether laying out under this theme gives the same result as under another: same lengths and type ramp.</summary>
    internal bool HasSameMetrics(Theme other)
    {
        if (ReferenceEquals(this, other))
            return true;

        // Either theme may have been built before some tokens were defined; it resolves those from their defaults.
        int metrics = Math.Max(_metrics.Length, other._metrics.Length);
        for (int i = 1; i < metrics; i++)
        {
            if (!Get(new MetricToken(i)).Equals(other.Get(new MetricToken(i))))
                return false;
        }

        int textStyles = Math.Max(_textStyles.Length, other._textStyles.Length);
        for (int i = 0; i < textStyles; i++)
        {
            if (Get(new TextStyleToken(i)) != other.Get(new TextStyleToken(i)))
                return false;
        }

        // Tokens defined after both themes were built resolve from the defaults of their variants.
        return Variant == other.Variant || !CustomTokens.LayoutDiffers(metrics, textStyles, Variant, other.Variant);
    }

    private void BuildColors(ThemeOverrides? overrides)
    {
        // A token's value may come from another token: one it was defined to follow (defined before it), or one a design
        // or the application makes it follow (ThemeBuilder.Set(token, follows)), which may be defined after it. Each is
        // resolved once, after what it follows; a token that ends up following itself is transparent.
        Color[] colors = _colors;
        var states = new byte[colors.Length]; // 0 not yet, 1 being resolved, 2 resolved.
        for (int i = 1; i < colors.Length; i++)
            ResolveColor(i, colors, states, overrides);
    }

    private void ResolveColor(int id, Color[] colors, byte[] states, ThemeOverrides? overrides)
    {
        if (states[id] == 2)
            return;
        if (states[id] == 1)
        {
            colors[id] = default;
            return;
        }

        states[id] = 1;
        ThemeVariant variant = Variant;
        int follows = 0;
        if (overrides is not null && overrides.ColorLinks.TryGet(id, out int link) && link != 0)
        {
            follows = link;
        }
        else if (overrides is not null && overrides.Colors.TryGet(id, out Color value))
        {
            colors[id] = value;
        }
        else
        {
            int source = CustomTokens.Source(id, variant);
            if (variant == ThemeVariant.HighContrast)
            {
                if (source is > 0 and < 10)
                    colors[id] = RoleColor((byte)source);
                else if (source < 0)
                    follows = -source;
                else
                    colors[id] = CustomTokens.Color(id, variant);
            }
            else if (source > 0)
            {
                follows = source;
            }
            else
            {
                colors[id] = source < 0 ? AccentPalette.Shade(-source - 1).WithAlpha(CustomTokens.Color(id, variant).A) : CustomTokens.Color(id, variant);
            }
        }

        if (follows > 0 && follows < colors.Length)
        {
            ResolveColor(follows, colors, states, overrides);
            colors[id] = colors[follows];
        }

        states[id] = 2;
    }

    private void BuildStrokes()
    {
        Stroke[] strokes = _strokes;
        for (int i = 1; i < strokes.Length; i++)
        {
            StrokeDefinition definition = CustomTokens.Stroke(i, Variant);
            strokes[i] = new Stroke(Get(definition.Main), Get(definition.EdgeColor), definition.Edge);
        }

        _effective?.ApplyStrokes(strokes);
    }

    private void BuildElevations()
    {
        Elevation[] elevations = _elevations;
        for (int i = 1; i < elevations.Length; i++)
            elevations[i] = CustomTokens.Elevation(i, Variant);
        _effective?.ApplyElevations(elevations);
    }

    private Color RoleColor(byte role)
    {
        HighContrastColors c = HighContrastColors;
        return role switch
        {
            1 => c.Window,
            2 => c.WindowText,
            3 => c.ButtonFace,
            4 => c.ButtonText,
            5 => c.Highlight,
            6 => c.HighlightText,
            7 => c.GrayText,
            8 => c.Hotlight,
            _ => default,
        };
    }

}

/// <summary>Collects token changes for <see cref="Theme.With(Action{ThemeBuilder})"/>.</summary>
public sealed class ThemeBuilder
{
    private readonly ThemeOverrides _overrides;

    internal ThemeBuilder(ThemeOverrides? existing)
    {
        _overrides = existing?.Clone() ?? new ThemeOverrides();
    }

    /// <summary>Sets a colour token.</summary>
    public ThemeBuilder Set(ColorToken token, Color value)
    {
        int id = Require(token.Id);
        _overrides.Colors.Set(id, value);
        if (_overrides.ColorLinks.TryGet(id, out _))
            _overrides.ColorLinks.Set(id, 0);
        return this;
    }

    /// <summary>
    /// Makes a colour token follow another in this theme, whichever of them was defined first: its value is the other's,
    /// with the accent and every change the theme makes to it. How a design gives the core's tokens its own:
    /// <c>theme.Set(ThemeColors.HoverFill, MyColors.HoverFill)</c>.
    /// </summary>
    /// <param name="token">The token to set.</param>
    /// <param name="follows">The token it follows.</param>
    public ThemeBuilder Set(ColorToken token, ColorToken follows)
    {
        _overrides.ColorLinks.Set(Require(token.Id), Require(follows.Id));
        return this;
    }

    /// <summary>Sets a border brush token.</summary>
    public ThemeBuilder Set(StrokeToken token, Stroke value)
    {
        _overrides.Strokes.Set(Require(token.Id), value);
        return this;
    }

    /// <summary>Sets a metric token.</summary>
    public ThemeBuilder Set(MetricToken token, float value)
    {
        _overrides.Metrics.Set(Require(token.Id), value);
        return this;
    }

    /// <summary>Sets a text style token.</summary>
    public ThemeBuilder Set(TextStyleToken token, TextStyle value)
    {
        _overrides.TextStyles.Set(Require(token.Id), value);
        return this;
    }

    /// <summary>Sets a motion token.</summary>
    public ThemeBuilder Set(MotionToken token, Motion value)
    {
        _overrides.Motions.Set(Require(token.Id), value);
        return this;
    }

    /// <summary>Sets an elevation token.</summary>
    public ThemeBuilder Set(ElevationToken token, Elevation value)
    {
        _overrides.Elevations.Set(Require(token.Id), value);
        return this;
    }

    /// <summary>Sets an application token of any type.</summary>
    public ThemeBuilder Set<T>(ThemeToken<T> token, T value)
    {
        ArgumentNullException.ThrowIfNull(token);
        _overrides.GenericValues.Set(token.Id, value);
        return this;
    }

    internal ThemeOverrides Build() => _overrides;

    private static int Require(int id) => id != 0 ? id : throw new ArgumentException("The token is not defined.", "token");
}

/// <summary>The tokens a theme changes from their defined values.</summary>
internal sealed class ThemeOverrides
{
    public Entries<Color> Colors;
    public Entries<int> ColorLinks; // A token's id to the id of the token it follows; 0 for none (a fixed colour set later).
    public Entries<Stroke> Strokes;
    public Entries<float> Metrics;
    public Entries<TextStyle> TextStyles;
    public Entries<Motion> Motions;
    public Entries<Elevation> Elevations;
    public Entries<object?> GenericValues;

    /// <summary>A design's values with an application's changes over them.</summary>
    public static ThemeOverrides? Combine(ThemeOverrides? design, ThemeOverrides? application)
    {
        if (design is null || application is null)
            return application ?? design;
        ThemeOverrides combined = design.Clone();
        application.Colors.CopyTo(ref combined.Colors);
        application.ColorLinks.CopyTo(ref combined.ColorLinks);
        application.ClearLinksOfColors(ref combined.ColorLinks);
        application.Strokes.CopyTo(ref combined.Strokes);
        application.Metrics.CopyTo(ref combined.Metrics);
        application.TextStyles.CopyTo(ref combined.TextStyles);
        application.Motions.CopyTo(ref combined.Motions);
        application.Elevations.CopyTo(ref combined.Elevations);
        application.GenericValues.CopyTo(ref combined.GenericValues);
        return combined;
    }

    /// <summary>A fixed colour set by the application replaces a link the design made for the same token.</summary>
    private void ClearLinksOfColors(ref Entries<int> links)
    {
        for (int i = 0; i < Colors.Count; i++)
        {
            int id = Colors.IdAt(i);
            if (links.TryGet(id, out _) && !(ColorLinks.TryGet(id, out int own) && own != 0))
                links.Set(id, 0);
        }
    }

    public ThemeOverrides Clone() => new()
    {
        Colors = Colors.Clone(),
        ColorLinks = ColorLinks.Clone(),
        Strokes = Strokes.Clone(),
        Metrics = Metrics.Clone(),
        TextStyles = TextStyles.Clone(),
        Motions = Motions.Clone(),
        Elevations = Elevations.Clone(),
        GenericValues = GenericValues.Clone(),
    };

    public void ApplyStrokes(Stroke[] strokes) => Strokes.ApplyTo(strokes);

    public void ApplyMetrics(ref float[] metrics) => Metrics.ApplyGrowing(ref metrics);

    public void ApplyTextStyles(ref TextStyle[] styles) => TextStyles.ApplyGrowing(ref styles);

    public void ApplyMotions(ref Motion[] motions) => Motions.ApplyGrowing(ref motions);

    public void ApplyElevations(Elevation[] elevations) => Elevations.ApplyTo(elevations);

    public object?[]? Generic()
    {
        if (GenericValues.Count == 0)
            return null;
        var values = new object?[CustomTokens.GenericCount + 1];
        GenericValues.ApplyTo(values);
        return values;
    }

    /// <summary>A small list of (id, value) pairs; later settings of an id replace earlier ones.</summary>
    internal struct Entries<T>
    {
        private int[]? _ids;
        private T[]? _values;

        public int Count { get; private set; }

        public void Set(int id, T value)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_ids![i] == id)
                {
                    _values![i] = value;
                    return;
                }
            }

            if (_ids is null || Count == _ids.Length)
            {
                int size = Math.Max(4, Count * 2);
                Array.Resize(ref _ids, size);
                Array.Resize(ref _values, size);
            }

            _ids[Count] = id;
            _values![Count] = value;
            Count++;
        }

        public readonly bool TryGet(int id, out T value)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_ids![i] == id)
                {
                    value = _values![i];
                    return true;
                }
            }

            value = default!;
            return false;
        }

        public readonly void ApplyTo(T[] target)
        {
            for (int i = 0; i < Count; i++)
            {
                if ((uint)_ids![i] < (uint)target.Length)
                    target[_ids[i]] = _values![i];
            }
        }

        public readonly void ApplyGrowing(ref T[] target)
        {
            for (int i = 0; i < Count; i++)
            {
                int id = _ids![i];
                if (id >= target.Length)
                    Array.Resize(ref target, id + 1);
                target[id] = _values![i];
            }
        }

        public readonly int IdAt(int index) => _ids![index];

        public readonly void CopyTo(ref Entries<T> target)
        {
            for (int i = 0; i < Count; i++)
                target.Set(_ids![i], _values![i]);
        }

        public readonly Entries<T> Clone()
        {
            Entries<T> copy = default;
            for (int i = 0; i < Count; i++)
                copy.Set(_ids![i], _values![i]);
            return copy;
        }
    }
}
