namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The request a server-backed <c>DataTable&lt;TItem&gt;</c> raises through
/// <c>DataTable.LoadData</c>: the page window plus the current sorting and filtering state.
/// </summary>
/// <remarks>
/// <para>
/// The shape mirrors Radzen's <c>LoadDataArgs</c>: <see cref="Skip"/> and <see cref="Top"/> describe
/// the page, <see cref="Sorts"/> and <see cref="Filters"/> describe the state, and
/// <see cref="TotalCount"/> is the place a handler reports the number of matching rows so the
/// footer can render "Page N of M".
/// </para>
/// <para>
/// A handler may either assign <see cref="TotalCount"/> on the request or set the table's
/// <c>TotalCount</c> parameter; the request value is read as soon as the handler returns and the
/// parameter wins on the next render.
/// </para>
/// </remarks>
public sealed class DataTableLoadDataArgs
{
    /// <summary>Rows to skip, computed as <c>(page - 1) * Top</c>. Never negative.</summary>
    public int Skip { get; init; }

    /// <summary>Rows to take; the table's current page size. Never less than one.</summary>
    public int Top { get; init; }

    /// <summary>
    /// The active sort descriptors, primary key first. A descriptor's
    /// <see cref="DataTableSortDescriptor.ColumnId"/> matches <c>DataTableColumn&lt;TItem&gt;.Id</c>.
    /// </summary>
    public IReadOnlyList<DataTableSortDescriptor> Sorts { get; init; } = Array.Empty<DataTableSortDescriptor>();

    /// <summary>
    /// The active column filters. Text filters carry one value, faceted filters carry every selected
    /// facet value. Empty text filters are omitted.
    /// </summary>
    public IReadOnlyList<DataTableColumnFilter> Filters { get; init; } = Array.Empty<DataTableColumnFilter>();

    /// <summary>The global filter text, or <c>null</c> when the toolbar input is empty.</summary>
    public string? GlobalFilter { get; init; }

    /// <summary>
    /// The total number of rows matching <see cref="GlobalFilter"/>/<see cref="Filters"/>. A handler
    /// may set this property before returning; the table uses it to derive the page count until the
    /// <c>TotalCount</c> parameter supplies a newer value.
    /// </summary>
    public int? TotalCount { get; set; }
}
