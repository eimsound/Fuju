using Fuju;
using static Fuju.UI;

namespace State;

// snippet: state-attribute
public sealed partial class Profile : Observable
{
    [State] public partial string Name { get; set; } = "";
    [State] public partial int Age { get; set; }
}
// endsnippet: state-attribute

// snippet: state-handwritten
public sealed class Draft : Observable
{
    public string Text { get => Get(ref field); set => Set(ref field, value); } = "";
}
// endsnippet: state-handwritten

// snippet: derived
public sealed partial class Basket : Component
{
    [State] public partial int Apples { get; set; }
    [State] public partial int Pears { get; set; }

    // A derived value: an ordinary getter. Whoever reads Total depends on Apples and Pears.
    public int Total => Apples + Pears;

    protected override Node Build() =>
        Column(
            Text(() => $"{Total} pieces of fruit").TestId("total"),
            Button("Add an apple", () => Apples++),
            Button("Add a pear", () => Pears++)
        );
}
// endsnippet: derived
