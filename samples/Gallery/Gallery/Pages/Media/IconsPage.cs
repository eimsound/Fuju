using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("icons", "Icons", PageGroup.Media, Icon = nameof(FluentIcons.Icons20Regular),
    Description = "Microsoft's official Fluent UI System Icons (Fuju.Icons.Fluent): every icon of the official set — monochrome and multi-colour with gradients — as vector paths, mirrored in right-to-left layout where the set says so. An application carries only the icons it uses.",
    Keywords = "icon icons fluent glyph symbol svg path color gradient mirrored rtl browser search catalogue")]
public sealed partial class IconsPage : Component
{
    protected override Node Build() => Column(
            Example<Sizes>("icons-sizes", "Sizes and styles", "Each size is drawn separately by the designers; an icon is sharpest at its own size. Light exists at 32 px only; Color renders embedded multi-colour and gradient fills natively."),
            Example<Colours>("icons-colours", "Colour", "A monochrome icon takes the inherited foreground or .Color; a Color icon or multi-colour badge keeps its embedded colours and gradients."),
            Example<Mirroring>("icons-mirroring", "Right to left", "Icons the set marks as directional mirror in right-to-left layout; arrows and chevrons keep their shape unless mirrored on purpose."),
            Section("Every icon"),
            Note("All " + FluentIconCatalog.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " icons of the package, read through FluentIconCatalog: names, lookup by name and every icon by index. Using the catalogue is what makes the gallery's executable carry every icon; an application that names its icons (FluentIcons.Add20Regular) carries only those."),
            new Browser().TestId("icons-browser"))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Sizes : Component
    {
        protected override Node Build() => Column(
            Row(
                Icon(FluentIcons.Mail12Regular).Width(12).Height(12),
                Icon(FluentIcons.Mail16Regular).Width(16).Height(16),
                Icon(FluentIcons.Mail20Regular).Width(20).Height(20),
                Icon(FluentIcons.Mail24Regular).Width(24).Height(24),
                Icon(FluentIcons.Mail28Regular).Width(28).Height(28),
                Icon(FluentIcons.Mail32Regular).Width(32).Height(32),
                Icon(FluentIcons.Mail48Regular).Width(48).Height(48)).Gap(16).AlignItems(Align.End),
            Row(
                Icon(FluentIcons.Mail32Regular).Width(32).Height(32).AccessibleName("Regular"),
                Icon(FluentIcons.Mail32Filled).Width(32).Height(32).AccessibleName("Filled"),
                Icon(FluentIcons.Mail32Light).Width(32).Height(32).AccessibleName("Light"),
                Icon(FluentIcons.Mail32Color).Width(32).Height(32).AccessibleName("Color"),
                Text("Regular, Filled, Light, Color").Color(FluentColors.TextFillColorSecondary)).Gap(16).AlignItems(Align.Center))
            .Gap(16);
    }

    [Example]
    public sealed partial class Colours : Component
    {
        protected override Node Build() => Row(
            Icon(FluentIcons.Heart20Regular).Width(20).Height(20),
            Icon(FluentIcons.Heart20Filled).Width(20).Height(20).Color(FluentColors.SystemFillColorCritical),
            Icon(FluentIcons.Star20Filled).Width(20).Height(20).Color(FluentColors.AccentTextFillColorPrimary),
            Icon(FluentIcons.Settings20Regular).Width(20).Height(20).Color(FluentColors.TextFillColorDisabled),
            Icon(FluentIcons.Calendar24Color).Width(24).Height(24).AccessibleName("Calendar color"),
            Icon(FluentIcons.AddCircle24Color).Width(24).Height(24).AccessibleName("Add circle color"),
            Icon(FluentIcons.FlagPride24Filled).Width(24).Height(24).AccessibleName("Flag pride"),
            Stack(Icon(FluentIcons.Delete20Regular).Width(20).Height(20))
                .Padding(8)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary).Foreground(FluentColors.SystemFillColorCritical))
                .Clickable(() => { })
                .AccessibleName("Delete")
                .ToolTip("Hover: the icon takes the state's foreground"))
            .Gap(16)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class Mirroring : Component
    {
        protected override Node Build() => Row(
            Side(LayoutDirection.LeftToRight),
            Side(LayoutDirection.RightToLeft))
            .Gap(24);

        private static Node Side(LayoutDirection direction) => Column(
            Text(direction == LayoutDirection.LeftToRight ? "Left to right" : "Right to left").TextStyle(FluentTextStyles.Caption),
            Row(
                Icon(FluentIcons.Send20Regular).Width(20).Height(20).AccessibleName("Send (mirrors)"),
                Icon(FluentIcons.TextBulletList20Regular).Width(20).Height(20).AccessibleName("List (mirrors)"),
                Icon(FluentIcons.ArrowLeft20Regular).Width(20).Height(20).AccessibleName("Arrow (keeps its shape)"),
                Icon(FluentIcons.ArrowLeft20Regular.WithMirroredWhenRightToLeft()).Width(20).Height(20).AccessibleName("Arrow (mirrored on purpose)"))
                .Gap(12))
            .Gap(8)
            .Padding(12)
            .Background(FluentColors.SubtleFillColorSecondary)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Direction(direction);
    }

    /// <summary>
    /// The browser of every icon: a filter, a lazy list of rows of icons, and the chosen icon's name, size and code.
    /// The gallery's own component, not an example: it reads the generated catalogue, which an application would not have.
    /// </summary>
    public sealed partial class Browser : Component
    {
        private const int PerRow = 10;
        private static string[]? s_names;

        [State] public partial string Filter { get; set; } = "";
        [State] public partial int Selected { get; set; } = -1;

        /// <summary>Every icon's name, read from the catalogue the first time the browser shows.</summary>
        public static string[] Names
        {
            get
            {
                if (s_names is null)
                {
                    var names = new string[FluentIconCatalog.Count];
                    for (int i = 0; i < names.Length; i++)
                        names[i] = FluentIconCatalog.NameAt(i);
                    s_names = names;
                }

                return s_names;
            }
        }

        /// <summary>The indices of the icons whose name contains every word of the filter.</summary>
        public int[] Matches
        {
            get
            {
                string[] words = Filter.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                string[] names = Names;
                var result = new List<int>();
                for (int i = 0; i < names.Length; i++)
                {
                    bool all = true;
                    foreach (string word in words)
                    {
                        if (!names[i].Contains(word, StringComparison.OrdinalIgnoreCase))
                        {
                            all = false;
                            break;
                        }
                    }

                    if (all)
                        result.Add(i);
                }

                return [.. result];
            }
        }

        private IEnumerable<IconRow> Rows()
        {
            int[] matches = Matches;
            for (int i = 0; i < matches.Length; i += PerRow)
                yield return new IconRow(matches.AsSpan(i, Math.Min(PerRow, matches.Length - i)).ToArray());
        }

        protected override Node Build() => Column(
                Row(
                    TextField(() => Filter, v => Filter = v).Placeholder("Filter, for example: arrow 20 filled").AccessibleName("Filter").Width(320).TestId("icons-filter"),
                    Text(() => Matches.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + " icons").Color(FluentColors.TextFillColorSecondary).TestId("icons-count"))
                    .Gap(12).AlignItems(Align.Center),
                List(Rows, r => r.Items[0], RowOf).Height(360).TestId("icons-list"),
                Show(() => Selected >= 0, () => Details()))
            .Gap(12)
            .AlignItems(Align.Stretch);

        private Node RowOf(IconRow row)
        {
            var nodes = new Node[row.Items.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                int index = row.Items[i];
                nodes[i] = Stack(Icon(FluentIconCatalog.Get(index)).Width(24).Height(24))
                    .AlignItems(Align.Center)
                    .Width(56).Height(56)
                    .CornerRadius(FluentMetrics.ControlCornerRadius)
                    .Background(() => Selected == index ? FluentColors.SubtleFillColorSecondary : FluentColors.SubtleFillColorTransparent)
                    .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
                    .Pressed(s => s.Background(FluentColors.SubtleFillColorTertiary))
                    .FocusVisible(s => s.FocusVisual())
                    .Clickable(() => Selected = index)
                    .AccessibleName(Names[index]);
            }

            return Row(nodes).Gap(4);
        }

        private Node Details() => Row(
                Icon(() => FluentIconCatalog.Get(Math.Max(0, Selected))).Width(48).Height(48),
                Column(
                    Text(() => Names[Math.Max(0, Selected)]).TextStyle(FluentTextStyles.BodyStrong).Selectable().TestId("icons-selected"),
                    Text(() => Describe(Names[Math.Max(0, Selected)])).Color(FluentColors.TextFillColorSecondary),
                    Text(() => "Icon(FluentIcons." + Names[Math.Max(0, Selected)] + ")").Font(GalleryTokens.Code).Selectable())
                .Gap(4))
            .Gap(16)
            .AlignItems(Align.Center)
            .Padding(12)
            .Background(GalleryTokens.CodeBackground)
            .CornerRadius(FluentMetrics.ControlCornerRadius);

        /// <summary>"20 px, regular" from a name such as <c>Add20Regular</c> (or <c>TextBold16Regular_ko</c>).</summary>
        public static string Describe(string name)
        {
            int end = name.IndexOf('_', StringComparison.Ordinal);
            string core = end < 0 ? name : name[..end];
            string style = core.EndsWith("Regular", StringComparison.Ordinal) ? "regular"
                : core.EndsWith("Filled", StringComparison.Ordinal) ? "filled"
                : core.EndsWith("Light", StringComparison.Ordinal) ? "light"
                : core.EndsWith("Color", StringComparison.Ordinal) ? "color"
                : "";
            int digitsEnd = core.Length - (style.Length == 0 ? 0 : style.Length);
            int digitsStart = digitsEnd;
            while (digitsStart > 0 && char.IsDigit(core[digitsStart - 1]))
                digitsStart--;
            string size = core[digitsStart..digitsEnd];
            string locale = end < 0 ? "" : ", " + name[(end + 1)..];
            return size + " px, " + style + locale;
        }

        /// <summary>One row of the browser: the catalogue indices of its icons.</summary>
        public sealed class IconRow(int[] items)
        {
            public int[] Items { get; } = items;
        }
    }
}
