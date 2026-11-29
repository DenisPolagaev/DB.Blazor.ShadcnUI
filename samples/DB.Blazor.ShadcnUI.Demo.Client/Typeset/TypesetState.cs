namespace DB.Blazor.ShadcnUI.Demo.Client.Typeset;

/// <summary>
/// The typeset designer state plus its undo/redo history. Every committed change is a snapshot;
/// undo/redo walk the snapshots and a new change after an undo drops the redo tail, exactly like
/// the upstream <c>use-history</c> hook.
/// </summary>
public sealed class TypesetState
{
    /// <summary>How many snapshots the history keeps (the oldest is dropped past this).</summary>
    public const int MaxEntries = 50;

    private readonly List<TypesetSearchParams> _entries;
    private int _index;

    /// <summary>Seeds the history with the URL state; that first snapshot has no undo.</summary>
    /// <param name="initial">The state parsed from the current URL.</param>
    public TypesetState(TypesetSearchParams? initial = null)
    {
        _entries = [initial ?? TypesetSearchParams.Default];
        _index = 0;
    }

    /// <summary>The current state.</summary>
    public TypesetSearchParams Current => _entries[_index];

    /// <summary>True while an older snapshot exists.</summary>
    public bool CanUndo => _index > 0;

    /// <summary>True while a newer snapshot exists.</summary>
    public bool CanRedo => _index < _entries.Count - 1;

    /// <summary>Number of snapshots in the history, capped at <see cref="MaxEntries"/>.</summary>
    public int Count => _entries.Count;

    /// <summary>Records a new state; a value equal to the current one is not recorded.</summary>
    /// <param name="next">The next state.</param>
    /// <returns>True when the state changed.</returns>
    public bool Commit(TypesetSearchParams next)
    {
        if (next == Current)
        {
            return false;
        }

        if (_index < _entries.Count - 1)
        {
            _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        }

        _entries.Add(next);
        if (_entries.Count > MaxEntries)
        {
            _entries.RemoveAt(0);
        }

        _index = _entries.Count - 1;
        return true;
    }

    /// <summary>Steps back one snapshot.</summary>
    /// <returns>True when the state changed.</returns>
    public bool Undo()
    {
        if (!CanUndo)
        {
            return false;
        }

        _index--;
        return true;
    }

    /// <summary>Steps forward one snapshot.</summary>
    /// <returns>True when the state changed.</returns>
    public bool Redo()
    {
        if (!CanRedo)
        {
            return false;
        }

        _index++;
        return true;
    }

    /// <summary>Clears every param back to its default (the upstream <c>reset</c>).</summary>
    /// <returns>True when the state changed.</returns>
    public bool Reset() => Commit(TypesetSearchParams.Default);

    /// <summary>Flips the preview theme.</summary>
    /// <returns>True when the state changed.</returns>
    public bool ToggleDark() => Commit(Current with { Dark = !Current.Dark });

    /// <summary>
    /// Randomizes the type design (fonts, size, measure, rhythm) and keeps the fixture, matching
    /// the upstream shuffle. The body font never picks a mono face.
    /// </summary>
    /// <param name="random">The random source; tests pass a seeded one.</param>
    /// <returns>True when the state changed.</returns>
    public bool Shuffle(Random? random = null)
    {
        var source = random ?? Random.Shared;
        var bodyFonts = TypesetSearchParams.Fonts
            .Where(font => font.Type != "mono")
            .Select(font => font.Name)
            .ToArray();
        var monoFonts = TypesetSearchParams.Fonts
            .Where(font => font.Type == "mono")
            .Select(font => font.Name)
            .ToArray();

        var next = Current with
        {
            Body = Pick(bodyFonts, source),
            Heading = Pick([TypesetSearchParams.Inherit, .. bodyFonts], source),
            Mono = Pick(monoFonts, source),
            Scale = Pick(TypesetSearchParams.Sizes.Select(option => option.Value).ToArray(), source),
            Measure = Pick(TypesetSearchParams.Measures.Select(option => option.Value).ToArray(), source),
            Leading = Pick(TypesetSearchParams.Leadings.Select(option => option.Value).ToArray(), source),
            Flow = Pick(TypesetSearchParams.Flows.Select(option => option.Value).ToArray(), source),
        };

        return Commit(next);
    }

    private static string Pick(IReadOnlyList<string> values, Random random) =>
        values[random.Next(values.Count)];
}
