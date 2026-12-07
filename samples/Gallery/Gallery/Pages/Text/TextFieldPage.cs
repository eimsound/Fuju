using Fuju.Platform;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("text-field", "Text field and password box", PageGroup.Text, Icon = nameof(FluentIcons.TextboxAlignMiddle20Regular), Order = 2,
    Description = "Single-line text entry: bound to a value or holding its own text, with a placeholder, a header and help text, read-only, limited in length, disabled; the password box with its reveal button; and a field to try an input method in.",
    Keywords = "text field textbox input entry placeholder header password reveal ime input method composition pinyin japanese")]
public sealed partial class TextFieldPage : Component
{
    protected override Node Build() => Column(
            Example<Bound>("text-field-bound", "A text field bound to a value", "The text below follows every keystroke; the clear button appears while the field has focus and text."),
            Example<Decorated>("text-field-decorated", "Header, placeholder and help text"),
            Example<States>("text-field-states", "Read-only, limited and disabled"),
            Example<Validated>("text-field-validation", "Validation", "Fluent 2's field states: an error turns the border red while the field does not have focus; warning and success only add their message."),
            Example<Filtered>("text-field-filtered", "A setter that filters", "Only digits are kept: a typed letter disappears and the caret stays where it was."),
            Example<SearchBox>("text-field-end-button", "A button inside the field", "The search button sits after the clear button; Enter searches too, since the button never takes focus."),
            Example<Password>("text-field-password", "Password box", "Hold the eye button to see the password. It cannot be copied."),
            Example<InputMethod>("text-field-ime", "Typing with an input method",
                "Switch to an input method (Pinyin, Japanese, Korean; IBus or Fcitx on Linux) and type here: the composition is underlined, the candidate window opens next to the caret, Enter or Space commits and Escape cancels."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Bound : Component
    {
        [State] public partial string Name { get; set; } = "";

        protected override Node Build() => Column(
            TextField(() => Name, v => Name = v).Placeholder("Your name").AccessibleName("Name").Width(280).TestId("text-field-name"),
            Text(() => Name.Length == 0 ? "Hello, whoever you are." : $"Hello, {Name}!").TestId("text-field-greeting"),
            Row(Button("Set from code", () => Name = "Ada Lovelace"), Button("Clear", () => Name = "")).Gap(8))
            .Gap(8);
    }

    [Example]
    public sealed partial class Decorated : Component
    {
        protected override Node Build() => Column(
            TextField().Header("Email address").Placeholder("name@example.com").HelpText("We never share it.").Width(320),
            TextField("Text the field holds itself").Header("Unbound").Width(320))
            .Gap(16);
    }

    [Example]
    public sealed partial class States : Component
    {
        protected override Node Build() => Column(
            TextField("You can select and copy this, not change it").ReadOnly(true).Header("Read-only").Width(320),
            TextField().MaxLength(5).Header("Postcode (at most 5 characters)").Placeholder("12345").Width(320),
            TextField("Disabled").Header("Disabled").Width(320).Enabled(false))
            .Gap(16);
    }

    [Example]
    public sealed partial class Validated : Component
    {
        [State] public partial string Email { get; set; } = "ada@";
        [State] public partial string Handle { get; set; } = "ada";

        protected override Node Build() => Column(
            TextField(() => Email, v => Email = v)
                .Header("Email")
                .Validation(() => Email.Contains('@') && !Email.EndsWith('@') ? Validation.None : Validation.Error("Enter an address such as name@example.com"))
                .Width(320)
                .TestId("text-field-email"),
            TextField(() => Handle, v => Handle = v)
                .Header("User name")
                .Validation(() => Handle.Length < 3 ? Validation.Warning("Short names are hard to find") : Validation.Success("Available"))
                .Width(320))
            .Gap(16);
    }

    [Example]
    public sealed partial class Filtered : Component
    {
        [State] public partial string Digits { get; set; } = "42";

        protected override Node Build() =>
            TextField(() => Digits, v => Digits = new string(v.Where(char.IsAsciiDigit).ToArray()))
                .Header("Quantity (digits only)")
                .Width(200)
                .TestId("text-field-digits");
    }

    [Example]
    public sealed partial class SearchBox : Component
    {
        [State] public partial string Query { get; set; } = "";
        [State] public partial string Result { get; set; } = "Nothing searched";

        protected override Node Build() => Column(
            TextField(() => Query, v => Query = v)
                .Placeholder("Search the gallery")
                .AccessibleName("Search")
                .EndButton(FluentIcons.Search16Regular, "Search", Search)
                .OnKeyDown(e => { if (e.Key == NamedKey.Enter) { Search(); e.Handled = true; } })
                .Width(320)
                .TestId("text-field-search"),
            Text(() => Result).TestId("text-field-search-result"))
            .Gap(8);

        private void Search() => Result = Query.Length == 0 ? "Type something first" : "Searched for " + Query;
    }

    [Example]
    public sealed partial class Password : Component
    {
        [State] public partial string Secret { get; set; } = "";

        protected override Node Build() => Column(
            PasswordBox(() => Secret, v => Secret = v).Header("Password").Placeholder("At least 8 characters").Width(280).TestId("text-field-secret"),
            Text(() => Secret.Length >= 8 ? "Long enough" : $"{8 - Secret.Length} more characters")
                .Color(() => Secret.Length >= 8 ? FluentColors.SystemFillColorSuccess : FluentColors.TextFillColorSecondary))
            .Gap(8);
    }

    [Example]
    public sealed partial class InputMethod : Component
    {
        [State] public partial string Typed { get; set; } = "";

        protected override Node Build() => Column(
            TextField(() => Typed, v => Typed = v).Header("Type with an input method").Placeholder("你好, こんにちは, 안녕하세요").Width(360),
            Text(() => $"Committed text: {Typed} ({Typed.Length} UTF-16 units)").Color(FluentColors.TextFillColorSecondary))
            .Gap(8);
    }
}
