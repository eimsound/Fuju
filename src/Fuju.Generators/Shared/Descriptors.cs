using Microsoft.CodeAnalysis;

namespace Fuju.Generators;

/// <summary>
/// Every diagnostic Fuju reports. The ids are stable; <c>docs/diagnostics.md</c> lists them with examples.
/// </summary>
internal static class Descriptors
{
    private const string Usage = "Fuju.Usage";
    private const string Correctness = "Fuju.Correctness";
    private const string Size = "Fuju.NativeAot";
    private const string Api = "Fuju.Api";
    private const string Design = "Fuju.Design";
    private const string HelpBase = "docs/diagnostics.md#";

    // ---- [State] ----

    public static readonly DiagnosticDescriptor StateNotPartial = Error(
        "FUJU0001", Usage,
        "[State] property must be partial",
        "'{0}' is marked [State] but is not partial; declare it as 'public partial {1} {0} {{ get; set; }}'");

    public static readonly DiagnosticDescriptor StateNotObservable = Error(
        "FUJU0002", Usage,
        "[State] property must be declared in an Observable",
        "'{0}' is marked [State] but '{1}' does not derive from Fuju.Observable (Component and Node do)");

    public static readonly DiagnosticDescriptor StateStatic = Error(
        "FUJU0003", Usage,
        "[State] property must not be static",
        "'{0}' is static; state is tracked per object, so a [State] property must be an instance property");

    public static readonly DiagnosticDescriptor StateAccessors = Error(
        "FUJU0004", Usage,
        "[State] property has unsupported accessors",
        "'{0}' {1}; a [State] property has exactly 'get; set;' (the setter may be less accessible)");

    public static readonly DiagnosticDescriptor StateTypeNotPartial = Error(
        "FUJU0005", Usage,
        "Type containing a [State] property must be partial",
        "'{1}' must be declared partial so that the implementation of [State] property '{0}' can be generated");

    public static readonly DiagnosticDescriptor StateAlreadyImplemented = Error(
        "FUJU0006", Usage,
        "[State] property already has an implementation",
        "'{0}' already has an implementing declaration; remove it, or remove [State] and write 'get => Get(ref field); set => Set(ref field, value);' by hand");

    // ---- [Main] ----

    public static readonly DiagnosticDescriptor MainShape = Error(
        "FUJU0010", Usage,
        "[Main] class must be a concrete App",
        "'{0}' {1}; the [Main] class is a non-abstract, non-generic subclass of Fuju.App with a parameterless constructor");

    public static readonly DiagnosticDescriptor MainDuplicate = Error(
        "FUJU0011", Usage,
        "More than one [Main] class",
        "'{0}' is marked [Main] but so is '{1}'; an application has exactly one [Main] class", compilationEnd: true);

    public static readonly DiagnosticDescriptor MainPlatformMissing = Error(
        "FUJU0012", Usage,
        "The target platform is not referenced",
        "The project is built for {0} ({1}), whose entry point needs '{2}' from {3}, which the project does not reference", compilationEnd: true);

    public static readonly DiagnosticDescriptor MainPlatformUnknown = Error(
        "FUJU0013", Usage,
        "No entry point for the target",
        "No Fuju platform builds for '{0}'; the supported targets are macOS (osx-*), Windows (win-*), Linux (linux-*), iOS (ios-*, iossimulator-*), Android (linux-bionic-*, android-*) and the web (browser-wasm), or set FujuPlatform to one of {1}", compilationEnd: true);

    public static readonly DiagnosticDescriptor MainPlatformIncomplete = Warning(
        "FUJU0014", Usage,
        "The target platform is not complete",
        "The entry point for {0} is generated, but {1}", compilationEnd: true);

    public static readonly DiagnosticDescriptor MainNotExecutable = Warning(
        "FUJU0015", Usage,
        "[Main] in a project that is not an application",
        "'{0}' is marked [Main], but the project builds a {1} for {2}, which needs an executable (OutputType Exe); no entry point is generated", compilationEnd: true);

    public static readonly DiagnosticDescriptor MainPlatformConstructor = Error(
        "FUJU0016", Usage,
        "The platform cannot be created",
        "'{0}' has no public constructor that takes no arguments, so the generated entry point cannot create it", compilationEnd: true);

    public static readonly DiagnosticDescriptor MainPlatformDuplicate = Error(
        "FUJU0017", Usage,
        "More than one platform registered for the target",
        "More than one referenced assembly registers a platform for {0}: '{1}' and '{2}'; reference one", compilationEnd: true);

    public static readonly DiagnosticDescriptor MainPlatformInvalid = Error(
        "FUJU0018", Usage,
        "The platform registration is invalid",
        "'{0}' is registered as the platform for {1}, but {2}", compilationEnd: true);

    // ---- [Modifier] ----

    public static readonly DiagnosticDescriptor ModifierShape = Error(
        "FUJU0020", Usage,
        "[Modifier] method has an unsupported shape",
        "'{0}' {1}; a [Modifier] method is a static extension method that takes the node and at least one value, and returns the node");

    public static readonly DiagnosticDescriptor ModifierTypeNotPartial = Error(
        "FUJU0021", Usage,
        "Class containing a [Modifier] method must be partial",
        "'{1}' must be declared partial so that the other forms of modifier '{0}' can be generated beside it");

    public static readonly DiagnosticDescriptor ModifierFormExists = Warning(
        "FUJU0022", Usage,
        "Modifier form already written by hand",
        "'{0}' already has a hand-written form taking {1}; it is not generated. Delete the hand-written form to use the generated one.");

    // ---- Analyzers ----

    public static readonly DiagnosticDescriptor NodePropertyNamedLikeModifier = Warning(
        "FUJU0100", Correctness,
        "Delegate-typed node member shares a name with a modifier",
        "Member '{0}' of node type '{1}' is a delegate with the name of the modifier '{0}'; C# invokes the delegate instead of the modifier, so '.{0}(...)' stops compiling on this type. Rename the member (for a handler, 'On…').");

    public static readonly DiagnosticDescriptor StateAccessorsNotCanonical = Warning(
        "FUJU0101", Correctness,
        "State property accessors are not the canonical pair",
        "State property '{0}' {1}; write 'get => Get(ref field); set => Set(ref field, value);' or use [State]");

    public static readonly DiagnosticDescriptor StateForeignField = Warning(
        "FUJU0102", Correctness,
        "State accessor passes a field that is not its own",
        "'{0}' passes '{1}' to {2}; the identity of a state property is its own backing field, so pass 'ref field' (or a field of this object that only this property uses)");

    public static readonly DiagnosticDescriptor StateSnapshot = Warning(
        "FUJU0103", Correctness,
        "Tracked state is read once instead of tracked",
        "This argument reads state ('{0}') once, so '{1}' will not follow it; '{2}' has a form that takes a function: pass '() => …' instead");

    public static readonly DiagnosticDescriptor BuildDecidesFromState = Warning(
        "FUJU0104", Correctness,
        "Build() decides from tracked state",
        "Build() reads '{0}' in {1}; Build() is not tracked and runs once, so the decision never changes. Use Show(() => …) for a condition or For(() => …) for a sequence; for a value meant to be taken once, write it in Reactive.Untracked(() => …).");

    public static readonly DiagnosticDescriptor BuildWritesState = Warning(
        "FUJU0105", Correctness,
        "Build() writes tracked state",
        "Build() writes state property '{0}'; Build() also runs again under Hot Reload, where this write would reset the state. Give it its starting value where it is declared ('[State] public partial int Count { get; set; } = 3;') or in the constructor.");

    public static readonly DiagnosticDescriptor DynamicIsShow = Warning(
        "FUJU0106", Correctness,
        "Dynamic block is a simple condition",
        "This Dynamic block only chooses between two fixed subtrees on '{0}', so it rebuilds its subtree whenever '{0}' changes, even when the choice stays the same; write {1}, which rebuilds only when the condition flips");

    public static readonly DiagnosticDescriptor TransitionCannotAnimate = Warning(
        "FUJU0107", Correctness,
        "Transition of a property that cannot animate",
        "This transition names {0}: it changes at once whatever the transition says. Leave it out of the transition.");

    public static readonly DiagnosticDescriptor RecordStruct = Warning(
        "FUJU0200", Size,
        "Record struct in a framework assembly",
        "'{0}' is a record struct; its generated ToString and PrintMembers stay in every Native AOT binary that boxes one. Write a plain readonly struct with hand-written equality (architecture: coding rules).");

    public static readonly DiagnosticDescriptor ArrayRangeSlice = Warning(
        "FUJU0201", Size,
        "Range slicing an array in a framework assembly",
        "Slicing an array with a range calls RuntimeHelpers.GetSubArray, which adds about 200–300 KB to a Native AOT binary; use AsSpan(start, length) or Array.Copy");

    public static readonly DiagnosticDescriptor LazyNativeImport = Warning(
        "FUJU0202", Size,
        "Native import that binds lazily in a framework assembly",
        "The native import of '{0}' from '{1}' binds lazily, which pulls the runtime's library loading and reflection into a Native AOT binary; {2}");

    public static readonly DiagnosticDescriptor TupleDelegate = Warning(
        "FUJU0203", Size,
        "Delegate over a tuple that holds a reference in a framework assembly",
        "'{0}' takes or returns '{1}'. Every delegate's Invoke is reflectable in Native AOT, and over a ValueTuple holding a reference type that keeps the run-time type loader (about 300 KB); use a named struct or separate arrays");

    public static readonly DiagnosticDescriptor EnumComparer = Warning(
        "FUJU0204", Size,
        "Enum compared through EqualityComparer in a framework assembly",
        "{0} boxes the enum '{1}' or compares it through EqualityComparer<T>.Default, which keeps the boxed enum and Enum's formatting and reflection in a Native AOT binary (about 80 KB); store the underlying integer and cast at the use, or compare and hash the integer");

    public static readonly DiagnosticDescriptor EnumOrTimeDelegate = Warning(
        "FUJU0205", Size,
        "Delegate over an enum or a time value in a framework assembly",
        "'{0}' takes or returns '{1}'. Every delegate's Invoke is reflectable in Native AOT, which boxes the value and keeps {2}; pass the underlying integer or ticks, or a bool");

    public static readonly DiagnosticDescriptor GenericArgumentCheck = Warning(
        "FUJU0206", Size,
        "Generic argument check over a non-primitive type in a framework assembly",
        "{0}<{1}> boxes the '{1}' value for its message, which keeps {2} in a Native AOT binary; compare and throw instead");
    public static readonly DiagnosticDescriptor ImplicitUsingClash = Warning(
        "FUJU0300", Api,
        "Public type shares its name with an implicitly imported type",
        "'{0}' has the name of '{1}', which implicit usings import into every application file; a file that also imports '{2}' can name neither without qualifying it (CS0104). Rename the type.");

    public static readonly DiagnosticDescriptor FujuTypeClash = Warning(
        "FUJU0301", Api,
        "Public type shares its name with another of Fuju's public types",
        "'{0}' has the name of '{1}'; a file that imports both namespaces can name neither without qualifying it (CS0104). Rename one of them.");
    public static readonly DiagnosticDescriptor UnsourcedDesignValue = Warning(
        "FUJU0400", Design,
        "Design value without a stated source",
        "{0} writes a duration, easing or colour without saying where it comes from; use a theme token, or add a comment with 'Source:' and where it was read, or 'Ours:' and why no source applies");

    // ---- Localisation ----

    public static readonly DiagnosticDescriptor InvalidStrings = Error(
        "FUJU0030", Usage, "Invalid translation table", "{0}");

    public static readonly DiagnosticDescriptor MissingString = Warning(
        "FUJU0031", Usage, "Translation is missing", "No translation for '{0}' in '{1}', using '{2}'");

    public static readonly DiagnosticDescriptor TrimmedLanguage = Warning(
        "FUJU0032", Usage, "Language omitted from the control translations",
        "The application supports '{0}' but FujuControlLanguages excludes its control translations");

    // ---- Testing ----

    public static readonly DiagnosticDescriptor AllocationCounterInTest = Warning(
        "FUJU0500", Correctness,
        "Allocations read from the thread's counter in a test",
        "GC.GetAllocatedBytesForCurrentThread counts bytes nothing allocated when a garbage collection runs meanwhile, so the test fails now and then; measure with Fuju.Testing's Allocations.AssertNone or Allocations.Measure");

    private static DiagnosticDescriptor Error(string id, string category, string title, string message, bool compilationEnd = false) =>
        Create(id, category, title, message, DiagnosticSeverity.Error, compilationEnd);

    private static DiagnosticDescriptor Warning(string id, string category, string title, string message, bool compilationEnd = false) =>
        Create(id, category, title, message, DiagnosticSeverity.Warning, compilationEnd);

    // Diagnostics reported at the end of a compilation carry the CompilationEnd tag, which tells the IDE they
    // only appear when the whole project is analysed.
    private static DiagnosticDescriptor Create(string id, string category, string title, string message, DiagnosticSeverity severity, bool compilationEnd) =>
        new(id, title, message, category, severity, isEnabledByDefault: true, helpLinkUri: HelpBase + id.ToLowerInvariant(),
            customTags: compilationEnd ? [WellKnownDiagnosticTags.CompilationEnd] : []);
}
