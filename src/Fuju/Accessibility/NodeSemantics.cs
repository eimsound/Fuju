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
    public Node? LabelledBy;
    public Node? DescribedBy;
    public Node? Controls;
    public Node? Owns;
    public Node? PopupFor;

    /// <summary>The application's describers, in the order they were added.</summary>
    public Action<SemanticsBuilder>? Describe;

    /// <summary>The application's own behaviour object (<c>.Semantics(ISemanticBehaviour)</c>), if any.</summary>
    public ISemanticBehaviour? Behaviour;

    public string[]? CustomActionNames;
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
        if (LabelledBy is not null)
            builder.LabelledBy(LabelledBy);
        if (DescribedBy is not null)
            builder.DescribedBy(DescribedBy);
        if (Controls is not null)
            builder.Controls(Controls);
        if (Owns is not null)
            builder.Owns(Owns);
        if (PopupFor is not null)
            builder.PopupFor(PopupFor);
        if (CustomActionNames is not null)
            builder.CustomActions(CustomActionNames);
        Describe?.Invoke(builder);
    }

    public void AddCustomAction(string name, Action action)
    {
        int count = CustomActionNames?.Length ?? 0;
        Array.Resize(ref CustomActionNames, count + 1);
        Array.Resize(ref CustomActions, count + 1);
        CustomActionNames[count] = name;
        CustomActions[count] = action;
    }
}
