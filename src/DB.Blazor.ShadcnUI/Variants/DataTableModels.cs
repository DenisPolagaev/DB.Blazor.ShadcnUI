using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The sort state of a <c>DataTable&lt;TItem&gt;</c> column — the C# stand-in for
/// TanStack Table's <c>SortingState</c> entry. <see cref="None"/> clears the descriptor, so the
/// ascending/descending/none cycle matches a header click.
/// </summary>
public enum DataTableSortDirection
{
    /// <summary>No sorting; rows keep the order of <c>DataTable&lt;TItem&gt;.Items</c>.</summary>
    None,

    /// <summary>Ascending (the Asc item of the column header menu).</summary>
    Ascending,

    /// <summary>Descending (the Desc item of the column header menu).</summary>
    Descending,
}

/// <summary>
/// One entry of the table's sorting state (<c>{ id, desc }</c> in TanStack). The table keeps the
/// descriptors in click order: the first is the primary key, later ones break its ties.
/// </summary>
/// <param name="ColumnId">The id of the sorted <see cref="DataTableColumn{TItem}"/>.</param>
/// <param name="Direction">Ascending or descending; <see cref="DataTableSortDirection.None"/> is never reported.</param>
public sealed record DataTableSortDescriptor(string ColumnId, DataTableSortDirection Direction)
{
    /// <summary>
    /// Optional consumer-defined key for translating this descriptor against a store whose sort
    /// vocabulary differs from <see cref="ColumnId"/>. The table leaves it <c>null</c>;
    /// <see cref="DataTableQuery"/> sorts by the column's <see cref="DataTableColumn{TItem}.SortExpression"/>
    /// and does not read this property.
    /// </summary>
    public string? SortKey { get; init; }
}

/// <summary>
/// The comparison a column filter applies to a value — the C# stand-in for Radzen's
/// <c>FilterOperator</c>. Text operators are case-insensitive, matching the table's global filter.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Equals"/>, <see cref="NotEquals"/>, <see cref="Contains"/>, <see cref="NotContains"/>,
/// <see cref="StartsWith"/> and <see cref="EndsWith"/> compare text. <see cref="In"/> and
/// <see cref="NotIn"/> compare the value to every entry of
/// <see cref="DataTableColumnFilter.Values"/>. <see cref="IsNull"/> and <see cref="IsNotNull"/>
/// ignore the value. The comparison operators accept numeric, date, GUID and enum terms; the term is
/// parsed into the column's sort expression type, so <c>GreaterThan</c> on a numeric column compares
/// numbers, not text.
/// </para>
/// <para>
/// <see cref="DataTableQuery"/> keeps every operator EF-translatable: it builds
/// <c>LOWER(...) LIKE ...</c>/comparison expression trees instead of compiling a delegate.
/// </para>
/// </remarks>
public enum DataTableFilterOperator
{
    /// <summary>The value equals the term (case-insensitive for text).</summary>
    Equals,

    /// <summary>The value differs from the term; <c>null</c> values also match.</summary>
    NotEquals,

    /// <summary>The value contains the term (case-insensitive).</summary>
    Contains,

    /// <summary>The value does not contain the term; <c>null</c> values also match.</summary>
    NotContains,

    /// <summary>The value starts with the term (case-insensitive).</summary>
    StartsWith,

    /// <summary>The value ends with the term (case-insensitive).</summary>
    EndsWith,

    /// <summary>The value equals one of <see cref="DataTableColumnFilter.Values"/>.</summary>
    In,

    /// <summary>The value equals none of <see cref="DataTableColumnFilter.Values"/>; <c>null</c> also matches.</summary>
    NotIn,

    /// <summary>The value is <c>null</c>.</summary>
    IsNull,

    /// <summary>The value is not <c>null</c>.</summary>
    IsNotNull,

    /// <summary>The value is greater than the term.</summary>
    GreaterThan,

    /// <summary>The value is greater than or equal to the term.</summary>
    GreaterThanOrEquals,

    /// <summary>The value is less than the term.</summary>
    LessThan,

    /// <summary>The value is less than or equal to the term.</summary>
    LessThanOrEquals,
}

/// <summary>
/// How the two filter conditions of an advanced column filter combine.
/// </summary>
public enum DataTableFilterLogicalOperator
{
    /// <summary>Both conditions must match (<c>AND</c>).</summary>
    And,

    /// <summary>At least one condition must match (<c>OR</c>).</summary>
    Or,
}

/// <summary>
/// How a <c>DataTable&lt;TItem&gt;</c> renders its column filters: the compact text/faceted controls
/// or one popover per column with an operator and two conditions.
/// </summary>
public enum DataTableFilterMode
{
    /// <summary>Text inputs and faceted multi-selects (<see cref="DataTableColumnFilterKind"/>).</summary>
    Simple,

    /// <summary>One popover per filterable column with an operator, a value and a second condition.</summary>
    Advanced,
}

/// <summary>
/// One condition of an advanced column filter: a column, an operator and its term.
/// </summary>
/// <remarks>
/// An advanced filter is a <see cref="DataTableFilterGroup"/>; this record is one leaf of it. A
/// condition without a value is ignored unless its operator is
/// <see cref="DataTableFilterOperator.IsNull"/> or <see cref="DataTableFilterOperator.IsNotNull"/>.
/// </remarks>
public sealed record DataTableFilterCondition
{
    /// <summary>Creates an empty condition; the object initializer sets the operator and term.</summary>
    public DataTableFilterCondition()
    {
    }

    /// <summary>Creates a condition with a single term.</summary>
    /// <param name="columnId">The filtered column id; <c>null</c> means the group's column.</param>
    /// <param name="op">The comparison.</param>
    /// <param name="value">The term; ignored by the null checks and by <c>In</c>/<c>NotIn</c>.</param>
    public DataTableFilterCondition(string? columnId, DataTableFilterOperator op, string? value = null)
    {
        ColumnId = columnId;
        Operator = op;
        Value = value;
    }

    /// <summary>
    /// The id of the filtered column. <c>null</c> means "the column that owns the group".
    /// </summary>
    public string? ColumnId { get; init; }

    /// <summary>
    /// The comparison. <c>null</c> uses the column default: <see cref="DataTableFilterOperator.Contains"/>
    /// for a text filter and <see cref="DataTableFilterOperator.In"/> for a faceted filter.
    /// </summary>
    public DataTableFilterOperator? Operator { get; init; }

    /// <summary>The term for a single-value operator; ignored by <see cref="DataTableFilterOperator.IsNull"/>,
    /// <see cref="DataTableFilterOperator.IsNotNull"/>, <see cref="DataTableFilterOperator.In"/> and
    /// <see cref="DataTableFilterOperator.NotIn"/>.</summary>
    public string? Value { get; init; }

    /// <summary>The terms of an <see cref="DataTableFilterOperator.In"/>/<see cref="DataTableFilterOperator.NotIn"/>
    /// condition.</summary>
    public IReadOnlyList<string>? Values { get; init; }

    /// <summary>Whether the condition filters anything: it has a value or it tests for null.</summary>
    public bool IsActive =>
        Operator is DataTableFilterOperator.IsNull or DataTableFilterOperator.IsNotNull ||
        !string.IsNullOrEmpty(Value) ||
        Values is { Count: > 0 };
}

/// <summary>
/// An advanced filter group: the conditions of one column plus the operator that joins them — the
/// C# equivalent of a Radzen advanced filter row.
/// </summary>
public sealed record DataTableFilterGroup
{
    /// <summary>The column the conditions belong to; a condition may override it.</summary>
    public string? ColumnId { get; init; }

    /// <summary>The conditions, evaluated left to right with <see cref="Operator"/>.</summary>
    public IReadOnlyList<DataTableFilterCondition> Conditions { get; init; } =
        Array.Empty<DataTableFilterCondition>();

    /// <summary>How the conditions combine.</summary>
    public DataTableFilterLogicalOperator Operator { get; init; } = DataTableFilterLogicalOperator.And;
}

/// <summary>
/// One option of a lookup-filter list (Radzen's <c>FilterLookupData</c>). A column that declares
/// <see cref="DataTableColumn{TItem}.FilterLookup"/> renders a select instead of a free-text term,
/// which is what an enum or foreign-key column needs.
/// </summary>
public sealed record DataTableFilterLookupData
{
    /// <summary>Creates an empty option; the object initializer sets the value and label.</summary>
    public DataTableFilterLookupData()
    {
    }

    /// <summary>Creates an option.</summary>
    /// <param name="value">The value the filter compares against.</param>
    /// <param name="label">The visible label; falls back to <paramref name="value"/>.</param>
    [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
    public DataTableFilterLookupData(string value, string? label = null)
    {
        Value = value;
        Label = label;
    }

    /// <summary>The value the filter compares against.</summary>
    public required string Value { get; init; }

    /// <summary>The visible label; falls back to <see cref="Value"/>.</summary>
    public string? Label { get; init; }

    /// <summary>The label rendered in the select.</summary>
    public string DisplayLabel => Label ?? Value;
}

/// <summary>
/// One entry of the table's column-filter state (<c>ColumnFiltersState</c> in TanStack):
/// <c>{ id, value }</c>. Text filters carry the typed term as the only value; faceted filters carry
/// every selected facet value.
/// </summary>
/// <param name="ColumnId">The id of the filtered <see cref="DataTableColumn{TItem}"/>.</param>
/// <param name="Values">The filter value(s); an empty list means the column has no filter.</param>
/// <remarks>
/// The two-argument constructor is the simple filter the toolbar has always produced. A filter may
/// additionally set <see cref="Operator"/> to change the comparison, and <see cref="Conditions"/> to
/// describe an advanced group. When <see cref="Conditions"/> is empty the table uses
/// <see cref="Operator"/> (or the column default) over <see cref="Values"/>.
/// </remarks>
public sealed record DataTableColumnFilter(string ColumnId, IReadOnlyList<string> Values)
{
    /// <summary>
    /// The comparison applied to <see cref="Values"/>. <c>null</c> uses the default:
    /// <see cref="DataTableFilterOperator.Contains"/> for a text filter and
    /// <see cref="DataTableFilterOperator.In"/> for a faceted filter.
    /// </summary>
    public DataTableFilterOperator? Operator { get; init; }

    /// <summary>
    /// The two conditions of an advanced filter. Empty for a simple filter. When set, the conditions
    /// (not <see cref="Values"/>) drive the filtering.
    /// </summary>
    public IReadOnlyList<DataTableFilterCondition> Conditions { get; init; } =
        Array.Empty<DataTableFilterCondition>();

    /// <summary>How <see cref="Conditions"/> combine; ignored by a simple filter.</summary>
    public DataTableFilterLogicalOperator LogicalOperator { get; init; } = DataTableFilterLogicalOperator.And;

    /// <summary>The conditions as a group, or <c>null</c> when this is a simple filter.</summary>
    public DataTableFilterGroup? Group => Conditions.Count == 0
        ? null
        : new DataTableFilterGroup
        {
            ColumnId = ColumnId,
            Conditions = Conditions,
            Operator = LogicalOperator,
        };
}

/// <summary>
/// The pagination state a <c>DataTable&lt;TItem&gt;</c> reports through
/// <c>PaginationChanged</c> — TanStack's <c>PaginationState</c> with its zero-based page index.
/// </summary>
/// <param name="PageIndex">Zero-based page index.</param>
/// <param name="PageSize">Rows (or group roots) per page.</param>
public sealed record DataTablePaginationState(int PageIndex, int PageSize);

/// <summary>
/// A faceted-filter option (<c>options</c> in the tasks example's <c>DataTableFacetedFilter</c>).
/// When <see cref="DataTableColumn{TItem}.Facets"/> is omitted the table derives the options from
/// the data, using the facet value as the label.
/// </summary>
public sealed record DataTableFacetOption
{
    /// <summary>The underlying facet value (<c>option.value</c>).</summary>
    public required string Value { get; init; }

    /// <summary>The visible label (<c>option.label</c>); falls back to <see cref="Value"/>.</summary>
    public string? Label { get; init; }

    /// <summary>Optional leading icon (<c>option.icon</c>).</summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>The label rendered in the filter and its badges.</summary>
    public string DisplayLabel => Label ?? Value;
}

/// <summary>
/// How a <c>DataTable&lt;TItem&gt;</c> column takes part in column filtering: no control, a text
/// input (<c>filterFn_includesString</c>) or a multi-select faceted filter.
/// </summary>
public enum DataTableColumnFilterKind
{
    /// <summary>The column has no column-filter control.</summary>
    None,

    /// <summary>A text input that keeps rows whose filter text contains the term.</summary>
    Text,

    /// <summary>A multi-select filter over the column's distinct facet values.</summary>
    Faceted,

    /// <summary>
    /// A compact minimum/maximum filter. The toolbar renders a range control (a two-thumb
    /// <see cref="Slider"/> when <see cref="DataTableColumn{TItem}.Min"/> and
    /// <see cref="DataTableColumn{TItem}.Max"/> are set, plus numeric inputs) and reports the
    /// bounds as the existing advanced conditions <c>&gt;=</c> and <c>&lt;=</c>.
    /// </summary>
    NumberRange,

    /// <summary>
    /// A compact start/end date filter built on <see cref="DateRangePicker"/>; the bounds are
    /// reported as the existing advanced conditions <c>&gt;=</c> and <c>&lt;=</c>.
    /// </summary>
    DateRange,
}

/// <summary>
/// Optional metadata about the kind of value a <c>DataTableColumn&lt;TItem&gt;</c> holds. When set
/// (and no explicit <c>Cell</c> or <c>CellEditor</c> is supplied) it selects a default cell
/// format, a default row-edit editor and a default column-filter control.
/// </summary>
/// <remarks>
/// The value is opt-in: a column with <c>Type</c> unset renders exactly as before. The default
/// formatting uses the column's <c>Format</c> with
/// <see cref="ShadcnLocalizer.CurrentCulture"/> when it is supplied.
/// </remarks>
public enum DataTableColumnType
{
    /// <summary>Plain text; the value is rendered with <c>ToString()</c>.</summary>
    Text,

    /// <summary>A number; a supplied <c>Format</c> is applied.</summary>
    Number,

    /// <summary>A date/time; a supplied <c>Format</c> is applied.</summary>
    Date,

    /// <summary>A boolean; rendered as <c>true</c>/<c>false</c> and edited with a checkbox.</summary>
    Boolean,

    /// <summary>
    /// A lookup value; the display label comes from the column's <c>FilterLookup</c> and the editor
    /// is a select.
    /// </summary>
    Select,

    /// <summary>Renders the value in a compact secondary badge.</summary>
    Badge,

    /// <summary>Renders the value as inline code (monospace, muted background).</summary>
    Code,

    /// <summary>Renders a 0–<see cref="DataTableColumn{TItem}.Max"/> numeric value as a horizontal bar.</summary>
    Bar,

    /// <summary>Renders a numeric value as a heatmap cell tinted by its value within Min–Max.</summary>
    Heatmap,

    /// <summary>Renders a numeric value as a compact bar plus its formatted value.</summary>
    Gauge,

    /// <summary>Renders a 0–5 numeric value as filled/empty stars.</summary>
    Star,

    /// <summary>Renders a date/time as a semantic <c>time</c> element with an ISO <c>datetime</c> and formatted text.</summary>
    Timestamp,
}

/// <summary>
/// How tightly a <c>DataTable&lt;TItem&gt;</c> packs its rows — Radzen's <c>Density</c>.
/// </summary>
public enum DataTableDensity
{
    /// <summary>The regular shadcn table spacing (the previous behaviour).</summary>
    Default,

    /// <summary>Reduced cell padding and header height for dashboard-style tables.</summary>
    Compact,
}

/// <summary>
/// How a <c>DataTable&lt;TItem&gt;</c> edits its rows.
/// </summary>
public enum DataTableEditMode
{
    /// <summary>No editing: neither the inline cell editor nor the row form appears.</summary>
    None,

    /// <summary>
    /// Inline cell editing through <see cref="DataTableColumn{TItem}.CellEditor"/> only (the
    /// previous behaviour and the default).
    /// </summary>
    Cell,

    /// <summary>
    /// Row editing: every row gets an edit control that opens the row form, and the toolbar offers
    /// "Add row" unless <c>AllowRowEdit</c> is the only switch that is on.
    /// </summary>
    Row,
}

/// <summary>
/// Where a <c>DataTable&lt;TItem&gt;</c> column is pinned (TanStack's <c>columnPinning</c>).
/// Start-pinned columns render first, end-pinned columns last, no matter the column order.
/// </summary>
public enum DataTableColumnPinning
{
    /// <summary>The column scrolls with the rest of the table.</summary>
    None,

    /// <summary>The column is pinned to the inline start of the table.</summary>
    Start,

    /// <summary>The column is pinned to the inline end of the table.</summary>
    End,
}

/// <summary>
/// The controlled column-pinning state (TanStack's <c>columnPinning</c>): the column ids pinned to
/// the inline start and to the inline end. Unknown ids are ignored when applied.
/// </summary>
public sealed record DataTableColumnPinningState
{
    /// <summary>Column ids pinned to the inline start, in their desired order.</summary>
    public IReadOnlyList<string> Start { get; init; } = Array.Empty<string>();

    /// <summary>Column ids pinned to the inline end, in their desired order.</summary>
    public IReadOnlyList<string> End { get; init; } = Array.Empty<string>();
}

/// <summary>How a <c>DataTable&lt;TItem&gt;</c> presents <see cref="DataTable{TItem}.RowDetail"/>.</summary>
public enum DataTableRowDetailMode
{
    /// <summary>The detail row expands inline below the row (the default).</summary>
    Inline,

    /// <summary>The detail opens in a <see cref="Sheet"/> side panel; the inline detail row is not rendered.</summary>
    Sheet,

    /// <summary>
    /// The detail opens in a side panel next to the master table (master-detail split view) with a
    /// draggable divider. Only one row's detail is shown at a time; clicking a row switches it.
    /// </summary>
    Split,
}

/// <summary>Where a pinned (frozen) DataTable row is rendered.</summary>
public enum DataTableRowPosition
{
    /// <summary>The row is not pinned.</summary>
    None,

    /// <summary>The row is pinned to the top of the table.</summary>
    Top,

    /// <summary>The row is pinned to the bottom of the table.</summary>
    Bottom,
}

/// <summary>One cell update reported by a DataTable paste or fill gesture.</summary>
/// <param name="RowKey">The row key (<c>RowId</c> when set, otherwise the row's generated key).</param>
/// <param name="ColumnId">The target column id.</param>
/// <param name="Value">The cell value as plain text.</param>
public sealed record DataTableCellValue(string RowKey, string ColumnId, string Value);

/// <summary>The payload of <c>DataTable.CellsPasted</c>: the anchor cell plus the pasted cells.</summary>
/// <param name="StartRowKey">The row key of the cell where the paste started.</param>
/// <param name="StartColumnId">The column id of the cell where the paste started.</param>
/// <param name="Cells">The cell updates resolved against the rendered rows/columns.</param>
public sealed record DataTableCellsPasteEventArgs(
    string StartRowKey,
    string StartColumnId,
    IReadOnlyList<DataTableCellValue> Cells);

/// <summary>The payload of <c>DataTable.CellsFilled</c>: the fill handle gesture resolved to cell updates.</summary>
/// <param name="StartRowKey">The row key of the selection's anchor cell.</param>
/// <param name="StartColumnId">The column id of the selection's anchor cell.</param>
/// <param name="Cells">The cell updates the fill target produced.</param>
public sealed record DataTableCellsFillEventArgs(
    string StartRowKey,
    string StartColumnId,
    IReadOnlyList<DataTableCellValue> Cells);

/// <summary>One entry of the DataTable undo/redo history.</summary>
/// <param name="Item">The row item the edit applied to.</param>
/// <param name="ColumnId">The edited column id.</param>
/// <param name="OldValue">The previous value as text.</param>
/// <param name="NewValue">The value the edit wrote.</param>
public sealed record DataTableHistoryEntry<TItem>(TItem Item, string ColumnId, string OldValue, string NewValue);

/// <summary>
/// The aggregate a <c>DataTable&lt;TItem&gt;</c> footer cell shows for a column. The value is
/// computed over the rows currently in scope: every filtered row for the table footer, or the
/// rows of one group for a group footer.
/// </summary>
public enum DataTableAggregate
{
    /// <summary>The column has no footer aggregate.</summary>
    None,

    /// <summary>The sum of the numeric values; non-numeric and <c>null</c> values are skipped.</summary>
    Sum,

    /// <summary>The average of the numeric values; non-numeric and <c>null</c> values are skipped.</summary>
    Average,

    /// <summary>The number of non-<c>null</c> values.</summary>
    Count,

    /// <summary>The smallest value, compared with the table's value comparer.</summary>
    Min,

    /// <summary>The largest value, compared with the table's value comparer.</summary>
    Max,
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
///     FilterKind = DataTableColumnFilterKind.Text,
///     FilterText = payment =&gt; payment.Email,
/// }
/// </code>
/// </remarks>
public sealed class DataTableColumn<TItem>
{
    /// <summary>
    /// Stable column id (TanStack's <c>id</c>). It keys the header/row cells, the column-visibility
    /// items, the filter state and the sort state, so it must be unique. The visibility dropdown
    /// labels the column with <see cref="Header"/>, not this id.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Plain-text header (<c>header: "Email"</c>). Also labels the column in the visibility dropdown
    /// and feeds the sort button's <c>aria-label</c>.
    /// </summary>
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
    /// Optional comparer for this column's <see cref="SortKey"/> values; <c>null</c> uses the
    /// table's default <see cref="DataTableValueComparer"/> (case-insensitive text, numeric across
    /// numeric types, nulls first ascending).
    /// </summary>
    public IComparer<IComparable?>? SortComparer { get; init; }

    /// <summary>
    /// Optional expression-tree sort accessor used by <see cref="DataTableQuery"/>. Unlike
    /// <see cref="SortKey"/> it is translatable by EF Core; the query builder strips the boxing
    /// <c>Expression.Convert(value, object)</c> and orders by the underlying value type. Ignored by the
    /// in-memory table.
    /// </summary>
    public Expression<Func<TItem, object?>>? SortExpression { get; init; }

    /// <summary>
    /// Global-filter accessor: the text the toolbar input matches. <c>null</c> excludes the column
    /// from the filter entirely (the port never parses rendered HTML to guess the text).
    /// </summary>
    public Func<TItem, string?>? SearchText { get; init; }

    /// <summary>
    /// Optional expression-tree global-filter accessor used by <see cref="DataTableQuery"/>, so a
    /// server query can filter without compiling a delegate. The query builder falls back to
    /// <see cref="FilterExpression"/> when this is omitted.
    /// </summary>
    public Expression<Func<TItem, string?>>? SearchExpression { get; init; }

    /// <summary>
    /// Column-filter accessor. Text filters default to a case-insensitive substring match
    /// (<c>filterFn_includesString</c>) and an advanced filter applies its
    /// <see cref="DataTableFilterOperator"/> to this value; when omitted the column falls back to
    /// <see cref="SearchText"/>. <c>null</c> on both disables the text filter.
    /// </summary>
    public Func<TItem, string?>? FilterText { get; init; }

    /// <summary>
    /// Optional expression-tree column-filter accessor used by <see cref="DataTableQuery"/>. A text
    /// filter matches it with a case-insensitive substring; a faceted filter compares it to each
    /// selected value. The query builder falls back to <see cref="SearchExpression"/> when this is
    /// omitted.
    /// </summary>
    public Expression<Func<TItem, string?>>? FilterExpression { get; init; }

    /// <summary>
    /// The value a faceted filter groups and matches (<c>getFacetedUniqueValues</c>). Required for
    /// <see cref="DataTableColumnFilterKind.Faceted"/>; without it the column renders no facet.
    /// </summary>
    public Func<TItem, string?>? FacetKey { get; init; }

    /// <summary>
    /// Optional explicit facet options, in display order, like the tasks example's
    /// <c>statuses</c>/<c>priorities</c> arrays. When omitted the options are the distinct
    /// <see cref="FacetKey"/> values, labelled with the value itself.
    /// </summary>
    public IReadOnlyList<DataTableFacetOption>? Facets { get; init; }

    /// <summary>
    /// Optional value metadata. When set it supplies a default cell format, row-edit editor and
    /// column filter wherever the column does not specify its own
    /// <see cref="Cell"/>, <see cref="CellEditor"/> or <see cref="FilterKind"/>. The default filter
    /// is a text filter unless <see cref="FacetKey"/> is set on a
    /// <see cref="DataTableColumnType.Boolean"/> or <see cref="DataTableColumnType.Select"/> column,
    /// in which case it is a faceted filter. Left <c>null</c> the column behaves exactly as before.
    /// </summary>
    public DataTableColumnType? Type { get; init; }

    /// <summary>
    /// Optional CLR property name used by the typed <c>UseEditForm</c> row editor to read/write the
    /// model member; defaults to <see cref="Id"/> (matched case-insensitively).
    /// </summary>
    public string? PropertyName { get; init; }

    /// <summary>
    /// Optional number of columns the body cell spans (<c>colspan</c>). Values are clamped to the
    /// remaining rendered columns; cells covered by a span are omitted from the row. Ignored by
    /// <c>RowRender</c> and virtualized columns when the span crosses the window.
    /// </summary>
    public Func<TItem, int>? ColSpan { get; init; }

    /// <summary>
    /// Optional number of item rows the body cell spans (<c>rowspan</c>). Values are clamped to the
    /// remaining rows on the page; spans stop at group/detail rows. Cells covered by a previous
    /// row's span are omitted and their <see cref="Cell"/> is not rendered.
    /// </summary>
    public Func<TItem, int>? RowSpan { get; init; }

    /// <summary>What kind of column filter the toolbar renders for this column.</summary>
    public DataTableColumnFilterKind FilterKind { get; init; } = DataTableColumnFilterKind.None;

    /// <summary>
    /// The filter kind the toolbar and the table actually use: the explicit
    /// <see cref="FilterKind"/> when it is not <see cref="DataTableColumnFilterKind.None"/>,
    /// otherwise the default implied by <see cref="Type"/>.
    /// </summary>
    internal DataTableColumnFilterKind EffectiveFilterKind =>
        FilterKind != DataTableColumnFilterKind.None
            ? FilterKind
            : Type switch
            {
                null => DataTableColumnFilterKind.None,
                DataTableColumnType.Boolean or DataTableColumnType.Select when FacetKey is not null =>
                    DataTableColumnFilterKind.Faceted,
                DataTableColumnType.Number or DataTableColumnType.Bar or DataTableColumnType.Heatmap
                    or DataTableColumnType.Gauge or DataTableColumnType.Star when Min is not null && Max is not null =>
                    DataTableColumnFilterKind.NumberRange,
                DataTableColumnType.Date or DataTableColumnType.Timestamp when MinDate is not null || MaxDate is not null =>
                    DataTableColumnFilterKind.DateRange,
                _ => DataTableColumnFilterKind.Text,
            };

    /// <summary>
    /// The operators the advanced filter popover offers for this column. When omitted the column
    /// gets the operators its <see cref="FilterKind"/> supports: the text operators for
    /// <see cref="DataTableColumnFilterKind.Text"/>, <see cref="DataTableFilterOperator.In"/>/
    /// <see cref="DataTableFilterOperator.NotIn"/> and the null checks for
    /// <see cref="DataTableColumnFilterKind.Faceted"/>, plus the comparison operators when
    /// <see cref="SortExpression"/> can supply a typed value.
    /// </summary>
    public IReadOnlyList<DataTableFilterOperator>? FilterOperators { get; init; }

    /// <summary>
    /// The values an advanced filter offers instead of a free-text term (an enum or lookup column).
    /// When set, the condition value editor is a select; when omitted it is a text input.
    /// </summary>
    public IReadOnlyList<DataTableFilterLookupData>? FilterLookup { get; init; }

    /// <summary>Placeholder of this column's text filter input ("Filter emails...").</summary>
    public string? FilterPlaceholder { get; init; }

    /// <summary>Lower bound of a <see cref="DataTableColumnFilterKind.NumberRange"/> filter/renderer.</summary>
    public double? Min { get; init; }

    /// <summary>Upper bound of a <see cref="DataTableColumnFilterKind.NumberRange"/> filter/renderer.</summary>
    public double? Max { get; init; }

    /// <summary>Step of a numeric range <see cref="Slider"/>; <c>null</c> uses the slider's default.</summary>
    public double? Step { get; init; }

    /// <summary>Optional unit suffix shown by a numeric range filter (for example <c>hr</c> or <c>$</c>).</summary>
    public string? Unit { get; init; }

    /// <summary>Earliest date of a <see cref="DataTableColumnFilterKind.DateRange"/> filter.</summary>
    public DateTime? MinDate { get; init; }

    /// <summary>Latest date of a <see cref="DataTableColumnFilterKind.DateRange"/> filter.</summary>
    public DateTime? MaxDate { get; init; }

    /// <summary>Whether the header renders the shadcn sort menu. Defaults to <c>true</c>.</summary>
    public bool Sortable { get; init; } = true;

    /// <summary>Whether the "View" dropdown offers the column. Defaults to <c>true</c>.</summary>
    public bool Hideable { get; init; } = true;

    /// <summary>Initial visibility. Defaults to <c>true</c>.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Where the column is pinned; start columns render first and end columns last.</summary>
    /// <remarks>Initial pinning when no <see cref="DataTableState.ColumnPinning"/> is supplied.</remarks>
    public DataTableColumnPinning Pinning { get; init; } = DataTableColumnPinning.None;

    /// <summary>
    /// Grouping accessor. When the column id is listed in <c>DataTable.Grouping</c> the rows are
    /// grouped by this value (TanStack groups by the configured accessor); when omitted the
    /// column's <see cref="SortKey"/> value is used.
    /// </summary>
    public Func<TItem, string?>? GroupKey { get; init; }

    /// <summary>
    /// Footer aggregate shown in this column when <c>DataTable.ShowFooter</c> (or
    /// <c>ShowGroupFooter</c>) is on. The value comes from <see cref="ExportValue"/> when set, then
    /// <see cref="SortKey"/>, then <see cref="SearchText"/>/<see cref="FilterText"/>.
    /// </summary>
    public DataTableAggregate Aggregate { get; init; } = DataTableAggregate.None;

    /// <summary>
    /// Optional text rendered before the aggregate value (for example <c>Total</c>). The table does
    /// not add a label on its own, so the footer stays a compact, numeric-aligned cell.
    /// </summary>
    public string? AggregateLabel { get; init; }

    /// <summary>
    /// .NET format string for a non-count aggregate (<c>N2</c>, <c>C0</c>, …), applied with
    /// <see cref="ShadcnLocalizer.CurrentCulture"/>. Ignored by
    /// <see cref="DataTableAggregate.Count"/> and when omitted the value uses its default format.
    /// </summary>
    public string? Format { get; init; }

    /// <summary>
    /// The value CSV/Excel export writes for this column, and the value the footer aggregates when
    /// the column has an <see cref="Aggregate"/>. It exists because a cell is a
    /// <c>RenderFragment</c> and its rendered HTML cannot be read back reliably: give the export a
    /// plain value here. When omitted the export falls back to <see cref="SortKey"/>, then
    /// <see cref="SearchText"/> and <see cref="FilterText"/>; a column with none of them exports an
    /// empty cell.
    /// </summary>
    public Func<TItem, object?>? ExportValue { get; init; }

    /// <summary>Extra classes for every body cell of this column.</summary>
    public string? Class { get; init; }

    /// <summary>Extra classes for this column's header cell.</summary>
    public string? HeaderClass { get; init; }

    /// <summary>
    /// Preferred column width in pixels. Applied as an inline <c>width</c> on the column's
    /// <c>col</c>, header and body cells, so it also works with sticky pinned columns.
    /// </summary>
    public double? Width { get; init; }

    /// <summary>Lower bound of an interactive resize, in pixels. Defaults to 48 in the resize code.</summary>
    public double? MinWidth { get; init; }

    /// <summary>Upper bound of an interactive resize, in pixels. Unbounded when omitted.</summary>
    public double? MaxWidth { get; init; }

    /// <summary>
    /// Whether the column shows a resize handle when <c>DataTable.EnableColumnResize</c> is on.
    /// Defaults to <c>true</c>; the table-wide switch still has to be enabled.
    /// </summary>
    public bool Resizable { get; init; } = true;

    /// <summary>
    /// Whether the cell can enter inline-edit mode on double click or Enter. Editing additionally
    /// requires <see cref="CellEditor"/>; without it the column stays read-only.
    /// </summary>
    public bool Editable { get; init; }

    /// <summary>
    /// Editor content rendered in place of the cell while it is being edited. The editor's
    /// <c>input</c>/<c>change</c> events are captured by the table, so the committed
    /// <see cref="DataTableCellEdit{TItem}.Value"/> is the editor's current value.
    /// </summary>
    public RenderFragment<TItem>? CellEditor { get; init; }
}

/// <summary>
/// The payload of <c>DataTable.OnCellEdit</c>: the edited row item, the column id and the value
/// captured from the editor. A custom editor that does not use a plain <c>input</c> element can
/// keep its own state and ignore <see cref="Value"/>
/// </summary>
/// <param name="Item">The row item the cell belongs to.</param>
/// <param name="ColumnId">The id of the edited <see cref="DataTableColumn{TItem}"/>.</param>
/// <param name="Value">The text captured from the editor, when the table could observe it.</param>
public sealed record DataTableCellEdit<TItem>(TItem Item, string ColumnId, string? Value);

/// <summary>
/// The values collected by the built-in row editor: one entry per visible column, keyed by
/// <see cref="DataTableColumn{TItem}.Id"/>.
/// </summary>
/// <remarks>
/// <para>
/// The table creates the object when a row enters edit mode and exposes it through
/// <c>DataTable&lt;TItem&gt;.CurrentRowEdit</c>, so a custom <c>RowEditTemplate</c> can read and write
/// the same values the default form uses and <c>SaveRowEditAsync</c> can apply them through
/// <c>RowUpdateValue</c>.
/// </para>
/// <para>
/// Values are text. <c>RowUpdateValue</c> converts them back to the row's typed members; the table
/// never parses them on its own, so an amount stays a <c>string</c> until the consumer decides how
/// to read it.
/// </para>
/// </remarks>
/// <typeparam name="TItem">The row item type.</typeparam>
public sealed class DataTableRowEdit<TItem>
{
    private readonly Dictionary<string, string?> _values;

    /// <summary>Creates an edit session for <paramref name="item"/>.</summary>
    /// <param name="item">The row item (a new/default item for a create).</param>
    /// <param name="isNew">Whether the session creates a row rather than editing an existing one.</param>
    /// <param name="values">The initial values, keyed by column id.</param>
    internal DataTableRowEdit(
        TItem item,
        bool isNew,
        IEnumerable<KeyValuePair<string, string?>> values)
    {
        Item = item;
        IsNew = isNew;
        _values = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var entry in values)
        {
            _values[entry.Key] = entry.Value;
        }
    }

    /// <summary>The row item the form edits (the new item when <see cref="IsNew"/> is set).</summary>
    public TItem Item { get; internal set; }

    /// <summary>Whether the form creates a row through <c>AddRowAsync</c>.</summary>
    public bool IsNew { get; internal set; }

    /// <summary>
    /// The <see cref="EditContext"/> created for the typed <c>UseEditForm</c> row editor, or
    /// <see langword="null"/> when the table uses text values only. Data annotation validation
    /// messages live on this context.
    /// </summary>
    public EditContext? EditContext { get; internal set; }

    /// <summary>True when the typed edit form has no validation messages (always true without <see cref="EditContext"/>).</summary>
    public bool IsValid => EditContext is null || EditContext.Validate();

    /// <summary>The current text values, keyed by <see cref="DataTableColumn{TItem}.Id"/>.</summary>
    public IReadOnlyDictionary<string, string?> Values => _values;

    /// <summary>Reads the value of a column; a missing column reads as <c>null</c>.</summary>
    /// <param name="columnId">The column id.</param>
    /// <returns>The current text, or <c>null</c> when the column was never set.</returns>
    public string? GetValue(string columnId) =>
        _values.TryGetValue(columnId, out var value) ? value : null;

    /// <summary>Sets the value of a column; a <c>null</c> value clears it.</summary>
    /// <param name="columnId">The column id.</param>
    /// <param name="value">The new text.</param>
    public void SetValue(string columnId, string? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(columnId);
        _values[columnId] = value;
    }
}

/// <summary>
/// The complete, serializable state of one <c>DataTable&lt;TItem&gt;</c> — Radzen's
/// <c>DataGridSettings</c> for the table component. Persist it (local storage, a user-preferences
/// row, the query string) and hand it back through <c>DataTable.State</c> or
/// <c>DataTable.LoadState</c> to restore sorting, filters, the page, column visibility, order and
/// widths.
/// </summary>
/// <remarks>
/// <para>
/// The record is immutable: every property is an <c>init</c> value. The table reports a new instance
/// through <c>StateChanged</c> after each change, so a consumer can use
/// <c>@bind-State</c> or store the value. When <c>State</c> is supplied it wins over the individual
/// parameters: <see cref="PageIndex"/>/<see cref="PageSize"/> override <c>PageSize</c>,
/// <see cref="HiddenColumns"/> overrides each column's <c>Visible</c>,
/// <see cref="ColumnOrder"/> overrides the <c>ColumnOrder</c> parameter, <see cref="GlobalFilter"/>
/// overrides the <c>GlobalFilter</c> parameter, and <see cref="ColumnWidths"/> replaces the widths
/// reported through <c>ColumnWidthsChanged</c>. With <c>State</c> omitted the table behaves exactly
/// as before — the individual parameters seed the internal state.
/// </para>
/// <para>
/// Column ids in <see cref="Sorting"/>, <see cref="ColumnFilters"/>, <see cref="HiddenColumns"/>,
/// <see cref="ColumnPinning"/> and
/// <see cref="ColumnOrder"/> that do not match a column are ignored, so a persisted state survives a
/// table whose columns changed. <see cref="ColumnFilters"/> keeps the operators and the advanced
/// condition groups, which is what makes an advanced filter restore exactly.
/// </para>
/// </remarks>
public sealed record DataTableState
{
    /// <summary>The active sort descriptors, primary key first.</summary>
    public IReadOnlyList<DataTableSortDescriptor> Sorting { get; init; } =
        Array.Empty<DataTableSortDescriptor>();

    /// <summary>
    /// The active column filters, including their <see cref="DataTableColumnFilter.Operator"/> and
    /// advanced <see cref="DataTableColumnFilter.Conditions"/>.
    /// </summary>
    public IReadOnlyList<DataTableColumnFilter> ColumnFilters { get; init; } =
        Array.Empty<DataTableColumnFilter>();

    /// <summary>Zero-based page index.</summary>
    public int PageIndex { get; init; }

    /// <summary>Rows per page. Values below one are clamped to one.</summary>
    public int PageSize { get; init; } = 25;

    /// <summary>The ids of the hidden columns.</summary>
    public IReadOnlyList<string> HiddenColumns { get; init; } = Array.Empty<string>();

    /// <summary>The column ids in display order; ids missing from the table are ignored.</summary>
    public IReadOnlyList<string> ColumnOrder { get; init; } = Array.Empty<string>();

    /// <summary>
    /// The pinned columns; <c>null</c> keeps the static <see cref="DataTableColumn{TItem}.Pinning"/>
    /// values. A supplied state is authoritative: columns not listed are unpinned.
    /// </summary>
    public DataTableColumnPinningState? ColumnPinning { get; init; }

    /// <summary>The effective column widths in pixels, keyed by column id.</summary>
    public IReadOnlyDictionary<string, double> ColumnWidths { get; init; } =
        new Dictionary<string, double>(StringComparer.Ordinal);

    /// <summary>The global filter text, or <c>null</c> when the toolbar input is empty.</summary>
    public string? GlobalFilter { get; init; }

    /// <summary>The grouping column ids, outermost first; <c>null</c> keeps the <c>Grouping</c> parameter.</summary>
    public IReadOnlyList<string>? Grouping { get; init; }

    /// <summary>The expanded row ids; <c>null</c> keeps the <c>ExpandedRowIds</c> parameter.</summary>
    public IReadOnlyList<string>? ExpandedRowIds { get; init; }

    /// <summary>The selected row ids; <c>null</c> keeps the <c>SelectedIds</c> parameter.</summary>
    public IReadOnlyList<string>? SelectedIds { get; init; }

    /// <summary>The row ids pinned to the top of the table; <c>null</c> keeps the <c>PinnedRowIds</c> parameter.</summary>
    public IReadOnlyList<string>? PinnedRowIds { get; init; }

    /// <summary>The row ids pinned to the bottom of the table; <c>null</c> keeps the <c>PinnedBottomRowIds</c> parameter.</summary>
    public IReadOnlyList<string>? PinnedBottomRowIds { get; init; }
}
