using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A generic, stateful data table built on the ported <see cref="Table"/> primitives — the C#
/// replacement for the <c>@tanstack/react-table</c> table the upstream Data Table guide builds.
/// </summary>
/// <remarks>
/// Sorting (header menu Asc/Desc, multi-column sorting state), global filtering, column filters (text, faceted, operators and
/// two-condition advanced groups), pagination, row selection, column visibility, column pinning,
/// drag reordering, grouping, row expansion, the manual (server-side) modes and the persistable
/// <see cref="DataTableState"/> all live here. Upstream has no data-table registry
/// component (the docs guide composes one), so the wrappers carry port-only
/// <c>data-slot="data-table*"</c> markers; the table itself still renders through
/// <see cref="Table"/>, <see cref="TableHeader"/>, <see cref="TableBody"/>, <see cref="TableRow"/>,
/// <see cref="TableHead"/> and <see cref="TableCell"/>, keeping the <c>table</c> slot contract.
/// </remarks>
public partial class DataTable<TItem> : ShadcnComponent
{
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private string? _selectionAnchorId;
    private readonly HashSet<string> _hiddenColumns = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DataTableColumnPinning> _columnPinning = new(StringComparer.Ordinal);
    private readonly List<DataTableSortDescriptor> _sorting = new();
    private readonly Dictionary<string, string> _columnFilterText = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _facetFilters = new(StringComparer.Ordinal);
    private readonly HashSet<string> _expandedRows = new(StringComparer.Ordinal);
    private readonly HashSet<string> _collapsedGroups = new(StringComparer.Ordinal);
    private List<string> _columnOrder = new();

    private string _filter = string.Empty;
    private int _page = 1;
    private int _pageSize = 25;
    private int _pageSizeParameter;
    private int _infinitePages = 1;
    private string? _nextCursor;
    private bool? _infiniteHasMoreOverride;
    private bool _infiniteLoading;
    private string? _dragColumnId;
    private DataTableDensity _density = DataTableDensity.Default;
    private DataTableDensity? _densitySnapshot;
    private TableView? _view;
    private IReadOnlyList<DataTableColumn<TItem>>? _columnsSnapshot;
    private IReadOnlySet<string>? _selectedSnapshot;
    private IReadOnlySet<string>? _expandedSnapshot;
    private IReadOnlyList<string>? _columnOrderSnapshot;
    private IReadOnlyList<DataTableSortDescriptor>? _sortingSnapshot;
    private IReadOnlyList<DataTableSortDescriptor>? _defaultSortingSnapshot;
    private DataTableState? _stateSnapshot;
    private IReadOnlyList<string>? _stateGrouping;

    private ViewKey _viewKey;
    private IReadOnlyList<DataTableColumn<TItem>>? _orderedColumns;
    private bool _detailSheetOpen;
    private string? _detailSheetKey;
    private DataTableLeaf? _detailSheetLeaf;
    private IReadOnlyList<DataTableColumn<TItem>>? _hideableColumns;
    private IReadOnlyList<DataTableColumn<TItem>>? _orderedHideableColumns;
    private int? _visibleHideableColumnCount;
    private RenderFragment<DataTableChildRow>? _childRowView;
    private RenderFragment<DataTableRowView>? _rowTemplate;
    private readonly KeyedHandlers<DataTableLeaf, MouseEventArgs> _rowClickHandlers = new(ReferenceComparer<DataTableLeaf>.Instance);
    private readonly KeyedHandlers<DataTableLeaf, MouseEventArgs> _rowDoubleClickHandlers = new(ReferenceComparer<DataTableLeaf>.Instance);
    private readonly KeyedHandlers<DataTableLeaf, KeyboardEventArgs> _rowKeyDownHandlers = new(ReferenceComparer<DataTableLeaf>.Instance);
    private readonly KeyedHandlers<DataTableLeaf, MouseEventArgs> _selectionCellClickHandlers = new(ReferenceComparer<DataTableLeaf>.Instance);
    private readonly KeyedHandlers<DataTableLeaf, DragEventArgs> _rowDragStartHandlers = new(ReferenceComparer<DataTableLeaf>.Instance);
    private readonly KeyedHandlers<DataTableLeaf, DragEventArgs> _rowDropHandlers = new(ReferenceComparer<DataTableLeaf>.Instance);
    private readonly KeyedHandlers<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), MouseEventArgs> _cellClickHandlers = new(ReferencePairComparer<DataTableLeaf, DataTableColumn<TItem>>.Instance);
    private readonly KeyedHandlers<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), MouseEventArgs> _cellContextMenuHandlers = new(ReferencePairComparer<DataTableLeaf, DataTableColumn<TItem>>.Instance);
    private readonly KeyedHandlers<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), MouseEventArgs> _cellDoubleClickHandlers = new(ReferencePairComparer<DataTableLeaf, DataTableColumn<TItem>>.Instance);
    private readonly KeyedHandlers<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), KeyboardEventArgs> _cellKeyDownHandlers = new(ReferencePairComparer<DataTableLeaf, DataTableColumn<TItem>>.Instance);
    private readonly KeyedHandlers<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), FocusEventArgs> _cellBlurHandlers = new(ReferencePairComparer<DataTableLeaf, DataTableColumn<TItem>>.Instance);
    private KeyedEventCallbacks<DataTableLeaf, MouseEventArgs>? _rowExpandCallbacks;
    private KeyedEventCallbacks<DataTableLeaf, MouseEventArgs>? _rowEditCallbacks;
    private KeyedEventCallbacks<DataTableLeaf, bool>? _rowSelectedCallbacks;
    private KeyedEventCallbacks<string, MouseEventArgs>? _groupToggleCallbacks;
    private Func<DataTableLeaf, MouseEventArgs, Task>? _rowClickDelegate;
    private Func<DataTableLeaf, MouseEventArgs, Task>? _rowDoubleClickDelegate;
    private Func<DataTableLeaf, KeyboardEventArgs, Task>? _rowKeyDownDelegate;
    private Func<DataTableLeaf, MouseEventArgs, Task>? _selectionCellClickDelegate;
    private Action<DataTableLeaf, DragEventArgs>? _rowDragStartDelegate;
    private Func<DataTableLeaf, DragEventArgs, Task>? _rowDropDelegate;
    private Action<DragEventArgs>? _rowDragEndHandler;
    private Func<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), MouseEventArgs, Task>? _cellClickDelegate;
    private Func<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), MouseEventArgs, Task>? _cellContextMenuDelegate;
    private Action<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), MouseEventArgs>? _cellDoubleClickDelegate;
    private Func<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), KeyboardEventArgs, Task>? _cellKeyDownDelegate;
    private Func<(DataTableLeaf Leaf, DataTableColumn<TItem> Column), FocusEventArgs, Task>? _cellBlurDelegate;
    private Func<DataTableLeaf, MouseEventArgs, Task>? _rowExpandDelegate;
    private Func<DataTableLeaf, MouseEventArgs, Task>? _rowEditDelegate;
    private Func<DataTableLeaf, bool, Task>? _rowSelectedDelegate;
    private Action<string, MouseEventArgs>? _groupToggleDelegate;

    /// <summary>The rows to display.</summary>
    /// <remarks>
    /// A new list instance invalidates the memoized view automatically. Call <see cref="Refresh"/>
    /// after mutating the same list (or a column definition) in place.
    /// </remarks>
    [Parameter]
    public IReadOnlyList<TItem> Items { get; set; } = Array.Empty<TItem>();

    /// <summary>The column definitions, in display order.</summary>
    [Parameter]
    public IReadOnlyList<DataTableColumn<TItem>> Columns { get; set; } = Array.Empty<DataTableColumn<TItem>>();

    /// <summary>
    /// Row identity. When set the table renders the leading checkbox column and reports selection
    /// through <see cref="SelectedIdsChanged"/>; when <c>null</c> there is no selection at all.
    /// </summary>
    [Parameter]
    public Func<TItem, string>? RowId { get; set; }

    /// <summary>Placeholder of the toolbar global filter input. Defaults to the localized "Filter…".</summary>
    [Parameter]
    public string? FilterPlaceholder { get; set; }

    /// <summary>Rows per page. Defaults to <c>25</c>, like the shadcn/ui tasks Data Table example.</summary>
    [Parameter]
    public int PageSize { get; set; } = 25;

    /// <summary>The rows-per-page options rendered by the footer select.</summary>
    [Parameter]
    public IReadOnlyList<int> PageSizeOptions { get; set; } = new[] { 10, 20, 25, 30, 40, 50 };

    /// <summary>
    /// Enables the load-more infinite mode: the table renders a "Load more" row instead of the
    /// pager. In client mode each click appends <see cref="PageSize"/> more rows; in
    /// <see cref="LoadData"/> mode it sends <see cref="DataTableLoadDataArgs.Append"/> with the
    /// previous <see cref="DataTableLoadDataArgs.Cursor"/> and the consumer appends the page to
    /// <see cref="Items"/>. Works with <see cref="Virtualize"/>.
    /// </summary>
    [Parameter]
    public bool InfiniteScroll { get; set; }

    /// <summary>
    /// Enables the selection column. Selection additionally requires <see cref="RowId"/>, so the
    /// effective default is "on exactly when <see cref="RowId"/> is set". When this is <c>false</c>
    /// no selection mode is active.
    /// </summary>
    [Parameter]
    public bool Selectable { get; set; } = true;

    /// <summary>
    /// How rows are selected. The default, <see cref="DataTableSelectionMode.CheckBox"/>, renders
    /// the leading checkbox column as before; <see cref="DataTableSelectionMode.Single"/> and
    /// <see cref="DataTableSelectionMode.Multiple"/> select on a row click instead, and
    /// <see cref="DataTableSelectionMode.None"/> disables selection. Selection still requires
    /// <see cref="RowId"/> and <see cref="Selectable"/>.
    /// </summary>
    /// <remarks>
    /// In <see cref="DataTableSelectionMode.Multiple"/> and
    /// <see cref="DataTableSelectionMode.CheckBox"/> a shift-click selects the range between the
    /// last clicked row and the clicked row (in the current filtered/sorted order). The checkbox
    /// header selects or clears the rows of the current page (TanStack's
    /// <c>toggleAllPageRowsSelected</c>); selected ids stay selected while paging and filtering.
    /// </remarks>
    [Parameter]
    public DataTableSelectionMode SelectionMode { get; set; } = DataTableSelectionMode.CheckBox;

    /// <summary>
    /// Shows a loading row (and marks the root <c>aria-busy</c>) while rows are being fetched. The
    /// existing rows stay rendered, so the state also composes with <see cref="Virtualize"/>.
    /// Defaults to <c>false</c>.
    /// </summary>
    [Parameter]
    public bool IsLoading { get; set; }

    /// <summary>Renders the table header row. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool ShowHeader { get; set; } = true;

    /// <summary>
    /// Raised with the row item after a click on a body row. The click still applies the selection
    /// when <see cref="SelectionMode"/> is <see cref="DataTableSelectionMode.Single"/> or
    /// <see cref="DataTableSelectionMode.Multiple"/>.
    /// </summary>
    [Parameter]
    public EventCallback<TItem> RowClick { get; set; }

    /// <summary>Raised with the row item after a double click on a body row.</summary>
    [Parameter]
    public EventCallback<TItem> RowDoubleClick { get; set; }

    /// <summary>Raised with the item and column after a click on a body cell.</summary>
    [Parameter]
    public EventCallback<DataTableCellEventArgs<TItem>> CellClick { get; set; }

    /// <summary>
    /// Raised with the item, column and mouse event when a body cell is right-clicked. The browser
    /// context menu is suppressed while a handler is attached.
    /// </summary>
    [Parameter]
    public EventCallback<DataTableCellEventArgs<TItem>> CellContextMenu { get; set; }

    /// <summary>
    /// Renders a custom body for an item row in place of the visible-column cells. The leading
    /// expand/selection cells and the trailing row-edit cell stay in place, so the row still takes
    /// part in expansion, selection and row editing. When <c>null</c> the cells render exactly as
    /// before.
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? RowRender { get; set; }

    /// <summary>Text of the row spanning the table when no row matches. Defaults to the localized "No results.".</summary>
    [Parameter]
    public string? EmptyText { get; set; }

    /// <summary>Custom empty state rendered in place of <see cref="EmptyText"/> / the empty card.</summary>
    [Parameter]
    public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>Custom loading state rendered in place of the default loading row/card while <see cref="IsLoading"/> is on.</summary>
    [Parameter]
    public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// Renders the command-palette filter button and dialog (search filterable columns, edit a
    /// filter, clear all). Off by default; the keyboard shortcut Ctrl/Cmd+K and Ctrl/Cmd+Shift+F
    /// opens the same dialog while enabled.
    /// </summary>
    [Parameter]
    public bool ShowCommandFilter { get; set; }

    /// <summary>Controlled selection (<c>@bind-SelectedIds</c>); <c>null</c> keeps it internal.</summary>
    [Parameter]
    public IReadOnlySet<string>? SelectedIds { get; set; }

    /// <summary>Raised with the complete selection after a row or the page header checkbox toggles.</summary>
    [Parameter]
    public EventCallback<IReadOnlySet<string>> SelectedIdsChanged { get; set; }

    /// <summary>
    /// Custom content of the selection action bar, placed next to the count; it receives the number
    /// of selected rows. When <c>null</c> the bar shows the localized "{0} selected" text.
    /// </summary>
    [Parameter]
    public RenderFragment<int>? SelectionBarContent { get; set; }

    /// <summary>
    /// Renders the selection action bar above the toolbar and the table while at least one row is
    /// selected. Defaults to <c>true</c>; the bar is never rendered without a selection.
    /// </summary>
    [Parameter]
    public bool ShowSelectionBar { get; set; } = true;

    /// <summary>
    /// Shows the toolbar (global filter, column filters, "Reset" and the "View" dropdown). The
    /// container is skipped when nothing would render inside it — every filter surface is off and
    /// no action (expand all, add row, column picker) is available.
    /// </summary>
    [Parameter]
    public bool ShowToolbar { get; set; } = true;

    /// <summary>
    /// Renders the global filter input. The tasks example filters through column filters only, so a
    /// consumer that configures <see cref="DataTableColumn{TItem}.FilterKind"/> can turn this off.
    /// </summary>
    [Parameter]
    public bool ShowGlobalFilter { get; set; } = true;

    /// <summary>Controlled global filter (<c>@bind-GlobalFilter</c>); <c>null</c> keeps it internal.</summary>
    [Parameter]
    public string? GlobalFilter { get; set; }

    /// <summary>Raised when the global filter changes (for <c>manualFiltering</c>).</summary>
    [Parameter]
    public EventCallback<string?> GlobalFilterChanged { get; set; }

    /// <summary>
    /// Raised with the ordered sort descriptors whenever a header menu sets a sort direction,
    /// including in <see cref="ManualSorting"/> mode.
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<DataTableSortDescriptor>> SortingChanged { get; set; }

    /// <summary>
    /// Controlled sorting state (primary key first); <c>null</c> keeps the internal state. Takes
    /// precedence over <see cref="DefaultSorting"/>; <see cref="State"/> wins over both. The sort
    /// menu, column header menu and public <see cref="SetSortingAsync"/> report changes through
    /// <see cref="SortingChanged"/>.
    /// </summary>
    [Parameter]
    public IReadOnlyList<DataTableSortDescriptor>? Sorting { get; set; }

    /// <summary>
    /// Initial sorting used while <see cref="Sorting"/> and <see cref="State"/> are unset, for
    /// example <c>new[] { new DataTableSortDescriptor("createdAt", DataTableSortDirection.Descending) }</c>.
    /// A changed instance seeds the internal sorting again.
    /// </summary>
    [Parameter]
    public IReadOnlyList<DataTableSortDescriptor>? DefaultSorting { get; set; }

    /// <summary>
    /// Raised with the active column filters whenever a text/faceted filter changes or resets,
    /// including in <see cref="ManualFiltering"/> mode.
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<DataTableColumnFilter>> ColumnFiltersChanged { get; set; }

    /// <summary>Raised when the page index or page size changes (zero-based index).</summary>
    [Parameter]
    public EventCallback<DataTablePaginationState> PaginationChanged { get; set; }

    /// <summary>Shows the footer (selection count, rows-per-page, page controls).</summary>
    [Parameter]
    public bool ShowPagination { get; set; } = true;

    /// <summary>Optional caption rendered through <see cref="TableCaption"/>.</summary>
    [Parameter]
    public string? Caption { get; set; }

    /// <summary>
    /// Renders only the rows inside the scroll viewport (<c>Virtualize</c> instead of a plain
    /// <c>foreach</c>). Off by default: it changes the DOM (spacer <c>tr</c> elements) and requires a
    /// scrolling ancestor, so it is opt-in for tables that opt out of paging.
    /// </summary>
    /// <remarks>
    /// ASP.NET Core's rendering guidance: for "a list or grid with thousands of entries" the
    /// framework virtualizer keeps the rendering cost proportional to the viewport. The expanded
    /// detail rows travel with their item, so a virtualized row can be two <c>tr</c> elements tall;
    /// <see cref="VirtualizeItemSize"/> is the initial estimate before the first measurement.
    /// </remarks>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>Estimated row height in pixels used by <see cref="Virtualize"/> before measuring.</summary>
    [Parameter]
    public float VirtualizeItemSize { get; set; } = 44f;

    /// <summary>
    /// Extra rows rendered above and below the viewport by <see cref="Virtualize"/>.
    /// </summary>
    /// <remarks>
    /// .NET 11 raised the framework default from 3 to 15 to make the average item height more
    /// precise; a table row is comparatively tall and expensive, so the port keeps a small value.
    /// </remarks>
    [Parameter]
    public int VirtualizeOverscanCount { get; set; } = 3;

    /// <summary>
    /// Server-side pagination mode (TanStack's <c>manualPagination</c>): the table does not slice
    /// <see cref="Items"/>; the consumer pages and supplies <see cref="PageCount"/> or
    /// <see cref="RowCount"/>, and listens to <see cref="PaginationChanged"/>.
    /// </summary>
    [Parameter]
    public bool ManualPagination { get; set; }

    /// <summary>
    /// Server-side sorting mode (TanStack's <c>manualSorting</c>): <see cref="Items"/> keeps its
    /// order and <see cref="SortingChanged"/> carries the descriptors to the server.
    /// </summary>
    [Parameter]
    public bool ManualSorting { get; set; }

    /// <summary>
    /// Server-side filtering mode (TanStack's <c>manualFiltering</c>): neither the global filter nor
    /// the column filters remove rows; their callbacks carry the state to the server.
    /// </summary>
    [Parameter]
    public bool ManualFiltering { get; set; }

    /// <summary>The page count advertised in <see cref="ManualPagination"/> mode (TanStack's <c>pageCount</c>).</summary>
    [Parameter]
    public int? PageCount { get; set; }

    /// <summary>
    /// The total matching row count in <see cref="ManualPagination"/> mode (TanStack's
    /// <c>rowCount</c>); derives the page count when <see cref="PageCount"/> is omitted.
    /// </summary>
    [Parameter]
    public int? RowCount { get; set; }

    /// <summary>
    /// Column ids to group by, outermost first (TanStack's <c>grouping</c> state). Each grouping
    /// column needs a <see cref="DataTableColumn{TItem}.GroupKey"/>, or a <c>SortKey</c> fallback.
    /// </summary>
    [Parameter]
    public IReadOnlyList<string>? Grouping { get; set; }

    /// <summary>
    /// Detail content rendered in a full-width row below an expanded row (TanStack's expanded row
    /// model). Setting it enables the leading expand/collapse column.
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? RowDetail { get; set; }

    /// <summary>
    /// Whether <see cref="RowDetail"/> expands inline (the default) or opens in a side
    /// <see cref="Sheet"/>. The sheet shares the row expansion state and <see cref="ExpandedRowIdsChanged"/>.
    /// </summary>
    [Parameter]
    public DataTableRowDetailMode RowDetailMode { get; set; } = DataTableRowDetailMode.Inline;

    private bool HasSheetDetail => HasRowDetail && RowDetailMode == DataTableRowDetailMode.Sheet;

    private bool HasInlineDetail => HasRowDetail && RowDetailMode == DataTableRowDetailMode.Inline;

    private bool ShowExpandAllAction => CanExpand && ShowExpandAll && RowDetailMode == DataTableRowDetailMode.Inline;

    /// <summary>Whether a row can expand (<c>getRowCanExpand</c>); all rows can when omitted.</summary>
    [Parameter]
    public Func<TItem, bool>? RowCanExpand { get; set; }

    /// <summary>Controlled expanded row ids (<c>@bind-ExpandedRowIds</c>); <c>null</c> keeps them internal.</summary>
    [Parameter]
    public IReadOnlySet<string>? ExpandedRowIds { get; set; }

    /// <summary>Raised with the expanded row ids after a row expander toggles.</summary>
    [Parameter]
    public EventCallback<IReadOnlySet<string>> ExpandedRowIdsChanged { get; set; }

    /// <summary>
    /// Enables HTML5 drag-and-drop reordering of the columns (no external library). The table keeps
    /// the order internally and reports it through <see cref="ColumnOrderChanged"/>.
    /// </summary>
    [Parameter]
    public bool EnableColumnReorder { get; set; }

    /// <summary>Controlled column order (ids); <c>null</c> keeps the order internal.</summary>
    [Parameter]
    public IReadOnlyList<string>? ColumnOrder { get; set; }

    /// <summary>Raised with the complete column-id order after a drag reorder.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<string>> ColumnOrderChanged { get; set; }

    /// <summary>
    /// Raised with the complete pinning state after a column is pinned, unpinned or moved to the
    /// other side (header menu or View menu).
    /// </summary>
    [Parameter]
    public EventCallback<DataTableColumnPinningState> ColumnPinningChanged { get; set; }

    /// <summary>
    /// How the toolbar renders column filters: the compact text/faceted controls
    /// (<see cref="DataTableFilterMode.Simple"/>, the default and the previous behaviour) or an
    /// operator popover per column (<see cref="DataTableFilterMode.Advanced"/>).
    /// </summary>
    [Parameter]
    public DataTableFilterMode FilterMode { get; set; } = DataTableFilterMode.Simple;

    /// <summary>
    /// How many conditions an advanced filter popover offers: two (the default) or one for
    /// <see cref="DataTableFilterMode.Simple"/>. Ignored when
    /// <see cref="FilterMode"/> is <see cref="DataTableFilterMode.Simple"/>.
    /// </summary>
    [Parameter]
    public DataTableFilterMode FilterConditionMode { get; set; } = DataTableFilterMode.Advanced;

    /// <summary>
    /// Adds the <see cref="DataTableFilterMenu{TItem}"/> — a single "Filter" button with the active
    /// filter count, a searchable column list and a "Clear all" action — next to the toolbar filter
    /// controls. Off by default, so <see cref="DataTableFilterBar{TItem}"/> stays the default and
    /// compact path.
    /// </summary>
    /// <remarks>
    /// Both surfaces are controlled by the same table state (<see cref="SnapshotColumnFilters"/> in,
    /// <see cref="OnFilterBarChangedAsync"/> out), so enabling the menu never duplicates a filter:
    /// editing in one surface immediately shows in the other, and one change raises
    /// <see cref="ColumnFiltersChanged"/> once. The menu's editor is the bar's editor, so
    /// <see cref="FilterMode"/> and <see cref="FilterConditionMode"/> apply to both.
    /// </remarks>
    [Parameter]
    public bool ShowFilterMenu { get; set; }

    /// <summary>
    /// Renders the <see cref="DataTableFilterBar{TItem}"/> inline filter controls in the toolbar.
    /// Defaults to <c>true</c>, so a table that does not set it renders exactly as before.
    /// </summary>
    /// <remarks>
    /// Both filter surfaces share the table state, so a consumer can keep the compact
    /// <see cref="DataTableFilterMenu{TItem}"/> and drop the bar with
    /// <c>ShowFilterBar="false" ShowFilterMenu="true"</c>. The toolbar also disappears when
    /// <see cref="ShowGlobalFilter"/>, this parameter and <see cref="ShowFilterMenu"/> are all off
    /// and no action (expand all, add row, column picker) is rendered.
    /// </remarks>
    [Parameter]
    public bool ShowFilterBar { get; set; } = true;

    /// <summary>
    /// Renders the <see cref="DataTableFilterChips{TItem}"/> strip — one removable chip per active
    /// filter or advanced condition, plus "Clear all" — under the toolbar and above the table.
    /// Defaults to <c>true</c>; the strip renders no markup while no filter is active, and a blank
    /// text term or an empty condition slot never produces a chip.
    /// </summary>
    /// <remarks>
    /// The chips are controlled by the same state as <see cref="DataTableFilterBar{TItem}"/> and
    /// <see cref="DataTableFilterMenu{TItem}"/>: clicking one removes exactly that filter (or that
    /// condition of an advanced group) through the same callback, so a removal raises
    /// <see cref="ColumnFiltersChanged"/> and <see cref="StateChanged"/> once and updates every
    /// filter surface. Set it to <c>false</c> to keep the toolbar and table exactly as before.
    /// </remarks>
    [Parameter]
    public bool ShowFilterChips { get; set; } = true;

    /// <summary>
    /// The complete table state (sorting, filters, page, visibility, order, widths, global filter,
    /// grouping and selection). When supplied it wins over the individual parameters; the table
    /// applies it on every new value and keeps it in sync through <see cref="StateChanged"/>.
    /// </summary>
    /// <remarks>
    /// Precedence: <see cref="State"/> over <see cref="PageSize"/>, <see cref="GlobalFilter"/> and
    /// <see cref="ColumnOrder"/>; the <see cref="DataTableState.HiddenColumns"/> list over each
    /// column's <see cref="DataTableColumn{TItem}.Visible"/>; and
    /// <see cref="DataTableState.ColumnWidths"/> over a declared
    /// <see cref="DataTableColumn{TItem}.Width"/>. With <see cref="State"/> omitted the individual
    /// parameters behave exactly as before. <see cref="LoadState"/> applies a state handed over
    /// programmatically without requiring the parameter.
    /// </remarks>
    [Parameter]
    public DataTableState? State { get; set; }

    /// <summary>Raised with the new complete state after every page, sort, filter, visibility, order or width change.</summary>
    [Parameter]
    public EventCallback<DataTableState> StateChanged { get; set; }

    /// <summary>
    /// Row density. <see cref="DataTableDensity.Compact"/> reduces the cell padding and the header
    /// height so a dashboard can fit more rows; the default keeps the regular shadcn spacing.
    /// </summary>
    [Parameter]
    public DataTableDensity Density { get; set; } = DataTableDensity.Default;

    /// <summary>
    /// Raised when <see cref="ShowDensityPicker"/> changes the density, or when
    /// <see cref="ResetViewAsync"/> restores the declared <see cref="Density"/>.
    /// </summary>
    [Parameter]
    public EventCallback<DataTableDensity> DensityChanged { get; set; }

    /// <summary>
    /// Renders a density picker (Default / Compact) in the toolbar. Off by default, so a table
    /// without it keeps the declared <see cref="Density"/>.
    /// </summary>
    [Parameter]
    public bool ShowDensityPicker { get; set; }

    /// <summary>
    /// Renders the toolbar "View" column picker (the visibility checkboxes and the drag order). It
    /// only appears when at least one column is <see cref="DataTableColumn{TItem}.Hideable"/>.
    /// Defaults to <c>true</c>.
    /// </summary>
    [Parameter]
    public bool ShowColumnPicker { get; set; } = true;

    /// <summary>Label of the column-picker button. Defaults to the localized "View", like upstream.</summary>
    [Parameter]
    public string? ColumnPickerLabel { get; set; }

    /// <summary>
    /// Renders the multi-column <see cref="DataTableSortMenu{TItem}"/> in the toolbar when at least
    /// one column is sortable. Off by default, so the default shadcn header-menu-only table stays
    /// unchanged.
    /// </summary>
    [Parameter]
    public bool ShowSortMenu { get; set; }

    /// <summary>
    /// Keeps the header row visible while the rows scroll. Pair it with <see cref="MaxHeight"/> for
    /// an internal scroll container, or leave <see cref="MaxHeight"/> unset when an ancestor scrolls.
    /// Off by default, so a plain table renders exactly as before.
    /// </summary>
    [Parameter]
    public bool StickyHeader { get; set; }

    /// <summary>
    /// Maximum height of the table's own scroll container, in CSS pixels. A positive value makes the
    /// wrapper scroll vertically and horizontally, which <see cref="StickyHeader"/> and
    /// <see cref="Virtualize"/> can use without an external scroll ancestor.
    /// </summary>
    [Parameter]
    public double? MaxHeight { get; set; }

    private string EffectiveColumnPickerLabel => ColumnPickerLabel ?? ShadcnLocalizer.Get("View");

    private string? Classes => MergeClass("w-full");

    /// <summary>
    /// Optional custom controls rendered at the start of the toolbar (for example page-specific
    /// filters that have no column representation). The toolbar is rendered even when every
    /// built-in filter surface and action is off as long as this fragment is supplied.
    /// </summary>
    [Parameter]
    public RenderFragment? ToolbarContent { get; set; }

    private bool HasInternalScroll => MaxHeight is > 0d;

    private bool HasScrollContainer => HasInternalScroll || StickyHeader;

    private string? ScrollStyle => HasInternalScroll
        ? "max-height: " + MaxHeight!.Value.ToString(CultureInfo.InvariantCulture) + "px"
        : null;

    private string? StickyHeaderClass => StickyHeader ? "sticky top-0 z-20 bg-background" : null;

    /// <summary>Whether any filter surface renders in the toolbar's leading container.</summary>
    private bool HasToolbarFilters => ShowGlobalFilter || ShowFilterBar || ShowFilterMenu;

    /// <summary>Whether any trailing toolbar action renders (expand all, add row, sort menu, column picker).</summary>
    private bool HasToolbarActions =>
        ShowExpandAllAction || CanRowEdit || ShowCommandFilter ||
        (ShowSortMenu && HasSortableColumns) || HasFilteredActions || ShowDensityPicker ||
        (ShowColumnPicker && HasHideableColumns);

    private int ActiveFilterCount => DataTableFilterRules.ActiveFilterCount(SnapshotColumnFilters());

    private RenderFragment LoadingContent =>
        LoadingTemplate ?? (builder => builder.AddContent(0, ShadcnLocalizer.Get("Loading")));

    private RenderFragment EmptyContent =>
        EmptyTemplate ?? (builder => builder.AddContent(0, EffectiveEmptyText));

    private bool HasSortableColumns
    {
        get
        {
            foreach (var column in Columns)
            {
                if (IsSortable(column))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Whether the toolbar renders at all. A toolbar with nothing inside it is never emitted, so a
    /// table with every filter surface off and no action does not reserve an empty row.
    /// </summary>
    private bool HasToolbarContent =>
        HasToolbarFilters || ToolbarContent is not null || HasToolbarActions;

    private TableView View => _view ??= BuildView();

    private string EffectiveFilterPlaceholder => FilterPlaceholder ?? ShadcnLocalizer.Get("Filter…");

    private string EffectiveEmptyText => EmptyText ?? ShadcnLocalizer.Get("NoResults");

    private bool CanSelect =>
        Selectable && RowId is not null && SelectionMode != DataTableSelectionMode.None;

    /// <summary>Whether the leading checkbox column is rendered (only in checkbox mode).</summary>
    private bool CanSelectCheckBox => CanSelect && SelectionMode == DataTableSelectionMode.CheckBox;

    /// <summary>Whether a row click can activate the row (select it or raise <see cref="RowClick"/>).</summary>
    private bool IsRowClickable =>
        RowClick.HasDelegate ||
        (CanSelect && SelectionMode is DataTableSelectionMode.Single or DataTableSelectionMode.Multiple) ||
        (HasSplitDetail && RowId is not null);

    private bool CanExpand => HasRowDetail || LoadChildData is not null;

    private bool HasHideableColumns => HideableColumns.Count > 0;

    /// <summary>The effective density (the picker updates it without requiring a parent round-trip).</summary>
    private DataTableDensity EffectiveDensity => _density;

    /// <summary>The <c>data-density</c> marker of the table root.</summary>
    private string DensityName => EffectiveDensity == DataTableDensity.Compact ? "compact" : "default";

    /// <summary>Compact body-cell classes; <c>null</c> at the default density.</summary>
    private static string? DensityCellClass(DataTableDensity density) =>
        density == DataTableDensity.Compact ? "px-2 py-1" : null;

    /// <summary>Compact header classes; <c>null</c> at the default density.</summary>
    private static string? DensityHeaderClass(DataTableDensity density) =>
        density == DataTableDensity.Compact ? "h-8 px-2" : null;

    /// <summary>
    /// The header style: the width plus, at the compact density, the height the shared
    /// <c>cn-table-head</c> class would otherwise keep at <c>h-10</c>. The utility cannot override a
    /// later rule of equal specificity, so the compact height has to be inline.
    /// </summary>
    /// <remarks>
    /// Memoized per column like <see cref="DataTable{TItem}.CellClasses"/>: the row template asks
    /// for the style once per cell, and <see cref="ColumnStyle"/> used to build a
    /// <see cref="System.Text.StringBuilder"/> for every one of them.
    /// </remarks>
    private string? HeaderStyle(DataTableColumn<TItem> column)
    {
        _headerStyles ??= new Dictionary<string, string?>(StringComparer.Ordinal);
        if (_headerStyles.TryGetValue(column.Id, out var cached))
        {
            return cached;
        }

        var style = ColumnStyle(column);
        _headerStyles[column.Id] = style;
        return style;
    }

    /// <summary>The body-cell style: the width plus the compact padding in the same shorthand order.</summary>
    private string? CellStyle(DataTableColumn<TItem> column)
    {
        _cellStyles ??= new Dictionary<string, string?>(StringComparer.Ordinal);
        if (_cellStyles.TryGetValue(column.Id, out var cached))
        {
            return cached;
        }

        var style = ColumnStyle(column);
        _cellStyles[column.Id] = style;
        return style;
    }

    private static string? CombineStyles(string? first, string? second)
    {
        if (string.IsNullOrWhiteSpace(second))
        {
            return first;
        }

        return string.IsNullOrWhiteSpace(first) ? second : first.TrimEnd() + "; " + second;
    }

    /// <summary>How many hideable columns are visible, for the picker counter.</summary>
    private int VisibleHideableColumnCount
    {
        get
        {
            if (_visibleHideableColumnCount is { } cached)
            {
                return cached;
            }

            var visible = 0;
            foreach (var column in Columns)
            {
                if (column.Hideable && !_hiddenColumns.Contains(column.Id))
                {
                    visible++;
                }
            }

            _visibleHideableColumnCount = visible;
            return visible;
        }
    }

    /// <summary>The "Showing X of Y" counter of the column picker.</summary>
    private string ColumnPickerCounter => ShadcnLocalizer.Format(
        "Showing {0} of {1}",
        VisibleHideableColumnCount,
        HideableColumns.Count);

    /// <summary>The columns in the current (reorderable) order.</summary>
    private IReadOnlyList<DataTableColumn<TItem>> OrderedColumns
    {
        get
        {
            if (_orderedColumns is { } cached)
            {
                return cached;
            }

            var order = State is null ? ColumnOrder ?? _columnOrder : _columnOrder;
            if (order.Count == 0)
            {
                _orderedColumns = Columns;
                return Columns;
            }

            var byId = new Dictionary<string, DataTableColumn<TItem>>(StringComparer.Ordinal);
            foreach (var column in Columns)
            {
                byId[column.Id] = column;
            }

            var ordered = new List<DataTableColumn<TItem>>(Columns.Count);
            var added = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in order)
            {
                if (byId.TryGetValue(id, out var column) && added.Add(id))
                {
                    ordered.Add(column);
                }
            }

            foreach (var column in Columns)
            {
                if (added.Add(column.Id))
                {
                    ordered.Add(column);
                }
            }

            _orderedColumns = ordered;
            return ordered;
        }
    }

    /// <summary>
    /// Visible columns in render order: start-pinned columns first, then the unpinned columns, then
    /// the end-pinned columns (the same split TanStack's <c>columnPinning</c> state produces).
    /// </summary>
    /// <remarks>
    /// Memoized for the same reason as the facet lists: the row template asks for the list once per
    /// row, so the unmemoized property rebuilt three lists and re-walked every column of every row
    /// on each render.
    /// </remarks>
    private IReadOnlyList<DataTableColumn<TItem>> VisibleColumns => _visibleColumns ??= BuildVisibleColumns();

    private IReadOnlyList<DataTableColumn<TItem>> BuildVisibleColumns()
    {
        var visible = new List<DataTableColumn<TItem>>(Columns.Count);
        var pinnedStart = new List<DataTableColumn<TItem>>();
        var pinnedEnd = new List<DataTableColumn<TItem>>();
        foreach (var column in OrderedColumns)
        {
            if (_hiddenColumns.Contains(column.Id))
            {
                continue;
            }

            switch (PinningOf(column))
            {
                case DataTableColumnPinning.Start:
                    pinnedStart.Add(column);
                    break;
                case DataTableColumnPinning.End:
                    pinnedEnd.Add(column);
                    break;
                default:
                    visible.Add(column);
                    break;
            }
        }

        if (pinnedStart.Count == 0 && pinnedEnd.Count == 0)
        {
            return visible;
        }

        pinnedStart.AddRange(visible);
        pinnedStart.AddRange(pinnedEnd);
        return pinnedStart;
    }

    /// <summary>The rows as a collection: <c>Virtualize.Items</c> takes <see cref="ICollection{T}"/>.</summary>
    private ICollection<DataTableRowView> VirtualRows =>
        View.DisplayRows as ICollection<DataTableRowView> ?? View.DisplayRows.ToList();

    private IReadOnlyList<DataTableColumn<TItem>> HideableColumns
    {
        get
        {
            if (_hideableColumns is { } cached)
            {
                return cached;
            }

            var hideable = new List<DataTableColumn<TItem>>();
            foreach (var column in Columns)
            {
                if (column.Hideable)
                {
                    hideable.Add(column);
                }
            }

            _hideableColumns = hideable;
            return hideable;
        }
    }

    /// <summary>The hideable columns in the current display order, for the picker list and its drag order.</summary>
    private IReadOnlyList<DataTableColumn<TItem>> OrderedHideableColumns
    {
        get
        {
            if (_orderedHideableColumns is { } cached)
            {
                return cached;
            }

            var hideable = new List<DataTableColumn<TItem>>();
            foreach (var column in OrderedColumns)
            {
                if (column.Hideable)
                {
                    hideable.Add(column);
                }
            }

            _orderedHideableColumns = hideable;
            return hideable;
        }
    }

    /// <summary>The grouping state: an applied <see cref="DataTableState"/> wins over the parameter.</summary>
    private IReadOnlyList<string>? EffectiveGrouping => _stateGrouping ?? Grouping;

    /// <summary>The grouping columns resolved from <see cref="EffectiveGrouping"/>, outer level first.</summary>
    private IReadOnlyList<DataTableColumn<TItem>> GroupColumns
    {
        get
        {
            var grouping = EffectiveGrouping;
            if (grouping is null || grouping.Count == 0)
            {
                return Array.Empty<DataTableColumn<TItem>>();
            }

            var columns = new List<DataTableColumn<TItem>>(grouping.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in grouping)
            {
                if (!seen.Add(id))
                {
                    continue;
                }

                var column = FindColumn(id);
                if (column is not null && (column.GroupKey is not null || column.SortKey is not null))
                {
                    columns.Add(column);
                }
            }

            return columns;
        }
    }

    /// <summary>
    /// The number of cells a spanning row occupies. It counts <see cref="RenderedColumns"/>, so a
    /// virtualized column window keeps every <c>colspan</c> exactly one rendered table wide.
    /// </summary>
    private int ColumnCount =>
        RenderedColumns.Count + (CanSelectCheckBox ? 1 : 0) + (CanExpand ? 1 : 0) +
        (CanRowEdit ? 1 : 0) + (CanRowActions ? 1 : 0);

    private string PageSizeValue => _pageSize.ToString(CultureInfo.InvariantCulture);

    private string PageInfo => ShadcnLocalizer.Format("PageOf", View.Page, View.PageCount);

    private bool EffectiveServerHasMore =>
        _infiniteHasMoreOverride ??
        (_nextCursor is not null ||
         (EffectiveTotalCount is { } total ? Items.Count < total : true));

    private bool HasMoreInfinite =>
        InfiniteScroll && (IsServerMode ? EffectiveServerHasMore : View.HasMore);

    /// <summary>
    /// Loads the next infinite-scroll page: in <see cref="LoadData"/> mode it raises one append
    /// request with the stored cursor; otherwise it reveals the next <see cref="PageSize"/> rows.
    /// </summary>
    public async Task LoadMoreAsync()
    {
        if (!InfiniteScroll || _infiniteLoading)
        {
            return;
        }

        if (IsServerMode)
        {
            _infiniteLoading = true;
            StateHasChanged();
            try
            {
                var args = CreateLoadDataArgs(append: true, cursor: _nextCursor);
                await LoadData.InvokeAsync(args);
                if (args.TotalCount is { } total)
                {
                    _loadedTotalCount = total;
                }

                _nextCursor = args.NextCursor;
                _infiniteHasMoreOverride = args.HasMore;
            }
            finally
            {
                _infiniteLoading = false;
                Invalidate();
                StateHasChanged();
            }

            return;
        }

        if (!View.HasMore)
        {
            return;
        }

        _infinitePages++;
        Invalidate();
        StateHasChanged();
        await Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // A parent render hands over the same parameter instances on an unrelated re-render; only
        // a new data/state instance may drop the memoized view. A consumer that mutates Items in
        // place calls Refresh().
        var viewKey = new ViewKey(
            Items,
            Columns,
            ColumnOrder,
            Grouping,
            State,
            SelectedIds,
            ExpandedRowIds,
            PageSize,
            GlobalFilter,
            Sorting,
            DefaultSorting,
            ManualPagination,
            ManualSorting,
            ManualFiltering,
            PageCount,
            RowCount,
            ShowGroupFooter,
            Selectable,
            RowId,
            Density);
        var invalidate = !viewKey.Equals(_viewKey);
        _viewKey = viewKey;

        if (!ReferenceEquals(_columnsSnapshot, Columns))
        {
            _columnsSnapshot = Columns;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var column in Columns)
            {
                ids.Add(column.Id);
            }

            _hiddenColumns.RemoveWhere(id => !ids.Contains(id));
            foreach (var column in Columns)
            {
                if (!column.Visible)
                {
                    _hiddenColumns.Add(column.Id);
                }
            }

            foreach (var id in _columnPinning.Keys.Where(id => !ids.Contains(id)).ToList())
            {
                _columnPinning.Remove(id);
            }

            foreach (var column in Columns)
            {
                if (!_columnPinning.ContainsKey(column.Id))
                {
                    _columnPinning[column.Id] = State?.ColumnPinning is null
                        ? column.Pinning
                        : DataTableColumnPinning.None;
                }
                else if (State?.ColumnPinning is null && column.Pinning != DataTableColumnPinning.None)
                {
                    _columnPinning[column.Id] = column.Pinning;
                }
            }

            _sortingSnapshot = null;
            _defaultSortingSnapshot = null;
            var normalized = NormalizeSorting(_sorting);
            _sorting.Clear();
            _sorting.AddRange(normalized);
            foreach (var column in Columns)
            {
                if (column.EffectiveFilterKind != DataTableColumnFilterKind.Text)
                {
                    _columnFilterText.Remove(column.Id);
                }

                if (column.EffectiveFilterKind != DataTableColumnFilterKind.Faceted)
                {
                    _facetFilters.Remove(column.Id);
                }
            }

            foreach (var id in _columnFilterText.Keys.Where(id => !ids.Contains(id)).ToList())
            {
                _columnFilterText.Remove(id);
            }

            foreach (var id in _facetFilters.Keys.Where(id => !ids.Contains(id)).ToList())
            {
                _facetFilters.Remove(id);
            }

            foreach (var id in _advancedFilters.Keys.Where(id => !ids.Contains(id)).ToList())
            {
                _advancedFilters.Remove(id);
            }
        }

        NormalizeColumnOrder();
        TrackColumnWindow();
        UpdateActions();

        if (_densitySnapshot != Density)
        {
            _densitySnapshot = Density;
            _density = Density;
        }

        if (State is null && _pageSizeParameter != PageSize)
        {
            _pageSizeParameter = PageSize;
            _pageSize = Math.Max(1, PageSize);
            _page = 1;
        }
        else
        {
            _pageSizeParameter = PageSize;
        }

        if (State is null && !ReferenceEquals(_sortingSnapshot, Sorting))
        {
            _sortingSnapshot = Sorting;
            _sorting.Clear();
            if (Sorting is not null)
            {
                _sorting.AddRange(NormalizeSorting(Sorting));
            }
        }
        else if (State is null && Sorting is null && !ReferenceEquals(_defaultSortingSnapshot, DefaultSorting))
        {
            _defaultSortingSnapshot = DefaultSorting;
            if (DefaultSorting is not null)
            {
                _sorting.Clear();
                _sorting.AddRange(NormalizeSorting(DefaultSorting));
            }
        }

        if (State is null && !ReferenceEquals(_selectedSnapshot, SelectedIds))
        {
            _selectedSnapshot = SelectedIds;
            _selected.Clear();
            if (SelectedIds is not null)
            {
                _selected.UnionWith(SelectedIds);
            }
        }

        if (State is null && !ReferenceEquals(_expandedSnapshot, ExpandedRowIds))
        {
            _expandedSnapshot = ExpandedRowIds;
            _expandedRows.Clear();
            if (ExpandedRowIds is not null)
            {
                _expandedRows.UnionWith(ExpandedRowIds);
            }
        }

        if (State is null && GlobalFilter is not null && !string.Equals(GlobalFilter, _filter, StringComparison.Ordinal))
        {
            _filter = GlobalFilter;
        }

        if (!ReferenceEquals(_stateSnapshot, State))
        {
            _stateSnapshot = State;
            if (State is not null)
            {
                ApplyState(State);
            }
        }

        if (invalidate)
        {
            Invalidate();
        }

        SyncPinnedRowParameters();
        SyncDetailPanelWidth();
        TrackChildDataSource();
        TrackDetailDataSource();
        ApplyExpandAllParameter();
    }

    /// <summary>
    /// Drops the memoized view, facet counts, class/style caches and footer aggregates. Call it after
    /// mutating <see cref="Items"/> (or a column definition) in place; a new list instance
    /// invalidates the view automatically.
    /// </summary>
    public void Refresh()
    {
        Invalidate();
        StateHasChanged();
    }

    /// <summary>
    /// Copies a <see cref="DataTableState"/> into the internal state. The state is authoritative:
    /// page size, sorting, filters (including operators and advanced groups), hidden columns, column
    /// order, widths, the global filter, grouping, selection and expansion all come from it. Unknown
    /// column ids are ignored, so a persisted state survives a changed column set.
    /// </summary>
    private void ApplyState(DataTableState state)
    {
        _pageSize = Math.Max(1, state.PageSize);
        _page = Math.Max(1, state.PageIndex + 1);

        _sorting.Clear();
        _sorting.AddRange(NormalizeSorting(state.Sorting));

        _hiddenColumns.Clear();
        foreach (var id in state.HiddenColumns)
        {
            if (FindColumn(id) is not null)
            {
                _hiddenColumns.Add(id);
            }
        }

        _columnOrder = new List<string>();
        foreach (var id in state.ColumnOrder)
        {
            if (FindColumn(id) is not null)
            {
                _columnOrder.Add(id);
            }
        }

        _columnWidths.Clear();
        foreach (var entry in state.ColumnWidths)
        {
            if (FindColumn(entry.Key) is not null && double.IsFinite(entry.Value))
            {
                _columnWidths[entry.Key] = entry.Value;
            }
        }

        ApplyColumnPinning(state.ColumnPinning);

        _filter = state.GlobalFilter ?? string.Empty;
        _stateGrouping = state.Grouping;

        SetColumnFilters(state.ColumnFilters);

        _selected.Clear();
        if (state.SelectedIds is { } selected)
        {
            _selected.UnionWith(selected);
        }
        else if (SelectedIds is { } selectedParameter)
        {
            _selected.UnionWith(selectedParameter);
        }

        _expandedRows.Clear();
        if (state.ExpandedRowIds is { } expanded)
        {
            _expandedRows.UnionWith(expanded);
        }
        else if (ExpandedRowIds is { } expandedParameter)
        {
            _expandedRows.UnionWith(expandedParameter);
        }

        _pinnedRows.Clear();
        if (state.PinnedRowIds is { } pinned)
        {
            _pinnedRows.UnionWith(pinned);
        }
        else if (PinnedRowIds is { } pinnedParameter)
        {
            _pinnedRows.UnionWith(pinnedParameter);
        }

        _pinnedBottomRows.Clear();
        if (state.PinnedBottomRowIds is { } pinnedBottom)
        {
            _pinnedBottomRows.UnionWith(pinnedBottom);
        }
        else if (PinnedBottomRowIds is { } pinnedBottomParameter)
        {
            _pinnedBottomRows.UnionWith(pinnedBottomParameter);
        }

        NormalizeColumnOrder();
        Invalidate();
    }

    /// <summary>
    /// The current complete state. Call it after an action, or store the value
    /// <see cref="StateChanged"/> reports; the result can be passed back through
    /// <see cref="State"/> or <see cref="LoadState"/>.
    /// </summary>
    /// <returns>An immutable snapshot of sorting, filters, pagination, visibility, order, widths and global filter.</returns>
    public DataTableState GetState() => new()
    {
        Sorting = SnapshotSorting(),
        ColumnFilters = SnapshotColumnFilters(),
        PageIndex = Math.Max(0, _page - 1),
        PageSize = _pageSize,
        HiddenColumns = _hiddenColumns.OrderBy(id => id, StringComparer.Ordinal).ToList(),
        ColumnOrder = _columnOrder.ToList(),
        ColumnPinning = SnapshotColumnPinning(),
        ColumnWidths = SnapshotColumnWidths(),
        GlobalFilter = _filter.Length == 0 ? null : _filter,
        Grouping = EffectiveGrouping?.ToList(),
        ExpandedRowIds = _expandedRows.OrderBy(id => id, StringComparer.Ordinal).ToList(),
        SelectedIds = _selected.OrderBy(id => id, StringComparer.Ordinal).ToList(),
        PinnedRowIds = _pinnedRows.OrderBy(id => id, StringComparer.Ordinal).ToList(),
        PinnedBottomRowIds = _pinnedBottomRows.OrderBy(id => id, StringComparer.Ordinal).ToList(),
    };

    /// <summary>
    /// Applies a state handed over programmatically (for example a user-preference row loaded after
    /// the first render). Unlike <see cref="State"/> this does not have to be a parameter; the
    /// method raises the matching <c>LoadData</c> request and re-renders. It does not echo the state
    /// back through <see cref="StateChanged"/>, so a handler cannot start a feedback loop.
    /// </summary>
    /// <param name="state">The state to apply; it must not be <c>null</c>.</param>
    /// <returns>A task that completes after the state is applied and the server request ran.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is <c>null</c>.</exception>
    public async Task LoadState(DataTableState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        ApplyState(state);
        _stateSnapshot = State;
        StateHasChanged();
        await RequestLoadDataAsync();
    }

    /// <summary>
    /// Raises <see cref="StateChanged"/> with <see cref="GetState"/> when a handler is attached and
    /// then runs <see cref="SaveSettings"/>.
    /// </summary>
    private async Task RaiseStateChangedAsync()
    {
        var state = GetState();
        if (StateChanged.HasDelegate)
        {
            await StateChanged.InvokeAsync(state);
        }

        await SaveSettingsAsync(state);
    }

    private void NormalizeColumnOrder()
    {
        if (State is null && !ReferenceEquals(_columnOrderSnapshot, ColumnOrder))
        {
            _columnOrderSnapshot = ColumnOrder;
            if (ColumnOrder is not null)
            {
                _columnOrder = new List<string>(ColumnOrder);
            }
        }

        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in Columns)
        {
            known.Add(column.Id);
        }

        var normalized = new List<string>(Columns.Count);
        var added = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in _columnOrder)
        {
            if (known.Contains(id) && added.Add(id))
            {
                normalized.Add(id);
            }
        }

        foreach (var column in Columns)
        {
            if (added.Add(column.Id))
            {
                normalized.Add(column.Id);
            }
        }

        _columnOrder = normalized;
    }

    private TableView BuildView()
    {
        var serverMode = IsServerMode;
        var term = _filter.Trim();
        var filtered = new List<TItem>();
        foreach (var item in Items)
        {
            if (!ManualFiltering && !serverMode)
            {
                if (!MatchesGlobalFilter(item, term) || !MatchesColumnFilters(item, skipColumnId: null))
                {
                    continue;
                }
            }

            filtered.Add(item);
        }

        var ordered = ManualSorting || serverMode ? filtered : SortItems(filtered);

        var leaves = new List<DataTableLeaf>(ordered.Count);
        for (var index = 0; index < ordered.Count; index++)
        {
            var item = ordered[index];
            var rowId = GetRowId(item);
            leaves.Add(new DataTableLeaf(item, rowId, RowKey(rowId, index)));
        }

        var consumedPinned = new HashSet<string>(StringComparer.Ordinal);
        var pinnedTopRows = BuildPinnedRows(_pinnedRows, leaves, consumedPinned, exclude: null);
        var pinnedBottomRows = BuildPinnedRows(_pinnedBottomRows, leaves, consumedPinned, exclude: _pinnedRows);
        var normalLeaves = new List<DataTableLeaf>(leaves.Count);
        foreach (var leaf in leaves)
        {
            if (leaf.RowId is null || !consumedPinned.Contains(leaf.RowId))
            {
                normalLeaves.Add(leaf);
            }
        }

        var groupColumns = GroupColumns;
        var roots = groupColumns.Count == 0
            ? normalLeaves.Select(leaf => new DataTableRowRoot(leaf.Key, leaf, Array.Empty<DataTableRowRoot>(), false, string.Empty, 1, 0)).ToList()
            : BuildGroupRoots(normalLeaves, groupColumns, 0, string.Empty);

        IReadOnlyList<DataTableRowRoot> pageRoots;
        bool hasMore = false;
        int pageCount;
        int page;
        if (InfiniteScroll && !ManualPagination && !serverMode)
        {
            var limit = Math.Max(1, _infinitePages) * _pageSize;
            pageRoots = roots.Take(limit).ToList();
            hasMore = roots.Count > pageRoots.Count;
            pageCount = 1;
            page = 1;
        }
        else
        {
            pageCount = ResolvePageCount(roots.Count);
            page = Math.Clamp(_page, 1, pageCount);
            if (ManualPagination || serverMode)
            {
                // The consumer already handed over exactly one page of rows.
                pageRoots = roots;
            }
            else
            {
                var sliced = new List<DataTableRowRoot>(_pageSize);
                for (var index = (page - 1) * _pageSize; index < roots.Count && sliced.Count < _pageSize; index++)
                {
                    sliced.Add(roots[index]);
                }

                pageRoots = sliced;
            }
        }

        var displayRows = new List<DataTableRowView>();
        foreach (var root in pageRoots)
        {
            Flatten(root, displayRows);
        }

        var pageRowIds = new List<string>();
        var selectedOnPage = 0;
        foreach (var row in displayRows)
        {
            if (row is not DataTableItemRow itemRow || itemRow.Leaf.RowId is null)
            {
                continue;
            }

            pageRowIds.Add(itemRow.Leaf.RowId);
            if (_selected.Contains(itemRow.Leaf.RowId))
            {
                selectedOnPage++;
            }
        }

        var filteredRowIds = new List<string>(leaves.Count);
        var selectedTotal = 0;
        foreach (var leaf in leaves)
        {
            if (leaf.RowId is null)
            {
                continue;
            }

            filteredRowIds.Add(leaf.RowId);
            if (_selected.Contains(leaf.RowId))
            {
                selectedTotal++;
            }
        }

        var filteredCount = serverMode
            ? EffectiveTotalCount ?? Items.Count
            : ManualPagination ? RowCount ?? Items.Count : filtered.Count;

        return new TableView(
            displayRows,
            page,
            pageCount,
            pageRowIds,
            filteredCount,
            selectedTotal,
            pageRowIds.Count > 0 && selectedOnPage == pageRowIds.Count,
            selectedOnPage > 0 && selectedOnPage < pageRowIds.Count,
            filteredRowIds.Count > 0 && selectedTotal == filteredRowIds.Count,
            selectedTotal > 0 && selectedTotal < filteredRowIds.Count,
            filteredRowIds,
            ordered,
            CollectPageItems(pageRoots),
            hasMore,
            pinnedTopRows,
            pinnedBottomRows);
    }

    private int ResolvePageCount(int rootCount)
    {
        if (IsServerMode)
        {
            // Server mode trusts the reported total; without one the current page is the last
            // page, so the footer neither invents pages nor lets the user page past the known data.
            var total = EffectiveTotalCount;
            return total is >= 0
                ? Math.Max(1, (int)Math.Ceiling(total.Value / (double)_pageSize))
                : Math.Max(1, _page);
        }

        if (ManualPagination)
        {
            if (PageCount is > 0)
            {
                return PageCount.Value;
            }

            if (RowCount is > 0)
            {
                return Math.Max(1, (int)Math.Ceiling(RowCount.Value / (double)_pageSize));
            }

            return 1;
        }

        return Math.Max(1, (int)Math.Ceiling(rootCount / (double)_pageSize));
    }

    private IReadOnlyList<DataTableRowRoot> BuildGroupRoots(
        IReadOnlyList<DataTableLeaf> leaves,
        IReadOnlyList<DataTableColumn<TItem>> groupColumns,
        int level,
        string path)
    {
        if (level >= groupColumns.Count)
        {
            return leaves
                .Select(leaf => new DataTableRowRoot(leaf.Key, leaf, Array.Empty<DataTableRowRoot>(), false, string.Empty, 1, level))
                .ToList();
        }

        var column = groupColumns[level];
        var groups = new Dictionary<string, List<DataTableLeaf>>(StringComparer.Ordinal);
        foreach (var leaf in leaves)
        {
            var label = GroupKeyValue(column, leaf.Item);
            if (!groups.TryGetValue(label, out var group))
            {
                group = new List<DataTableLeaf>();
                groups.Add(label, group);
            }

            group.Add(leaf);
        }

        var labels = groups.Keys
            .OrderBy(label => label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(label => label, StringComparer.Ordinal)
            .ToList();

        var roots = new List<DataTableRowRoot>(labels.Count);
        foreach (var label in labels)
        {
            var group = groups[label];
            var groupPath = path.Length == 0 ? label : path + "\u001f" + label;
            var children = BuildGroupRoots(group, groupColumns, level + 1, groupPath);
            roots.Add(new DataTableRowRoot(groupPath, null, children, true, label, group.Count, level));
        }

        return roots;
    }

    private void Flatten(DataTableRowRoot root, List<DataTableRowView> rows)
    {
        if (!root.IsGroup)
        {
            rows.Add(new DataTableItemRow(root.Leaf!, root.Depth));
            return;
        }

        var collapsed = _collapsedGroups.Contains(root.Key);
        rows.Add(new DataTableGroupRow(root.Key, root.Label, root.Count, root.Depth, collapsed));
        if (collapsed)
        {
            return;
        }

        foreach (var child in root.Children)
        {
            Flatten(child, rows);
        }

        if (ShowGroupFooter)
        {
            var items = new List<TItem>();
            CollectRootItems(root, items);
            rows.Add(new DataTableGroupFooterRow(root.Key, root.Label, items, root.Depth));
        }
    }

    private static string GroupKeyValue(DataTableColumn<TItem> column, TItem item) =>
        column.GroupKey?.Invoke(item) ?? column.SortKey?.Invoke(item)?.ToString() ?? string.Empty;

    private List<TItem> SortItems(List<TItem> items)
    {
        var descriptors = new List<(Func<TItem, IComparable?> Key, DataTableSortDirection Direction, IComparer<IComparable?> Comparer)>();
        foreach (var descriptor in _sorting)
        {
            if (descriptor.Direction == DataTableSortDirection.None)
            {
                continue;
            }

            var column = FindColumn(descriptor.ColumnId);
            if (column?.SortKey is null)
            {
                continue;
            }

            descriptors.Add((
                column.SortKey,
                descriptor.Direction,
                column.SortComparer ?? DataTableValueComparer.Instance));
        }

        if (descriptors.Count == 0)
        {
            return items;
        }

        var indexed = new List<(TItem Item, IComparable?[] Keys, int Index)>(items.Count);
        for (var index = 0; index < items.Count; index++)
        {
            var keys = new IComparable?[descriptors.Count];
            for (var keyIndex = 0; keyIndex < descriptors.Count; keyIndex++)
            {
                keys[keyIndex] = descriptors[keyIndex].Key(items[index]);
            }

            indexed.Add((items[index], keys, index));
        }

        // OrderBy/ThenBy are stable; ThenBy(index) makes that explicit even if a future runtime
        // changed the guarantee (TanStack's sorted row model keeps ties in data order too).
        IOrderedEnumerable<(TItem Item, IComparable?[] Keys, int Index)>? sorted = null;
        for (var index = 0; index < descriptors.Count; index++)
        {
            var keyIndex = index;
            var comparer = descriptors[index].Comparer;
            sorted = sorted is null
                ? descriptors[index].Direction == DataTableSortDirection.Ascending
                    ? indexed.OrderBy(entry => entry.Keys[keyIndex], comparer)
                    : indexed.OrderByDescending(entry => entry.Keys[keyIndex], comparer)
                : descriptors[index].Direction == DataTableSortDirection.Ascending
                    ? sorted.ThenBy(entry => entry.Keys[keyIndex], comparer)
                    : sorted.ThenByDescending(entry => entry.Keys[keyIndex], comparer);
        }

        return sorted!
            .ThenBy(entry => entry.Index)
            .Select(entry => entry.Item)
            .ToList();
    }

    private bool HasHeaderMenu(DataTableColumn<TItem> column) => IsSortable(column) || column.Hideable;

    private bool IsSortable(DataTableColumn<TItem> column) =>
        column.Sortable &&
        (column.SortKey is not null || ((IsServerMode || ManualSorting) && column.SortExpression is not null));

    private List<DataTableSortDescriptor> NormalizeSorting(IEnumerable<DataTableSortDescriptor>? descriptors)
    {
        var result = new List<DataTableSortDescriptor>();
        if (descriptors is null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var descriptor in descriptors)
        {
            if (descriptor.Direction == DataTableSortDirection.None)
            {
                continue;
            }

            var column = FindColumn(descriptor.ColumnId);
            if (column is null || !IsSortable(column) || !seen.Add(column.Id))
            {
                continue;
            }

            result.Add(descriptor);
        }

        return result;
    }

    private bool IsColumnVisible(DataTableColumn<TItem> column) => !_hiddenColumns.Contains(column.Id);

    private DataTableSortDirection? SortDirectionFor(DataTableColumn<TItem> column)
    {
        foreach (var descriptor in _sorting)
        {
            if (string.Equals(descriptor.ColumnId, column.Id, StringComparison.Ordinal))
            {
                return descriptor.Direction;
            }
        }

        return null;
    }

    private int SortPriorityFor(DataTableColumn<TItem> column)
    {
        if (_sorting.Count < 2)
        {
            return 0;
        }

        for (var index = 0; index < _sorting.Count; index++)
        {
            if (string.Equals(_sorting[index].ColumnId, column.Id, StringComparison.Ordinal))
            {
                return index + 1;
            }
        }

        return 0;
    }

    private string? AriaSortFor(DataTableColumn<TItem> column) =>
        SortDirectionFor(column) switch
        {
            DataTableSortDirection.Ascending => "ascending",
            DataTableSortDirection.Descending => "descending",
            _ => null,
        };

    private static readonly RenderFragment NoContent = _ => { };

    private static RenderFragment HeaderContent(DataTableColumn<TItem> column) =>
        column.HeaderTemplate ?? BuildHeader(column);

    private static RenderFragment BuildHeader(DataTableColumn<TItem> column) =>
        builder => builder.AddContent(0, column.Header);

    private static RenderFragment CellContent(DataTableColumn<TItem> column, TItem item) =>
        column.Cell?.Invoke(item)
        ?? (column.Type is null
            ? NoContent
            : (RenderFragment)(builder => BuildDefaultCell(builder, column, item)));

    private string? GetRowId(TItem item)
    {
        var rowId = RowId;
        if (rowId is null)
        {
            return null;
        }

        var id = rowId(item);
        return string.IsNullOrEmpty(id) ? null : id;
    }

    private static string RowKey(string? id, int index) =>
        id ?? "row-" + index.ToString(CultureInfo.InvariantCulture);

    private static string SizeValue(int size) => size.ToString(CultureInfo.InvariantCulture);

    private DataTableColumn<TItem>? FindColumn(string id)
    {
        foreach (var column in Columns)
        {
            if (string.Equals(column.Id, id, StringComparison.Ordinal))
            {
                return column;
            }
        }

        return null;
    }

    /// <summary>
    /// Applies the Asc/Desc menu item of the shadcn <c>DataTableColumnHeader</c>: the column replaces
    /// the whole sorting state with one descriptor in the chosen direction (TanStack's
    /// <c>toggleSorting(false)</c>/<c>toggleSorting(true)</c>).
    /// </summary>
    private async Task SetSortAsync(DataTableColumn<TItem> column, DataTableSortDirection direction)
    {
        if (!IsSortable(column) || direction == DataTableSortDirection.None)
        {
            return;
        }

        await SetSortingAsync(new[] { new DataTableSortDescriptor(column.Id, direction) });
    }

    /// <summary>
    /// Replaces the complete sorting state. Descriptors for unknown or non-sortable columns,
    /// duplicates and <see cref="DataTableSortDirection.None"/> entries are ignored. The page
    /// resets to the first one, <see cref="SortingChanged"/> and <see cref="StateChanged"/> fire and
    /// the server request (when configured) runs once.
    /// </summary>
    /// <param name="descriptors">The new sort descriptors, primary key first.</param>
    public async Task SetSortingAsync(IReadOnlyList<DataTableSortDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);
        var next = NormalizeSorting(descriptors);
        if (SortingEquals(_sorting, next))
        {
            return;
        }

        _sorting.Clear();
        _sorting.AddRange(next);
        Invalidate();
        StateHasChanged();
        await ResetPageAsync();
        await SortingChanged.InvokeAsync(SnapshotSorting());
        await RequestLoadDataAsync();
        await RaiseStateChangedAsync();
    }

    private static bool SortingEquals(
        IReadOnlyList<DataTableSortDescriptor> left,
        IReadOnlyList<DataTableSortDescriptor> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (left[index].Direction != right[index].Direction ||
                !string.Equals(left[index].ColumnId, right[index].ColumnId, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private IReadOnlyList<DataTableSortDescriptor> SnapshotSorting() =>
        _sorting
            .Where(descriptor => descriptor.Direction != DataTableSortDirection.None)
            .ToList();

    private async Task ResetPageAsync()
    {
        var pageChanged = _page != 1;
        var infiniteChanged = _infinitePages != 1;
        _page = 1;
        _infinitePages = 1;
        if (!pageChanged && !infiniteChanged)
        {
            return;
        }

        if (infiniteChanged)
        {
            _nextCursor = null;
            _infiniteHasMoreOverride = null;
        }

        Invalidate();
        if (pageChanged)
        {
            await PaginationChanged.InvokeAsync(new DataTablePaginationState(0, _pageSize));
        }
    }

    private async Task OnGlobalFilterChangedAsync(string? value)
    {
        var next = value ?? string.Empty;
        if (string.Equals(_filter, next, StringComparison.Ordinal))
        {
            return;
        }

        _filter = next;
        Invalidate();
        await ResetPageAsync();
        await GlobalFilterChanged.InvokeAsync(_filter);
        await RequestLoadDataAsync();
        await RaiseStateChangedAsync();
    }

    private async Task OnPageSizeChangedAsync(string? value)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) || size < 1)
        {
            return;
        }

        if (size == _pageSize)
        {
            return;
        }

        _pageSize = size;
        _page = 1;
        Invalidate();
        await PaginationChanged.InvokeAsync(new DataTablePaginationState(0, _pageSize));
        await RequestLoadDataAsync();
        await RaiseStateChangedAsync();
    }

    private async Task GoToPageAsync(int page)
    {
        var next = Math.Clamp(page, 1, View.PageCount);
        if (next == _page)
        {
            return;
        }

        _page = next;
        Invalidate();
        await PaginationChanged.InvokeAsync(new DataTablePaginationState(next - 1, _pageSize));
        await RequestLoadDataAsync();
        await RaiseStateChangedAsync();
    }

    private async Task SetColumnVisibleAsync(DataTableColumn<TItem> column, bool visible)
    {
        if (!column.Hideable)
        {
            return;
        }

        var changed = visible
            ? _hiddenColumns.Remove(column.Id)
            : _hiddenColumns.Add(column.Id);
        if (!changed)
        {
            return;
        }

        Invalidate();
        await RaiseStateChangedAsync();
    }

    private bool CanExpandRow(TItem item) => CanExpand && (RowCanExpand?.Invoke(item) ?? true);

    private static string ExpansionKey(DataTableLeaf leaf) => leaf.RowId ?? leaf.Key;

    private bool IsRowExpanded(DataTableLeaf leaf) => _expandedRows.Contains(ExpansionKey(leaf));

    private async Task ToggleRowExpandedAsync(DataTableLeaf leaf)
    {
        var key = ExpansionKey(leaf);
        if (HasSplitDetail)
        {
            if (_expandedRows.Contains(key))
            {
                if (_expandedRows.Remove(key))
                {
                    Invalidate();
                    await ExpandedRowIdsChanged.InvokeAsync(new HashSet<string>(_expandedRows, StringComparer.Ordinal));
                    await RaiseStateChangedAsync();
                }
            }
            else
            {
                await SetSplitDetailAsync(leaf);
            }

            return;
        }

        if (_expandedRows.Add(key))
        {
            EnsureDetailLoaded(leaf);
        }
        else
        {
            _expandedRows.Remove(key);
            if (string.Equals(_detailSheetKey, key, StringComparison.Ordinal))
            {
                _detailSheetOpen = false;
            }
        }

        Invalidate();
        await ExpandedRowIdsChanged.InvokeAsync(new HashSet<string>(_expandedRows, StringComparer.Ordinal));
        await RaiseStateChangedAsync();
    }

    private void ToggleGroup(string groupKey)
    {
        if (!_collapsedGroups.Add(groupKey))
        {
            _collapsedGroups.Remove(groupKey);
        }

        Invalidate();
    }

    private void OnColumnDragStart(DataTableColumn<TItem> column) => _dragColumnId = column.Id;

    private void OnColumnDragEnd() => _dragColumnId = null;

    /// <summary>
    /// Moves one column in front of another by id (the programmatic form of a picker/header drag)
    /// and raises <see cref="ColumnOrderChanged"/> plus <see cref="StateChanged"/>.
    /// </summary>
    /// <param name="columnId">The id of the column to move.</param>
    /// <param name="targetColumnId">The id of the column it is inserted before.</param>
    /// <returns>A task that completes after the callbacks ran.</returns>
    public async Task MoveColumnAsync(string columnId, string targetColumnId)
    {
        var source = FindColumn(columnId);
        var target = FindColumn(targetColumnId);
        if (source is null || target is null || string.Equals(columnId, targetColumnId, StringComparison.Ordinal))
        {
            return;
        }

        _dragColumnId = source.Id;
        await MoveColumnAsync(target);
        StateHasChanged();
    }

    private async Task MoveColumnAsync(DataTableColumn<TItem> target)
    {
        var sourceId = _dragColumnId;
        _dragColumnId = null;
        if (sourceId is null || string.Equals(sourceId, target.Id, StringComparison.Ordinal))
        {
            return;
        }

        var order = OrderedColumns.Select(column => column.Id).ToList();
        var sourceIndex = order.IndexOf(sourceId);
        if (sourceIndex < 0 || !order.Contains(target.Id))
        {
            return;
        }

        order.RemoveAt(sourceIndex);
        var targetIndex = order.IndexOf(target.Id);
        order.Insert(targetIndex, sourceId);
        _columnOrder = order;
        Invalidate();
        await ColumnOrderChanged.InvokeAsync(order);
        await RaiseStateChangedAsync();
    }

    private DataTableColumnPinning PinningOf(DataTableColumn<TItem> column) =>
        _columnPinning.TryGetValue(column.Id, out var pinning) ? pinning : column.Pinning;

    /// <summary>The columns not already pinned to <paramref name="pinning"/> (for the View menu).</summary>
    private List<DataTableColumn<TItem>> PinCandidates(DataTableColumnPinning pinning)
    {
        var columns = new List<DataTableColumn<TItem>>();
        foreach (var column in OrderedColumns)
        {
            if (PinningOf(column) != pinning)
            {
                columns.Add(column);
            }
        }

        return columns;
    }

    /// <summary>The currently pinned columns (for the View menu's Unpin submenu).</summary>
    private List<DataTableColumn<TItem>> PinnedCandidates()
    {
        var columns = new List<DataTableColumn<TItem>>();
        foreach (var column in OrderedColumns)
        {
            if (PinningOf(column) != DataTableColumnPinning.None)
            {
                columns.Add(column);
            }
        }

        return columns;
    }

    /// <summary>
    /// Switches between the default and compact density, invalidates the size caches and raises
    /// <see cref="DensityChanged"/>. The parent may keep <see cref="Density"/> bound or rely on the
    /// table's internal state.
    /// </summary>
    public async Task SetDensityAsync(DataTableDensity density)
    {
        if (_density == density)
        {
            return;
        }

        _density = density;
        _cellClasses = null;
        _headerClasses = null;
        Invalidate();
        StateHasChanged();
        await DensityChanged.InvokeAsync(density);
    }

    /// <summary>
    /// Resets the view layout to the column definitions: visibility follows
    /// <see cref="DataTableColumn{TItem}.Visible"/>, order returns to the declared order, pinning
    /// returns to <see cref="DataTableColumn{TItem}.Pinning"/> and resized widths are dropped.
    /// Filters, sorting, paging and selection are left untouched.
    /// </summary>
    public async Task ResetViewAsync()
    {
        var visibilityChanged = false;
        var nextHidden = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in Columns)
        {
            if (!column.Visible && !_hiddenColumns.Contains(column.Id))
            {
                visibilityChanged = true;
            }

            if (!column.Visible)
            {
                nextHidden.Add(column.Id);
            }
        }

        if (visibilityChanged || !nextHidden.SetEquals(_hiddenColumns))
        {
            _hiddenColumns.Clear();
            _hiddenColumns.UnionWith(nextHidden);
            visibilityChanged = true;
        }

        var orderChanged = _columnOrder.Count > 0;
        if (orderChanged)
        {
            _columnOrder.Clear();
            _columnOrderSnapshot = null;
        }

        var widthsChanged = _columnWidths.Count > 0;
        if (widthsChanged)
        {
            _columnWidths.Clear();
            _cellStyles = null;
            _headerStyles = null;
        }

        var densityChanged = _density != Density;
        if (densityChanged)
        {
            _density = Density;
            _cellClasses = null;
            _headerClasses = null;
        }

        var pinningBefore = SnapshotColumnPinning();
        ApplyColumnPinning(null);
        var pinningChanged = !PinningEquals(pinningBefore, SnapshotColumnPinning());

        if (!visibilityChanged && !orderChanged && !widthsChanged && !pinningChanged && !densityChanged)
        {
            return;
        }

        Invalidate();
        StateHasChanged();
        if (orderChanged)
        {
            await ColumnOrderChanged.InvokeAsync(OrderedColumns.Select(column => column.Id).ToList());
        }

        if (widthsChanged)
        {
            await ColumnWidthsChanged.InvokeAsync(SnapshotColumnWidths());
        }

        if (pinningChanged)
        {
            await ColumnPinningChanged.InvokeAsync(SnapshotColumnPinning());
        }

        if (densityChanged)
        {
            await DensityChanged.InvokeAsync(_density);
        }

        await RaiseStateChangedAsync();
    }

    private static bool PinningEquals(DataTableColumnPinningState left, DataTableColumnPinningState right) =>
        left.Start.SequenceEqual(right.Start, StringComparer.Ordinal) &&
        left.End.SequenceEqual(right.End, StringComparer.Ordinal);

    private string? PinnedPosition(DataTableColumn<TItem> column) => PinningOf(column) switch
    {
        DataTableColumnPinning.Start => "start",
        DataTableColumnPinning.End => "end",
        _ => null,
    };

    private string? PinnedClass(DataTableColumn<TItem> column, bool header = false) => PinningOf(column) switch
    {
        DataTableColumnPinning.Start => header ? "sticky start-0 z-30 bg-background" : "sticky start-0 z-10 bg-background",
        DataTableColumnPinning.End => header ? "sticky end-0 z-30 bg-background" : "sticky end-0 z-10 bg-background",
        _ => null,
    };

    private void ApplyColumnPinning(DataTableColumnPinningState? pinning)
    {
        _columnPinning.Clear();
        if (pinning is null)
        {
            foreach (var column in Columns)
            {
                _columnPinning[column.Id] = column.Pinning;
            }

            return;
        }

        var start = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in pinning.Start)
        {
            if (FindColumn(id) is not null && start.Add(id))
            {
                _columnPinning[id] = DataTableColumnPinning.Start;
            }
        }

        var end = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in pinning.End)
        {
            if (FindColumn(id) is not null && !start.Contains(id) && end.Add(id))
            {
                _columnPinning[id] = DataTableColumnPinning.End;
            }
        }

        foreach (var column in Columns)
        {
            if (!_columnPinning.ContainsKey(column.Id))
            {
                _columnPinning[column.Id] = DataTableColumnPinning.None;
            }
        }
    }

    private DataTableColumnPinningState SnapshotColumnPinning()
    {
        var start = new List<string>();
        var end = new List<string>();
        foreach (var column in OrderedColumns)
        {
            switch (PinningOf(column))
            {
                case DataTableColumnPinning.Start:
                    start.Add(column.Id);
                    break;
                case DataTableColumnPinning.End:
                    end.Add(column.Id);
                    break;
            }
        }

        return new DataTableColumnPinningState { Start = start, End = end };
    }

    /// <summary>
    /// Pins, unpins or moves a column to the other pinning side. Unknown ids are ignored; a changed
    /// pinning invalidates the rendered view, raises <see cref="ColumnPinningChanged"/> and
    /// <see cref="StateChanged"/>.
    /// </summary>
    /// <param name="columnId">The id of the column to change.</param>
    /// <param name="pinning">The new pinning side.</param>
    public async Task SetColumnPinningAsync(string columnId, DataTableColumnPinning pinning)
    {
        var column = FindColumn(columnId);
        if (column is null || PinningOf(column) == pinning)
        {
            return;
        }

        _columnPinning[column.Id] = pinning;
        Invalidate();
        StateHasChanged();
        await ColumnPinningChanged.InvokeAsync(SnapshotColumnPinning());
        await RaiseStateChangedAsync();
    }

    private async Task SetRowSelectedAsync(TItem item, bool selected)
    {
        var id = GetRowId(item);
        if (id is null)
        {
            return;
        }

        var changed = selected ? _selected.Add(id) : _selected.Remove(id);
        if (!changed)
        {
            return;
        }

        Invalidate();
        await SelectedIdsChanged.InvokeAsync(new HashSet<string>(_selected, StringComparer.Ordinal));
        await RaiseStateChangedAsync();
    }

    /// <summary>Applies the click selection for the current mode, then raises <see cref="RowClick"/>.</summary>
    private async Task OnRowClickAsync(TItem item, MouseEventArgs? args = null, DataTableLeaf? leaf = null)
    {
        await SelectRowFromClickAsync(item, args);
        if (HasSplitDetail)
        {
            leaf ??= FindLeaf(item);
            if (leaf is not null)
            {
                await SetSplitDetailAsync(leaf);
            }
        }

        if (RowClick.HasDelegate)
        {
            await RowClick.InvokeAsync(item);
        }
    }

    /// <summary>
    /// Single replaces the selection, multiple toggles the row; checkbox mode ignores row clicks.
    /// A shift-click in multiple mode selects the range between the last clicked row and this one.
    /// </summary>
    private async Task SelectRowFromClickAsync(TItem item, MouseEventArgs? args)
    {
        if (!CanSelect)
        {
            return;
        }

        var id = GetRowId(item);
        if (id is null)
        {
            return;
        }

        bool changed;
        switch (SelectionMode)
        {
            case DataTableSelectionMode.Single:
                if (_selected.Count == 1 && _selected.Contains(id))
                {
                    return;
                }

                _selected.Clear();
                _selected.Add(id);
                _selectionAnchorId = id;
                changed = true;
                break;
            case DataTableSelectionMode.Multiple:
                if (args?.ShiftKey == true && _selectionAnchorId is { } anchor &&
                    !string.Equals(anchor, id, StringComparison.Ordinal))
                {
                    changed = SelectRange(anchor, id, select: true);
                }
                else
                {
                    changed = _selected.Remove(id) || _selected.Add(id);
                    _selectionAnchorId = id;
                }

                break;
            default:
                return;
        }

        if (!changed)
        {
            return;
        }

        Invalidate();
        await SelectedIdsChanged.InvokeAsync(new HashSet<string>(_selected, StringComparer.Ordinal));
        await RaiseStateChangedAsync();
    }

    private async Task OnRowDoubleClickAsync(TItem item)
    {
        if (RowDoubleClick.HasDelegate)
        {
            await RowDoubleClick.InvokeAsync(item);
        }
    }

    /// <summary>Enter/Space activate a clickable row, mirroring the mouse click.</summary>
    private async Task OnRowKeyDownAsync(KeyboardEventArgs args, TItem item)
    {
        if (!IsRowClickable)
        {
            return;
        }

        if (string.Equals(args.Key, "Enter", StringComparison.Ordinal) ||
            string.Equals(args.Key, " ", StringComparison.Ordinal) ||
            string.Equals(args.Key, "Space", StringComparison.Ordinal))
        {
            await OnRowClickAsync(item, args: null, FindLeaf(item));
        }
    }

    private async Task OnCellClickAsync(DataTableLeaf leaf, DataTableColumn<TItem> column, MouseEventArgs args)
    {
        if (CellClick.HasDelegate)
        {
            await CellClick.InvokeAsync(new DataTableCellEventArgs<TItem>(leaf.Item, column, args));
        }
    }

    private async Task OnCellContextMenuAsync(DataTableLeaf leaf, DataTableColumn<TItem> column, MouseEventArgs args)
    {
        if (CellContextMenu.HasDelegate)
        {
            await CellContextMenu.InvokeAsync(new DataTableCellEventArgs<TItem>(leaf.Item, column, args));
        }
    }

    /// <summary>
    /// Clears the complete selection and raises <see cref="SelectedIdsChanged"/> with an empty set
    /// (the same source of truth the row and header checkboxes use). The selection action bar of
    /// <see cref="ShowSelectionBar"/> hides on the next render.
    /// </summary>
    /// <returns>A task that completes after the callback and <see cref="StateChanged"/> ran.</returns>
    public async Task ClearSelectionAsync()
    {
        if (_selected.Count == 0)
        {
            return;
        }

        _selected.Clear();
        _selectionAnchorId = null;
        Invalidate();
        StateHasChanged();
        await SelectedIdsChanged.InvokeAsync(new HashSet<string>(StringComparer.Ordinal));
        await RaiseStateChangedAsync();
    }

    /// <summary>
    /// The header checkbox: selects or clears the rows of the current page (TanStack's
    /// <c>toggleAllPageRowsSelected</c>). Rows selected on other pages keep their state.
    /// </summary>
    private async Task TogglePageSelectionAsync()
    {
        var view = View;
        if (view.PageRowIds.Count == 0)
        {
            return;
        }

        var selectAll = !view.AllPageSelected;
        foreach (var id in view.PageRowIds)
        {
            if (selectAll)
            {
                _selected.Add(id);
            }
            else
            {
                _selected.Remove(id);
            }
        }

        Invalidate();
        await SelectedIdsChanged.InvokeAsync(new HashSet<string>(_selected, StringComparer.Ordinal));
        await RaiseStateChangedAsync();
    }

    private sealed record DataTableLeaf(TItem Item, string? RowId, string Key);

    private abstract record DataTableRowView(int Depth);

    private sealed record DataTableItemRow(DataTableLeaf Leaf, int Depth) : DataTableRowView(Depth);

    private sealed record DataTableGroupRow(string GroupKey, string Label, int Count, int Depth, bool Collapsed) : DataTableRowView(Depth);

    private sealed record DataTableGroupFooterRow(
        string GroupKey,
        string Label,
        IReadOnlyList<TItem> Items,
        int Depth) : DataTableRowView(Depth);

    private sealed record DataTableRowRoot(
        string Key,
        DataTableLeaf? Leaf,
        IReadOnlyList<DataTableRowRoot> Children,
        bool IsGroup,
        string Label,
        int Count,
        int Depth);

    /// <summary>
    /// The external parameters that affect the view model. Internal actions (sort, filter, page,
    /// selection) invalidate the view explicitly; this key only catches a parent handing over a new
    /// data/state instance.
    /// </summary>
    private readonly record struct ViewKey(
        object? Items,
        object? Columns,
        object? ColumnOrder,
        object? Grouping,
        object? State,
        object? SelectedIds,
        object? ExpandedRowIds,
        int PageSize,
        string? GlobalFilter,
        object? Sorting,
        object? DefaultSorting,
        bool ManualPagination,
        bool ManualSorting,
        bool ManualFiltering,
        int? PageCount,
        int? RowCount,
        bool ShowGroupFooter,
        bool Selectable,
        object? RowId,
        DataTableDensity Density);

    /// <summary>
    /// The rows visible for the current filter/sort/page plus the counts the footer needs, and the
    /// two item lists exports and aggregates read: every filtered/sorted row
    /// (<see cref="FilteredItems"/>) and the items of the current page (<see cref="PageItems"/>).
    /// In <c>LoadData</c> mode both lists contain exactly the server-supplied <see cref="Items"/>.
    /// </summary>
    private sealed record TableView(
        IReadOnlyList<DataTableRowView> DisplayRows,
        int Page,
        int PageCount,
        IReadOnlyList<string> PageRowIds,
        int FilteredCount,
        int FilteredSelectedCount,
        bool AllPageSelected,
        bool SomePageSelected,
        bool AllFilteredSelected,
        bool SomeFilteredSelected,
        IReadOnlyList<string> FilteredRowIds,
        IReadOnlyList<TItem> FilteredItems,
        IReadOnlyList<TItem> PageItems,
        bool HasMore,
        IReadOnlyList<DataTableItemRow> PinnedTopRows,
        IReadOnlyList<DataTableItemRow> PinnedBottomRows);

    /// <summary>
    /// The value a default editor renders. A date is converted to the <c>yyyy-MM-dd</c> form a native
    /// <c>input type="date"</c> requires; every other type keeps the collected text.
    /// </summary>
    private string? RowEditInputValue(DataTableColumn<TItem> column)
    {
        var value = CurrentRowEdit?.GetValue(column.Id);
        if (column.Type == DataTableColumnType.Date && value is not null &&
            DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date))
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return value;
    }

    /// <summary>The padding that indents a child row at <paramref name="depth"/>.</summary>
    private static string ChildIndentStyle(int depth) =>
        "padding-inline-start: " + (depth * 16).ToString(CultureInfo.InvariantCulture) + "px";

    private Func<MouseEventArgs, Task> RowClickHandler(DataTableLeaf leaf) =>
        _rowClickHandlers.ForAsync(leaf, _rowClickDelegate ??= HandleRowClickAsync);

    private Task HandleRowClickAsync(DataTableLeaf leaf, MouseEventArgs args) =>
        OnRowClickAsync(leaf.Item, args, leaf);

    private Func<MouseEventArgs, Task> RowDoubleClickHandler(DataTableLeaf leaf) =>
        _rowDoubleClickHandlers.ForAsync(leaf, _rowDoubleClickDelegate ??= HandleRowDoubleClickAsync);

    private Task HandleRowDoubleClickAsync(DataTableLeaf leaf, MouseEventArgs args) =>
        OnRowDoubleClickAsync(leaf.Item);

    private Func<KeyboardEventArgs, Task> RowKeyDownHandler(DataTableLeaf leaf) =>
        _rowKeyDownHandlers.ForAsync(leaf, _rowKeyDownDelegate ??= HandleRowKeyDownAsync);

    private Task HandleRowKeyDownAsync(DataTableLeaf leaf, KeyboardEventArgs args) =>
        OnRowKeyDownAsync(args, leaf.Item);

    private Func<MouseEventArgs, Task> SelectionCellClickHandler(DataTableLeaf leaf) =>
        _selectionCellClickHandlers.ForAsync(leaf, _selectionCellClickDelegate ??= HandleSelectionCellClickAsync);

    private Task HandleSelectionCellClickAsync(DataTableLeaf leaf, MouseEventArgs args) =>
        OnSelectionCellClickAsync(args, leaf);

    private Action<DragEventArgs> RowDragStartHandler(DataTableLeaf leaf) =>
        _rowDragStartHandlers.ForAction(leaf, _rowDragStartDelegate ??= HandleRowDragStart);

    private void HandleRowDragStart(DataTableLeaf leaf, DragEventArgs args) => OnRowDragStart(leaf);

    private Func<DragEventArgs, Task> RowDropHandler(DataTableLeaf leaf) =>
        _rowDropHandlers.ForAsync(leaf, _rowDropDelegate ??= HandleRowDropAsync);

    private Task HandleRowDropAsync(DataTableLeaf leaf, DragEventArgs args) => MoveRowAsync(leaf);

    private Action<DragEventArgs> RowDragEndHandler =>
        _rowDragEndHandler ??= HandleRowDragEnd;

    private void HandleRowDragEnd(DragEventArgs args) => OnRowDragEnd();

    private Func<MouseEventArgs, Task> CellClickHandler(DataTableLeaf leaf, DataTableColumn<TItem> column) =>
        _cellClickHandlers.ForAsync((leaf, column), _cellClickDelegate ??= HandleCellClickAsync);

    private Task HandleCellClickAsync(
        (DataTableLeaf Leaf, DataTableColumn<TItem> Column) key,
        MouseEventArgs args) =>
        OnCellClickAsync(key.Leaf, key.Column, args);

    private Func<MouseEventArgs, Task> CellContextMenuHandler(DataTableLeaf leaf, DataTableColumn<TItem> column) =>
        _cellContextMenuHandlers.ForAsync((leaf, column), _cellContextMenuDelegate ??= HandleCellContextMenuAsync);

    private Task HandleCellContextMenuAsync(
        (DataTableLeaf Leaf, DataTableColumn<TItem> Column) key,
        MouseEventArgs args) =>
        OnCellContextMenuAsync(key.Leaf, key.Column, args);

    private Action<MouseEventArgs> CellDoubleClickHandler(DataTableLeaf leaf, DataTableColumn<TItem> column) =>
        _cellDoubleClickHandlers.ForAction((leaf, column), _cellDoubleClickDelegate ??= HandleCellDoubleClick);

    private void HandleCellDoubleClick(
        (DataTableLeaf Leaf, DataTableColumn<TItem> Column) key,
        MouseEventArgs args) =>
        OnCellDoubleClick(key.Leaf, key.Column);

    private Func<KeyboardEventArgs, Task> CellKeyDownHandler(DataTableLeaf leaf, DataTableColumn<TItem> column) =>
        _cellKeyDownHandlers.ForAsync((leaf, column), _cellKeyDownDelegate ??= HandleCellKeyDownAsync);

    private Task HandleCellKeyDownAsync(
        (DataTableLeaf Leaf, DataTableColumn<TItem> Column) key,
        KeyboardEventArgs args) =>
        OnCellKeyDownAsync(args, key.Leaf, key.Column);

    private Func<FocusEventArgs, Task> CellBlurHandler(DataTableLeaf leaf, DataTableColumn<TItem> column) =>
        _cellBlurHandlers.ForAsync((leaf, column), _cellBlurDelegate ??= HandleCellBlurAsync);

    private Task HandleCellBlurAsync(
        (DataTableLeaf Leaf, DataTableColumn<TItem> Column) key,
        FocusEventArgs args) =>
        CommitCellEditAsync(key.Leaf, key.Column);

    private EventCallback<MouseEventArgs> RowExpandHandler(DataTableLeaf leaf) =>
        (_rowExpandCallbacks ??= new(this, ReferenceComparer<DataTableLeaf>.Instance))
        .ForAsync(leaf, _rowExpandDelegate ??= HandleRowExpandAsync);

    private Task HandleRowExpandAsync(DataTableLeaf leaf, MouseEventArgs args)
    {
        if (HasSheetDetail)
        {
            var key = ExpansionKey(leaf);
            if (_expandedRows.Contains(key))
            {
                _detailSheetOpen = false;
            }
            else
            {
                _detailSheetKey = key;
                _detailSheetLeaf = leaf;
                _detailSheetOpen = true;
            }
        }

        return ToggleRowExpandedAsync(leaf);
    }

    private async Task OnDetailSheetOpenChangedAsync(bool open)
    {
        if (_detailSheetOpen == open)
        {
            return;
        }

        _detailSheetOpen = open;
        if (!open && _detailSheetKey is { } key && _expandedRows.Remove(key))
        {
            Invalidate();
            await ExpandedRowIdsChanged.InvokeAsync(new HashSet<string>(_expandedRows, StringComparer.Ordinal));
            await RaiseStateChangedAsync();
        }

        StateHasChanged();
    }

    private EventCallback<MouseEventArgs> RowEditHandler(DataTableLeaf leaf) =>
        (_rowEditCallbacks ??= new(this, ReferenceComparer<DataTableLeaf>.Instance))
        .ForAsync(leaf, _rowEditDelegate ??= HandleRowEditAsync);

    private Task HandleRowEditAsync(DataTableLeaf leaf, MouseEventArgs args) => StartRowEditAsync(leaf.Item);

    private EventCallback<bool> RowSelectedHandler(DataTableLeaf leaf) =>
        (_rowSelectedCallbacks ??= new(this, ReferenceComparer<DataTableLeaf>.Instance))
        .ForAsync(leaf, _rowSelectedDelegate ??= HandleRowSelectedAsync);

    private Task HandleRowSelectedAsync(DataTableLeaf leaf, bool selected) =>
        SetRowSelectedAsync(leaf.Item, selected);

    private EventCallback<MouseEventArgs> GroupToggleHandler(string groupKey) =>
        (_groupToggleCallbacks ??= new(this))
        .For(groupKey, _groupToggleDelegate ??= HandleGroupToggle);

    private void HandleGroupToggle(string groupKey, MouseEventArgs args) => ToggleGroup(groupKey);

    internal void ClearCachedHandlers()
    {
        _rowClickHandlers.Clear();
        _rowDoubleClickHandlers.Clear();
        _rowKeyDownHandlers.Clear();
        _selectionCellClickHandlers.Clear();
        _rowDragStartHandlers.Clear();
        _rowDropHandlers.Clear();
        _cellClickHandlers.Clear();
        _cellContextMenuHandlers.Clear();
        _cellDoubleClickHandlers.Clear();
        _cellKeyDownHandlers.Clear();
        _cellBlurHandlers.Clear();
        _rowExpandCallbacks?.Clear();
        _rowEditCallbacks?.Clear();
        _rowSelectedCallbacks?.Clear();
        _groupToggleCallbacks?.Clear();
    }
}

/// <summary>
/// Compares the boxed <see cref="IComparable"/> values a <c>DataTableColumn&lt;TItem&gt;.SortKey</c>
/// returns: case-insensitive for text, numeric across numeric types, chronological for dates and
/// ordinal (type-aware <c>CompareTo</c>) for everything else — the behaviour the TanStack demo gets
/// from <c>sortFn_text</c>/<c>sortFn_alphanumeric</c>. Nulls sort first.
/// </summary>
internal sealed class DataTableValueComparer : IComparer<IComparable?>
{
    /// <summary>The shared instance.</summary>
    public static readonly DataTableValueComparer Instance = new();

    private DataTableValueComparer()
    {
    }

    /// <inheritdoc />
    public int Compare(IComparable? x, IComparable? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        if (x is string left && y is string right)
        {
            return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        }

        if (IsNumeric(x) && IsNumeric(y))
        {
            if (x is double or float || y is double or float)
            {
                return Convert.ToDouble(x, CultureInfo.InvariantCulture)
                    .CompareTo(Convert.ToDouble(y, CultureInfo.InvariantCulture));
            }

            return Convert.ToDecimal(x, CultureInfo.InvariantCulture)
                .CompareTo(Convert.ToDecimal(y, CultureInfo.InvariantCulture));
        }

        if (x.GetType() == y.GetType())
        {
            return x.CompareTo(y);
        }

        return string.Compare(x.ToString(), y.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNumeric(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;
}
