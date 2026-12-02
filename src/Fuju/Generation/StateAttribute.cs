namespace Fuju;

/// <summary>
/// Makes a partial property a state property: the source generator supplies its implementation,
/// <c>{ get =&gt; Get(ref field); set =&gt; Set(ref field, value); }</c>, the same body as a hand-written one.
/// </summary>
/// <remarks>
/// <para>
/// The property must be a partial, non-static instance property with a getter and a setter (the setter may
/// be less accessible), declared in a partial class that derives from <see cref="Observable"/>:
/// </para>
/// <code>
/// [State] public partial bool HideDone { get; set; }
/// </code>
/// <para>
/// The attribute stays in metadata so that analyzers in other projects recognise the property as state.
/// Nothing reads it at run time.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public sealed class StateAttribute : Attribute
{
}
