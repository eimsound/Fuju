using Fuju.Platform;

namespace Fuju.Editing;

/// <summary>The input method's composition clauses, when the platform reports them.</summary>
internal sealed partial class TextEditor
{
    private CompositionClause[] _clauses = [];
    private int _clauseCount;

    /// <summary>The clauses of the composition, relative to its start; empty when the platform reports none.</summary>
    public ReadOnlySpan<CompositionClause> CompositionClauses => new(_clauses, 0, _clauseCount);

    /// <summary>A composition update with the clauses the input method marks.</summary>
    public void UpdateComposition(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)
    {
        using TextDocument.EditScope edit = _owner.BeginEdit();

        // The clauses first: the update reports the change, and painting reads them.
        int length = text.Length;
        if (_clauses.Length < clauses.Length)
            _clauses = new CompositionClause[Math.Max(clauses.Length, 4)];
        int n = 0;
        foreach (CompositionClause clause in clauses)
        {
            int start = Math.Clamp(clause.Start, 0, length);
            int end = Math.Clamp(clause.Start + clause.Length, start, length);
            if (end > start)
                _clauses[n++] = new CompositionClause(start, end - start, clause.IsTarget);
        }

        UpdateComposition(text, selectionStart, selectionLength);
        _clauseCount = IsComposing ? n : 0;
    }
}
