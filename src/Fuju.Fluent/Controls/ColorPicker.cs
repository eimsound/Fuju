using Fuju.Controls;
using System.Globalization;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>
/// The looks, dimensions and tokens of <see cref="FluentUI.ColorPicker(Func{Color}, Action{Color}, bool, bool, bool)"/>,
/// matching WinUI 3's <c>ColorPicker</c>.
/// </summary>
public static class ColorPickerStyles
{
    /// <summary>The height of the 2D saturation/value spectrum, in logical pixels.</summary>
    public const float SpectrumHeight = 200;

    /// <summary>The minimum width of the 2D saturation/value spectrum, in logical pixels.</summary>
    public const float SpectrumMinWidth = 200;

    /// <summary>The height of the hue and alpha colour bars, in logical pixels.</summary>
    public const float SliderHeight = 14;

    /// <summary>The interactive height of each colour slider row (including its thumb), in logical pixels.</summary>
    public const float SliderHitHeight = 20;

    /// <summary>The width of the colour preview swatch beside the spectrum, in logical pixels.</summary>
    public const float PreviewWidth = 44;

    /// <summary>The radius of each slider's circular thumb, in logical pixels.</summary>
    public const float ThumbRadius = 8;

    /// <summary>The radius of the spectrum's selection reticle, in logical pixels.</summary>
    public const float ReticleRadius = 6;

    /// <summary>The spacing between major sections of the picker, in logical pixels.</summary>
    public const float SectionSpacing = 12;

    /// <summary>The spacing between inputs in a row, in logical pixels.</summary>
    public const float InputSpacing = 8;

    /// <summary>The vertical gap between a channel label and its input field, in logical pixels.</summary>
    public const float ChannelLabelSpacing = 4;

    internal const int SpectrumBitmapSize = 128;
    internal const int HueBitmapWidth = 360;
    internal const int AlphaBitmapWidth = 128;
    internal const int CheckerCellSize = 5;

    /// <summary>Border around the spectrum, sliders and preview swatch: <c>CardStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken CardStrokeColorDefault =
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>Foreground of the Hex and R/G/B/A labels: <c>TextFillColorSecondary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken LabelForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary>Fill of the hue and alpha slider thumbs: <c>ControlSolidFillColorDefault</c>, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ThumbFill =
        ColorToken.DefineAlias(FluentColors.ControlSolidFillColorDefault, HighContrastRole.ButtonFace);

    /// <summary>Border of the hue and alpha slider thumbs: <c>ControlStrongStrokeColorDefault</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken ThumbBorder =
        ColorToken.DefineAlias(FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.ButtonText);

    /// <summary>Light square of the transparency checkerboard, Window in high contrast.</summary>
    // Source: WinUI ColorPicker checkerboard contrast squares (#FFFFFFFF light, #FF2D2D2D dark).
    public static readonly ColorToken CheckerLight =
        ColorToken.Define(Color.Rgb(0xFF, 0xFF, 0xFF), Color.Rgb(0x2D, 0x2D, 0x2D), HighContrastRole.Window);

    /// <summary>Dark square of the transparency checkerboard, ButtonFace in high contrast.</summary>
    // Source: WinUI ColorPicker checkerboard contrast squares (#FFE6E6E6 light, #FF1E1E1E dark).
    public static readonly ColorToken CheckerDark =
        ColorToken.Define(Color.Rgb(0xE6, 0xE6, 0xE6), Color.Rgb(0x1E, 0x1E, 0x1E), HighContrastRole.ButtonFace);
}

/// <summary>
/// A colour picker: WinUI's <c>ColorPicker</c>, combining a 2D saturation/value spectrum, hue slider, optional alpha
/// slider, preview swatch, hex text field and RGBA numeric channel inputs. Made by
/// <see cref="FluentUI.ColorPicker(Func{Color}, Action{Color}, bool, bool, bool)"/> or
/// <see cref="FluentUI.ColorPicker(Color, bool, bool, bool)"/>.
/// </summary>
public sealed partial class ColorPickerNode : Layout
{
    private readonly Func<Color> _color;
    private readonly Action<Color> _setColor;
    private readonly ColumnLayout _root;
    private readonly byte[] _spectrumPixels = new byte[ColorPickerStyles.SpectrumBitmapSize * ColorPickerStyles.SpectrumBitmapSize * 4];
    private readonly byte[] _huePixels = new byte[ColorPickerStyles.HueBitmapWidth * 4];
    private readonly byte[] _alphaPixels = new byte[ColorPickerStyles.AlphaBitmapWidth * 4];

    private double _h;
    private double _s;
    private double _v;
    private byte _a = 255;
    private Color _currentColor;
    private Color _lastPushed;
    private bool _hasLastPushed;
    private bool _suppressHexChange;
    private bool _isEditingHex;

    private Bitmap? _spectrumBitmap;
    private double _renderedSpectrumHue = double.NaN;

    private Bitmap? _hueBitmap;
    private bool _renderedHueRtl;

    private Bitmap? _alphaBitmap;
    private int _renderedAlphaRgb = -1;
    private bool _renderedAlphaRtl;

    private Bitmap? _alphaCheckerBitmap;
    private Color _alphaCheckerLight;
    private Color _alphaCheckerDark;

    private Bitmap? _previewCheckerBitmap;
    private Color _previewCheckerLight;
    private Color _previewCheckerDark;

    internal ColorPickerNode(
        Func<Color> color,
        Action<Color> setColor,
        bool isAlphaEnabled,
        bool isHexInputVisible,
        bool isChannelInputsVisible)
    {
        ArgumentNullException.ThrowIfNull(color);
        ArgumentNullException.ThrowIfNull(setColor);

        _color = color;
        _setColor = setColor;
        IsAlphaEnabled = isAlphaEnabled;
        IsHexInputVisible = isHexInputVisible;
        IsChannelInputsVisible = isChannelInputsVisible;

        Color initial = Reactive.Untracked(color);
        if (!isAlphaEnabled)
            initial = initial.WithAlpha(1f);
        RgbToHsv(initial, ref _h, ref _s, ref _v, out _a);
        if (!isAlphaEnabled)
            _a = 255;
        _currentColor = initial;
        _lastPushed = initial;
        _hasLastPushed = true;

        Spectrum = UI.Canvas(PaintSpectrum)
            .Height(ColorPickerStyles.SpectrumHeight)
            .MinWidth(ColorPickerStyles.SpectrumMinWidth)
            .Grow()
            .Cursor(CursorShape.Crosshair)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Focusable()
            .FocusVisible(static s => s.FocusVisual())
            .Draggable(OnSpectrumDrag)
            .Role(SemanticRole.Canvas)
            .Semantics(s => s.Name(ControlStrings.Current.ColorSpectrum).Value(FormatHexText(CurrentColor, IsAlphaEnabled)));
        Spectrum.OnControlKeyDown(OnSpectrumKeyDown);

        PreviewSwatch = UI.Canvas(PaintPreview)
            .Width(ColorPickerStyles.PreviewWidth)
            .Height(ColorPickerStyles.SpectrumHeight)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Role(SemanticRole.Image)
            .Semantics(s => s.Name(ControlStrings.Current.ColorPreview).Value(FormatHexText(CurrentColor, IsAlphaEnabled)));

        RowLayout topRow = UI.Row(Spectrum, PreviewSwatch)
            .Gap(ColorPickerStyles.SectionSpacing)
            .AlignItems(Align.Stretch);

        HueSlider = UI.Canvas(PaintHue)
            .Height(ColorPickerStyles.SliderHitHeight)
            .Cursor(CursorShape.PointingHand)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Focusable()
            .FocusVisible(static s => s.FocusVisual())
            .Draggable(OnHueDrag, axis: Orientation.Horizontal)
            .Semantics(new SliderSemantics(this, isAlpha: false));
        HueSlider.OnControlKeyDown(OnHueKeyDown);

        _root = UI.Column(topRow, HueSlider)
            .Gap(ColorPickerStyles.SectionSpacing)
            .AlignItems(Align.Stretch);

        if (isAlphaEnabled)
        {
            AlphaSlider = UI.Canvas(PaintAlpha)
                .Height(ColorPickerStyles.SliderHitHeight)
                .Cursor(CursorShape.PointingHand)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Focusable()
                .FocusVisible(static s => s.FocusVisual())
                .Draggable(OnAlphaDrag, axis: Orientation.Horizontal)
                .Semantics(new SliderSemantics(this, isAlpha: true));
            AlphaSlider.OnControlKeyDown(OnAlphaKeyDown);
            _root.Add(AlphaSlider);
        }

        if (isHexInputVisible)
        {
            TextNode hexLabel = UI.Text(static () => ControlStrings.Current.Hex)
                .TextStyle(FluentTextStyles.Caption)
                .Color(ColorPickerStyles.LabelForeground);
            TextEditorNode hexField = UI.TextField("")
                .FontFeatures(FontFeatures.TabularFigures)
                .Placeholder(isAlphaEnabled ? "#AARRGGBB" : "#RRGGBB")
                .MaxLength(9)
                .LabelledBy(hexLabel)
                .AccessibleName(static () => ControlStrings.Current.Hex)
                .Grow();
            hexField.OnTextChanged(OnHexTextChanged);
            hexField.OnFocusChanged(OnHexFocusChanged);

            hexField.OnControlKeyDown(OnHexKeyDown, first: true);

            HexField = hexField;
            SetHexFieldText(FormatHexText(_currentColor, IsAlphaEnabled));
            _root.Add(UI.Row(hexLabel, hexField)
                .Gap(ColorPickerStyles.InputSpacing)
                .AlignItems(Align.Center));
        }

        if (isChannelInputsVisible)
        {
            RowLayout channelsRow = new RowLayout()
                .Gap(ColorPickerStyles.InputSpacing)
                .AlignItems(Align.Stretch);

            RedBox = CreateChannelBox(
                static () => ControlStrings.Current.RedShort,
                static () => ControlStrings.Current.Red,
                () => ToByte(CurrentColor.R),
                v => SetChannelRgb(ToByte(v), ToByte(_currentColor.G), ToByte(_currentColor.B), _a),
                channelsRow);

            GreenBox = CreateChannelBox(
                static () => ControlStrings.Current.GreenShort,
                static () => ControlStrings.Current.Green,
                () => ToByte(CurrentColor.G),
                v => SetChannelRgb(ToByte(_currentColor.R), ToByte(v), ToByte(_currentColor.B), _a),
                channelsRow);

            BlueBox = CreateChannelBox(
                static () => ControlStrings.Current.BlueShort,
                static () => ControlStrings.Current.Blue,
                () => ToByte(CurrentColor.B),
                v => SetChannelRgb(ToByte(_currentColor.R), ToByte(_currentColor.G), ToByte(v), _a),
                channelsRow);

            if (isAlphaEnabled)
            {
                AlphaBox = CreateChannelBox(
                    static () => ControlStrings.Current.AlphaShort,
                    static () => ControlStrings.Current.Alpha,
                    () => Alpha,
                    v => ApplyHsv(_h, _s, _v, ToByte(v)),
                    channelsRow);
            }

            _root.Add(channelsRow);
        }

        float minWidth = isAlphaEnabled && isChannelInputsVisible ? 280 : 256;
        this.MinWidth(minWidth)
            .Role(SemanticRole.Group)
            .Semantics(s => s.Value(FormatHexText(CurrentColor, IsAlphaEnabled)));

        AddChild(_root);
        Binding<Color>.Start(this, color, static (n, v) => ((ColorPickerNode)n).OnBoundColorChanged(v));
    }

    /// <summary>The currently selected colour; reading it is tracked.</summary>
    public Color CurrentColor
    {
        get => Get(ref _currentColor);
        private set => Set(ref _currentColor, value);
    }

    /// <summary>The current hue, in degrees from 0 to 360; reading it is tracked.</summary>
    public double Hue
    {
        get => Get(ref _h);
        private set => Set(ref _h, value);
    }

    /// <summary>The current saturation, from 0 to 1; reading it is tracked.</summary>
    public double Saturation
    {
        get => Get(ref _s);
        private set => Set(ref _s, value);
    }

    /// <summary>The current value (brightness), from 0 to 1; reading it is tracked.</summary>
    public double Value
    {
        get => Get(ref _v);
        private set => Set(ref _v, value);
    }

    /// <summary>The current alpha channel, from 0 to 255; reading it is tracked.</summary>
    public byte Alpha
    {
        get => Get(ref _a);
        private set => Set(ref _a, value);
    }

    /// <summary>Whether alpha editing (slider, alpha channel box and 8-digit hex) is enabled.</summary>
    public bool IsAlphaEnabled { get; }

    /// <summary>Whether the hexadecimal text field is shown.</summary>
    public bool IsHexInputVisible { get; }

    /// <summary>Whether the RGBA numeric channel inputs are shown.</summary>
    public bool IsChannelInputsVisible { get; }

    /// <summary>The 2D saturation/value spectrum canvas.</summary>
    public CanvasNode Spectrum { get; }

    /// <summary>The horizontal hue slider canvas.</summary>
    public CanvasNode HueSlider { get; }

    /// <summary>The horizontal alpha slider canvas, or <see langword="null"/> when <see cref="IsAlphaEnabled"/> is <see langword="false"/>.</summary>
    public CanvasNode? AlphaSlider { get; }

    /// <summary>The colour preview swatch canvas beside the spectrum.</summary>
    public CanvasNode PreviewSwatch { get; }

    /// <summary>The hexadecimal text field, or <see langword="null"/> when <see cref="IsHexInputVisible"/> is <see langword="false"/>.</summary>
    public TextEditorNode? HexField { get; }

    /// <summary>The red channel input, or <see langword="null"/> when <see cref="IsChannelInputsVisible"/> is <see langword="false"/>.</summary>
    public NumberBoxNode? RedBox { get; }

    /// <summary>The green channel input, or <see langword="null"/> when <see cref="IsChannelInputsVisible"/> is <see langword="false"/>.</summary>
    public NumberBoxNode? GreenBox { get; }

    /// <summary>The blue channel input, or <see langword="null"/> when <see cref="IsChannelInputsVisible"/> is <see langword="false"/>.</summary>
    public NumberBoxNode? BlueBox { get; }

    /// <summary>The alpha channel input, or <see langword="null"/> when <see cref="IsChannelInputsVisible"/> or <see cref="IsAlphaEnabled"/> is <see langword="false"/>.</summary>
    public NumberBoxNode? AlphaBox { get; }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild root = children[0];
        Size size = root.Measure(constraints);
        root.Place(0, 0);
        return constraints.Constrain(size);
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        DisposeBitmaps();
    }

    private NumberBoxNode CreateChannelBox(
        Func<string> shortLabel,
        Func<string> accessibleName,
        Func<double> getter,
        Action<double> setter,
        RowLayout row)
    {
        TextNode label = UI.Text(shortLabel)
            .TextStyle(FluentTextStyles.Caption)
            .Color(ColorPickerStyles.LabelForeground);
        NumberBoxNode box = FluentUI.NumberBox(
            getter,
            v =>
            {
                // A cleared box writes no value; the channel keeps the one it had, and the box shows it again.
                if (!double.IsNaN(v))
                    setter(v);
            },
            minimum: 0,
            maximum: 255,
            smallChange: 1,
            largeChange: 16,
            numberFormat: "F0",
            spinButtonPlacement: NumberBoxSpinButtonPlacement.Hidden);
        box.Field.LabelledBy(label).AccessibleName(accessibleName);
        row.Add(UI.Column(label, box)
            .Gap(ColorPickerStyles.ChannelLabelSpacing)
            .AlignItems(Align.Stretch)
            .Grow());
        return box;
    }

    // ---- Sync & HSV state ----

    private void OnBoundColorChanged(Color incoming)
    {
        if (!IsAlphaEnabled)
            incoming = incoming.WithAlpha(1f);

        if (_hasLastPushed && SameBytes(incoming, _lastPushed))
            return;

        double h = _h;
        double s = _s;
        double v = _v;
        RgbToHsv(incoming, ref h, ref s, ref v, out byte a);
        if (!IsAlphaEnabled)
            a = 255;

        _hasLastPushed = true;
        _lastPushed = incoming;
        SetStateValues(h, s, v, a, incoming);
    }

    private void ApplyHsv(double h, double s, double v, byte a)
    {
        h = Math.Clamp(h, 0.0, 360.0);
        s = Math.Clamp(s, 0.0, 1.0);
        v = Math.Clamp(v, 0.0, 1.0);
        if (!IsAlphaEnabled)
            a = 255;

        Color next = HsvToColor(h, s, v, a);
        _hasLastPushed = true;
        _lastPushed = next;
        SetStateValues(h, s, v, a, next);
        _setColor(next);
    }

    private void SetChannelRgb(byte r, byte g, byte b, byte a)
    {
        if (!IsAlphaEnabled)
            a = 255;

        Color next = Color.Rgba(r, g, b, a);
        double h = _h;
        double s = _s;
        double v = _v;
        RgbToHsv(next, ref h, ref s, ref v, out _);

        _hasLastPushed = true;
        _lastPushed = next;
        SetStateValues(h, s, v, a, next);
        _setColor(next);
    }

    private void SetStateValues(double h, double s, double v, byte a, Color color)
    {
        Hue = h;
        Saturation = s;
        Value = v;
        Alpha = a;
        CurrentColor = color;
        SyncHexField();
        InvalidateCanvases();
    }

    private void InvalidateCanvases()
    {
        Spectrum.Invalidate();
        HueSlider.Invalidate();
        AlphaSlider?.Invalidate();
        PreviewSwatch.Invalidate();
    }

    // ---- Pointer & keyboard input ----

    private void OnSpectrumDrag(DragEventArgs e)
    {
        if (!IsEffectivelyEnabled || e.Phase is not (DragPhase.Started or DragPhase.Moved))
            return;
        Size size = Spectrum.Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0)
            return;

        double s = Math.Clamp(e.Position.X / size.Width, 0.0, 1.0);
        double v = Math.Clamp(1.0 - (e.Position.Y / size.Height), 0.0, 1.0);
        ApplyHsv(_h, s, v, _a);
    }

    private void OnSpectrumKeyDown(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || e.Target != Spectrum || !IsEffectivelyEnabled)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;

        double step = (e.Modifiers & KeyModifiers.Shift) != 0 ? 0.1 : 0.02;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowLeft:
                ApplyHsv(_h, Math.Clamp(_s - step, 0.0, 1.0), _v, _a);
                break;
            case NamedKey.ArrowRight:
                ApplyHsv(_h, Math.Clamp(_s + step, 0.0, 1.0), _v, _a);
                break;
            case NamedKey.ArrowUp:
                ApplyHsv(_h, _s, Math.Clamp(_v + step, 0.0, 1.0), _a);
                break;
            case NamedKey.ArrowDown:
                ApplyHsv(_h, _s, Math.Clamp(_v - step, 0.0, 1.0), _a);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnHueDrag(DragEventArgs e)
    {
        if (!IsEffectivelyEnabled || e.Phase is not (DragPhase.Started or DragPhase.Moved))
            return;
        double fraction = PointToSliderFraction(HueSlider, e.Position.X);
        ApplyHsv(fraction * 360.0, _s, _v, _a);
    }

    private void OnHueKeyDown(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || e.Target != HueSlider || !IsEffectivelyEnabled)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;

        double step = (e.Modifiers & KeyModifiers.Shift) != 0 ? 10.0 : 1.0;
        bool rtl = HueSlider.IsRightToLeft;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowLeft:
                ApplyHsv(_h + (rtl ? step : -step), _s, _v, _a);
                break;
            case NamedKey.ArrowRight:
                ApplyHsv(_h + (rtl ? -step : step), _s, _v, _a);
                break;
            case NamedKey.ArrowUp:
            case NamedKey.PageUp:
                ApplyHsv(_h + (e.Key.Named == NamedKey.PageUp ? 10.0 : step), _s, _v, _a);
                break;
            case NamedKey.ArrowDown:
            case NamedKey.PageDown:
                ApplyHsv(_h - (e.Key.Named == NamedKey.PageDown ? 10.0 : step), _s, _v, _a);
                break;
            case NamedKey.Home:
                ApplyHsv(0.0, _s, _v, _a);
                break;
            case NamedKey.End:
                ApplyHsv(360.0, _s, _v, _a);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnAlphaDrag(DragEventArgs e)
    {
        if (!IsEffectivelyEnabled || AlphaSlider is null || e.Phase is not (DragPhase.Started or DragPhase.Moved))
            return;
        double fraction = PointToSliderFraction(AlphaSlider, e.Position.X);
        byte alpha = (byte)Math.Clamp((int)Math.Round(fraction * 255.0), 0, 255);
        ApplyHsv(_h, _s, _v, alpha);
    }

    private void OnAlphaKeyDown(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || e.Target != AlphaSlider || !IsEffectivelyEnabled)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;

        int step = (e.Modifiers & KeyModifiers.Shift) != 0 ? 16 : 1;
        bool rtl = AlphaSlider!.IsRightToLeft;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowLeft:
                ApplyHsv(_h, _s, _v, (byte)Math.Clamp(_a + (rtl ? step : -step), 0, 255));
                break;
            case NamedKey.ArrowRight:
                ApplyHsv(_h, _s, _v, (byte)Math.Clamp(_a + (rtl ? -step : step), 0, 255));
                break;
            case NamedKey.ArrowUp:
            case NamedKey.PageUp:
                ApplyHsv(_h, _s, _v, (byte)Math.Clamp(_a + (e.Key.Named == NamedKey.PageUp ? 16 : step), 0, 255));
                break;
            case NamedKey.ArrowDown:
            case NamedKey.PageDown:
                ApplyHsv(_h, _s, _v, (byte)Math.Clamp(_a - (e.Key.Named == NamedKey.PageDown ? 16 : step), 0, 255));
                break;
            case NamedKey.Home:
                ApplyHsv(_h, _s, _v, 0);
                break;
            case NamedKey.End:
                ApplyHsv(_h, _s, _v, 255);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private static double PointToSliderFraction(CanvasNode slider, float localX)
    {
        Size size = slider.Bounds.Size;
        if (size.Width <= 0)
            return 0;
        float pad = ColorPickerStyles.ThumbRadius;
        float travel = MathF.Max(1f, size.Width - (2f * pad));
        float x = slider.IsRightToLeft ? size.Width - pad - localX : localX - pad;
        return Math.Clamp(x / travel, 0.0, 1.0);
    }

    // ---- Hex field ----

    private void OnHexTextChanged(string _)
    {
        if (_suppressHexChange)
            return;
        _isEditingHex = true;
    }

    private void OnHexFocusChanged(bool focused)
    {
        if (!focused)
            CommitHex();
    }

    private void OnHexKeyDown(KeyEventArgs e)
    {
        if (HexField is null || e.Kind != KeyEventKind.Down || e.Handled || HexField.IsComposing)
            return;
        if (!IsEffectivelyEnabled || HexField.IsReadOnly)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift)) != 0)
            return;

        if (e.Key.Named == NamedKey.Enter)
        {
            CommitHex();
            e.Handled = true;
        }
        else if (e.Key.Named == NamedKey.Escape && _isEditingHex)
        {
            _isEditingHex = false;
            SetHexFieldText(FormatHexText(_currentColor, IsAlphaEnabled));
            e.Handled = true;
        }
    }

    private void CommitHex()
    {
        if (HexField is null)
            return;
        _isEditingHex = false;
        if (TryParseHex(HexField.Text, IsAlphaEnabled, out byte r, out byte g, out byte b, out byte a))
            SetChannelRgb(r, g, b, a);
        SetHexFieldText(FormatHexText(_currentColor, IsAlphaEnabled));
    }

    private void SyncHexField()
    {
        if (HexField is null || (_isEditingHex && HexField.IsFocused))
            return;
        _isEditingHex = false;
        SetHexFieldText(FormatHexText(_currentColor, IsAlphaEnabled));
    }

    private void SetHexFieldText(string text)
    {
        if (HexField is null || string.Equals(HexField.Text, text, StringComparison.Ordinal))
            return;
        _suppressHexChange = true;
        try
        {
            HexField.Text = text;
        }
        finally
        {
            _suppressHexChange = false;
        }
    }

    // ---- Canvas painting & bitmaps ----

    private void PaintSpectrum(CanvasContext c)
    {
        float w = c.Size.Width;
        float h = c.Size.Height;
        if (w <= 0 || h <= 0)
            return;

        double hue = Hue;
        double sat = Saturation;
        double val = Value;

        EnsureSpectrumBitmap(hue);

        float radius = c.Resolve(FluentMetrics.ControlCornerRadius);
        var bounds = new Rect(0, 0, w, h);
        var radii = new CornerRadii(radius);
        float opacity = c.IsDisabled ? 0.5f : 1f;

        c.DrawImage(_spectrumBitmap!, bounds, radii, opacity);

        float rx = (float)(sat * w);
        float ry = (float)((1.0 - val) * h);
        c.PushClip(bounds, radii);
        float r = ColorPickerStyles.ReticleRadius;
        Color outerRing = Color.Black.WithAlpha(0.6f * opacity);
        Color innerRing = Color.White.WithAlpha(opacity);
        c.StrokePath(c.NewPath().AddCircle(new Point(rx, ry), r + 0.75f), outerRing, 1.5f);
        c.StrokePath(c.NewPath().AddCircle(new Point(rx, ry), r), innerRing, 2f);
        c.PopClip();

        c.DrawRect(bounds, Color.Transparent, c.Resolve(ColorPickerStyles.CardStrokeColorDefault), 1, radii);
    }

    private void PaintHue(CanvasContext c)
    {
        float w = c.Size.Width;
        float h = c.Size.Height;
        if (w <= 0 || h <= 0)
            return;

        double hue = Hue;
        bool rtl = c.IsRightToLeft;
        EnsureHueBitmap(rtl);

        float barHeight = MathF.Min(ColorPickerStyles.SliderHeight, h);
        float barY = (h - barHeight) / 2f;
        var barBounds = new Rect(0, barY, w, barHeight);
        var barRadii = new CornerRadii(barHeight / 2f);
        float opacity = c.IsDisabled ? 0.5f : 1f;

        c.DrawImage(_hueBitmap!, barBounds, barRadii, opacity);
        c.DrawRect(barBounds, Color.Transparent, c.Resolve(ColorPickerStyles.CardStrokeColorDefault), 1, barRadii);

        float pad = ColorPickerStyles.ThumbRadius;
        float travel = MathF.Max(0f, w - (2f * pad));
        float thumbX = c.FromStart(pad + (float)(hue / 360.0) * travel);
        Color indicator = HsvToColor(hue, 1.0, 1.0, 255);
        DrawSliderThumb(c, new Point(thumbX, h / 2f), indicator, opacity);
    }

    private void PaintAlpha(CanvasContext c)
    {
        float w = c.Size.Width;
        float h = c.Size.Height;
        if (w <= 0 || h <= 0)
            return;

        Color color = CurrentColor;
        byte alpha = Alpha;
        bool rtl = c.IsRightToLeft;

        byte r = ToByte(color.R);
        byte g = ToByte(color.G);
        byte b = ToByte(color.B);

        float barHeight = MathF.Min(ColorPickerStyles.SliderHeight, h);
        float barY = (h - barHeight) / 2f;
        var barBounds = new Rect(0, barY, w, barHeight);
        var barRadii = new CornerRadii(barHeight / 2f);
        float opacity = c.IsDisabled ? 0.5f : 1f;

        Color light = c.Resolve(ColorPickerStyles.CheckerLight);
        Color dark = c.Resolve(ColorPickerStyles.CheckerDark);
        int checkerW = Math.Clamp((int)MathF.Round(w), 1, 1024);
        int checkerH = Math.Clamp((int)MathF.Round(barHeight), 1, 256);
        EnsureCheckerboard(ref _alphaCheckerBitmap, ref _alphaCheckerLight, ref _alphaCheckerDark, checkerW, checkerH, light, dark);
        EnsureAlphaBitmap(r, g, b, rtl);

        c.DrawImage(_alphaCheckerBitmap!, barBounds, barRadii, opacity);
        c.DrawImage(_alphaBitmap!, barBounds, barRadii, opacity);
        c.DrawRect(barBounds, Color.Transparent, c.Resolve(ColorPickerStyles.CardStrokeColorDefault), 1, barRadii);

        float pad = ColorPickerStyles.ThumbRadius;
        float travel = MathF.Max(0f, w - (2f * pad));
        float thumbX = c.FromStart(pad + (alpha / 255f) * travel);
        Color thumbIndicator = Color.Rgba(r, g, b, 255);
        DrawSliderThumb(c, new Point(thumbX, h / 2f), thumbIndicator, opacity);
    }

    private void PaintPreview(CanvasContext c)
    {
        float w = c.Size.Width;
        float h = c.Size.Height;
        if (w <= 0 || h <= 0)
            return;

        Color color = CurrentColor;
        float radius = c.Resolve(FluentMetrics.ControlCornerRadius);
        var bounds = new Rect(0, 0, w, h);
        var radii = new CornerRadii(radius);
        float opacity = c.IsDisabled ? 0.5f : 1f;

        Color light = c.Resolve(ColorPickerStyles.CheckerLight);
        Color dark = c.Resolve(ColorPickerStyles.CheckerDark);
        int checkerW = Math.Clamp((int)MathF.Round(w), 1, 512);
        int checkerH = Math.Clamp((int)MathF.Round(h), 1, 512);
        EnsureCheckerboard(ref _previewCheckerBitmap, ref _previewCheckerLight, ref _previewCheckerDark, checkerW, checkerH, light, dark);

        c.DrawImage(_previewCheckerBitmap!, bounds, radii, opacity);
        c.FillRoundedRect(bounds, radii, color.WithAlpha(color.A * opacity));
        c.DrawRect(bounds, Color.Transparent, c.Resolve(ColorPickerStyles.CardStrokeColorDefault), 1, radii);
    }

    private static void DrawSliderThumb(CanvasContext c, Point center, Color dotColor, float opacity)
    {
        float radius = ColorPickerStyles.ThumbRadius;
        Color fill = c.Resolve(ColorPickerStyles.ThumbFill);
        Color border = c.Resolve(ColorPickerStyles.ThumbBorder);

        c.FillCircle(center, radius, fill.WithAlpha(fill.A * opacity));
        c.StrokePath(c.NewPath().AddCircle(center, radius - 0.5f), border.WithAlpha(border.A * opacity), 1f);
        c.FillCircle(center, radius - 3.5f, dotColor.WithAlpha(dotColor.A * opacity));
    }

    private void EnsureSpectrumBitmap(double hue)
    {
        if (_spectrumBitmap is not null && !_spectrumBitmap.IsDisposed && _renderedSpectrumHue.Equals(hue))
            return;

        const int size = ColorPickerStyles.SpectrumBitmapSize;
        int idx = 0;
        for (int y = 0; y < size; y++)
        {
            double v = 1.0 - (y / (double)(size - 1));
            for (int x = 0; x < size; x++)
            {
                double s = x / (double)(size - 1);
                HsvToRgbBytes(hue, s, v, out byte r, out byte g, out byte b);
                _spectrumPixels[idx++] = r;
                _spectrumPixels[idx++] = g;
                _spectrumPixels[idx++] = b;
                _spectrumPixels[idx++] = 255;
            }
        }

        if (_spectrumBitmap is null || _spectrumBitmap.IsDisposed)
            _spectrumBitmap = new Bitmap(size, size, _spectrumPixels);
        else
            _spectrumBitmap.Update(_spectrumPixels);

        _renderedSpectrumHue = hue;
    }

    private void EnsureHueBitmap(bool rtl)
    {
        if (_hueBitmap is not null && !_hueBitmap.IsDisposed && _renderedHueRtl == rtl)
            return;

        const int width = ColorPickerStyles.HueBitmapWidth;
        int idx = 0;
        for (int x = 0; x < width; x++)
        {
            double t = x / (double)(width - 1);
            double h = (rtl ? 1.0 - t : t) * 360.0;
            HsvToRgbBytes(h, 1.0, 1.0, out byte r, out byte g, out byte b);
            _huePixels[idx++] = r;
            _huePixels[idx++] = g;
            _huePixels[idx++] = b;
            _huePixels[idx++] = 255;
        }

        if (_hueBitmap is null || _hueBitmap.IsDisposed)
            _hueBitmap = new Bitmap(width, 1, _huePixels);
        else
            _hueBitmap.Update(_huePixels);

        _renderedHueRtl = rtl;
    }

    private void EnsureAlphaBitmap(byte r, byte g, byte b, bool rtl)
    {
        int rgbKey = (r << 16) | (g << 8) | b;
        if (_alphaBitmap is not null && !_alphaBitmap.IsDisposed && _renderedAlphaRgb == rgbKey && _renderedAlphaRtl == rtl)
            return;

        const int width = ColorPickerStyles.AlphaBitmapWidth;
        int idx = 0;
        for (int x = 0; x < width; x++)
        {
            double t = x / (double)(width - 1);
            if (rtl)
                t = 1.0 - t;
            byte a = (byte)Math.Round(t * 255.0);
            _alphaPixels[idx++] = (byte)((r * a + 127) / 255);
            _alphaPixels[idx++] = (byte)((g * a + 127) / 255);
            _alphaPixels[idx++] = (byte)((b * a + 127) / 255);
            _alphaPixels[idx++] = a;
        }

        if (_alphaBitmap is null || _alphaBitmap.IsDisposed)
            _alphaBitmap = new Bitmap(width, 1, _alphaPixels);
        else
            _alphaBitmap.Update(_alphaPixels);

        _renderedAlphaRgb = rgbKey;
        _renderedAlphaRtl = rtl;
    }

    private static void EnsureCheckerboard(
        ref Bitmap? bitmap,
        ref Color lastLight,
        ref Color lastDark,
        int width,
        int height,
        Color light,
        Color dark)
    {
        if (bitmap is not null && !bitmap.IsDisposed && bitmap.Width == width && bitmap.Height == height &&
            lastLight == light && lastDark == dark)
        {
            return;
        }

        byte lr = ToByte(light.R), lg = ToByte(light.G), lb = ToByte(light.B), la = ToByte(light.A);
        byte dr = ToByte(dark.R), dg = ToByte(dark.G), db = ToByte(dark.B), da = ToByte(dark.A);
        byte lpr = (byte)((lr * la + 127) / 255), lpg = (byte)((lg * la + 127) / 255), lpb = (byte)((lb * la + 127) / 255);
        byte dpr = (byte)((dr * da + 127) / 255), dpg = (byte)((dg * da + 127) / 255), dpb = (byte)((db * da + 127) / 255);

        byte[] pixels = new byte[width * height * 4];
        int cell = ColorPickerStyles.CheckerCellSize;
        int idx = 0;
        for (int y = 0; y < height; y++)
        {
            int cy = (y / cell) & 1;
            for (int x = 0; x < width; x++)
            {
                bool isLight = (((x / cell) & 1) ^ cy) == 0;
                if (isLight)
                {
                    pixels[idx++] = lpr;
                    pixels[idx++] = lpg;
                    pixels[idx++] = lpb;
                    pixels[idx++] = la;
                }
                else
                {
                    pixels[idx++] = dpr;
                    pixels[idx++] = dpg;
                    pixels[idx++] = dpb;
                    pixels[idx++] = da;
                }
            }
        }

        if (bitmap is not null && !bitmap.IsDisposed && bitmap.Width == width && bitmap.Height == height)
        {
            bitmap.Update(pixels);
        }
        else
        {
            bitmap?.Dispose();
            bitmap = new Bitmap(width, height, pixels);
        }

        lastLight = light;
        lastDark = dark;
    }

    private void DisposeBitmaps()
    {
        _spectrumBitmap?.Dispose();
        _spectrumBitmap = null;
        _renderedSpectrumHue = double.NaN;

        _hueBitmap?.Dispose();
        _hueBitmap = null;

        _alphaBitmap?.Dispose();
        _alphaBitmap = null;
        _renderedAlphaRgb = -1;

        _alphaCheckerBitmap?.Dispose();
        _alphaCheckerBitmap = null;

        _previewCheckerBitmap?.Dispose();
        _previewCheckerBitmap = null;
    }

    // ---- Colour math & hex formatting ----

    private static Color HsvToColor(double h, double s, double v, byte a)
    {
        HsvToRgbBytes(h, s, v, out byte r, out byte g, out byte b);
        return Color.Rgba(r, g, b, a);
    }

    private static void HsvToRgbBytes(double h, double s, double v, out byte r, out byte g, out byte b)
    {
        double hh = ((h % 360.0) + 360.0) % 360.0;
        double sat = Math.Clamp(s, 0.0, 1.0);
        double val = Math.Clamp(v, 0.0, 1.0);

        double c = val * sat;
        double sector = hh / 60.0;
        double x = c * (1.0 - Math.Abs((sector % 2.0) - 1.0));
        double m = val - c;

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

        r = (byte)Math.Clamp((int)Math.Round((r1 + m) * 255.0), 0, 255);
        g = (byte)Math.Clamp((int)Math.Round((g1 + m) * 255.0), 0, 255);
        b = (byte)Math.Clamp((int)Math.Round((b1 + m) * 255.0), 0, 255);
    }

    private static void RgbToHsv(Color color, ref double h, ref double s, ref double v, out byte a)
    {
        double r = Math.Clamp(color.R, 0f, 1f);
        double g = Math.Clamp(color.G, 0f, 1f);
        double b = Math.Clamp(color.B, 0f, 1f);
        a = ToByte(color.A);

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        v = max;
        if (max <= 0)
        {
            s = 0;
            return;
        }

        s = delta / max;
        if (delta <= 0)
            return;

        double hue;
        if (max == r)
            hue = 60.0 * (((g - b) / delta) % 6.0);
        else if (max == g)
            hue = 60.0 * (((b - r) / delta) + 2.0);
        else
            hue = 60.0 * (((r - g) / delta) + 4.0);

        if (hue < 0)
            hue += 360.0;

        h = hue;
    }

    private static string FormatHexText(Color color, bool includeAlpha)
    {
        byte r = ToByte(color.R);
        byte g = ToByte(color.G);
        byte b = ToByte(color.B);
        if (includeAlpha)
        {
            byte a = ToByte(color.A);
            return string.Create(CultureInfo.InvariantCulture, $"#{a:X2}{r:X2}{g:X2}{b:X2}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}");
    }

    private static bool TryParseHex(string text, bool isAlphaEnabled, out byte r, out byte g, out byte b, out byte a)
    {
        r = g = b = 0;
        a = 255;
        ReadOnlySpan<char> span = text.AsSpan().Trim();
        if (span.Length > 0 && span[0] == '#')
            span = span.Slice(1);

        if (span.Length == 6)
        {
            return byte.TryParse(span.Slice(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
                && byte.TryParse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
                && byte.TryParse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b);
        }

        if (span.Length == 8)
        {
            bool parsed = byte.TryParse(span.Slice(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte parsedA)
                && byte.TryParse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
                && byte.TryParse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
                && byte.TryParse(span.Slice(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b);
            if (!parsed)
                return false;
            a = isAlphaEnabled ? parsedA : (byte)255;
            return true;
        }

        if (span.Length == 3)
        {
            if (!TryHexNibble(span[0], out byte nr) || !TryHexNibble(span[1], out byte ng) || !TryHexNibble(span[2], out byte nb))
                return false;
            r = (byte)(nr * 17);
            g = (byte)(ng * 17);
            b = (byte)(nb * 17);
            return true;
        }

        if (span.Length == 4)
        {
            if (!TryHexNibble(span[0], out byte na) || !TryHexNibble(span[1], out byte nr) ||
                !TryHexNibble(span[2], out byte ng) || !TryHexNibble(span[3], out byte nb))
                return false;
            a = isAlphaEnabled ? (byte)(na * 17) : (byte)255;
            r = (byte)(nr * 17);
            g = (byte)(ng * 17);
            b = (byte)(nb * 17);
            return true;
        }

        return false;
    }

    private static bool TryHexNibble(char ch, out byte value)
    {
        if ((uint)(ch - '0') <= 9)
        {
            value = (byte)(ch - '0');
            return true;
        }

        if ((uint)(ch - 'A') <= 5)
        {
            value = (byte)(ch - 'A' + 10);
            return true;
        }

        if ((uint)(ch - 'a') <= 5)
        {
            value = (byte)(ch - 'a' + 10);
            return true;
        }

        value = 0;
        return false;
    }

    private static byte ToByte(float component) =>
        (byte)Math.Clamp((int)MathF.Round(Math.Clamp(component, 0f, 1f) * 255f), 0, 255);

    private static byte ToByte(double value) =>
        (byte)Math.Clamp((int)Math.Round(double.IsFinite(value) ? value : 0.0), 0, 255);

    private static bool SameBytes(Color left, Color right) =>
        ToByte(left.R) == ToByte(right.R)
        && ToByte(left.G) == ToByte(right.G)
        && ToByte(left.B) == ToByte(right.B)
        && ToByte(left.A) == ToByte(right.A);

    private sealed class SliderSemantics(ColorPickerNode owner, bool isAlpha) : ISemanticBehaviour
    {
        void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
        {
            double value = isAlpha ? owner.Alpha : owner.Hue;
            double max = isAlpha ? 255.0 : 360.0;
            double jump = isAlpha ? 16.0 : 10.0;
            semantics.Role(SemanticRole.Slider)
                .Name(isAlpha ? ControlStrings.Current.Alpha : ControlStrings.Current.Hue)
                .Orientation(Orientation.Horizontal)
                .Range(value, 0.0, max, 1.0, jump)
                .Actions(SemanticActions.SetValue | SemanticActions.Increment | SemanticActions.Decrement);
        }

        bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
        {
            if (!owner.IsEffectivelyEnabled)
                return false;

            if (isAlpha)
            {
                switch (request.Action)
                {
                    case SemanticAction.Increment:
                        owner.ApplyHsv(owner._h, owner._s, owner._v, (byte)Math.Clamp(owner._a + 1, 0, 255));
                        return true;
                    case SemanticAction.Decrement:
                        owner.ApplyHsv(owner._h, owner._s, owner._v, (byte)Math.Clamp(owner._a - 1, 0, 255));
                        return true;
                    case SemanticAction.SetValue when request.Text is null && double.IsFinite(request.Number):
                        owner.ApplyHsv(owner._h, owner._s, owner._v, ToByte(request.Number));
                        return true;
                    default:
                        return false;
                }
            }

            switch (request.Action)
            {
                case SemanticAction.Increment:
                    owner.ApplyHsv(owner._h + 1.0, owner._s, owner._v, owner._a);
                    return true;
                case SemanticAction.Decrement:
                    owner.ApplyHsv(owner._h - 1.0, owner._s, owner._v, owner._a);
                    return true;
                case SemanticAction.SetValue when request.Text is null && double.IsFinite(request.Number):
                    owner.ApplyHsv(request.Number, owner._s, owner._v, owner._a);
                    return true;
                default:
                    return false;
            }
        }
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A colour picker: WinUI's <c>ColorPicker</c>, bound two ways to a <see cref="Color"/> value.
    /// </summary>
    /// <param name="color">Reads the selected colour; tracked.</param>
    /// <param name="setColor">Writes the new colour when the user picks or edits one.</param>
    /// <param name="isAlphaEnabled">Whether the alpha slider, alpha channel box and alpha hex digits are enabled.</param>
    /// <param name="isHexInputVisible">Whether the hexadecimal text field is shown.</param>
    /// <param name="isChannelInputsVisible">Whether the R, G, B (and A) numeric channel boxes are shown.</param>
    /// <exception cref="ArgumentNullException"><paramref name="color"/> or <paramref name="setColor"/> is <see langword="null"/>.</exception>
    public static ColorPickerNode ColorPicker(
        Func<Color> color,
        Action<Color> setColor,
        bool isAlphaEnabled = true,
        bool isHexInputVisible = true,
        bool isChannelInputsVisible = true) =>
        new(color, setColor, isAlphaEnabled, isHexInputVisible, isChannelInputsVisible);

    /// <summary>
    /// A colour picker holding its own colour, starting at <paramref name="initialColor"/>.
    /// </summary>
    /// <param name="initialColor">The initial colour.</param>
    /// <param name="isAlphaEnabled">Whether the alpha slider, alpha channel box and alpha hex digits are enabled.</param>
    /// <param name="isHexInputVisible">Whether the hexadecimal text field is shown.</param>
    /// <param name="isChannelInputsVisible">Whether the R, G, B (and A) numeric channel boxes are shown.</param>
    public static ColorPickerNode ColorPicker(
        Color initialColor,
        bool isAlphaEnabled = true,
        bool isHexInputVisible = true,
        bool isChannelInputsVisible = true)
    {
        var current = new Signal<Color>(isAlphaEnabled ? initialColor : initialColor.WithAlpha(1f));
        return ColorPicker(() => current.Value, v => current.Value = v, isAlphaEnabled, isHexInputVisible, isChannelInputsVisible);
    }
}
