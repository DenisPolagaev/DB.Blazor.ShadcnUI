using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The sort state of a <c>DataTable&lt;TItem&gt;</c> column — the C# stand-in for one entry of
/// TanStack Table's <c>SortingState</c>. Only one column is sorted at a time.
/// </summary>
public enum DataTableSortDirection
{
    /// <summary>No sorting; rows keep the order of <c>DataTable&lt;TItem&gt;.Items</c>.</summary>
    None,

    /// <summary>Ascending (the first click on a sortable header).</summary>
    Ascending,

    /// <summary>Descending (the second click on a sortable header).</summary>
    Descending,
}

/// <summary>
/// One column definition of a <c>DataTable&lt;TItem&gt;</c>.
/// </summary>
/// <remarks>
/// TanStack Table v9 splits a column into an <c>accessor</c>/<c>display</c> helper plus callbacks.
/// The port keeps that shape but makes every accessor an explicit delegate instead of a string
/// path, so there is no reflection and generic columns stay typed:
/// <code>
/// new DataTableColumn&lt;Payment&gt;
/// {
///     Id = "email",
///     Header = "Email",
///     Cell = payment =&gt; @&lt;span class="lowercase"&gt;@payment.Email&lt;/span&gt;,
///     SortKey = payment =&gt; payment.Email,
///     SearchText = payment =&gt; payment.Email,
/// }
/// </code>
/// </remarks>
public sealed class DataTableColumn<TItem>
{
    /// <summary>
    /// Stable column id (TanStack's <c>id</c>). It keys the header/row cells, the column-visibility
    /// items and the sort state, so it must be unique. Also used as the visibility dropdown label,
    /// like upstream, where the item text is <c>column.id</c>.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>Plain-text header (<c>header: "Email"</c>). Also feeds the sort button's aria-label.</summary>
    public required string Header { get; init; }

    /// <summary>Optional custom header content; replaces <see cref="Header"/> inside the header cell.</summary>
    public RenderFragment? HeaderTemplate { get; init; }

    /// <summary>Cell renderer (<c>cell: ({ row }) =&gt; …</c>) — receives the row item.</summary>
    public RenderFragment<TItem>? Cell { get; init; }

    /// <summary>
    /// Sort accessor (<c>accessorFn</c>). <c>null</c> makes the column non-sortable even when
    /// <see cref="Sortable"/> is true.
    /// </summary>
    public Func<TItem, IComparable?>? SortKey { get; init; }

    /// <summary>
    /// Global-filter accessor: the text the toolbar input matches. <c>null</c> excludes the column
    /// from the filter entirely (the port never parses rendered HTML to guess the text).
    /// </summary>
    public Func<TItem, string?>? SearchText { get; init; }

    /// <summary>Whether the header renders the sort control. Defaults to <c>true</c>.</summary>
    public bool Sortable { get; init; } = true;

    /// <summary>Whether the "View" dropdown offers the column. Defaults to <c>true</c>.</summary>
    public bool Hideable { get; init; } = true;

    /// <summary>Initial visibility. Defaults to <c>true</c>.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Extra classes for every body cell of this column.</summary>
    public string? Class { get; init; }

    /// <summary>Extra classes for this column's header cell.</summary>
    public string? HeaderClass { get; init; }
}
