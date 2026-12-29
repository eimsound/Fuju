using Fuju;
using Fuju.Fluent;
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

// snippet: transformations
public sealed partial class BirthDate : Component
{
    /// <summary>The date as its digits, MMDDYYYY: the value the application keeps.</summary>
    [State] public partial string Digits { get; set; } = "";

    /// <summary>Only digits, at most eight: a typed slash or letter is dropped, a paste keeps its digits.</summary>
    private static readonly TextInputTransformation EightDigits = TextInputTransformation.Create(static edit =>
    {
        for (int i = edit.Text.Length - 1; i >= 0; i--)
        {
            if (!char.IsAsciiDigit(edit.Text[i]))
                edit.Delete(i, i + 1);
        }

        if (edit.Text.Length > 8)
            edit.Reject();
    });

    /// <summary>The digits shown as MM/DD/YYYY, without the slashes being part of the value.</summary>
    private static readonly TextOutputTransformation Slashes = TextOutputTransformation.Create(static shown =>
    {
        if (shown.Text.Length > 2)
            shown.Insert(2, "/");
        if (shown.Text.Length > 4)
            shown.Insert(4, "/");
    });

    protected override Node Build() =>
        TextField(() => Digits, v => Digits = v)
            .InputTransformation(EightDigits)
            .OutputTransformation(Slashes)
            .Placeholder("MM/DD/YYYY")
            .TestId("date");
}
// endsnippet: transformations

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

// snippet: suggestions
public sealed partial class Message : Component
{
    private static readonly string[] People = ["Ada", "Alan", "Grace"];

    [State] public partial string Draft { get; set; } = "";

    private int At => Draft.LastIndexOf('@');

    protected override Node Build() =>
        TextArea(() => Draft, v => Draft = v)
            .Suggestions(Matches, person => person, person => person, Mention, atCaret: true)
            .Height(96);

    private IEnumerable<string> Matches() =>
        At < 0 ? [] : People.Where(p => p.StartsWith(Draft[(At + 1)..], StringComparison.OrdinalIgnoreCase));

    private void Mention(string person) => Draft = Draft[..(At + 1)] + person + " ";
}
// endsnippet: suggestions

// snippet: edit-commands
public sealed partial class Comment : Component
{
    [State] public partial string Body { get; set; } = "";

    protected override Node Build()
    {
        TextEditorNode box = TextArea(() => Body, v => Body = v).TestId("comment");
        box.EditMenu(menu => [.. menu.Items, MenuFlyoutItem("Insert the date", () => Body += "2026-05-12")]);
        return Column(
            Row(
                Button("Undo", () => box.Undo()).Enabled(() => box.CanUndo).TestId("undo"),
                Button("Cut", () => box.Cut()).Enabled(() => box.CanCut).TestId("cut")
            ).Gap(8),
            box
        ).Gap(8);
    }
}
// endsnippet: edit-commands

// snippet: field-slots
public sealed partial class Payment : Component
{
    [State] public partial string Amount { get; set; } = "";
    [State] public partial string Account { get; set; } = "";
    [State] public partial bool Copied { get; set; }

    protected override Node Build() =>
        Column(
            TextField(() => Amount, v => Amount = v)
                .Header(Slot(() => Row(Text("Amount"), Text("*").Foreground(ThemeColors.Critical)).Gap(4), "Amount, required"))
                .StartContent("€")
                .EndContent(Slot(() => $"{Amount.Length}/9"))
                .MaxLength(9)
                .TestId("amount"),
            TextField(() => Account, v => Account = v)
                .Header("Account")
                .HelpText(Slot(() => Text(Span("Printed on your card. "), Hyperlink("Where?", () => { })).Wrap()))
                .StartContent(Slot(() => Icon(Glyphs.Search)))
                .EndButton(Slot(() => Copied ? FluentIcons.Checkmark16Regular : FluentIcons.Copy16Regular), "Copy", () => Copied = true)
                .TestId("account")
        ).Gap(12);
}
// endsnippet: field-slots

// snippet: validation-message
public sealed partial class Terms : Component
{
    [State] public partial bool Accepted { get; set; }

    protected override Node Build()
    {
        Node message = ValidationMessage(() => Accepted ? Validation.None : Validation.Error("Accept the terms to go on."));
        return Column(
            CheckBox("I accept the terms", () => Accepted, v => Accepted = v).DescribedBy(message).TestId("terms"),
            message
        ).Gap(2);
    }
}
// endsnippet: validation-message
