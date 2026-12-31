namespace Fuju.Theming;

/// <summary>
/// A design system as the core sees it: the values it gives the core's own tokens (<see cref="ThemeColors"/> and the
/// others) and how it draws what the core draws itself. The core keeps what these do (a menu's keyboard, its
/// submenus, placement and dismissal, the system's own menus where there are any, accessibility) and asks the design how
/// they look. The application's design is <see cref="AppTheme.Design"/>; a design package installs its own.
/// </summary>
/// <remarks>
/// Every theme starts from the values the design gives tokens in its variant, and the application's own changes
/// (<see cref="Theme.With(Action{ThemeBuilder})"/>) apply over them. A design system's own tokens carry their values from
/// where they are defined and need no entry here.
/// </remarks>
public abstract class Design
{
    private static Design? s_plain;
    private ThemeOverrides?[]? _tokens;
    private PopupPresenter? _popups;
    private MenuPresenter? _menus;
    private TextFieldPresenter? _textFields;
    private SelectionIndicatorPresenter? _selectionIndicator;
    private ListPresenter? _lists;
    private TableViewPresenter? _tables;
    private GridViewPresenter? _grids;
    private ScrollBarPresenter? _scrollBars;

    /// <summary>Creates a design.</summary>
    protected Design()
    {
    }

    /// <summary>
    /// The core's own design: the tokens' own values and a plain look for what the core draws, with no design system's
    /// character, for an application that draws its controls itself.
    /// </summary>
    public static Design Plain => s_plain ??= new PlainDesign();

    /// <summary>
    /// Sets the values this design gives tokens in a variant, such as <c>theme.Set(ThemeColors.Foreground, ...)</c>. Called
    /// once per variant, the first time a theme of it is created.
    /// </summary>
    /// <param name="theme">Where to set them.</param>
    /// <param name="variant">The variant.</param>
    protected virtual void SetTokens(ThemeBuilder theme, ThemeVariant variant)
    {
    }

    /// <summary>How the core's popups look: flyouts, menus' and tooltips' surfaces. The core's plain look by default.</summary>
    public virtual PopupPresenter Popups => _popups ??= new PopupPresenter();

    /// <summary>How the core's drawn menus and menu bars look. The core's plain look by default.</summary>
    public virtual MenuPresenter Menus => _menus ??= new MenuPresenter();

    /// <summary>How the core's text fields look: their frame, header, description, validation and inner buttons. The core's plain look by default.</summary>
    public virtual TextFieldPresenter TextFields => _textFields ??= new TextFieldPresenter();

    /// <summary>How the bar on the selected item of a sidebar or a strip looks and moves (<c>UI.SelectionIndicator(...)</c>). The core's plain look by default.</summary>
    public virtual SelectionIndicatorPresenter SelectionIndicator => _selectionIndicator ??= new SelectionIndicatorPresenter();

    /// <summary>How the rows of the core's list views and trees look. The core's look by default.</summary>
    public virtual ListPresenter Lists => _lists ??= new ListPresenter();

    /// <summary>How the core's tables look: their frame, rows, grid lines, current cell and header. <see cref="Fuju.Styling.TableViewStyles"/> by default.</summary>
    public virtual TableViewPresenter Tables => _tables ??= new TableViewPresenter();

    /// <summary>How the core's grid views' tiles look. <see cref="GridViewStyles"/> by default.</summary>
    public virtual GridViewPresenter Grids => _grids ??= new GridViewPresenter();

    /// <summary>How scroll bars look and move: their size, thumb, track, arrows and expansion. The look of Windows 11 by default.</summary>
    public virtual ScrollBarPresenter ScrollBars => _scrollBars ??= new ScrollBarPresenter();

    /// <summary>
    /// What the core shows while something it draws is loading, such as a tree item's children: a node
    /// <paramref name="size"/> square. The core's plain look is an ellipsis in <see cref="ThemeColors.ForegroundSecondary"/>.
    /// </summary>
    /// <param name="size">The width and height, in logical pixels.</param>
    public virtual Node LoadingIndicator(float size) =>
        UI.Icon(Glyphs.More).Width(size).Height(size).Color(ThemeColors.ForegroundSecondary);

    /// <summary>The values this design gives tokens in a variant, made once.</summary>
    internal ThemeOverrides? TokensFor(ThemeVariant variant)
    {
        _tokens ??= new ThemeOverrides?[3];
        ref ThemeOverrides? slot = ref _tokens[(int)variant];
        if (slot is null)
        {
            var builder = new ThemeBuilder(null);
            SetTokens(builder, variant);
            slot = builder.Build();
        }

        return slot;
    }

    private sealed class PlainDesign : Design
    {
    }
}
