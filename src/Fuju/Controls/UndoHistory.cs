using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Fuju.Editing;

/// <summary>
/// A document's undo and redo history, shared by every editor of it. Typing coalesces into one step until the caret
/// moves, another kind of edit happens, another editor edits, or a space follows a word; consecutive backspaces
/// coalesce, and so do consecutive forward deletions. An edit that takes out or brings in an object is a step of its own.
/// </summary>
internal sealed class UndoHistory
{
    private const int Limit = 500;
    private readonly List<UndoEntry> _undo = [];
    private readonly List<UndoEntry> _redo = [];
    private bool _coalesce;
    private char[] _scratch = new char[64];

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>Ends coalescing: the next edit is a step of its own.</summary>
    public void EndCoalescing() => _coalesce = false;

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        _coalesce = false;
    }

    /// <summary>A scratch buffer of at least a length, for the inserted text of <see cref="Record"/>.</summary>
    public Span<char> Scratch(int length)
    {
        if (_scratch.Length < length)
            _scratch = new char[Math.Max(length, _scratch.Length * 2)];
        return _scratch.AsSpan(0, length);
    }

    /// <summary>Records an edit that replaced <paramref name="removed"/> at <paramref name="start"/> with <paramref name="inserted"/>.</summary>
    public void Record(EditKind kind, int start, ReadOnlySpan<char> removed, ReadOnlySpan<char> inserted, int beforeAnchor, int beforeCaret,
        int afterAnchor, int afterCaret, int owner, InlineMark[]? removedInlines = null, InlineMark[]? insertedInlines = null)
    {
        _redo.Clear();
        if (removedInlines is not null || insertedInlines is not null)
            kind = EditKind.Other;
        if (_coalesce && _undo.Count > 0 && kind != EditKind.Other)
        {
            UndoEntry last = _undo[^1];
            if (last.Kind == kind && last.Owner == owner)
            {
                switch (kind)
                {
                    case EditKind.Typing when removed.Length == 0 && last.Start + last.Inserted.Length == start && !StartsWord(last.Inserted, inserted):
                        last.Inserted.Append(inserted);
                        last.AfterAnchor = afterAnchor;
                        last.AfterCaret = afterCaret;
                        return;
                    case EditKind.DeleteBackward when inserted.Length == 0 && start + removed.Length == last.Start:
                        last.Removed.Insert(0, removed);
                        last.Start = start;
                        last.AfterAnchor = afterAnchor;
                        last.AfterCaret = afterCaret;
                        return;
                    case EditKind.DeleteForward when inserted.Length == 0 && start == last.Start:
                        last.Removed.Append(removed);
                        last.AfterAnchor = afterAnchor;
                        last.AfterCaret = afterCaret;
                        return;
                }
            }
        }

        var entry = new UndoEntry
        {
            Kind = kind,
            Start = start,
            BeforeAnchor = beforeAnchor,
            BeforeCaret = beforeCaret,
            AfterAnchor = afterAnchor,
            AfterCaret = afterCaret,
            Owner = owner,
            RemovedInlines = removedInlines,
            InsertedInlines = insertedInlines,
        };
        entry.Removed.Append(removed);
        entry.Inserted.Append(inserted);
        _undo.Add(entry);
        if (_undo.Count > Limit)
            _undo.RemoveAt(0);
        _coalesce = kind != EditKind.Other;
    }

    /// <summary>Whether typed text starts a new word after what was typed: a space after a non-space.</summary>
    private static bool StartsWord(StringBuilder before, ReadOnlySpan<char> text) =>
        text.Length > 0 && char.IsWhiteSpace(text[0]) && before.Length > 0 && !char.IsWhiteSpace(before[^1]);

    public bool TryTakeUndo([NotNullWhen(true)] out UndoEntry? entry)
    {
        _coalesce = false;
        if (_undo.Count == 0)
        {
            entry = null;
            return false;
        }

        entry = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(entry);
        return true;
    }

    public bool TryTakeRedo([NotNullWhen(true)] out UndoEntry? entry)
    {
        _coalesce = false;
        if (_redo.Count == 0)
        {
            entry = null;
            return false;
        }

        entry = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(entry);
        return true;
    }
}

/// <summary>One step of an <see cref="UndoHistory"/>.</summary>
internal sealed class UndoEntry
{
    public EditKind Kind;
    public int Start;
    public readonly StringBuilder Removed = new();
    public readonly StringBuilder Inserted = new();
    public int BeforeAnchor;
    public int BeforeCaret;
    public int AfterAnchor;
    public int AfterCaret;

    /// <summary>The occurrences removed and inserted by this edit, or null for plain text.</summary>
    public InlineMark[]? RemovedInlines;
    public InlineMark[]? InsertedInlines;

    /// <summary>
    /// The ID of the editor whose selection undo restores, or zero for a code edit. History holds no editor reference.
    /// </summary>
    public int Owner;

    public int InsertedLength => Inserted.Length;

    public string RemovedText => Removed.ToString();

    public string InsertedText => Inserted.ToString();
}
