namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The aggregate a <c>PivotTable&lt;TItem&gt;</c> applies to a measure: sum, average, count, minimum
/// or maximum of the non-<c>null</c> values in a row/column bucket.
/// </summary>
public enum PivotAggregate
{
    /// <summary>The sum of the values; a bucket without values renders an empty cell.</summary>
    Sum,

    /// <summary>The arithmetic mean of the values; a bucket without values renders an empty cell.</summary>
    Average,

    /// <summary>The number of non-<c>null</c> values; an empty bucket renders <c>0</c>.</summary>
    Count,

    /// <summary>The smallest value; a bucket without values renders an empty cell.</summary>
    Min,

    /// <summary>The largest value; a bucket without values renders an empty cell.</summary>
    Max,
}

/// <summary>
/// The initial or interactive sort direction of a pivot field. <see cref="None"/> keeps the order in
/// which the keys first appear in <c>PivotTable&lt;TItem&gt;.Items</c>.
/// </summary>
public enum PivotSortDirection
{
    /// <summary>No sorting: keys keep the order in which they first appear in the items.</summary>
    None,

    /// <summary>Ascending by the group label (the culture-aware string order).</summary>
    Ascending,

    /// <summary>Descending by the group label.</summary>
    Descending,
}

/// <summary>
/// One grouping field of a <c>PivotTable&lt;TItem&gt;</c> — either a row field or a column field.
/// </summary>
/// <remarks>
/// The field reads a string key from every item; the pivot builds the nested header tree from the
/// distinct keys. <see cref="Label"/> optionally replaces the key in the rendered headers (a lookup
/// name for an id), while <see cref="Sort"/> sets the initial order of the field's groups.
/// </remarks>
/// <typeparam name="TItem">The row item type.</typeparam>
public sealed class PivotField<TItem>
{
    /// <summary>Stable field id, used by the sort state and rendered as <c>data-field</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Plain-text header of the field.</summary>
    public required string Header { get; init; }

    /// <summary>
    /// The grouping key of an item. <c>null</c> is a group of its own: it renders as
    /// <c>(blank)</c> and is kept separate from an empty string.
    /// </summary>
    public required Func<TItem, string?> Key { get; init; }

    /// <summary>
    /// Optional display label of a key (a country name instead of its code). When omitted the key
    /// itself is rendered.
    /// </summary>
    public Func<TItem, string?>? Label { get; init; }

    /// <summary>The initial sort of this field's groups; <see cref="PivotSortDirection.None"/> keeps the item order.</summary>
    public PivotSortDirection Sort { get; init; } = PivotSortDirection.None;
}

/// <summary>
/// One value measure of a <c>PivotTable&lt;TItem&gt;</c>: the number aggregated in every cell.
/// </summary>
/// <typeparam name="TItem">The row item type.</typeparam>
public sealed class PivotMeasure<TItem>
{
    /// <summary>Stable measure id, used as <c>data-measure</c> and by the value sort state.</summary>
    public required string Id { get; init; }

    /// <summary>Plain-text header of the measure.</summary>
    public required string Header { get; init; }

    /// <summary>The value of an item; <c>null</c> values are skipped by every aggregate.</summary>
    public required Func<TItem, decimal?> Value { get; init; }

    /// <summary>
    /// The aggregate of this measure. <c>null</c> (the default) falls back to
    /// <c>PivotTable&lt;TItem&gt;.Aggregate</c>, so one table-level aggregate covers the common case
    /// and a measure overrides it only when it has to.
    /// </summary>
    public PivotAggregate? Aggregate { get; init; }

    /// <summary>
    /// .NET number format (<c>N2</c>, <c>C0</c>, <c>P1</c>, …) applied with
    /// <see cref="ShadcnLocalizer.CurrentCulture"/>. The count aggregate defaults to <c>0</c>, every
    /// other aggregate to <c>0.##</c>.
    /// </summary>
    public string? Format { get; init; }

    /// <summary>
    /// A custom value formatter. When set it wins over <see cref="Format"/>; it receives the
    /// aggregated value (including counts) and returns the cell text.
    /// </summary>
    public Func<decimal, string>? Formatter { get; init; }
}

/// <summary>
/// The data a custom <c>PivotTable&lt;TItem&gt;.CellTemplate</c> receives. It carries both the
/// aggregated value and the items behind it, so a template can render a badge, a link or a
/// sparkline without recomputing the bucket.
/// </summary>
/// <typeparam name="TItem">The row item type.</typeparam>
public sealed class PivotCellContext<TItem>
{
    /// <summary>The items of the row group that also fall into the cell's column group.</summary>
    public required IReadOnlyList<TItem> Items { get; init; }

    /// <summary>The aggregated value; <c>null</c> when the bucket has no non-<c>null</c> values.</summary>
    public required decimal? Value { get; init; }

    /// <summary>The measure the cell aggregates.</summary>
    public required PivotMeasure<TItem> Measure { get; init; }

    /// <summary>The labels of the row group, outermost first.</summary>
    public required IReadOnlyList<string> RowPath { get; init; }

    /// <summary>The labels of the column group, outermost first; empty for a row total.</summary>
    public required IReadOnlyList<string> ColumnPath { get; init; }

    /// <summary>The row group depth; <c>0</c> is the outermost row field.</summary>
    public required int RowDepth { get; init; }

    /// <summary>Whether the cell is a row, column or grand total.</summary>
    public required bool IsTotal { get; init; }

    /// <summary>The text the default cell would render (the formatter, format or an em dash).</summary>
    public required string FormattedValue { get; init; }
}
