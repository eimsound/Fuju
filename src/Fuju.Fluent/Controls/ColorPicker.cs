using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks, dimensions and tokens of <see cref="FluentUI.ColorPicker(Func{Color}, Action{Color}, bool, bool, bool)"/>,
/// matching WinUI 3's <c>ColorPicker</c>.
/// </summary>
public static class ColorPickerStyles
{
    /// <summary>The height of the two-dimensional spectrum, in logical pixels.</summary>
    public const float SpectrumHeight = 200;

    /// <summary>The minimum width of the two-dimensional spectrum, in logical pixels.</summary>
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
/// A colour picker: WinUI's <c>ColorPicker</c>, combining a two-dimensional spectrum, a slider of the number it leaves
/// out, an optional alpha slider, a preview swatch, a hex field and RGBA inputs. Made by
/// <see cref="FluentUI.ColorPicker(Func{Color}, Action{Color}, bool, bool, bool)"/> or
/// <see cref="FluentUI.ColorPicker(Color, bool, bool, bool)"/>. Its parts are also controls of their own:
/// <see cref="FluentUI.ColorSpectrum"/>, <see cref="FluentUI.ColorSlider"/> and <see cref="FluentUI.ColorHexBox"/>.
/// </summary>
public sealed partial class ColorPickerNode : Layout
{
    // Ours: the width the sliders and inputs take beside the spectrum in a horizontal picker, the picker's own minimum.
    private const float SideWidth = 256;

    private readonly Func<Color> _color;
    private readonly Action<Color> _setColor;
    private readonly Scope? _buildScope = Scope.Current;
    private readonly ColorBounds _bounds = new();
    private readonly ColorSpectrumPart _spectrum;
    private readonly ColorSliderPart _third;
    private readonly Checkerboard _previewCheckerboard = new();
    private readonly ColumnLayout _controls;
    private readonly ColumnLayout _alphaSlot;
    private readonly ColumnLayout _moreSlot;
    private readonly ColumnLayout _hexSlot;
    private readonly ColumnLayout _channelSlot;
    private readonly Signal<bool> _alphaEnabled;
    private readonly Signal<bool> _hexVisible;
    private readonly Signal<bool> _channelsVisible;
    private readonly Signal<bool> _expanded = new(false);
    private readonly Signal<Func<Color?>?> _previousColor = new(null);

    private ColorSliderPart? _alphaPart;
    private ColorHex? _hex;
    private NumberBoxNode? _redBox;
    private NumberBoxNode? _greenBox;
    private NumberBoxNode? _blueBox;
    private NumberBoxNode? _alphaBox;
    private Node? _alphaColumn;
    private RowLayout? _channelsRow;
    private Action<DragEventArgs>? _dragged;
    private bool _moreVisible;
    private bool _horizontal;

    private double _h;
    private double _s;
    private double _v;
    private byte _a = 255;
    private Color _currentColor;
    private Color _lastPushed;
    private bool _hasLastPushed;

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
        _alphaEnabled = new(isAlphaEnabled);
        _hexVisible = new(isHexInputVisible);
        _channelsVisible = new(isChannelInputsVisible);

        Color initial = Reactive.Untracked(color);
        if (!isAlphaEnabled)
            initial = initial.WithAlpha(1f);
        HsvColor start = HsvColor.FromColor(initial);
        (_h, _s, _v) = (start.Hue, start.Saturation, start.Value);
        _a = isAlphaEnabled ? ColorHex.Byte(initial.A) : (byte)255;
        _currentColor = initial;
        _lastPushed = initial;
        _hasLastPushed = true;

        _spectrum = new ColorSpectrumPart(Hsv, ApplyHsv, _bounds) { Dragged = OnPartDragged };
        _spectrum.Canvas.Grow();

        PreviewSwatch = UI.Canvas(PaintPreview)
            .Width(ColorPickerStyles.PreviewWidth)
            .Height(ColorPickerStyles.SpectrumHeight)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Role(SemanticRole.Image)
            .Semantics(s => s.Name(ControlStrings.Current.ColorPreview).Value(ColorHex.Format(CurrentColor, IsAlphaEnabled)));

        RowLayout topRow = UI.Row(_spectrum.Canvas, PreviewSwatch)
            .Gap(ColorPickerStyles.SectionSpacing)
            .AlignItems(Align.Stretch);

        _third = new ColorSliderPart(ColorChannel.Hue, Hsv, ApplyHsv, _bounds) { Dragged = OnPartDragged };
        _alphaSlot = UI.Column().AlignItems(Align.Stretch);
        _moreSlot = UI.Column().AlignItems(Align.Stretch);
        _hexSlot = UI.Column().AlignItems(Align.Stretch);
        _channelSlot = UI.Column().AlignItems(Align.Stretch);
        _controls = UI.Column(_third.Canvas, _alphaSlot, _moreSlot, _hexSlot, _channelSlot)
            .Gap(ColorPickerStyles.SectionSpacing)
            .AlignItems(Align.Stretch);

        BuildSections();

        float minWidth = isAlphaEnabled && isChannelInputsVisible ? 280 : SideWidth;
        this.MinWidth(minWidth)
            .Role(SemanticRole.Group)
            .Semantics(s => s.Value(ColorHex.Format(CurrentColor, IsAlphaEnabled)));

        AddChild(topRow);
        AddChild(_controls);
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

    /// <summary>
    /// Whether alpha editing (slider, alpha channel box and 8-digit hex) is enabled. Turning it off makes the colour
    /// opaque.
    /// </summary>
    public bool IsAlphaEnabled
    {
        get => _alphaEnabled.Value;
        set
        {
            if (_alphaEnabled.Peek() == value)
                return;
            _alphaEnabled.Value = value;
            BuildSectionsLater();
            if (value)
            {
                _hasLastPushed = false;
                OnBoundColorChanged(Reactive.Untracked(_color));
            }
            else if (_a != 255)
            {
                ApplyHsv(new HsvColor(_h, _s, _v));
            }

            if (_hex is { } hex)
                hex.IsAlphaEnabled = value;
            InvalidateCanvases();
        }
    }

    /// <summary>Whether the hexadecimal text field is shown.</summary>
    public bool IsHexInputVisible
    {
        get => _hexVisible.Value;
        set
        {
            _hexVisible.Value = value;
            BuildSectionsLater();
        }
    }

    /// <summary>Whether the RGBA numeric channel inputs are shown.</summary>
    public bool IsChannelInputsVisible
    {
        get => _channelsVisible.Value;
        set
        {
            _channelsVisible.Value = value;
            BuildSectionsLater();
        }
    }

    /// <summary>
    /// Whether the hex field and the channel inputs stay folded behind a "More" button (WinUI's
    /// <c>IsMoreButtonVisible</c>).
    /// </summary>
    public bool IsMoreButtonVisible
    {
        get => _moreVisible;
        set
        {
            _moreVisible = value;
            BuildSectionsLater();
        }
    }

    /// <summary>
    /// Whether the sliders and inputs stand under the spectrum (<see cref="Orientation.Vertical"/>, the default) or
    /// beside it, at its end.
    /// </summary>
    public Orientation Orientation
    {
        get => _horizontal ? Orientation.Horizontal : Orientation.Vertical;
        set
        {
            if (_horizontal == (value == Orientation.Horizontal))
                return;
            _horizontal = value == Orientation.Horizontal;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// The two numbers the spectrum shows; saturation and value by default. The slider below it shows the third.
    /// </summary>
    public ColorSpectrumComponents SpectrumComponents
    {
        get => _spectrum.Components;
        set
        {
            _spectrum.Components = value;
            _third.Channel = _spectrum.Rest;
        }
    }

    /// <summary>The shape of the spectrum; a rectangle by default.</summary>
    public ColorSpectrumShape SpectrumShape
    {
        get => _spectrum.Shape;
        set => _spectrum.Shape = value;
    }

    /// <summary>The two-dimensional spectrum canvas.</summary>
    public CanvasNode Spectrum => _spectrum.Canvas;

    /// <summary>
    /// The slider of the number the spectrum leaves out: the hue, unless <see cref="SpectrumComponents"/> says otherwise.
    /// </summary>
    public CanvasNode HueSlider => _third.Canvas;

    /// <summary>The horizontal alpha slider canvas, or <see langword="null"/> when <see cref="IsAlphaEnabled"/> is <see langword="false"/>.</summary>
    public CanvasNode? AlphaSlider => IsAlphaEnabled ? _alphaPart?.Canvas : null;

    /// <summary>The colour preview swatch canvas beside the spectrum.</summary>
    public CanvasNode PreviewSwatch { get; }

    /// <summary>The hexadecimal text field, or <see langword="null"/> when <see cref="IsHexInputVisible"/> is <see langword="false"/>.</summary>
    public TextEditorNode? HexField => IsHexInputVisible ? _hex?.Field : null;

    /// <summary>The red channel input, or <see langword="null"/> when <see cref="IsChannelInputsVisible"/> is <see langword="false"/>.</summary>
    public NumberBoxNode? RedBox => IsChannelInputsVisible ? _redBox : null;

    /// <summary>The green channel input, or <see langword="null"/> when <see cref="IsChannelInputsVisible"/> is <see langword="false"/>.</summary>
    public NumberBoxNode? GreenBox => IsChannelInputsVisible ? _greenBox : null;

    /// <summary>The blue channel input, or <see langword="null"/> when <see cref="IsChannelInputsVisible"/> is <see langword="false"/>.</summary>
    public NumberBoxNode? BlueBox => IsChannelInputsVisible ? _blueBox : null;

    /// <summary>The alpha channel input, or <see langword="null"/> when <see cref="IsChannelInputsVisible"/> or <see cref="IsAlphaEnabled"/> is <see langword="false"/>.</summary>
    public NumberBoxNode? AlphaBox => IsChannelInputsVisible && IsAlphaEnabled ? _alphaBox : null;

    /// <summary>
    /// Calls <paramref name="handler"/> for the pointer's drags on the spectrum and the sliders, from their start to
    /// their end, after the colour each step chose was written: one drag, one step of undo.
    /// </summary>
    /// <param name="handler">Hears each drag event.</param>
    public ColorPickerNode OnDrag(Action<DragEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _dragged += handler;
        return this;
    }

    /// <summary>Limits the hues the spectrum and sliders choose from, in degrees; a typed colour is not limited.</summary>
    /// <param name="minimum">The smallest hue, from 0.</param>
    /// <param name="maximum">The largest hue, to 360.</param>
    public ColorPickerNode HueRange(double minimum, double maximum) => Range(ColorChannel.Hue, minimum, maximum);

    /// <summary>Limits the saturations the spectrum and sliders choose from, from 0 to 1.</summary>
    /// <param name="minimum">The smallest saturation.</param>
    /// <param name="maximum">The largest saturation.</param>
    public ColorPickerNode SaturationRange(double minimum, double maximum) => Range(ColorChannel.Saturation, minimum, maximum);

    /// <summary>Limits the values (brightness) the spectrum and sliders choose from, from 0 to 1.</summary>
    /// <param name="minimum">The smallest value.</param>
    /// <param name="maximum">The largest value.</param>
    public ColorPickerNode ValueRange(double minimum, double maximum) => Range(ColorChannel.Value, minimum, maximum);

    /// <summary>
    /// Shows a colour to compare with in the lower half of the preview swatch (WinUI's <c>PreviousColor</c>).
    /// </summary>
    /// <param name="color">Reads the colour, or <see langword="null"/> for none; tracked.</param>
    public ColorPickerNode PreviousColor(Func<Color?> color)
    {
        ArgumentNullException.ThrowIfNull(color);
        _previousColor.Value = color;
        PreviewSwatch.Invalidate();
        return this;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild visual = children[0];
        LayoutChild controls = children[1];
        const float gap = ColorPickerStyles.SectionSpacing;
        if (_horizontal)
        {
            float most = float.IsFinite(constraints.MaxWidth) ? MathF.Max(0, constraints.MaxWidth - gap - SideWidth) : float.PositiveInfinity;
            float least = MathF.Min(most, MathF.Max(0, constraints.MinWidth - gap - SideWidth));
            Size left = visual.Measure(new Constraints(least, most, 0, float.PositiveInfinity));
            Size right = controls.Measure(new Constraints(SideWidth, SideWidth, 0, float.PositiveInfinity));
            visual.Place(0, 0);
            controls.Place(left.Width + gap, 0);
            return constraints.Constrain(new Size(left.Width + gap + right.Width, MathF.Max(left.Height, right.Height)));
        }

        // Each child is measured once: the sliders and inputs first, then the spectrum's row at the width they took.
        Size bottom = controls.Measure(new Constraints(constraints.MinWidth, constraints.MaxWidth, 0, float.PositiveInfinity));
        Size top = visual.Measure(new Constraints(bottom.Width, bottom.Width, 0, float.PositiveInfinity));
        visual.Place(0, 0);
        controls.Place(0, top.Height + gap);
        return constraints.Constrain(new Size(bottom.Width, top.Height + gap + bottom.Height));
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _spectrum.Dispose();
        _third.Dispose();
        _alphaPart?.Dispose();
        _previewCheckerboard.Dispose();
    }

    private ColorPickerNode Range(ColorChannel channel, double minimum, double maximum)
    {
        _bounds.Set(channel, minimum, maximum);
        InvalidateCanvases();
        return this;
    }

    private HsvColor Hsv() => new(Hue, Saturation, Value, Alpha / 255.0);

    private void OnPartDragged(DragEventArgs e) => _dragged?.Invoke(e);

    // ---- Sections ----

    // Parts asked for after the picker was made live in the scope it was made in, or its window's.
    private void BuildSectionsLater() => new Scope(_buildScope ?? WindowHost?.RootScope, this).Run(BuildSections);

    // Creates what is shown for the first time, and shows or hides the rest.
    private void BuildSections()
    {
        bool alpha = _alphaEnabled.Peek();
        bool hex = _hexVisible.Peek();
        bool channels = _channelsVisible.Peek();
        if (alpha && _alphaPart is null)
        {
            _alphaPart = new ColorSliderPart(ColorChannel.Alpha, Hsv, ApplyHsv, _bounds) { Dragged = OnPartDragged };
            _alphaSlot.Add(_alphaPart.Canvas);
        }

        if (hex && _hex is null)
            BuildHexRow();
        if (channels && _channelsRow is null)
            BuildChannelsRow();
        if (channels && alpha && _alphaBox is null)
        {
            _alphaBox = CreateChannelBox(
                static () => ControlStrings.Current.AlphaShort,
                static () => ControlStrings.Current.Alpha,
                () => Alpha,
                v => ApplyHsv(new HsvColor(_h, _s, _v, ColorHex.Byte((float)(v / 255)) / 255.0)));
            _alphaColumn = _alphaBox.Parent;
        }

        if (_moreVisible && _moreSlot.Children.Length == 0)
            BuildMoreButton();

        bool open = !_moreVisible || _expanded.Peek();
        _alphaSlot.IsVisible = alpha;
        _moreSlot.IsVisible = _moreVisible && (hex || channels);
        _hexSlot.IsVisible = hex && open;
        _channelSlot.IsVisible = channels && open;
        if (_alphaColumn is not null)
            _alphaColumn.IsVisible = alpha;
    }

    private void BuildMoreButton()
    {
        _moreSlot.Add(FluentUI.Button(static () => ControlStrings.Current.More, () =>
            {
                _expanded.Value = !_expanded.Peek();
                BuildSectionsLater();
            })
            .Semantics(s => s.Expanded(_expanded.Value)));
    }

    private void BuildHexRow()
    {
        TextNode label = UI.Text(static () => ControlStrings.Current.Hex)
            .TextStyle(FluentTextStyles.Caption)
            .Color(ColorPickerStyles.LabelForeground);
        _hex = new ColorHex(() => _currentColor, SetRgb, _alphaEnabled.Peek());
        _hex.Field.LabelledBy(label).Grow();
        _hexSlot.Add(UI.Row(label, _hex.Field)
            .Gap(ColorPickerStyles.InputSpacing)
            .AlignItems(Align.Center));
    }

    private void BuildChannelsRow()
    {
        _channelsRow = new RowLayout()
            .Gap(ColorPickerStyles.InputSpacing)
            .AlignItems(Align.Stretch);
        _redBox = CreateChannelBox(
            static () => ControlStrings.Current.RedShort,
            static () => ControlStrings.Current.Red,
            () => ColorHex.Byte(CurrentColor.R),
            v => SetRgb(Color.Rgba(ToByte(v), ColorHex.Byte(_currentColor.G), ColorHex.Byte(_currentColor.B), _a)));
        _greenBox = CreateChannelBox(
            static () => ControlStrings.Current.GreenShort,
            static () => ControlStrings.Current.Green,
            () => ColorHex.Byte(CurrentColor.G),
            v => SetRgb(Color.Rgba(ColorHex.Byte(_currentColor.R), ToByte(v), ColorHex.Byte(_currentColor.B), _a)));
        _blueBox = CreateChannelBox(
            static () => ControlStrings.Current.BlueShort,
            static () => ControlStrings.Current.Blue,
            () => ColorHex.Byte(CurrentColor.B),
            v => SetRgb(Color.Rgba(ColorHex.Byte(_currentColor.R), ColorHex.Byte(_currentColor.G), ToByte(v), _a)));
        _channelSlot.Add(_channelsRow);
    }

    private NumberBoxNode CreateChannelBox(Func<string> shortLabel, Func<string> accessibleName, Func<double> getter, Action<double> setter)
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
        _channelsRow!.Add(UI.Column(label, box)
            .Gap(ColorPickerStyles.ChannelLabelSpacing)
            .AlignItems(Align.Stretch)
            .Grow());
        return box;
    }

    private static byte ToByte(double value) =>
        (byte)Math.Clamp((int)Math.Round(double.IsFinite(value) ? value : 0.0), 0, 255);

    // ---- Sync & HSV state ----

    private void OnBoundColorChanged(Color incoming)
    {
        if (!_alphaEnabled.Peek())
            incoming = incoming.WithAlpha(1f);

        if (_hasLastPushed && SameBytes(incoming, _lastPushed))
            return;

        HsvColor next = HsvColor.FromColor(incoming, new HsvColor(_h, _s, _v));
        _hasLastPushed = true;
        _lastPushed = incoming;
        SetStateValues(next.Hue, next.Saturation, next.Value, ColorHex.Byte(incoming.A), incoming);
    }

    private void ApplyHsv(HsvColor chosen)
    {
        byte a = _alphaEnabled.Peek() ? ColorHex.Byte((float)chosen.Alpha) : (byte)255;
        Color next = new HsvColor(chosen.Hue, chosen.Saturation, chosen.Value, a / 255.0).ToColor();
        _hasLastPushed = true;
        _lastPushed = next;
        SetStateValues(chosen.Hue, chosen.Saturation, chosen.Value, a, next);
        _setColor(next);
    }

    // A colour written in red, green and blue: the hue is kept where the colour does not say one.
    private void SetRgb(Color written)
    {
        byte a = _alphaEnabled.Peek() ? ColorHex.Byte(written.A) : (byte)255;
        Color next = Color.Rgba(ColorHex.Byte(written.R), ColorHex.Byte(written.G), ColorHex.Byte(written.B), a);
        HsvColor hsv = HsvColor.FromColor(next, new HsvColor(_h, _s, _v));
        _hasLastPushed = true;
        _lastPushed = next;
        SetStateValues(hsv.Hue, hsv.Saturation, hsv.Value, a, next);
        _setColor(next);
    }

    private void SetStateValues(double h, double s, double v, byte a, Color color)
    {
        Hue = h;
        Saturation = s;
        Value = v;
        Alpha = a;
        CurrentColor = color;
        _hex?.Show();
        InvalidateCanvases();
    }

    private void InvalidateCanvases()
    {
        Spectrum.Invalidate();
        HueSlider.Invalidate();
        _alphaPart?.Canvas.Invalidate();
        PreviewSwatch.Invalidate();
    }

    private void PaintPreview(CanvasContext c)
    {
        float w = c.Size.Width;
        float h = c.Size.Height;
        if (w <= 0 || h <= 0)
            return;

        Color color = CurrentColor;
        var bounds = new Rect(0, 0, w, h);
        var radii = new CornerRadii(c.Resolve(FluentMetrics.ControlCornerRadius));
        float opacity = c.IsDisabled ? 0.5f : 1f;
        int width = Math.Clamp((int)MathF.Round(w), 1, 512);
        int height = Math.Clamp((int)MathF.Round(h), 1, 512);

        c.DrawImage(_previewCheckerboard.For(c, width, height), bounds, radii, opacity);
        c.PushClip(bounds, radii);
        Color? previous = _previousColor.Value?.Invoke();
        float split = previous is null ? h : MathF.Round(h / 2);
        c.FillRoundedRect(new Rect(0, 0, w, split), default, color.WithAlpha(color.A * opacity));
        if (previous is { } old)
            c.FillRoundedRect(new Rect(0, split, w, h - split), default, old.WithAlpha(old.A * opacity));
        c.PopClip();
        c.DrawRect(bounds, Color.Transparent, c.Resolve(ColorPickerStyles.CardStrokeColorDefault), 1, radii);
    }

    private static bool SameBytes(Color left, Color right) =>
        ColorHex.Byte(left.R) == ColorHex.Byte(right.R)
        && ColorHex.Byte(left.G) == ColorHex.Byte(right.G)
        && ColorHex.Byte(left.B) == ColorHex.Byte(right.B)
        && ColorHex.Byte(left.A) == ColorHex.Byte(right.A);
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
