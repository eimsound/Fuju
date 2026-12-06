using System.Diagnostics;

namespace Fuju;

/// <summary>
/// Marks the application class. The source generator emits the entry point of the platform the project
/// is built for, which creates the platform and runs the application on it: a <c>Main</c> that calls
/// <see cref="App.Run"/> on macOS, Windows and Linux, a <c>Main</c> that enters UIKit on iOS, the activity Android
/// starts (<c>MainActivity</c>), and on the web a <c>Main</c> that starts the application and returns to the
/// browser.
/// </summary>
/// <remarks>
/// <para>
/// An application declares exactly one non-abstract <see cref="App"/> subclass with this attribute and a
/// parameterless constructor, and writes no entry point of its own:
/// </para>
/// <code>
/// [Main]
/// sealed class CounterApp : App
/// {
///     protected override Window MainWindow() =&gt; Window("Counter", () =&gt; new Counter());
/// }
/// </code>
/// <para>
/// The platform is chosen at build time from the runtime identifier the project is built for (or, when
/// there is none, the SDK's own), so a published application references exactly one platform. The
/// property <c>FujuPlatform</c> overrides the choice; <c>FujuGenerateEntryPoint=false</c> turns generation
/// off for a project that supplies its own entry point. The attribute is not kept in the compiled assembly.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
[Conditional("FUJU_KEEP_GENERATOR_ATTRIBUTES")]
public sealed class MainAttribute : Attribute
{
}
