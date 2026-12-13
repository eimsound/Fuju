namespace Fuju.Graphics;

/// <summary>
/// The scenes a paint context keeps to draw again (<see cref="PaintRecording"/>s), held weakly: an atlas does not evict the
/// entries their sprites sample while they live.
/// </summary>
internal sealed class ScenePins
{
    private readonly List<WeakReference<Scene>> _scenes = [];

    /// <summary>The number of pins, some of them perhaps collected.</summary>
    public int Count => _scenes.Count;

    /// <summary>Pins a scene, once.</summary>
    public void Add(Scene scene)
    {
        for (int i = _scenes.Count - 1; i >= 0; i--)
        {
            if (!_scenes[i].TryGetTarget(out Scene? held))
                _scenes.RemoveAt(i);
            else if (ReferenceEquals(held, scene))
                return;
        }

        _scenes.Add(new WeakReference<Scene>(scene));
    }

    /// <summary>The scene at an index, if it is still alive.</summary>
    public bool TryGet(int index, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Scene? scene)
    {
        scene = null;
        return (uint)index < (uint)_scenes.Count && _scenes[index].TryGetTarget(out scene);
    }
}
