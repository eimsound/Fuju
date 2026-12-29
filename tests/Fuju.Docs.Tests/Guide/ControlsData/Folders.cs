using Fuju;
using static Fuju.UI;

namespace ControlsData;

// snippet: tree
public sealed class Folder(string path, params Folder[] children)
{
    public string Path { get; } = path;
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
    public Folder[] Children { get; } = children;
}

public sealed partial class FolderTree(Folder[] roots) : Component
{
    [State] public partial string Opened { get; set; } = "";

    protected override Node Build() =>
        TreeView(() => roots, f => f.Path, f => f.Children, f => Text(f.Name))
            .TypeAheadText(f => f.Name)
            .OnItemInvoked(f => Opened = f.Path)
            .Grow();
}
// endsnippet: tree

// snippet: tree-async
public sealed class RemoteFolders(Func<string, CancellationToken, Task<IEnumerable<string>>> listFolder) : Component
{
    protected override Node Build() =>
        TreeView(() => ["/"], path => path, listFolder, path => Text(path), hasChildren: path => path.EndsWith('/'))
            .Grow();
}
// endsnippet: tree-async

// snippet: hierarchy-list
public sealed class Outline(Folder[] roots) : Component
{
    public StateList<string> OpenPaths { get; } = [];

    protected override Node Build()
    {
        return HierarchyList(() => roots, f => f.Path, f => f.Children,
                row => Row(
                        TreeChevron(() => OpenPaths.Contains(row.Item.Path), () => row.Item.Children.Length > 0).Width(20).Height(20),
                        Text(row.Item.Name))
                    .Padding(start: 16 * row.Depth)
                    .Clickable(() => Toggle(row.Item.Path)))
            .Expanded(f => OpenPaths.Contains(f.Path), (f, _) => Toggle(f.Path))
            .Grow();
    }

    private void Toggle(string path)
    {
        if (!OpenPaths.Remove(path))
            OpenPaths.Add(path);
    }
}
// endsnippet: hierarchy-list
