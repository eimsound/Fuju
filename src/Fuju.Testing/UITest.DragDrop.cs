using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>Drag and drop and file dialogs by intent.</summary>
public sealed partial class UITest
{
    private const DragEffects AllEffects = DragEffects.Copy | DragEffects.Move | DragEffects.Link;

    /// <summary>
    /// Drags a drag source (<c>.DragSource(...)</c>) onto a node of the window, as a user does: presses on the source,
    /// moves past the drag threshold, which starts the system drag, then carries the drag to the target's centre and
    /// drops it there, and tells the source what the drop did. Runs until idle after each step.
    /// </summary>
    /// <param name="source">The node to drag; its centre is pressed.</param>
    /// <param name="target">The node to drop on; the drop goes to the drop target the core finds there.</param>
    /// <param name="modifiers">The modifier keys held while dragging (they choose copy or move, as on the systems).</param>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    /// <exception cref="UITestException">The press did not start a drag, or a node is not where a user could reach it.</exception>
    public DragEffects DragAndDrop(Node source, Node target, KeyModifiers modifiers = KeyModifiers.None)
    {
        ArgumentNullException.ThrowIfNull(target);
        Point start = ReachableCenter(source);
        Window.Move(start);
        Window.Down(start);
        RunUntilIdle();
        Window.Move(new Point(start.X + Window.DragThreshold + 1, start.Y));
        RunUntilIdle();
        if (Window.ActiveDrag is not { } drag)
            throw new UITestException("The press on the node did not start a drag: is it a drag source, and did its start function return content?");

        DragEffects effect = DragEffects.None;
        try
        {
            Point end = ReachableCenter(target);
            if (Window.DropEvents is not null)
            {
                var data = new TestDragData(drag);
                Window.DragEnter(data, end, drag.AllowedEffects, modifiers);
                RunUntilIdle();
                effect = Window.DropAt(end, drag.AllowedEffects, modifiers);
            }
        }
        finally
        {
            if (Window.ActiveDrag == drag)
                Window.EndDrag(effect);
            RunUntilIdle();
        }

        return effect;
    }

    /// <summary>
    /// Drags the drag source with a test identifier onto the node with another, as
    /// <see cref="DragAndDrop(Node, Node, KeyModifiers)"/> does.
    /// </summary>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects DragAndDrop(string sourceTestId, string targetTestId, KeyModifiers modifiers = KeyModifiers.None) =>
        DragAndDrop(FindByTestId(sourceTestId), FindByTestId(targetTestId), modifiers);

    /// <summary>Drops files from another application (a file manager) onto a node, then runs until idle.</summary>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects DropFiles(Node target, params string[] paths) => Drop(target, TestDragData.FromFiles(paths));

    /// <summary>Drops files and folders from another application onto a node, such as <see cref="TestFile"/>s, then runs until idle.</summary>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects DropFiles(Node target, params StorageItem[] items) => Drop(target, TestDragData.FromFiles(items));

    /// <summary>Drops text from another application onto a node, then runs until idle.</summary>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects DropText(Node target, string text) => Drop(target, TestDragData.FromText(text));

    /// <summary>Drops files from another application onto the node with a test identifier, as <see cref="DropFiles(Node, string[])"/> does.</summary>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects DropFiles(string testId, params string[] paths) => DropFiles(FindByTestId(testId), paths);

    /// <summary>Drops files and folders from another application onto the node with a test identifier, as <see cref="DropFiles(Node, StorageItem[])"/> does.</summary>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects DropFiles(string testId, params StorageItem[] items) => DropFiles(FindByTestId(testId), items);

    /// <summary>Drops text from another application onto the node with a test identifier, as <see cref="DropText(Node, string)"/> does.</summary>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects DropText(string testId, string text) => DropText(FindByTestId(testId), text);

    /// <summary>
    /// Drags data from another application into the window, over a node's centre, and drops it there, then runs until
    /// idle.
    /// </summary>
    /// <param name="target">The node to drop on; the drop goes to the drop target the core finds there.</param>
    /// <param name="data">What is dragged.</param>
    /// <param name="allowed">The effects the other application allows.</param>
    /// <param name="modifiers">The modifier keys held.</param>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects Drop(Node target, TestDragData data, DragEffects allowed = AllEffects, KeyModifiers modifiers = KeyModifiers.None)
    {
        ArgumentNullException.ThrowIfNull(data);
        Point point = ReachableCenter(target);
        if (Window.DropEvents is null)
            return DragEffects.None; // No drop target has mounted: the system would not offer the drag to the window.
        Window.DragEnter(data, point, allowed, modifiers);
        RunUntilIdle();
        DragEffects effect = Window.DropAt(point, allowed, modifiers);
        RunUntilIdle();
        return effect;
    }

    /// <summary>
    /// Drags data from another application over the node with a test identifier and drops it there, as
    /// <see cref="Drop(Node, TestDragData, DragEffects, KeyModifiers)"/> does.
    /// </summary>
    /// <returns>What the drop did; <see cref="DragEffects.None"/> if nothing took it.</returns>
    public DragEffects Drop(string testId, TestDragData data, DragEffects allowed = AllEffects, KeyModifiers modifiers = KeyModifiers.None) =>
        Drop(FindByTestId(testId), data, allowed, modifiers);

    /// <summary>The oldest file picker that is up in any window of the platform, or <see langword="null"/>.</summary>
    public TestFilePicker? OpenFilePicker
    {
        get
        {
            RunUntilIdle();
            foreach (TestWindow window in Platform.Windows)
            {
                foreach (TestFilePicker picker in window.FilePickers)
                {
                    if (picker.IsOpen)
                        return picker;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Answers the file picker that is up (the oldest, if several) as the user would, by choosing these paths, then runs
    /// until idle. A save picker's file is written before this returns.
    /// </summary>
    /// <returns>The picker, for checking what the application asked for.</returns>
    /// <exception cref="UITestException">No file picker is up.</exception>
    public TestFilePicker AnswerFilePicker(params string[] paths)
    {
        TestFilePicker picker = OpenFilePicker ?? throw new UITestException("No file picker is up.");
        picker.Choose(paths);
        RunUntilIdle();
        return picker;
    }

    /// <summary>
    /// Answers the file picker that is up (the oldest, if several) by choosing these items, such as
    /// <see cref="TestFile"/>s and <see cref="TestFolder"/>s, then runs until idle.
    /// </summary>
    /// <returns>The picker, for checking what the application asked for.</returns>
    /// <exception cref="UITestException">No file picker is up.</exception>
    public TestFilePicker AnswerFilePicker(params StorageItem[] items)
    {
        TestFilePicker picker = OpenFilePicker ?? throw new UITestException("No file picker is up.");
        picker.Choose(items);
        RunUntilIdle();
        return picker;
    }

    /// <summary>Cancels the file picker that is up (the oldest, if several) as the user would, then runs until idle.</summary>
    /// <returns>The picker, for checking what the application asked for.</returns>
    /// <exception cref="UITestException">No file picker is up.</exception>
    public TestFilePicker CancelFilePicker()
    {
        TestFilePicker picker = OpenFilePicker ?? throw new UITestException("No file picker is up.");
        picker.Cancel();
        RunUntilIdle();
        return picker;
    }
}
