using System.Diagnostics;

namespace Fuju;

/// <summary>
/// Marks the fixed-value form of a modifier. The source generator adds the two other forms beside it: one
/// that takes a tracked function (<see cref="Func{TResult}"/>) and one that takes a <see cref="Signal{T}"/>.
/// </summary>
/// <remarks>
/// <para>
/// The method must be a public or internal static extension method of a partial static class, take the
/// node as its first parameter and return it, and have at least one more parameter. Its last parameter is
/// the one that can change; any parameters before it stay fixed values in all three forms. The generated
/// forms evaluate the function (or read the signal) once immediately and again whenever state it read
/// changes, and each time call this method with the new value. They carry this method's documentation.
/// </para>
/// <code>
/// [Modifier]
/// public static T Width&lt;T&gt;(this T node, float width) where T : Node
/// {
///     node.FixedWidth = width;
///     return node;
/// }
/// // generated: Width&lt;T&gt;(this T node, Func&lt;float&gt; width) and Width&lt;T&gt;(this T node, Signal&lt;float&gt; width)
/// </code>
/// <para>The attribute is not kept in the compiled assembly.</para>
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
[Conditional("FUJU_KEEP_GENERATOR_ATTRIBUTES")]
public sealed class ModifierAttribute : Attribute
{
}
