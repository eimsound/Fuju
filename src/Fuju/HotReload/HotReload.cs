using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Metadata;

[assembly: MetadataUpdateHandler(typeof(Fuju.HotReloadHandler))]

namespace Fuju;

/// <summary>
/// Hot Reload: when the runtime applies an edit, live components of the affected types re-run
/// <see cref="Component.Build"/> while keeping their instances, and child components re-created by
/// that build take over the state of the ones they replace.
/// </summary>
/// <remarks>
/// <para>
/// All of it is behind <see cref="IsSupported"/>, a feature switch bound to the runtime's own
/// <c>System.Reflection.Metadata.MetadataUpdater.IsSupported</c>. The SDK sets that switch to false, with
/// trimming, in every configuration other than Debug, so in a published build the property is the
/// constant false and the trimmer removes every guarded call, including the reflection that migrates
/// state. In a Debug build it is true; components are tracked only while an edit can actually arrive
/// (the runtime reports <see cref="MetadataUpdater.IsSupported"/>) or a test forces it.
/// </para>
/// <para>
/// Migration is positional: before a component rebuilds, its descendant components are listed by type
/// in tree order, and each new component of a listed type, as it mounts and before it builds, copies
/// every instance field declared by its class and its bases below <see cref="Component"/> from the
/// next old one of the same type. Fields generated for primary constructor parameters are inputs, not
/// state, and are left as the new instance has them. Reordering same-typed siblings in an edit pairs
/// them wrongly.
/// </para>
/// </remarks>
internal static class HotReload
{
    private const string SwitchName = "System.Reflection.Metadata.MetadataUpdater.IsSupported";

    private static readonly HashSet<Component> s_live = [];
    private static readonly Lock s_gate = new();

    private static Type[]? s_pendingTypes;
    private static bool s_pendingAll;
    private static volatile bool s_pending;
    private static bool s_forced;
    private static Action<Action>? s_post;
    private static Action? s_requestFrames;
    private static Dictionary<Type, Queue<Component>>? s_migration;

    /// <summary>Whether Hot Reload can exist in this build. The constant false in trimmed builds.</summary>
    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsSupported => !AppContext.TryGetSwitch(SwitchName, out bool enabled) || enabled;

    /// <summary>Whether live components are being tracked.</summary>
    internal static bool Enabled => IsSupported && (MetadataUpdater.IsSupported || s_forced);

    /// <summary>Whether an update is waiting to be applied.</summary>
    internal static bool Pending => s_pending;

    /// <summary>The number of child components whose state the last update migrated.</summary>
    internal static int MigratedCount { get; private set; }

    /// <summary>For tests: tracks components without a debugger or <c>dotnet watch</c>.</summary>
    internal static void ForceEnable() => s_forced = true;

    /// <summary>Records an applied edit; called by <see cref="HotReloadHandler"/> on a runtime thread.</summary>
    internal static void Enqueue(Type[]? updatedTypes)
    {
        Action<Action>? post;
        lock (s_gate)
        {
            if (updatedTypes is null)
                s_pendingAll = true;
            else
                s_pendingTypes = s_pendingTypes is null ? updatedTypes : [.. s_pendingTypes, .. updatedTypes];
            s_pending = true;
            post = s_post;
        }

        post?.Invoke(RequestFrames);
    }

    // ---- UI thread ----

    /// <summary>Connects updates to an application's event loop.</summary>
    internal static void Attach(Action<Action> post, Action requestFrames)
    {
        lock (s_gate)
        {
            s_post = post;
            s_requestFrames = requestFrames;
        }
    }

    internal static void Detach()
    {
        lock (s_gate)
        {
            s_post = null;
            s_requestFrames = null;
        }
    }

    /// <summary>Applies a waiting update, if any. Called at the start of a frame.</summary>
    internal static void ApplyPending()
    {
        if (!s_pending || !IsSupported)
            return;

        Type[]? types;
        lock (s_gate)
        {
            types = s_pendingAll ? null : s_pendingTypes;
            s_pendingTypes = null;
            s_pendingAll = false;
            s_pending = false;
        }

        if (Enabled)
            Apply(types);
    }

    /// <summary>For tests: behaves as if the given types had been edited. Returns the number of components rebuilt.</summary>
    internal static int Simulate(params Type[]? updatedTypes) => IsSupported && Enabled ? Apply(updatedTypes) : 0;

    internal static void OnComponentMounting(Component component)
    {
        if (!IsSupported || !Enabled)
            return;
        lock (s_gate)
            s_live.Add(component);
        if (s_migration is not null)
            Migrate(component);
    }

    internal static void OnComponentUnmounted(Component component)
    {
        if (!IsSupported || !Enabled)
            return;
        lock (s_gate)
            s_live.Remove(component);
    }

    private static void RequestFrames() => s_requestFrames?.Invoke();

    private static int Apply(Type[]? updatedTypes)
    {
        Component[] live;
        lock (s_gate)
            live = [.. s_live];

        var targets = new List<Component>();
        foreach (Component component in live)
        {
            if (IsAffected(component, updatedTypes))
                targets.Add(component);
        }

        // An edit outside every component type, such as a static helper used by a build, may still
        // change what builds produce, so everything is rebuilt.
        if (targets.Count == 0)
            targets.AddRange(live);

        // A component whose ancestor rebuilds is rebuilt by that ancestor.
        var set = new HashSet<Component>(targets);
        targets.RemoveAll(c => HasAncestorIn(c, set));

        MigratedCount = 0;
        foreach (Component target in targets)
        {
            if (!target.IsMounted)
                continue;
            s_migration = CollectDescendants(target);
            try
            {
                target.Rebuild();
            }
            finally
            {
                s_migration = null;
            }
        }

        return targets.Count;
    }

    private static void Migrate(Component fresh)
    {
        if (s_migration!.TryGetValue(fresh.GetType(), out Queue<Component>? queue) && queue.TryDequeue(out Component? old))
        {
            CopyState(old, fresh);
            MigratedCount++;
        }
    }

    private static bool IsAffected(Component component, Type[]? updatedTypes)
    {
        if (updatedTypes is null)
            return true;
        foreach (Type updated in updatedTypes)
        {
            // An edited lambda is reported as its compiler-generated closure class, nested in the component.
            for (Type? type = updated; type is not null; type = type.DeclaringType)
            {
                if (type.IsInstanceOfType(component))
                    return true;
            }
        }

        return false;
    }

    private static bool HasAncestorIn(Component component, HashSet<Component> set)
    {
        for (Node? node = component.Parent; node is not null; node = node.Parent)
        {
            if (node is Component ancestor && set.Contains(ancestor))
                return true;
        }

        return false;
    }

    private static Dictionary<Type, Queue<Component>> CollectDescendants(Component root)
    {
        var map = new Dictionary<Type, Queue<Component>>();
        foreach (Node child in root.Children)
            Visit(child, map);
        return map;

        static void Visit(Node node, Dictionary<Type, Queue<Component>> map)
        {
            if (node is Component component)
            {
                Type type = component.GetType();
                if (!map.TryGetValue(type, out Queue<Component>? queue))
                    map[type] = queue = new Queue<Component>();
                queue.Enqueue(component);
            }

            foreach (Node child in node.Children)
                Visit(child, map);
        }
    }

    // The only reflection in the assembly. Every path here passes through IsSupported, which is the
    // constant false in trimmed builds, so the trimmer removes this method along with its callers;
    // a published binary contains none of it.
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Reachable only when Hot Reload is supported, which is never the case in a trimmed build.")]
    private static void CopyState(Component old, Component fresh)
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        for (Type? type = fresh.GetType(); type is not null && type != typeof(Component); type = type.BaseType)
        {
            foreach (FieldInfo field in type.GetFields(Flags))
            {
                // Primary constructor parameters are captured in fields named <name>P.
                if (field.Name.EndsWith(">P", StringComparison.Ordinal))
                    continue;
                field.SetValue(fresh, field.GetValue(old));
            }
        }
    }
}

/// <summary>
/// The entry point the runtime calls when it applies an edit. Kept apart from <see cref="HotReload"/>
/// because the attribute that registers it keeps every member of the type it names.
/// </summary>
internal static class HotReloadHandler
{
    /// <summary>Called by the runtime before <see cref="UpdateApplication"/>; nothing is cached.</summary>
    public static void ClearCache(Type[]? updatedTypes)
    {
    }

    /// <summary>Called by the runtime, on a thread of its own, after an edit has been applied.</summary>
    public static void UpdateApplication(Type[]? updatedTypes)
    {
        if (HotReload.IsSupported)
            HotReload.Enqueue(updatedTypes);
    }
}
