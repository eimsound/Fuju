using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using System.Globalization;

namespace Fuju.Fluent;

/// <summary>
/// A colour as hue, saturation, value and alpha: what a colour spectrum and colour sliders work in, so that a hue is
/// kept while the colour is grey or black.
/// </summary>
public readonly struct HsvColor : IEquatable<HsvColor>
{
    /// <summary>Creates a colour; each number is brought into its range.</summary>
    /// <param name="hue">The hue, in degrees from 0 to 360.</param>
    /// <param name="saturation">The saturation, from 0 to 1.</param>
    /// <param name="value">The value (brightness), from 0 to 1.</param>
    /// <param name="alpha">The alpha, from 0 (transparent) to 1.</param>
    public HsvColor(double hue, double saturation, double value, double alpha = 1)
    {
        Hue = Within(hue, 360);
        Saturation = Within(saturation, 1);
        Value = Within(value, 1);
        Alpha = Within(alpha, 1);
    }

    /// <summary>The hue, in degrees from 0 to 360.</summary>
    public double Hue { get; }

    /// <summary>The saturation, from 0 to 1.</summary>
    public double Saturation { get; }

    /// <summary>The value (brightness), from 0 to 1.</summary>
    public double Value { get; }

    /// <summary>The alpha, from 0 to 1.</summary>
    public double Alpha { get; }

    /// <summary>The colour in sRGB, each channel rounded to a byte.</summary>
    public Color ToColor()
    {
        ToRgb(Hue, Saturation, Value, out byte r, out byte g, out byte b);
        return Color.Rgba(r, g, b, (byte)Math.Round(Alpha * 255));
    }

    /// <summary>The hue, saturation, value and alpha of a colour; a grey has the hue 0.</summary>
    public static HsvColor FromColor(Color color) => FromColor(color, default);

    /// <summary>
    /// As <see cref="FromColor(Color)"/>, keeping what the colour does not say from <paramref name="keep"/>: the hue of
    /// a grey or black.
    /// </summary>
    /// <param name="color">The colour.</param>
    /// <param name="keep">The colour shown before.</param>
    public static HsvColor FromColor(Color color, HsvColor keep)
    {
        double r = Math.Clamp(color.R, 0f, 1f);
        double g = Math.Clamp(color.G, 0f, 1f);
        double b = Math.Clamp(color.B, 0f, 1f);
        double max = Math.Max(r, Math.Max(g, b));
        double delta = max - Math.Min(r, Math.Min(g, b));
        double h = keep.Hue;
        double s = max > 0 ? delta / max : 0;
        if (delta > 0)
        {
            h = max == r ? 60 * (((g - b) / delta) % 6)
                : max == g ? 60 * (((b - r) / delta) + 2)
                : 60 * (((r - g) / delta) + 4);
            if (h < 0)
                h += 360;
        }

        return new HsvColor(h, s, max, color.A);
    }

    /// <inheritdoc/>
    public bool Equals(HsvColor other) => Hue == other.Hue && Saturation == other.Saturation && Value == other.Value && Alpha == other.Alpha;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is HsvColor other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Hue, Saturation, Value, Alpha);

    /// <summary>Whether two colours have the same numbers.</summary>
    public static bool operator ==(HsvColor left, HsvColor right) => left.Equals(right);

    /// <summary>Whether two colours differ in some number.</summary>
    public static bool operator !=(HsvColor left, HsvColor right) => !left.Equals(right);

    internal static void ToRgb(double h, double s, double v, out byte r, out byte g, out byte b)
    {
        double sector = ((h % 360) + 360) % 360 / 60;
        double c = v * s;
        double x = c * (1 - Math.Abs((sector % 2) - 1));
        double m = v - c;

        double r1, g1, b1;
        switch ((int)sector)
        {
            case 0: r1 = c; g1 = x; b1 = 0; break;
            case 1: r1 = x; g1 = c; b1 = 0; break;
            case 2: r1 = 0; g1 = c; b1 = x; break;
            case 3: r1 = 0; g1 = x; b1 = c; break;
            case 4: r1 = x; g1 = 0; b1 = c; break;
            default: r1 = c; g1 = 0; b1 = x; break;
        }

        r = (byte)Math.Clamp((int)Math.Round((r1 + m) * 255), 0, 255);
        g = (byte)Math.Clamp((int)Math.Round((g1 + m) * 255), 0, 255);
        b = (byte)Math.Clamp((int)Math.Round((b1 + m) * 255), 0, 255);
    }

    private static double Within(double number, double maximum) => number > 0 ? Math.Min(number, maximum) : 0;
}

/// <summary>One number of an <see cref="HsvColor"/>, which a colour slider changes.</summary>
public enum ColorChannel
{
    /// <summary>The hue, in degrees.</summary>
    Hue,

    /// <summary>The saturation.</summary>
    Saturation,

    /// <summary>The value (brightness).</summary>
    Value,

    /// <summary>The alpha.</summary>
    Alpha,
}

/// <summary>
/// Which two numbers a colour spectrum shows, the first along it (around it, in a ring) and the second up it (from a
/// ring's centre): WinUI's <c>ColorSpectrumComponents</c>.
/// </summary>
public enum ColorSpectrumComponents
{
    /// <summary>Hue along, value up.</summary>
    HueValue,

    /// <summary>Value along, hue up.</summary>
    ValueHue,

    /// <summary>Hue along, saturation up.</summary>
    HueSaturation,

    /// <summary>Saturation along, hue up.</summary>
    SaturationHue,

    /// <summary>Saturation along, value up.</summary>
    SaturationValue,

    /// <summary>Value along, saturation up.</summary>
    ValueSaturation,
}

/// <summary>The shape of a colour spectrum: WinUI's <c>ColorSpectrumShape</c>.</summary>
public enum ColorSpectrumShape
{
    /// <summary>A rectangle.</summary>
    Box,

    /// <summary>A disc: the first number around it, the second from its centre.</summary>
    Ring,
}

// The ranges the spectrum and the sliders let the user choose within, in the units of HsvColor.
internal sealed class ColorBounds
{
    private readonly double[] _minimum = [0, 0, 0, 0];
    private readonly double[] _maximum = [360, 1, 1, 1];

    public double Minimum(ColorChannel channel) => _minimum[(int)channel];

    public double Maximum(ColorChannel channel) => _maximum[(int)channel];

    public void Set(ColorChannel channel, double minimum, double maximum)
    {
        double full = channel == ColorChannel.Hue ? 360 : 1;
        if (!(minimum >= 0 && maximum <= full && minimum <= maximum))
            throw new ArgumentOutOfRangeException(nameof(minimum), "The range must lie within the channel's, its minimum first.");
        _minimum[(int)channel] = minimum;
        _maximum[(int)channel] = maximum;
    }

    public static double Read(HsvColor color, ColorChannel channel) => channel switch
    {
        ColorChannel.Hue => color.Hue,
        ColorChannel.Saturation => color.Saturation,
        ColorChannel.Value => color.Value,
        _ => color.Alpha,
    };

    public static HsvColor With(HsvColor color, ColorChannel channel, double number) => channel switch
    {
        ColorChannel.Hue => new(number, color.Saturation, color.Value, color.Alpha),
        ColorChannel.Saturation => new(color.Hue, number, color.Value, color.Alpha),
        ColorChannel.Value => new(color.Hue, color.Saturation, number, color.Alpha),
        _ => new(color.Hue, color.Saturation, color.Value, number),
    };
}

// The two-dimensional spectrum: a canvas, its bitmap, and the pointer and keyboard that move its reticle.
internal sealed class ColorSpectrumPart : IDisposable
{
    private const int Size = ColorPickerStyles.SpectrumBitmapSize;

    private readonly Func<HsvColor> _read;
    private readonly Action<HsvColor> _write;
    private readonly ColorBounds _bounds;
    private readonly byte[] _pixels = new byte[Size * Size * 4];
    private Bitmap? _bitmap;
    private double _renderedRest = double.NaN;
    private int _renderedLayout = -1;
    private byte _components = (byte)ColorSpectrumComponents.SaturationValue;
    private byte _shape = (byte)ColorSpectrumShape.Box;

    public ColorSpectrumPart(Func<HsvColor> read, Action<HsvColor> write, ColorBounds bounds)
    {
        _read = read;
        _write = write;
        _bounds = bounds;
        Canvas = UI.Canvas(Paint)
            .Height(ColorPickerStyles.SpectrumHeight)
            .MinWidth(ColorPickerStyles.SpectrumMinWidth)
            .Cursor(CursorShape.Crosshair)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Focusable()
            .FocusVisible(static s => s.FocusVisual())
            .Draggable(OnDrag)
            .Role(SemanticRole.Canvas)
            .Semantics(s => s.Name(ControlStrings.Current.ColorSpectrum).Value(ColorHex.Format(_read().ToColor(), true)));
        Canvas.OnControlKeyDown(OnKeyDown);
    }

    public CanvasNode Canvas { get; }

    public Action<DragEventArgs>? Dragged { get; set; }

    public ColorSpectrumComponents Components
    {
        get => (ColorSpectrumComponents)_components;
        set
        {
            _components = (byte)value;
            Canvas.Invalidate();
        }
    }

    public ColorSpectrumShape Shape
    {
        get => (ColorSpectrumShape)_shape;
        set
        {
            _shape = (byte)value;
            Canvas.Invalidate();
        }
    }

    public ColorChannel First => Components switch
    {
        ColorSpectrumComponents.HueValue or ColorSpectrumComponents.HueSaturation => ColorChannel.Hue,
        ColorSpectrumComponents.SaturationHue or ColorSpectrumComponents.SaturationValue => ColorChannel.Saturation,
        _ => ColorChannel.Value,
    };

    public ColorChannel Second => Components switch
    {
        ColorSpectrumComponents.ValueHue or ColorSpectrumComponents.SaturationHue => ColorChannel.Hue,
        ColorSpectrumComponents.HueSaturation or ColorSpectrumComponents.ValueSaturation => ColorChannel.Saturation,
        _ => ColorChannel.Value,
    };

    /// <summary>The number the spectrum leaves to a slider.</summary>
    public ColorChannel Rest => (ColorChannel)(3 - (int)First - (int)Second);

    public void Dispose()
    {
        _bitmap?.Dispose();
        _bitmap = null;
        _renderedRest = double.NaN;
    }

    private void Move(double first, double second)
    {
        HsvColor color = _read();
        ColorChannel x = First;
        ColorChannel y = Second;
        first = Math.Clamp(first, _bounds.Minimum(x), _bounds.Maximum(x));
        second = Math.Clamp(second, _bounds.Minimum(y), _bounds.Maximum(y));
        _write(ColorBounds.With(ColorBounds.With(color, x, first), y, second));
    }

    private double At(ColorChannel channel, double fraction) =>
        _bounds.Minimum(channel) + Math.Clamp(fraction, 0, 1) * (_bounds.Maximum(channel) - _bounds.Minimum(channel));

    private double Fraction(HsvColor color, ColorChannel channel)
    {
        double span = _bounds.Maximum(channel) - _bounds.Minimum(channel);
        return span > 0 ? Math.Clamp((ColorBounds.Read(color, channel) - _bounds.Minimum(channel)) / span, 0, 1) : 0;
    }

    private void OnDrag(DragEventArgs e)
    {
        if (!Canvas.IsEffectivelyEnabled)
            return;
        Size size = Canvas.Bounds.Size;
        if (size.Width > 0 && size.Height > 0 && e.Phase is DragPhase.Started or DragPhase.Moved)
        {
            if (Shape == ColorSpectrumShape.Ring)
            {
                double radius = Math.Min(size.Width, size.Height) / 2.0;
                double dx = e.Position.X - size.Width / 2.0;
                double dy = size.Height / 2.0 - e.Position.Y;
                double turn = Math.Atan2(dy, dx) / (2 * Math.PI);
                Move(At(First, turn < 0 ? turn + 1 : turn), At(Second, Math.Sqrt(dx * dx + dy * dy) / radius));
            }
            else
            {
                Move(At(First, e.Position.X / size.Width), At(Second, 1 - e.Position.Y / size.Height));
            }
        }

        Dragged?.Invoke(e);
    }

    private void OnKeyDown(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || e.Target != Canvas || !Canvas.IsEffectivelyEnabled)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;

        double step = (e.Modifiers & KeyModifiers.Shift) != 0 ? 0.1 : 0.02;
        double across = 0;
        double up = 0;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowLeft: across = -step; break;
            case NamedKey.ArrowRight: across = step; break;
            case NamedKey.ArrowUp: up = step; break;
            case NamedKey.ArrowDown: up = -step; break;
            default: return;
        }

        HsvColor color = _read();
        ColorChannel x = First;
        ColorChannel y = Second;
        Move(
            ColorBounds.Read(color, x) + across * (x == ColorChannel.Hue ? 360 : 1),
            ColorBounds.Read(color, y) + up * (y == ColorChannel.Hue ? 360 : 1));
        e.Handled = true;
    }

    private void Paint(CanvasContext c)
    {
        float w = c.Size.Width;
        float h = c.Size.Height;
        if (w <= 0 || h <= 0)
            return;

        HsvColor color = _read();
        EnsureBitmap(color);

        bool ring = Shape == ColorSpectrumShape.Ring;
        float side = MathF.Min(w, h);
        Rect bounds = ring ? new Rect((w - side) / 2, (h - side) / 2, side, side) : new Rect(0, 0, w, h);
        var radii = new CornerRadii(ring ? side / 2 : c.Resolve(FluentMetrics.ControlCornerRadius));
        float opacity = c.IsDisabled ? 0.5f : 1f;

        c.DrawImage(_bitmap!, bounds, radii, opacity);

        double first = Fraction(color, First);
        double second = Fraction(color, Second);
        Point at = ring
            ? new Point(
                (float)(w / 2 + Math.Cos(first * 2 * Math.PI) * second * side / 2),
                (float)(h / 2 - Math.Sin(first * 2 * Math.PI) * second * side / 2))
            : new Point((float)(first * w), (float)((1 - second) * h));
        c.PushClip(bounds, radii);
        float r = ColorPickerStyles.ReticleRadius;
        c.StrokePath(c.NewPath().AddCircle(at, r + 0.75f), Color.Black.WithAlpha(0.6f * opacity), 1.5f);
        c.StrokePath(c.NewPath().AddCircle(at, r), Color.White.WithAlpha(opacity), 2f);
        c.PopClip();

        c.DrawRect(bounds, Color.Transparent, c.Resolve(ColorPickerStyles.CardStrokeColorDefault), 1, radii);
    }

    private void EnsureBitmap(HsvColor color)
    {
        ColorChannel x = First;
        ColorChannel y = Second;
        ColorChannel rest = Rest;
        bool ring = Shape == ColorSpectrumShape.Ring;
        double held = ColorBounds.Read(color, rest);
        // What the pixels depend on beside the held number: the axes, the shape and the ranges.
        int layout = HashCode.Combine(_components, _shape, _bounds.Minimum(x), _bounds.Maximum(x), _bounds.Minimum(y), _bounds.Maximum(y));
        if (_bitmap is { IsDisposed: false } && _renderedRest.Equals(held) && _renderedLayout == layout)
            return;

        int index = 0;
        for (int row = 0; row < Size; row++)
        {
            double down = row / (double)(Size - 1);
            for (int column = 0; column < Size; column++)
            {
                double along = column / (double)(Size - 1);
                double first = along;
                double second = 1 - down;
                if (ring)
                {
                    double dx = along * 2 - 1;
                    double dy = 1 - down * 2;
                    double turn = Math.Atan2(dy, dx) / (2 * Math.PI);
                    first = turn < 0 ? turn + 1 : turn;
                    second = Math.Min(1, Math.Sqrt(dx * dx + dy * dy));
                }

                HsvColor pixel = ColorBounds.With(ColorBounds.With(color, x, At(x, first)), y, At(y, second));
                HsvColor.ToRgb(pixel.Hue, pixel.Saturation, pixel.Value, out byte red, out byte green, out byte blue);
                _pixels[index++] = red;
                _pixels[index++] = green;
                _pixels[index++] = blue;
                _pixels[index++] = 255;
            }
        }

        if (_bitmap is { IsDisposed: false })
            _bitmap.Update(_pixels);
        else
            _bitmap = new Bitmap(Size, Size, _pixels);
        _renderedRest = held;
        _renderedLayout = layout;
    }
}

// A bar that shows one number's range in the current colour, with a thumb: the range behaviour of the core gives it its
// keys, its steps (which .OnStep replaces) and what assistive technologies are told.
internal sealed class ColorSliderPart : IDisposable
{
    private const int Width = ColorPickerStyles.HueBitmapWidth;

    private readonly Func<HsvColor> _read;
    private readonly Action<HsvColor> _write;
    private readonly ColorBounds _bounds;
    private readonly Signal<byte> _channel;
    private readonly byte[] _pixels = new byte[Width * 4];
    private readonly Checkerboard _checkerboard = new();
    private Bitmap? _bitmap;
    private int _renderedKey;

    public ColorSliderPart(ColorChannel channel, Func<HsvColor> read, Action<HsvColor> write, ColorBounds bounds)
    {
        _read = read;
        _write = write;
        _bounds = bounds;
        _channel = new((byte)channel);
        Canvas = UI.Canvas(Paint)
            .Height(ColorPickerStyles.SliderHitHeight)
            .Cursor(CursorShape.PointingHand)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .FocusVisible(static s => s.FocusVisual())
            .Draggable(OnDrag, axis: Orientation.Horizontal);
        Canvas.OnControlKeyDown(OnKeyDown);
        Canvas.Adjustable(
                () => ColorBounds.Read(_read(), Channel) * Unit,
                number => Set(number / Unit),
                () => _bounds.Minimum(Channel) * Unit,
                () => _bounds.Maximum(Channel) * Unit,
                static () => 1,
                () => LargeChange)
            .Semantics(s => s.Name(Name()));
    }

    public CanvasNode Canvas { get; }

    public Action<DragEventArgs>? Dragged { get; set; }

    public ColorChannel Channel
    {
        get => (ColorChannel)_channel.Value;
        set
        {
            _channel.Value = (byte)value;
            Canvas.Invalidate();
        }
    }

    // The units of the range as the keyboard and assistive technologies see it: degrees, per cent, or a byte of alpha.
    private double Unit => Channel switch
    {
        ColorChannel.Hue => 1,
        ColorChannel.Alpha => 255,
        _ => 100,
    };

    private double LargeChange => Channel == ColorChannel.Alpha ? 16 : 10;

    public void Dispose()
    {
        _bitmap?.Dispose();
        _bitmap = null;
        _checkerboard.Dispose();
    }

    private string Name() => Channel switch
    {
        ColorChannel.Hue => ControlStrings.Current.Hue,
        ColorChannel.Saturation => ControlStrings.Current.Saturation,
        ColorChannel.Value => ControlStrings.Current.Brightness,
        _ => ControlStrings.Current.Alpha,
    };

    private void Set(double number)
    {
        ColorChannel channel = Channel;
        number = Math.Clamp(number, _bounds.Minimum(channel), _bounds.Maximum(channel));
        _write(ColorBounds.With(_read(), channel, number));
    }

    private void OnDrag(DragEventArgs e)
    {
        if (!Canvas.IsEffectivelyEnabled)
            return;
        Size size = Canvas.Bounds.Size;
        if (size.Width > 0 && e.Phase is DragPhase.Started or DragPhase.Moved)
        {
            float pad = ColorPickerStyles.ThumbRadius;
            float travel = MathF.Max(1f, size.Width - 2 * pad);
            float x = Canvas.IsRightToLeft ? size.Width - pad - e.Position.X : e.Position.X - pad;
            ColorChannel channel = Channel;
            double minimum = _bounds.Minimum(channel);
            double number = minimum + Math.Clamp(x / travel, 0f, 1f) * (_bounds.Maximum(channel) - minimum);
            if (channel == ColorChannel.Alpha)
                number = Math.Round(number * 255) / 255;
            Set(number);
        }

        Dragged?.Invoke(e);
    }

    // Page Up, Page Down and the arrows with Shift take the large step, which the range behaviour leaves to its user.
    private void OnKeyDown(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || e.Target != Canvas || !Canvas.IsEffectivelyEnabled)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;

        bool shift = (e.Modifiers & KeyModifiers.Shift) != 0;
        bool rtl = Canvas.IsRightToLeft;
        int direction = e.Key.Named switch
        {
            NamedKey.PageUp => 1,
            NamedKey.PageDown => -1,
            NamedKey.ArrowUp when shift => 1,
            NamedKey.ArrowDown when shift => -1,
            NamedKey.ArrowRight when shift => rtl ? -1 : 1,
            NamedKey.ArrowLeft when shift => rtl ? 1 : -1,
            _ => 0,
        };
        if (direction == 0)
            return;

        double amount = direction * LargeChange;
        if (!Canvas.InvokeStep(amount))
            Set((ColorBounds.Read(_read(), Channel) * Unit + amount) / Unit);
        e.Handled = true;
    }

    private void Paint(CanvasContext c)
    {
        float w = c.Size.Width;
        float h = c.Size.Height;
        if (w <= 0 || h <= 0)
            return;

        HsvColor color = _read();
        ColorChannel channel = Channel;
        bool rtl = c.IsRightToLeft;
        EnsureBitmap(color, channel, rtl);

        float barHeight = MathF.Min(ColorPickerStyles.SliderHeight, h);
        var bar = new Rect(0, (h - barHeight) / 2f, w, barHeight);
        var radii = new CornerRadii(barHeight / 2f);
        float opacity = c.IsDisabled ? 0.5f : 1f;

        if (channel == ColorChannel.Alpha)
        {
            int width = Math.Clamp((int)MathF.Round(w), 1, 1024);
            int height = Math.Clamp((int)MathF.Round(barHeight), 1, 256);
            c.DrawImage(_checkerboard.For(c, width, height), bar, radii, opacity);
        }

        c.DrawImage(_bitmap!, bar, radii, opacity);
        c.DrawRect(bar, Color.Transparent, c.Resolve(ColorPickerStyles.CardStrokeColorDefault), 1, radii);

        double span = _bounds.Maximum(channel) - _bounds.Minimum(channel);
        double fraction = span > 0 ? Math.Clamp((ColorBounds.Read(color, channel) - _bounds.Minimum(channel)) / span, 0, 1) : 0;
        float pad = ColorPickerStyles.ThumbRadius;
        float thumb = c.FromStart(pad + (float)fraction * MathF.Max(0f, w - 2 * pad));
        HsvColor indicator = channel switch
        {
            ColorChannel.Hue => new HsvColor(color.Hue, 1, 1),
            _ => new HsvColor(color.Hue, color.Saturation, color.Value),
        };
        DrawThumb(c, new Point(thumb, h / 2f), indicator.ToColor(), opacity);
    }

    private static void DrawThumb(CanvasContext c, Point center, Color dot, float opacity)
    {
        float radius = ColorPickerStyles.ThumbRadius;
        Color fill = c.Resolve(ColorPickerStyles.ThumbFill);
        Color border = c.Resolve(ColorPickerStyles.ThumbBorder);
        c.FillCircle(center, radius, fill.WithAlpha(fill.A * opacity));
        c.StrokePath(c.NewPath().AddCircle(center, radius - 0.5f), border.WithAlpha(border.A * opacity), 1f);
        c.FillCircle(center, radius - 3.5f, dot.WithAlpha(dot.A * opacity));
    }

    private void EnsureBitmap(HsvColor color, ColorChannel channel, bool rtl)
    {
        // The hue bar shows the pure hues whatever the colour; the others show their range in it.
        HsvColor basis = channel == ColorChannel.Hue ? new HsvColor(0, 1, 1) : ColorBounds.With(color, channel, 0);
        double minimum = _bounds.Minimum(channel);
        double maximum = _bounds.Maximum(channel);
        int key = HashCode.Combine((int)channel, rtl, basis, minimum, maximum);
        if (_bitmap is { IsDisposed: false } && _renderedKey == key)
            return;

        int index = 0;
        for (int column = 0; column < Width; column++)
        {
            double along = column / (double)(Width - 1);
            double number = minimum + (rtl ? 1 - along : along) * (maximum - minimum);
            HsvColor pixel = ColorBounds.With(basis, channel, number);
            HsvColor.ToRgb(pixel.Hue, pixel.Saturation, pixel.Value, out byte r, out byte g, out byte b);
            byte a = channel == ColorChannel.Alpha ? (byte)Math.Round(number * 255) : (byte)255;
            _pixels[index++] = (byte)((r * a + 127) / 255);
            _pixels[index++] = (byte)((g * a + 127) / 255);
            _pixels[index++] = (byte)((b * a + 127) / 255);
            _pixels[index++] = a;
        }

        if (_bitmap is { IsDisposed: false })
            _bitmap.Update(_pixels);
        else
            _bitmap = new Bitmap(Width, 1, _pixels);
        _renderedKey = key;
    }
}

// The squares shown behind a translucent colour, made again when the size or the theme's colours change.
internal sealed class Checkerboard : IDisposable
{
    private Bitmap? _bitmap;
    private Color _light;
    private Color _dark;

    public Bitmap For(CanvasContext c, int width, int height)
    {
        Color light = c.Resolve(ColorPickerStyles.CheckerLight);
        Color dark = c.Resolve(ColorPickerStyles.CheckerDark);
        if (_bitmap is { IsDisposed: false } && _bitmap.Width == width && _bitmap.Height == height && _light == light && _dark == dark)
            return _bitmap;

        var pixels = new byte[width * height * 4];
        int cell = ColorPickerStyles.CheckerCellSize;
        int index = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color color = (((x / cell) ^ (y / cell)) & 1) == 0 ? light : dark;
                float alpha = color.A;
                pixels[index++] = (byte)MathF.Round(color.R * alpha * 255f);
                pixels[index++] = (byte)MathF.Round(color.G * alpha * 255f);
                pixels[index++] = (byte)MathF.Round(color.B * alpha * 255f);
                pixels[index++] = (byte)MathF.Round(alpha * 255f);
            }
        }

        if (_bitmap is { IsDisposed: false } && _bitmap.Width == width && _bitmap.Height == height)
        {
            _bitmap.Update(pixels);
        }
        else
        {
            _bitmap?.Dispose();
            _bitmap = new Bitmap(width, height, pixels);
        }

        _light = light;
        _dark = dark;
        return _bitmap;
    }

    public void Dispose()
    {
        _bitmap?.Dispose();
        _bitmap = null;
    }
}

// A field for a colour written #RRGGBB or #AARRGGBB, which writes it on Enter or when the focus leaves.
internal sealed class ColorHex
{
    private readonly Func<Color> _read;
    private readonly Action<Color> _write;
    private bool _alpha;
    private bool _writing;
    private bool _editing;

    public ColorHex(Func<Color> read, Action<Color> write, bool alpha)
    {
        _read = read;
        _write = write;
        _alpha = alpha;
        Field = UI.TextField("")
            .FontFeatures(Typography.FontFeatures.TabularFigures)
            .MaxLength(9)
            .AccessibleName(static () => ControlStrings.Current.Hex);
        Field.OnTextChanged(_ =>
        {
            if (!_writing)
                _editing = true;
        });
        Field.OnFocusChanged(focused =>
        {
            if (!focused)
                Commit();
        });
        Field.OnControlKeyDown(OnKeyDown, first: true);
        Describe();
    }

    public TextEditorNode Field { get; }

    public bool IsAlphaEnabled
    {
        get => _alpha;
        set
        {
            _alpha = value;
            Describe();
        }
    }

    /// <summary>Shows the colour, unless the user is in the middle of writing one.</summary>
    public void Show()
    {
        if (_editing && Field.IsFocused)
            return;
        _editing = false;
        Write(Format(_read(), _alpha));
    }

    private void Describe()
    {
        Field.PlaceholderText = _alpha ? "#AARRGGBB" : "#RRGGBB";
        _editing = false;
        Show();
    }

    private void OnKeyDown(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || Field.IsComposing || !Field.IsEffectivelyEnabled || Field.IsReadOnly)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift)) != 0)
            return;

        if (e.Key.Named == NamedKey.Enter)
        {
            Commit();
            e.Handled = true;
        }
        else if (e.Key.Named == NamedKey.Escape && _editing)
        {
            _editing = false;
            Write(Format(_read(), _alpha));
            e.Handled = true;
        }
    }

    private void Commit()
    {
        _editing = false;
        if (TryParse(Field.Text, _alpha, out Color color))
            _write(color);
        Write(Format(_read(), _alpha));
    }

    private void Write(string text)
    {
        if (string.Equals(Field.Text, text, StringComparison.Ordinal))
            return;
        _writing = true;
        try
        {
            Field.Text = text;
        }
        finally
        {
            _writing = false;
        }
    }

    public static string Format(Color color, bool alpha)
    {
        byte r = Byte(color.R);
        byte g = Byte(color.G);
        byte b = Byte(color.B);
        return alpha
            ? string.Create(CultureInfo.InvariantCulture, $"#{Byte(color.A):X2}{r:X2}{g:X2}{b:X2}")
            : string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}");
    }

    public static byte Byte(float component) => (byte)Math.Clamp((int)MathF.Round(Math.Clamp(component, 0f, 1f) * 255f), 0, 255);

    // #RGB, #ARGB, #RRGGBB or #AARRGGBB, the number sign optional.
    private static bool TryParse(string text, bool alpha, out Color color)
    {
        color = default;
        ReadOnlySpan<char> span = text.AsSpan().Trim();
        if (span.Length > 0 && span[0] == '#')
            span = span[1..];
        if (span.Length is not (3 or 4 or 6 or 8) || !uint.TryParse(span, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint n))
            return false;

        bool brief = span.Length < 6;
        int bits = brief ? 4 : 8;
        uint mask = brief ? 0xFu : 0xFFu;
        uint scale = brief ? 17u : 1u;
        byte Part(int index) => (byte)(((n >> (index * bits)) & mask) * scale);
        byte a = alpha && span.Length is 4 or 8 ? Part(3) : (byte)255;
        color = Color.Rgba(Part(2), Part(1), Part(0), a);
        return true;
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// The two-dimensional spectrum of a colour picker on its own (WinUI's <c>ColorSpectrum</c>): two numbers of a
    /// colour, chosen with the pointer or the arrows (with <c>Shift</c> in larger steps). 200 by 200 or wider.
    /// </summary>
    /// <param name="color">Reads the colour shown; tracked.</param>
    /// <param name="setColor">Writes the colour the user chose, which differs in the two numbers shown.</param>
    /// <param name="components">Which two numbers; saturation along and value up by default.</param>
    /// <param name="shape">A rectangle or a disc.</param>
    /// <param name="onDrag">Hears a pointer's drag from start to end, after the colour it chose was written.</param>
    public static CanvasNode ColorSpectrum(
        Func<HsvColor> color,
        Action<HsvColor> setColor,
        ColorSpectrumComponents components = ColorSpectrumComponents.SaturationValue,
        ColorSpectrumShape shape = ColorSpectrumShape.Box,
        Action<DragEventArgs>? onDrag = null)
    {
        ArgumentNullException.ThrowIfNull(color);
        ArgumentNullException.ThrowIfNull(setColor);
        var part = new ColorSpectrumPart(color, setColor, new ColorBounds()) { Components = components, Shape = shape, Dragged = onDrag };
        Scope.Current?.CancellationToken.Register(part.Dispose);
        return part.Canvas;
    }

    /// <summary>
    /// A colour slider on its own: a bar of one number's range in the current colour, with a thumb. It is a slider to
    /// the keyboard and to assistive technologies (arrows step, <c>Page Up</c>, <c>Page Down</c> and <c>Shift</c> take
    /// larger steps), and <c>.OnStep</c> takes the steps over.
    /// </summary>
    /// <param name="channel">The number it changes.</param>
    /// <param name="color">Reads the colour shown; tracked.</param>
    /// <param name="setColor">Writes the colour the user chose.</param>
    /// <param name="onDrag">Hears a pointer's drag from start to end, after the colour it chose was written.</param>
    public static CanvasNode ColorSlider(ColorChannel channel, Func<HsvColor> color, Action<HsvColor> setColor, Action<DragEventArgs>? onDrag = null)
    {
        ArgumentNullException.ThrowIfNull(color);
        ArgumentNullException.ThrowIfNull(setColor);
        var part = new ColorSliderPart(channel, color, setColor, new ColorBounds()) { Dragged = onDrag };
        Scope.Current?.CancellationToken.Register(part.Dispose);
        return part.Canvas;
    }

    /// <summary>
    /// A field for a colour written <c>#RRGGBB</c>, or <c>#AARRGGBB</c> with alpha (the short forms are read too),
    /// which writes it on <c>Enter</c> or when the focus leaves; <c>Escape</c> gives the edit up.
    /// </summary>
    /// <param name="color">Reads the colour shown; tracked.</param>
    /// <param name="setColor">Writes the colour the user typed.</param>
    /// <param name="isAlphaEnabled">Whether the alpha is shown and read.</param>
    public static TextEditorNode ColorHexBox(Func<Color> color, Action<Color> setColor, bool isAlphaEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(color);
        ArgumentNullException.ThrowIfNull(setColor);
        var hex = new ColorHex(color, setColor, isAlphaEnabled);
        Binding<Color>.Start(hex.Field, color, (_, _) => hex.Show());
        return hex.Field;
    }
}
