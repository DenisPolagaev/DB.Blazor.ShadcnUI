namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>The undo/redo stack of the builder: whole-document JSON snapshots.</summary>
/// <remarks>
/// Snapshots instead of commands: the document is small, always serializable, and a snapshot cannot
/// drift from the model the way a hand-written inverse command can. The stack is capped so a long
/// editing session cannot grow without bound.
/// </remarks>
internal sealed class BuilderHistory
{
    private const int Limit = 100;

    private readonly List<string> _snapshots = [];
    private int _index = -1;

    /// <summary>True when there is an older snapshot.</summary>
    public bool CanUndo => _index > 0;

    /// <summary>True when there is a newer snapshot.</summary>
    public bool CanRedo => _index >= 0 && _index < _snapshots.Count - 1;

    /// <summary>Clears the stack with <paramref name="snapshot"/> as its only entry.</summary>
    /// <param name="snapshot">The current document JSON.</param>
    public void Reset(string snapshot)
    {
        _snapshots.Clear();
        _snapshots.Add(snapshot);
        _index = 0;
    }

    /// <summary>Records <paramref name="snapshot"/> unless it repeats the current one.</summary>
    /// <param name="snapshot">The document JSON after the change.</param>
    public void Push(string snapshot)
    {
        if (_index >= 0 && string.Equals(_snapshots[_index], snapshot, StringComparison.Ordinal))
        {
            return;
        }

        if (_index < _snapshots.Count - 1)
        {
            _snapshots.RemoveRange(_index + 1, _snapshots.Count - _index - 1);
        }

        _snapshots.Add(snapshot);

        if (_snapshots.Count > Limit)
        {
            _snapshots.RemoveAt(0);
        }

        _index = _snapshots.Count - 1;
    }

    /// <summary>Steps back.</summary>
    /// <returns>The snapshot to restore, or <c>null</c> when there is nothing to undo.</returns>
    public string? Undo() => CanUndo ? _snapshots[--_index] : null;

    /// <summary>Steps forward.</summary>
    /// <returns>The snapshot to restore, or <c>null</c> when there is nothing to redo.</returns>
    public string? Redo() => CanRedo ? _snapshots[++_index] : null;
}
