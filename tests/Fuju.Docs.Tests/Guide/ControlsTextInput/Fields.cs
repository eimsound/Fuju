using Fuju;
using Fuju.Platform;
using Fuju.Theming;
using static Fuju.UI;

namespace ControlsTextInput;

// snippet: fields
public sealed partial class SignIn : Component
{
    [State] public partial string Name { get; set; } = "";
    [State] public partial string Password { get; set; } = "";
    [State] public partial string Notes { get; set; } = "";

    protected override Node Build() =>
        Column(
            TextField(() => Name, v => Name = v).Placeholder("Your name").Header("Name"),
            PasswordBox(() => Password, v => Password = v).Header("Password"),
            TextArea(() => Notes, v => Notes = v).Height(120).Header("Notes"),
            Text(() => $"Hello, {Name}").TestId("greeting")
        ).Gap(12).Padding(16);
}
// endsnippet: fields

// snippet: options
public sealed partial class Options : Component
{
    [State] public partial string Code { get; set; } = "";
    [State] public partial bool Locked { get; set; }

    protected override Node Build() =>
        Column(
            TextField(() => Code, v => Code = v).MaxLength(6).ReadOnly(() => Locked).TestId("code"),
            CheckBox("Locked", () => Locked, v => Locked = v)
        ).Gap(8);
}
// endsnippet: options

// snippet: send
public sealed partial class Chat : Component
{
    [State] public partial string Draft { get; set; } = "";
    public List<string> Sent { get; } = [];

    protected override Node Build() =>
        TextArea(() => Draft, v => Draft = v)
            .OnKeyDown(e =>
            {
                if (e.Key == Key.Enter && e.Modifiers == KeyModifiers.None)
                {
                    Sent.Add(Draft);
                    Draft = "";
                    e.Handled = true; // the text area never sees this Enter
                }
            });
}
// endsnippet: send

// snippet: validation
public sealed partial class Email : Component
{
    [State] public partial string Address { get; set; } = "";

    private bool IsValid => Address.Contains('@');

    protected override Node Build() =>
        Column(
            TextField(() => Address, v => Address = v)
                .Header("Email")
                .Validation(() => Address.Length > 0 && !IsValid ? Validation.Error("Enter an address with an @.") : Validation.None)
                .TestId("email"),
            AccentButton("Subscribe", () => { }).Enabled(() => IsValid).TestId("subscribe")
        ).Gap(8);
}
// endsnippet: validation

// snippet: filter
public sealed partial class Quantity : Component
{
    [State] public partial string Digits { get; set; } = "";

    protected override Node Build() =>
        TextField(() => Digits, v => Digits = new string(v.Where(char.IsAsciiDigit).ToArray())).TestId("digits");
}
// endsnippet: filter

// snippet: end-button
public sealed partial class Search : Component
{
    [State] public partial string Query { get; set; } = "";
    [State] public partial int Searches { get; set; }

    protected override Node Build() =>
        TextField(() => Query, v => Query = v)
            .Placeholder("Search")
            .EndButton(Glyphs.Search, "Search", () => Searches++)
            .OnKeyDown(e => { if (e.Key == NamedKey.Enter) { Searches++; e.Handled = true; } })
            .TestId("search");
}
// endsnippet: end-button
