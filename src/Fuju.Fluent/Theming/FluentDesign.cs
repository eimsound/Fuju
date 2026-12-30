using Fuju.Theming;
using Fuju.Styling;
using Fuju.Controls;
namespace Fuju.Fluent;

/// <summary>
/// Fluent Design 2 as a <see cref="Design"/>: WinUI's values for the core's tokens and Fluent's look for what the core draws.
/// An application that changes part of it derives from it (and from the presenter it changes) and installs the result in
/// <see cref="AppTheme.Design"/> at start-up.
/// </summary>
public class FluentDesign : Design
{
    private static FluentDesign? s_instance;

    /// <summary>Creates the design; <see cref="Instance"/> is the one Fuju.Fluent installs.</summary>
    protected FluentDesign()
    {
    }

    private PopupPresenter? _popups;
    private MenuPresenter? _menus;
    private TextFieldPresenter? _textFields;
    private SelectionIndicatorPresenter? _selectionIndicator;

    /// <summary>The Fluent design.</summary>
    public static FluentDesign Instance => s_instance ??= new FluentDesign();

    /// <summary>
    /// Makes Fluent the application's design (<see cref="AppTheme.Design"/>). Applications that reference Fuju.Fluent
    /// call it automatically before <c>Main</c> unless <c>FujuFluent</c> is <c>false</c>.
    /// </summary>
    public static void Install() => AppTheme.Design = Instance;

    /// <inheritdoc/>
    public override PopupPresenter Popups => _popups ??= new FluentPopupPresenter();

    /// <inheritdoc/>
    public override MenuPresenter Menus => _menus ??= new FluentMenuPresenter();

    /// <inheritdoc/>
    /// <remarks>Fluent's indeterminate progress ring, as WinUI's <c>TreeView</c> shows while it loads children.</remarks>
    public override Node LoadingIndicator(float size) => FluentUI.ProgressRing().Width(size).Height(size);

    /// <inheritdoc/>
    public override TextFieldPresenter TextFields => _textFields ??= new FluentTextFieldPresenter();

    /// <inheritdoc/>
    /// <remarks>The indicator of WinUI's <c>NavigationView</c>, which stretches as it slides.</remarks>
    public override SelectionIndicatorPresenter SelectionIndicator => _selectionIndicator ??= new FluentSelectionIndicatorPresenter();

    /// <inheritdoc/>
    /// <remarks>
    /// The core's text, background, focus, selection and link colours are Fluent's own tokens already
    /// (<see cref="FluentColors.TextFillColorPrimary"/> is <see cref="ThemeColors.Foreground"/>); the others follow the Fluent
    /// tokens WinUI uses for the same parts, in light and dark. In high contrast they keep the system colours they take.
    /// </remarks>
    protected override void SetTokens(ThemeBuilder theme, ThemeVariant variant)
    {
        if (variant != ThemeVariant.HighContrast)
        {
            theme.Set(ThemeColors.Surface, FlyoutStyles.Background)
                .Set(ThemeColors.SurfaceBorder, FluentColors.SurfaceStrokeColorFlyout)
                .Set(ThemeColors.HoverFill, FluentColors.SubtleFillColorSecondary)
                .Set(ThemeColors.PressedFill, FluentColors.SubtleFillColorTertiary)
                .Set(ThemeColors.Divider, FluentColors.DividerStrokeColorDefault)
                .Set(ThemeColors.Accent, FluentColors.AccentFillColorDefault)
                .Set(ThemeColors.AccentDisabled, FluentColors.AccentFillColorDisabled)
                .Set(ThemeColors.OnAccent, FluentColors.TextOnAccentFillColorPrimary)
                .Set(ThemeColors.OnAccentDisabled, FluentColors.TextOnAccentFillColorDisabled)
                .Set(ThemeColors.StrongBorder, FluentColors.ControlStrongStrokeColorDefault)
                .Set(ThemeColors.StrongFill, FluentColors.ControlStrongFillColorDefault)
                .Set(ThemeColors.StrongFillDisabled, FluentColors.ControlStrongFillColorDisabled)
                .Set(ThemeColors.Critical, FluentColors.SystemFillColorCritical)
                .Set(ThemeColors.Caution, FluentColors.SystemFillColorCaution)
                .Set(ThemeColors.Success, FluentColors.SystemFillColorSuccess);
        }

        // Source: TextBlock_themeresources.xaml (the body and caption sizes), FluentTokens.md; Elevation.ForDepth at
        // Fluent's flyout depth, 32 (the layering page).
        theme.Set(ThemeTextStyles.Default, new TextStyle(FluentTextStyles.TextFamily, 14, OpticalSizing: FluentTextStyles.NamedOpticalSize))
            .Set(ThemeTextStyles.Small, new TextStyle(FluentTextStyles.SmallFamily, 12, 16, OpticalSizing: FluentTextStyles.NamedOpticalSize))
            .Set(ThemeElevation.Popup, variant == ThemeVariant.HighContrast ? default : Elevation.ForDepth(32, variant == ThemeVariant.Dark));
    }
}
