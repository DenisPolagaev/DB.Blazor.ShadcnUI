namespace DB.Blazor.ShadcnUI.Components;

/// <summary>How a <see cref="Kanban"/> lays its columns out.</summary>
public enum KanbanOrientation
{
    /// <summary>Columns side by side in a horizontally scrollable board (the default).</summary>
    Horizontal,

    /// <summary>Columns stacked vertically.</summary>
    Vertical,
}

/// <summary>Maps <see cref="KanbanOrientation"/> onto the <c>data-orientation</c> attribute.</summary>
public static class KanbanOrientationNames
{
    /// <summary><c>horizontal</c> or <c>vertical</c>.</summary>
    /// <param name="orientation">The orientation to encode.</param>
    public static string ToDataValue(this KanbanOrientation orientation) =>
        orientation == KanbanOrientation.Vertical ? "vertical" : "horizontal";
}

/// <summary>One column of a <see cref="Kanban"/> board.</summary>
public sealed record KanbanColumn
{
    /// <summary>A stable identifier, unique across the board and rendered as <c>data-column-id</c>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The column title shown in the header.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>The cards in display order.</summary>
    public IReadOnlyList<KanbanCard> Cards { get; init; } = [];

    /// <summary>An optional work-in-progress limit; the header shows it and marks an exceeded column.</summary>
    public int? WipLimit { get; init; }

    /// <summary>An optional CSS colour used as the column accent.</summary>
    public string? Accent { get; init; }
}

/// <summary>One card of a <see cref="Kanban"/> column.</summary>
public sealed class KanbanCard
{
    /// <summary>A stable identifier, unique across all columns and rendered as <c>data-card-id</c>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The card title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>An optional one-line description.</summary>
    public string? Description { get; init; }

    /// <summary>An optional assignee name or initials shown on the card.</summary>
    public string? Assignee { get; init; }

    /// <summary>Optional tags rendered as small chips.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>An optional due date shown on the card.</summary>
    public DateTimeOffset? Due { get; init; }

    /// <summary>Arbitrary host data carried through the template and the move event.</summary>
    public object? Data { get; init; }
}

/// <summary>Reported after a card is dropped (by pointer or keyboard) in a new position.</summary>
/// <param name="Card">The card that moved.</param>
/// <param name="CardId">Its identifier.</param>
/// <param name="FromColumnId">The column it left.</param>
/// <param name="FromIndex">The zero-based index it had in that column.</param>
/// <param name="ToColumnId">The column it landed in.</param>
/// <param name="ToIndex">The zero-based index it has in the destination column.</param>
public sealed record KanbanMove(
    KanbanCard Card,
    string CardId,
    string FromColumnId,
    int FromIndex,
    string ToColumnId,
    int ToIndex);
