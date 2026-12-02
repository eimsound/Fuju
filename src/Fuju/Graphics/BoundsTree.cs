namespace Fuju.Graphics;

/// <summary>
/// The rectangles placed so far in one draw-order space of a <see cref="Scene"/>, each with a key, able
/// to answer "the largest key among the rectangles that overlap this one" without visiting them all.
/// </summary>
/// <remarks>
/// <para>
/// An R-tree: nodes hold up to <see cref="MaxChildren"/> entries and know the bounding box and the
/// largest key of everything below them. A query descends only into nodes that overlap the query and
/// whose largest key beats the best found so far, so content that is drawn later than everything near
/// the query (the usual case: a label over the background it was just painted on) is found in a few
/// steps. A rectangle goes into the leaf whose box grows least; a full node is split in two halves of
/// its entries sorted along its longer side. Insertion order is irrelevant to the answers, so the
/// result is exactly that of comparing against every rectangle.
/// </para>
/// <para>
/// The most recently inserted rectangle with the largest key is remembered: a query that overlaps it
/// is answered without descending at all.
/// </para>
/// <para>
/// Why an R-tree rather than a grid: a grid needs a cell size, and interface scenes mix window-sized
/// backgrounds with glyph-sized sprites, which either crowd one cell or span thousands. The tree adapts
/// to both, and its pruning by key is what makes the common query cheap. Everything lives in arrays
/// that are reset, not freed, so after warm-up the tree allocates nothing.
/// </para>
/// </remarks>
internal sealed class BoundsTree
{
    /// <summary>The most entries a node holds.</summary>
    public const int MaxChildren = 12;

    // A node's entries live in _slots[node * Slots ...]; one spare slot holds the entry that overflows it.
    private const int Slots = MaxChildren + 1;

    private Node[] _nodes = new Node[16];
    private int _nodeCount;
    private int[] _slots = new int[16 * Slots];
    private Item[] _items = new Item[64];
    private int _itemCount;
    private int _root = -1;
    private int _topItem = -1;
    private int[] _stack = new int[64];

    private struct Node
    {
        public float MinX;
        public float MinY;
        public float MaxX;
        public float MaxY;
        public ulong MaxKey;
        public int Parent;
        public int Count;
        public bool IsLeaf;
    }

    private struct Item
    {
        public float MinX;
        public float MinY;
        public float MaxX;
        public float MaxY;
        public ulong Key;
    }

    /// <summary>The number of rectangles inserted since the last <see cref="Clear"/>.</summary>
    public int Count => _itemCount;

    /// <summary>Forgets every rectangle, keeping the storage.</summary>
    public void Clear()
    {
        _nodeCount = 0;
        _itemCount = 0;
        _root = -1;
        _topItem = -1;
    }

    /// <summary>The largest key of the rectangles that share area with <paramref name="bounds"/>; zero if none does.</summary>
    public ulong FindMax(in Rect bounds)
    {
        if (_root < 0)
            return 0;

        float minX = bounds.X, minY = bounds.Y, maxX = bounds.X + bounds.Width, maxY = bounds.Y + bounds.Height;
        ref Item top = ref _items[_topItem];
        if (top.MinX < maxX && minX < top.MaxX && top.MinY < maxY && minY < top.MaxY)
            return top.Key;

        Node[] nodes = _nodes;
        int[] slots = _slots;
        Item[] items = _items;
        int[] stack = _stack;
        ulong best = 0;
        int sp = 0;
        stack[sp++] = _root;
        while (sp > 0)
        {
            int index = stack[--sp];
            ref Node node = ref nodes[index];
            if (node.MaxKey <= best)
                continue;

            int first = index * Slots;
            int count = node.Count;
            if (node.IsLeaf)
            {
                for (int i = 0; i < count; i++)
                {
                    ref Item item = ref items[slots[first + i]];
                    if (item.Key > best && item.MinX < maxX && minX < item.MaxX && item.MinY < maxY && minY < item.MaxY)
                        best = item.Key;
                }
            }
            else
            {
                if (sp + count > stack.Length)
                {
                    Array.Resize(ref _stack, _stack.Length * 2);
                    stack = _stack;
                }

                for (int i = 0; i < count; i++)
                {
                    int child = slots[first + i];
                    ref Node c = ref nodes[child];
                    if (c.MaxKey > best && c.MinX < maxX && minX < c.MaxX && c.MinY < maxY && minY < c.MaxY)
                        stack[sp++] = child;
                }
            }
        }

        return best;
    }

    /// <summary>Adds a rectangle with a key.</summary>
    public void Insert(in Rect bounds, ulong key)
    {
        if (_itemCount == _items.Length)
            Array.Resize(ref _items, _items.Length * 2);
        int item = _itemCount++;
        float minX = bounds.X, minY = bounds.Y, maxX = bounds.X + bounds.Width, maxY = bounds.Y + bounds.Height;
        _items[item] = new Item { MinX = minX, MinY = minY, MaxX = maxX, MaxY = maxY, Key = key };
        if (_topItem < 0 || key >= _items[_topItem].Key)
            _topItem = item;

        if (_root < 0)
            _root = NewNode(isLeaf: true, parent: -1);

        int leaf = ChooseLeaf(minX, minY, maxX, maxY);
        AddEntry(leaf, item, minX, minY, maxX, maxY, key);
    }

    private int ChooseLeaf(float minX, float minY, float maxX, float maxY)
    {
        int index = _root;
        while (!_nodes[index].IsLeaf)
        {
            ref Node node = ref _nodes[index];
            int first = index * Slots;
            int bestChild = -1;
            float bestGrowth = float.MaxValue;
            float bestArea = float.MaxValue;
            for (int i = 0; i < node.Count; i++)
            {
                int child = _slots[first + i];
                ref Node c = ref _nodes[child];
                float area = (c.MaxX - c.MinX) * (c.MaxY - c.MinY);
                float grown = (MathF.Max(c.MaxX, maxX) - MathF.Min(c.MinX, minX)) * (MathF.Max(c.MaxY, maxY) - MathF.Min(c.MinY, minY));
                float growth = grown - area;
                if (growth < bestGrowth || (growth == bestGrowth && area < bestArea))
                {
                    bestChild = child;
                    bestGrowth = growth;
                    bestArea = area;
                }
            }

            index = bestChild;
        }

        return index;
    }

    /// <summary>Appends an entry (an item of a leaf or a child of an inner node), widening every ancestor.</summary>
    private void AddEntry(int index, int entry, float minX, float minY, float maxX, float maxY, ulong key)
    {
        ref Node node = ref _nodes[index];
        _slots[index * Slots + node.Count] = entry;
        node.Count++;
        for (int n = index; n >= 0; n = _nodes[n].Parent)
        {
            ref Node a = ref _nodes[n];
            bool first = a.Count == 1 && n == index;
            a.MinX = first ? minX : MathF.Min(a.MinX, minX);
            a.MinY = first ? minY : MathF.Min(a.MinY, minY);
            a.MaxX = first ? maxX : MathF.Max(a.MaxX, maxX);
            a.MaxY = first ? maxY : MathF.Max(a.MaxY, maxY);
            a.MaxKey = first ? key : Math.Max(a.MaxKey, key);
        }

        if (_nodes[index].Count > MaxChildren)
            Split(index);
    }

    private void Split(int index)
    {
        bool isLeaf = _nodes[index].IsLeaf;
        int first = index * Slots;

        // Sort the entries by their centre along the node's longer side.
        Span<int> entries = stackalloc int[Slots];
        Span<float> centres = stackalloc float[Slots];
        ref Node full = ref _nodes[index];
        bool alongX = full.MaxX - full.MinX >= full.MaxY - full.MinY;
        for (int i = 0; i < Slots; i++)
        {
            int entry = _slots[first + i];
            GetBox(isLeaf, entry, out float x0, out float y0, out float x1, out float y1, out _);
            entries[i] = entry;
            centres[i] = alongX ? x0 + x1 : y0 + y1;
        }

        for (int i = 1; i < Slots; i++)
        {
            int entry = entries[i];
            float centre = centres[i];
            int j = i - 1;
            while (j >= 0 && centres[j] > centre)
            {
                entries[j + 1] = entries[j];
                centres[j + 1] = centres[j];
                j--;
            }

            entries[j + 1] = entry;
            centres[j + 1] = centre;
        }

        int parent = _nodes[index].Parent;
        int sibling = NewNode(isLeaf, parent);
        int keep = Slots / 2 + 1;
        Fill(index, entries[..keep], isLeaf);
        Fill(sibling, entries[keep..], isLeaf);

        if (parent < 0)
        {
            int root = NewNode(isLeaf: false, parent: -1);
            _nodes[index].Parent = root;
            _nodes[sibling].Parent = root;
            _slots[root * Slots] = index;
            _slots[root * Slots + 1] = sibling;
            ref Node r = ref _nodes[root];
            r.Count = 2;
            ref Node a = ref _nodes[index];
            ref Node b = ref _nodes[sibling];
            r.MinX = MathF.Min(a.MinX, b.MinX);
            r.MinY = MathF.Min(a.MinY, b.MinY);
            r.MaxX = MathF.Max(a.MaxX, b.MaxX);
            r.MaxY = MathF.Max(a.MaxY, b.MaxY);
            r.MaxKey = Math.Max(a.MaxKey, b.MaxKey);
            _root = root;
            return;
        }

        ref Node s = ref _nodes[sibling];
        AddEntry(parent, sibling, s.MinX, s.MinY, s.MaxX, s.MaxY, s.MaxKey);
    }

    /// <summary>Makes a node hold exactly the given entries and recomputes its box and key.</summary>
    private void Fill(int index, ReadOnlySpan<int> entries, bool isLeaf)
    {
        int first = index * Slots;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        ulong maxKey = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            int entry = entries[i];
            _slots[first + i] = entry;
            GetBox(isLeaf, entry, out float x0, out float y0, out float x1, out float y1, out ulong key);
            minX = MathF.Min(minX, x0);
            minY = MathF.Min(minY, y0);
            maxX = MathF.Max(maxX, x1);
            maxY = MathF.Max(maxY, y1);
            maxKey = Math.Max(maxKey, key);
            if (!isLeaf)
                _nodes[entry].Parent = index;
        }

        ref Node node = ref _nodes[index];
        node.Count = entries.Length;
        node.MinX = minX;
        node.MinY = minY;
        node.MaxX = maxX;
        node.MaxY = maxY;
        node.MaxKey = maxKey;
    }

    private void GetBox(bool isLeaf, int entry, out float minX, out float minY, out float maxX, out float maxY, out ulong key)
    {
        if (isLeaf)
        {
            ref Item item = ref _items[entry];
            (minX, minY, maxX, maxY, key) = (item.MinX, item.MinY, item.MaxX, item.MaxY, item.Key);
        }
        else
        {
            ref Node node = ref _nodes[entry];
            (minX, minY, maxX, maxY, key) = (node.MinX, node.MinY, node.MaxX, node.MaxY, node.MaxKey);
        }
    }

    private int NewNode(bool isLeaf, int parent)
    {
        if (_nodeCount == _nodes.Length)
        {
            Array.Resize(ref _nodes, _nodes.Length * 2);
            Array.Resize(ref _slots, _nodes.Length * Slots);
        }

        int index = _nodeCount++;
        _nodes[index] = new Node { Parent = parent, IsLeaf = isLeaf };
        return index;
    }
}
