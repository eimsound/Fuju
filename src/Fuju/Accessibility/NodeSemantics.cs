namespace Fuju.Accessibility;

/// <summary>
/// What an application said about a node with the accessibility modifiers (<c>.Role</c>, <c>.AccessibleName</c>,
/// <c>.Semantics</c>, ...). Kept in the node's out-of-line data and allocated by the first such modifier, so a node
/// without one carries nothing.
/// </summary>
internal sealed class NodeSemantics
{
    public SemanticRole Role;
    public bool HasName;
    public string? Name;
    public bool HasDescription;
    public string? Description;
    public bool Hidden;
    public LiveRegion Live;
    public int HeadingLevel;
    public SemanticCurrent? Current;

    /// <summary>The relations the application set, each kind's targets in order (<c>.LabelledBy</c>, <c>.FlowsTo</c>, ...), or <see langword="null"/>.</summary>
    public Node[]?[]? Relations;

    /// <summary>The application's describers, in the order they were added.</summary>
    public Action<SemanticsBuilder>? Describe;

    /// <summary>The elements the application attached that are not nodes (<c>.SemanticItems(...)</c>), if any.</summary>
    public SemanticItems? Items;

    /// <summary>The text whose lines the application attached (<c>.SemanticText(...)</c>), if any.</summary>
    public SemanticText? Text;

    /// <summary>The application's own behaviour object (<c>.Semantics(ISemanticBehaviour)</c>), if any.</summary>
    public ISemanticBehaviour? Behaviour;

    // A constant string or a Func<string> evaluated by the same computation as Describe.
    public object[]? CustomActionNames;
    public Action[]? CustomActions;

    /// <summary>Applies what the application set, after the built-in node and the behaviour have described the node.</summary>
    public void Apply(SemanticsBuilder builder)
    {
        Behaviour?.Describe(builder);
        if (Role != SemanticRole.None)
            builder.Role(Role);
        if (HeadingLevel > 0)
            builder.Level(HeadingLevel);
        if (HasName)
            builder.Name(Name);
        if (HasDescription)
            builder.Description(Description);
        if (Live != LiveRegion.Off)
            builder.LiveRegion(Live);
        if (Current is { } current)
            builder.Current(current);
        if (Relations is { } relations)
        {
            for (int i = 0; i < relations.Length; i++)
            {
                if (relations[i] is { } targets)
                    builder.Relation((SemanticRelation)i, targets);
            }
        }

        if (CustomActionNames is { } names)
        {
            // The application's own are numbered below zero, apart from the ones behaviours number from zero.
            for (int i = 0; i < names.Length; i++)
                builder.AddCustomAction(ApplicationActionId(i), names[i] is string text ? text : ((Func<string>)names[i])());
        }

        Describe?.Invoke(builder);
    }

    /// <summary>The identifier of the application's custom action at an index (<c>.AccessibleAction</c>): -1, -2, ...</summary>
    public static int ApplicationActionId(int index) => -1 - index;

    /// <summary>The application's custom action with an identifier, or <see langword="null"/>.</summary>
    public Action? ApplicationAction(int id) => CustomActions is { } actions && (uint)(-1 - id) < (uint)actions.Length ? actions[-1 - id] : null;

    /// <summary>The targets of a relation the application set, or <see langword="null"/>.</summary>
    public Node[]? Relation(SemanticRelation relation) => Relations is { } all ? all[(int)relation] : null;

    /// <summary>Sets the targets of a relation (<see langword="null"/> to remove it).</summary>
    public void SetRelation(SemanticRelation relation, Node[]? targets)
    {
        Relations ??= new Node[]?[(int)SemanticRelation.ActiveDescendant + 1];
        Relations[(int)relation] = targets;
    }

    public void AddCustomAction(object name, Action action)
    {
        int count = CustomActionNames?.Length ?? 0;
        Array.Resize(ref CustomActionNames, count + 1);
        Array.Resize(ref CustomActions, count + 1);
        CustomActionNames[count] = name;
        CustomActions[count] = action;
    }
}
