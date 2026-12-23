using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Tree</c> (ReUI): a data-driven, ARIA tree with roving focus, single or multiple
/// selection, tri-state checkboxes and lazy child loading.
/// </summary>
/// <remarks>
/// <para>
/// The React component is a thin skin over <c>@headless-tree/core</c>. This port keeps the
/// behaviour a Blazor consumer needs — expand/collapse, selection, checking and the keyboard
/// contract — and uses the <see cref="TreeItem{TValue}"/> model instead of the headless-tree
/// instance. The tree root is <c>role="tree"</c>; every node is a <c>role="treeitem"</c> followed
/// by its nested <c>role="group"</c>.
/// </para>
/// <para>
/// State is controlled where a parameter is supplied (<see cref="SelectedValue"/>,
/// <see cref="SelectedValues"/>, <see cref="CheckedIds"/>, <see cref="ExpandedIds"/>) and
/// uncontrolled otherwise; the <c>IsExpanded</c>/<c>IsChecked</c>/<c>IsSelected</c> flags of
/// <see cref="TreeItem{TValue}"/> seed the uncontrolled state.
/// </para>
/// <para>
/// <c>dp-tree.js</c> owns only the two things the renderer cannot do cheaply: moving DOM focus to a
/// node after a keyboard command, and preventing the page from scrolling under the tree.
/// </para>
/// <para>
/// Search/filtering (<see cref="Searchable"/>) is an opt-in, render-time projection: it never
/// mutates <see cref="Items"/>, never changes the expanded/checked/selected sets and never calls
/// <see cref="ExpandAsync"/>. Consequently a search can only reveal matches inside children that
/// are already loaded; expanding a lazy branch is still a user action.
/// </para>
/// <para>
/// Drag-and-drop reordering is <b>not</b> implemented. It would need a dedicated JS module
/// (pointer capture, drop indicators and drag/drop callbacks), so it is deliberately outside this
/// pass; consumers that need it can compose their own wrapper around the tree.
/// </para>
/// </remarks>
/// <typeparam name="TValue">
/// The value reported by selection. For a value type use a nullable type (<c>int?</c>) when
/// "nothing selected" must be representable.
/// </typeparam>
public partial class Tree<TValue> : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-tree.js";
    private const int IndentPerLevel = 16;

    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private readonly HashSet<string> _checked = new(StringComparer.Ordinal);
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);

    /// <summary>Keys whose <c>IsExpanded</c>/<c>IsChecked</c>/<c>IsSelected</c> seed was applied.</summary>
    private readonly HashSet<string> _seededKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<TreeItem<TValue>>> _lazyChildren = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Exception> _lazyErrors = new(StringComparer.Ordinal);
    private readonly HashSet<string> _loadedLazy = new(StringComparer.Ordinal);
    private readonly HashSet<string> _loading = new(StringComparer.Ordinal);

    /// <summary>Branches the user collapsed while a search was active; cleared on every query change.</summary>
    private readonly HashSet<string> _searchCollapsed = new(StringComparer.Ordinal);

    private IReadOnlyList<TreeRow>? _visibleRows;
    private string _searchText = string.Empty;
    private string? _searchTextReference;
    private bool _hasSearchTextReference;
    private IReadOnlyList<TreeItem<TValue>>? _itemsReference;
    private IReadOnlySet<string>? _expandedReference;
    private IReadOnlySet<string>? _checkedReference;
    private IReadOnlyList<TValue>? _selectedValuesReference;
    private TValue? _selectedValueReference;
    private bool _hasSelectedValueReference;
    private string? _focusedKey;
    private string? _pendingFocus;
    private IReadOnlyList<TreeRow>? _rows;
    private IReadOnlyList<TreeRow>? _allFlatRows;
    private Dictionary<string, TreeRow>? _rowsByKey;
    private IReadOnlyList<TreeRow>? _flatRowsSource;
    private List<TreeRow>? _flatRowsCache;
    private Dictionary<string, TreeRow>? _flatRowsIndex;
    private ElementReference _root;
    private IJSObjectReference? _module;
    private bool _bound;
    private bool _disposed;
    private string? _renderedFocusKey;
    private string? _draggedKey;
    private string? _dropTargetKey;
    private TreeDropPosition _dropPosition = TreeDropPosition.Inside;

    /// <summary>Injected JS runtime used by <c>dp-tree.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The root nodes of the tree.</summary>
    [Parameter]
    public IReadOnlyList<TreeItem<TValue>>? Items { get; set; }

    /// <summary>Whether the user can select one node, several or none (single by default).</summary>
    [Parameter]
    public TreeSelectionMode SelectionMode { get; set; } = TreeSelectionMode.Single;

    /// <summary>Controlled single selection. Use <c>@bind-SelectedValue</c>.</summary>
    [Parameter]
    public TValue? SelectedValue { get; set; }

    /// <summary>Raised when a single selection changes.</summary>
    [Parameter]
    public EventCallback<TValue?> SelectedValueChanged { get; set; }

    /// <summary>Controlled multiple selection (used by <see cref="TreeSelectionMode.Multiple"/>).</summary>
    [Parameter]
    public IReadOnlyList<TValue>? SelectedValues { get; set; }

    /// <summary>Raised with the selected values when multiple selection changes.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<TValue>> SelectedValuesChanged { get; set; }

    /// <summary>Shows a tri-state checkbox in front of every checkable node.</summary>
    [Parameter]
    public bool Checkable { get; set; }

    /// <summary>Checking a branch also checks every descendant.</summary>
    [Parameter]
    public bool AllowCheckChildren { get; set; } = true;

    /// <summary>Checking every child also checks the ancestors (a partially checked parent is mixed).</summary>
    [Parameter]
    public bool AllowCheckParents { get; set; } = true;

    /// <summary>Controlled set of checked node ids. Use <c>@bind-CheckedIds</c>.</summary>
    [Parameter]
    public IReadOnlySet<string>? CheckedIds { get; set; }

    /// <summary>Raised with the checked ids after a checkbox click.</summary>
    [Parameter]
    public EventCallback<IReadOnlySet<string>> CheckedIdsChanged { get; set; }

    /// <summary>Only one branch stays open: expanding a node collapses its siblings.</summary>
    [Parameter]
    public bool SingleExpand { get; set; }

    /// <summary>
    /// Loads the children of a node on first expansion. The node must have
    /// <see cref="TreeItem{TValue}.HasChildren"/> set; the returned list is cached and the callback
    /// is not invoked again for that node. A failed load stays retryable and raises
    /// <see cref="LoadError"/>.
    /// </summary>
    [Parameter]
    public Func<TreeItem<TValue>, Task<IReadOnlyList<TreeItem<TValue>>>>? ExpandAsync { get; set; }

    /// <summary>
    /// Raised when <see cref="ExpandAsync"/> throws. The node is not marked as loaded, so expanding
    /// it again (or clicking its inline retry button) calls the callback once more.
    /// </summary>
    [Parameter]
    public EventCallback<Exception> LoadError { get; set; }

    /// <summary>
    /// Text of the inline error row shown when <see cref="ExpandAsync"/> throws. Defaults to the
    /// localized "Could not load child rows.".
    /// </summary>
    [Parameter]
    public string? ChildLoadErrorText { get; set; }

    /// <summary>
    /// Renders an "Expand all rows"/"Collapse all rows" button above the tree. Defaults to
    /// <c>false</c>; expanding a lazy branch through it loads the branch.
    /// </summary>
    [Parameter]
    public bool ShowExpandAll { get; set; }

    /// <summary>
    /// Shows a search box above the tree that filters the nodes by label. Defaults to
    /// <c>false</c>; when disabled the tree renders exactly as before.
    /// </summary>
    [Parameter]
    public bool Searchable { get; set; }

    /// <summary>Placeholder of the search box; defaults to the localized "Search".</summary>
    [Parameter]
    public string? SearchPlaceholder { get; set; }

    /// <summary>
    /// Controlled search text. When supplied the field mirrors this value and typing raises
    /// <see cref="SearchTextChanged"/>; when omitted the tree keeps the text internally.
    /// </summary>
    [Parameter]
    public string? SearchText { get; set; }

    /// <summary>
    /// Raised with the new search text on every keystroke and when the clear button is used.
    /// </summary>
    [Parameter]
    public EventCallback<string> SearchTextChanged { get; set; }

    /// <summary>
    /// Minimum number of characters a query needs before the tree filters. Defaults to <c>1</c>;
    /// <c>0</c> behaves like <c>1</c> because an empty query never filters.
    /// </summary>
    [Parameter]
    public int SearchMinLength { get; set; } = 1;

    /// <summary>
    /// Custom matcher: receives the node and the trimmed query and returns <c>true</c> to keep it.
    /// Defaults to a case-insensitive label "contains". Branches are kept when a descendant
    /// matches, so an override usually targets the leaf content only.
    /// </summary>
    [Parameter]
    public Func<TreeItem<TValue>, string, bool>? Filter { get; set; }

    /// <summary>
    /// Text of the row shown when the search matches nothing; defaults to the localized
    /// "No results.".
    /// </summary>
    [Parameter]
    public string? NoResultsText { get; set; }

    /// <summary>
    /// Expands every branch that contains a match while a search is active. Defaults to
    /// <c>true</c>. The search never changes the underlying expanded set and never calls
    /// <see cref="ExpandAsync"/>, so matches inside children that are not loaded yet only appear
    /// after the branch is expanded manually.
    /// </summary>
    [Parameter]
    public bool AutoExpandMatches { get; set; } = true;

    /// <summary>
    /// Raised with the item after a click on an enabled node. Disabled nodes never raise it.
    /// </summary>
    [Parameter]
    public EventCallback<TreeItem<TValue>> ItemClick { get; set; }

    /// <summary>
    /// Raised with the item when an enabled node is right-clicked. The browser context menu is
    /// suppressed while a handler is attached. Disabled nodes never raise it.
    /// </summary>
    [Parameter]
    public EventCallback<TreeItem<TValue>> ItemContextMenu { get; set; }

    /// <summary>Enables HTML5 drag-and-drop of nodes and raises <see cref="ItemDrop"/> with the target and position.</summary>
    [Parameter]
    public bool AllowDragDrop { get; set; }

    /// <summary>Optional predicate controlling whether a node can be dragged.</summary>
    [Parameter]
    public Func<TreeItem<TValue>, bool>? CanDragItem { get; set; }

    /// <summary>Optional predicate controlling whether a drop on a target/position is accepted.</summary>
    [Parameter]
    public Func<TreeItem<TValue>, TreeDropPosition, bool>? CanDropItem { get; set; }

    /// <summary>Raised when a dragged node is dropped on a target; the tree itself never mutates <see cref="Items"/>.</summary>
    [Parameter]
    public EventCallback<TreeDropEventArgs<TValue>> ItemDrop { get; set; }

    /// <summary>
    /// Virtualizes the visible rows in a fixed-height scroll viewport. Nested groups are flattened
    /// for rendering (indentation and <c>aria-level</c> keep the hierarchy) so large trees mount
    /// only the rows near the viewport.
    /// </summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>Estimated row height in pixels used by <see cref="Virtualize"/> (32 by default).</summary>
    [Parameter]
    public float VirtualizeItemSize { get; set; } = 32f;

    /// <summary>Rows rendered beyond the visible window when <see cref="Virtualize"/> is on (6 by default).</summary>
    [Parameter]
    public int VirtualizeOverscanCount { get; set; } = 6;

    /// <summary>CSS height of the virtualized scroll viewport (24rem by default).</summary>
    [Parameter]
    public string Height { get; set; } = "24rem";

    /// <summary>Controlled set of expanded node ids. Use <c>@bind-ExpandedIds</c>.</summary>
    [Parameter]
    public IReadOnlySet<string>? ExpandedIds { get; set; }

    /// <summary>Raised with the expanded ids after an expand or collapse.</summary>
    [Parameter]
    public EventCallback<IReadOnlySet<string>> ExpandedIdsChanged { get; set; }

    /// <summary>Disables the whole tree (all clicks and keys are ignored).</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Draws a connector line beside the nested groups.</summary>
    [Parameter]
    public bool ShowLines { get; set; }

    /// <summary>Accessible name of the tree root; localizes to "Tree" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Replaces the default label content. The toggle, icon and checkbox stay in place; the
    /// template renders the node's own content.
    /// </summary>
    [Parameter]
    public RenderFragment<TreeItem<TValue>>? ItemTemplate { get; set; }

    /// <summary>Alias of <see cref="ItemTemplate"/> for the upstream <c>TreeItemView</c> name.</summary>
    [Parameter]
    public RenderFragment<TreeItem<TValue>>? TreeItemView { get; set; }

    /// <summary>The effective item template: <see cref="ItemTemplate"/> or <see cref="TreeItemView"/>.</summary>
    private RenderFragment<TreeItem<TValue>>? EffectiveItemTemplate => ItemTemplate ?? TreeItemView;

    /// <summary>
    /// Expression for validation messages and <c>aria-invalid</c> inside an <c>EditForm</c>.
    /// Selection notifies the <see cref="EditContext"/> field.
    /// </summary>
    [Parameter]
    public Expression<Func<TValue?>>? ValueExpression { get; set; }

    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The ids currently expanded.</summary>
    public IReadOnlySet<string> CurrentExpandedIds => new HashSet<string>(_expanded, StringComparer.Ordinal);

    /// <summary>The ids currently checked.</summary>
    public IReadOnlySet<string> CurrentCheckedIds => new HashSet<string>(_checked, StringComparer.Ordinal);

    /// <summary>The ids currently selected (single select keeps at most one).</summary>
    public IReadOnlySet<string> CurrentSelectedIds => new HashSet<string>(_selected, StringComparer.Ordinal);

    /// <summary>True when the bound <see cref="ValueExpression"/> currently has validation messages.</summary>
    public bool IsInvalid =>
        ValueExpression is not null
        && CurrentEditContext is not null
        && CurrentEditContext.GetValidationMessages(FieldIdentifier.Create(ValueExpression)).Any();

    /// <inheritdoc />
    protected override string SlotName => "tree";

    /// <summary>
    /// The root rows for the current state. The tree is rebuilt when the parameters or one of the
    /// expand/check/select/load mutations invalidates it, not on every property access: the razor
    /// used to build it once for <c>Rows.Count</c> and again for the fragment.
    /// </summary>
    private IReadOnlyList<TreeRow> Rows => _rows ??= BuildRows(Items ?? [], 1, null);

    /// <summary>
    /// The rows rendered for the current query. When no search is active this is the full row
    /// list, so the default markup and behaviour are unchanged.
    /// </summary>
    private IReadOnlyList<TreeRow> VisibleRows =>
        _visibleRows ??= IsSearchActive ? FilterRows(Rows, EffectiveQuery) : Rows;

    /// <summary>Drops the cached rows; every state mutation calls it.</summary>
    private void InvalidateRows()
    {
        _rows = null;
        _visibleRows = null;
        _allFlatRows = null;
        _rowsByKey = null;
        _flatRowsSource = null;
        _flatRowsCache = null;
        _flatRowsIndex = null;
    }

    /// <summary>All rows of the full tree, flattened once per state version.</summary>
    private IReadOnlyList<TreeRow> AllFlatRows
    {
        get
        {
            if (_allFlatRows is not null)
            {
                return _allFlatRows;
            }

            var flat = FlattenAll(Rows);
            _allFlatRows = flat;
            var index = new Dictionary<string, TreeRow>(flat.Count, StringComparer.Ordinal);
            foreach (var row in flat)
            {
                index.TryAdd(row.Key, row);
            }

            _rowsByKey = index;
            return flat;
        }
    }

    private TreeRow? RowByKey(string? key)
    {
        if (key is null)
        {
            return null;
        }

        _ = AllFlatRows;
        return _rowsByKey!.TryGetValue(key, out var row) ? row : null;
    }

    private List<TreeRow> FlatRows(IReadOnlyList<TreeRow> rows)
    {
        if (ReferenceEquals(_flatRowsSource, rows) && _flatRowsCache is not null)
        {
            return _flatRowsCache;
        }

        var flat = Flatten(rows);
        var index = new Dictionary<string, TreeRow>(flat.Count, StringComparer.Ordinal);
        foreach (var row in flat)
        {
            index.TryAdd(row.Key, row);
        }

        _flatRowsSource = rows;
        _flatRowsCache = flat;
        _flatRowsIndex = index;
        return flat;
    }

    private TreeRow? FindFlatRow(IReadOnlyList<TreeRow> flat, string? key)
    {
        if (key is null)
        {
            return null;
        }

        if (ReferenceEquals(_flatRowsCache, flat) && _flatRowsIndex is not null)
        {
            return _flatRowsIndex.TryGetValue(key, out var indexed) ? indexed : null;
        }

        foreach (var row in flat)
        {
            if (string.Equals(row.Key, key, StringComparison.Ordinal))
            {
                return row;
            }
        }

        return null;
    }

    /// <summary>Drops the cached rows after mutating <see cref="Items"/> in place.</summary>
    public void Refresh()
    {
        InvalidateRows();
        StateHasChanged();
    }

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Tree");

    private string EffectiveChildLoadErrorText =>
        ChildLoadErrorText ?? ShadcnLocalizer.Get("Could not load child rows.");

    private string EffectiveSearchPlaceholder =>
        SearchPlaceholder ?? ShadcnLocalizer.Get("Search");

    private string EffectiveNoResultsText => NoResultsText ?? ShadcnLocalizer.Get("NoResults");

    /// <summary>The trimmed query actually used for filtering.</summary>
    private string EffectiveQuery => _searchText.Trim();

    /// <summary>
    /// True when the tree is filtering. An empty query never filters even when
    /// <see cref="SearchMinLength"/> is <c>0</c>.
    /// </summary>
    private bool IsSearchActive =>
        Searchable
        && EffectiveQuery.Length > 0
        && EffectiveQuery.Length >= Math.Max(0, SearchMinLength);

    /// <summary>The label match used by <see cref="FilterRows"/> unless <see cref="Filter"/> overrides it.</summary>
    private bool MatchesFilter(TreeItem<TValue> item, string query) =>
        Filter is not null
            ? Filter(item, query)
            : LabelOf(item).Contains(query, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>Whether every expandable, enabled node is expanded, for the expand-all toggle.</summary>
    private bool AreAllExpanded
    {
        get
        {
            var found = false;
            foreach (var row in AllFlatRows)
            {
                if (!row.HasChildren || row.Item.Disabled)
                {
                    continue;
                }

                found = true;
                if (!_expanded.Contains(row.Key))
                {
                    return false;
                }
            }

            return found;
        }
    }

    private string SelectionModeValue => SelectionMode switch
    {
        TreeSelectionMode.Multiple => "multiple",
        TreeSelectionMode.None => "none",
        _ => "single",
    };

    private string? Classes => MergeClass("cn-tree flex w-full flex-col gap-0.5 text-sm outline-none");

    private RenderFragment RowsFragment(IReadOnlyList<TreeRow> rows) => builder =>
    {
        var visible = FlatRows(rows);
        _renderedFocusKey = FindFlatRow(visible, _focusedKey) is { Item.Disabled: false } focused
            ? focused.Key
            : (visible.FirstOrDefault(row => !row.Item.Disabled) ?? visible.FirstOrDefault())?.Key;
        if (Virtualize && visible.Count > 0)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "data-slot", "tree-virtual-viewport");
            builder.AddAttribute(2, "class", "cn-tree-virtual-viewport min-h-0 w-full overflow-auto");
            builder.AddAttribute(3, "style", $"height: {Height}; overflow-y: auto;");
            builder.OpenComponent<Virtualize<TreeRow>>(4);
            builder.AddAttribute(5, "Items", (ICollection<TreeRow>)visible);
            builder.AddAttribute(6, "ItemSize", Math.Max(1f, VirtualizeItemSize));
            builder.AddAttribute(7, "OverscanCount", Math.Max(0, VirtualizeOverscanCount));
            builder.AddAttribute(8, "SpacerElement", "div");
            builder.AddAttribute(9, "ChildContent", (RenderFragment<TreeRow>)(row => rowBuilder => RenderRow(rowBuilder, row, includeChildren: false)));
            builder.CloseComponent();
            builder.CloseElement();
        }
        else
        {
            RenderRows(builder, rows);
        }

        _renderedFocusKey = null;
    };

    /// <summary>
    /// Applies a drag-and-drop operation imperatively (also used by the HTML5 drop handlers).
    /// Descendant drops, disabled nodes and a <see cref="CanDragItem"/>/<see cref="CanDropItem"/>
    /// rejection are ignored.
    /// </summary>
    /// <param name="draggedItem">The dragged node.</param>
    /// <param name="targetItem">The target node.</param>
    /// <param name="position">Where relative to the target the node is dropped.</param>
    public async Task DropAsync(
        TreeItem<TValue> draggedItem,
        TreeItem<TValue> targetItem,
        TreeDropPosition position = TreeDropPosition.Inside)
    {
        ArgumentNullException.ThrowIfNull(draggedItem);
        ArgumentNullException.ThrowIfNull(targetItem);
        if (!AllowDragDrop || Disabled || draggedItem.Disabled || targetItem.Disabled)
        {
            return;
        }

        var draggedKey = KeyOf(draggedItem);
        var targetKey = KeyOf(targetItem);
        if (string.Equals(draggedKey, targetKey, StringComparison.Ordinal))
        {
            return;
        }

        if (CanDragItem is { } canDrag && !canDrag(draggedItem))
        {
            return;
        }

        if (CanDropItem is { } canDrop && !canDrop(targetItem, position))
        {
            return;
        }

        var targetRow = RowByKey(targetKey);
        for (var cursor = targetRow; cursor is not null; cursor = cursor.Parent)
        {
            if (string.Equals(cursor.Key, draggedKey, StringComparison.Ordinal))
            {
                return;
            }
        }

        _draggedKey = null;
        _dropTargetKey = null;
        InvalidateRows();
        await ItemDrop.InvokeAsync(new TreeDropEventArgs<TValue>(draggedItem, targetItem, position));
        await InvokeAsync(StateHasChanged);
    }

    private bool CanDragRow(TreeRow row) =>
        AllowDragDrop && !Disabled && !row.Item.Disabled && (CanDragItem?.Invoke(row.Item) ?? true);

    private void HandleDragStart(TreeRow row)
    {
        if (!CanDragRow(row))
        {
            return;
        }

        _draggedKey = row.Key;
        _dropTargetKey = null;
        _ = InvokeAsync(StateHasChanged);
    }

    private void HandleDragOver(TreeRow row, DragEventArgs args)
    {
        if (_draggedKey is null || string.Equals(_draggedKey, row.Key, StringComparison.Ordinal) || Disabled || row.Item.Disabled)
        {
            return;
        }

        var position = args.OffsetY <= 0
            ? TreeDropPosition.Inside
            : args.OffsetY < VirtualizeItemSize * 0.3f
                ? TreeDropPosition.Before
                : args.OffsetY > VirtualizeItemSize * 0.7f
                    ? TreeDropPosition.After
                    : TreeDropPosition.Inside;

        if (CanDropItem is { } canDrop && !canDrop(row.Item, position))
        {
            return;
        }

        if (!string.Equals(_dropTargetKey, row.Key, StringComparison.Ordinal) || _dropPosition != position)
        {
            _dropTargetKey = row.Key;
            _dropPosition = position;
            _ = InvokeAsync(StateHasChanged);
        }
    }

    private async Task HandleDropAsync(TreeRow targetRow)
    {
        if (_draggedKey is null)
        {
            return;
        }

        var dragged = RowByKey(_draggedKey);
        var position = _dropPosition;
        _draggedKey = null;
        _dropTargetKey = null;
        if (dragged is not null)
        {
            await DropAsync(dragged.Item, targetRow.Item, position);
        }
    }

    private void HandleDragEnd()
    {
        if (_draggedKey is null && _dropTargetKey is null)
        {
            return;
        }

        _draggedKey = null;
        _dropTargetKey = null;
        _ = InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_itemsReference, Items))
        {
            _itemsReference = Items;
            _lazyErrors.Clear();
            SeedFromItems(Items);
        }

        if (ExpandedIds is not null && !ReferenceEquals(_expandedReference, ExpandedIds))
        {
            _expandedReference = ExpandedIds;
            _expanded.Clear();
            _expanded.UnionWith(ExpandedIds);
        }

        if (CheckedIds is not null && !ReferenceEquals(_checkedReference, CheckedIds))
        {
            _checkedReference = CheckedIds;
            _checked.Clear();
            _checked.UnionWith(CheckedIds);
            ExpandCheckedBranches();
        }

        if (SelectionMode == TreeSelectionMode.Multiple && SelectedValues is not null
            && !ReferenceEquals(_selectedValuesReference, SelectedValues))
        {
            _selectedValuesReference = SelectedValues;
            _selected.Clear();
            foreach (var value in SelectedValues)
            {
                if (FindKeyByValue(value) is { } key)
                {
                    _selected.Add(key);
                }
            }
        }
        else if (!_hasSelectedValueReference
                 || !EqualityComparer<TValue?>.Default.Equals(_selectedValueReference, SelectedValue))
        {
            _hasSelectedValueReference = true;
            _selectedValueReference = SelectedValue;
            if (SelectionMode == TreeSelectionMode.Single && FindKeyByValue(SelectedValue) is { } key)
            {
                _selected.Clear();
                _selected.Add(key);
            }
        }

        if (SearchText is not null
            && (!_hasSearchTextReference || !string.Equals(_searchTextReference, SearchText, StringComparison.Ordinal)))
        {
            _hasSearchTextReference = true;
            _searchTextReference = SearchText;
            _searchText = SearchText;
            _searchCollapsed.Clear();
        }

        InvalidateRows();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            if (!_bound)
            {
                _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
                if (_module is null)
                {
                    return;
                }

                await ShadcnJs.InvokeVoidAsync(_module, "bindTree", _root);
                _bound = true;
            }

            if (_pendingFocus is { } key)
            {
                _pendingFocus = null;
                await ShadcnJs.InvokeVoidAsync(_module!, "focusTreeItem", _root, key);
            }

            // An initially expanded lazy branch has no children yet: load the first one now and
            // let the next render pick up the following branch if any.
            TreeRow? pendingLoad = null;
            foreach (var row in AllFlatRows)
            {
                if (row.IsExpanded
                    && row.HasChildren
                    && ExpandAsync is not null
                    && !_loadedLazy.Contains(row.Key)
                    && !_loading.Contains(row.Key)
                    && !_lazyErrors.ContainsKey(row.Key))
                {
                    pendingLoad = row;
                    break;
                }
            }
            if (pendingLoad is not null)
            {
                await EnsureExpandedAsync(pendingLoad);
                await InvokeAsync(StateHasChanged);
            }
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindTree", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        GC.SuppressFinalize(this);
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    /// <summary>Expands or collapses a node, loading its lazy children on the first expansion.</summary>
    public async Task ToggleExpandAsync(TreeItem<TValue> item)
    {
        var row = RowByKey(KeyOf(item));
        if (row is not null)
        {
            await ToggleExpandAsync(row);
        }
    }

    /// <summary>Expands a node (and loads its lazy children when needed).</summary>
    public async Task ExpandNodeAsync(TreeItem<TValue> item)
    {
        var row = RowByKey(KeyOf(item));
        if (row is null || Disabled || row.Item.Disabled || !row.HasChildren)
        {
            return;
        }

        _searchCollapsed.Remove(row.Key);
        await EnsureExpandedAsync(row);
        await PublishExpandedAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Collapses a node and its descendants.</summary>
    public Task CollapseAsync(TreeItem<TValue> item)
    {
        var row = RowByKey(KeyOf(item));
        if (row is null)
        {
            return Task.CompletedTask;
        }

        CollapseRow(row);
        return PublishExpandedAsync();
    }

    private async Task ToggleExpandAsync(TreeRow row)
    {
        if (Disabled || row.Item.Disabled || !row.HasChildren)
        {
            return;
        }

        _focusedKey = row.Key;
        _pendingFocus = row.Key;

        if (row.IsExpanded)
        {
            CollapseRow(row);
            await PublishExpandedAsync();
            await InvokeAsync(StateHasChanged);
            return;
        }

        _searchCollapsed.Remove(row.Key);
        await EnsureExpandedAsync(row);
        if (SingleExpand)
        {
            foreach (var sibling in SiblingsOf(row))
            {
                if (!string.Equals(sibling.Key, row.Key, StringComparison.Ordinal))
                {
                    CollapseBranch(sibling);
                }
            }
        }

        await PublishExpandedAsync();
        await InvokeAsync(StateHasChanged);
    }

    private async Task EnsureExpandedAsync(TreeRow row)
    {
        if (row.HasChildren && ExpandAsync is not null && !_loadedLazy.Contains(row.Key))
        {
            _loading.Add(row.Key);
            _lazyErrors.Remove(row.Key);
            InvalidateRows();
            await InvokeAsync(StateHasChanged);
            try
            {
                var children = await ExpandAsync(row.Item);
                _lazyChildren[row.Key] = children ?? [];
                _loadedLazy.Add(row.Key);
            }
            catch (Exception exception)
            {
                // Keep the node retryable: it is not added to _loadedLazy and the inline error row
                // offers a retry. The callback owns reporting; the tree only notifies LoadError.
                _lazyErrors[row.Key] = exception;
                if (LoadError.HasDelegate)
                {
                    await LoadError.InvokeAsync(exception);
                }
            }
            finally
            {
                _loading.Remove(row.Key);
                InvalidateRows();
            }

            if (!_lazyErrors.ContainsKey(row.Key))
            {
                _expanded.Add(row.Key);
                InvalidateRows();
            }

            return;
        }

        _expanded.Add(row.Key);
        InvalidateRows();
    }

    /// <summary>Retries the failed lazy load of a node and expands it on success.</summary>
    private async Task RetryChildLoadAsync(TreeRow row)
    {
        _lazyErrors.Remove(row.Key);
        InvalidateRows();
        await EnsureExpandedAsync(row);
        await PublishExpandedAsync();
        await InvokeAsync(StateHasChanged);
    }

    private async Task ToggleExpandAllAsync()
    {
        if (Disabled)
        {
            return;
        }

        var expand = !AreAllExpanded;
        foreach (var row in AllFlatRows)
        {
            if (row.Item.Disabled)
            {
                continue;
            }

            if (expand)
            {
                if (row.HasChildren)
                {
                    await EnsureExpandedAsync(row);
                }
            }
            else
            {
                _expanded.Remove(row.Key);
            }
        }

        InvalidateRows();
        await PublishExpandedAsync();
        await InvokeAsync(StateHasChanged);
    }

    private void CollapseRow(TreeRow row)
    {
        if (IsSearchActive)
        {
            _searchCollapsed.Add(row.Key);
        }

        CollapseBranch(row);
    }

    private void CollapseBranch(TreeRow row)
    {
        _expanded.Remove(row.Key);
        InvalidateRows();
        foreach (var child in row.Children)
        {
            CollapseBranch(child);
        }
    }

    private async Task ToggleCheckAsync(TreeRow row)
    {
        if (!Checkable || Disabled || row.Item.Disabled || !row.Item.Checkable)
        {
            return;
        }

        _focusedKey = row.Key;
        _pendingFocus = row.Key;

        // A search renders a filtered projection; checking must still propagate through the full
        // tree so parents and hidden siblings stay consistent.
        var target = !row.IsChecked;
        var source = RowByKey(row.Key) ?? row;
        SetBranchChecked(source, target);
        if (AllowCheckParents)
        {
            UpdateAncestors(source.Parent);
        }

        InvalidateRows();
        await CheckedIdsChanged.InvokeAsync(CurrentCheckedIds);
        await InvokeAsync(StateHasChanged);
    }

    private void SetBranchChecked(TreeRow row, bool value)
    {
        SetChecked(row.Key, value);
        row.IsChecked = value;
        row.IsIndeterminate = false;
        if (!AllowCheckChildren)
        {
            return;
        }

        foreach (var child in row.Children)
        {
            SetBranchChecked(child, value);
        }
    }

    private void SetChecked(string key, bool value)
    {
        InvalidateRows();
        if (value)
        {
            _checked.Add(key);
        }
        else
        {
            _checked.Remove(key);
        }
    }

    private void UpdateAncestors(TreeRow? parent)
    {
        while (parent is not null)
        {
            var allChecked = parent.Children.Count > 0
                && parent.Children.All(child => child.IsChecked && !child.IsIndeterminate);
            SetChecked(parent.Key, allChecked);
            parent = parent.Parent;
        }
    }

    private void ExpandCheckedBranches()
    {
        foreach (var row in AllFlatRows)
        {
            if (row.HasChildren && row.IsChecked)
            {
                foreach (var child in row.Children)
                {
                    SetBranchChecked(child, true);
                }
            }
        }
    }

    private async Task SelectAsync(TreeRow row)
    {
        if (Disabled || row.Item.Disabled || SelectionMode == TreeSelectionMode.None)
        {
            return;
        }

        if (SelectionMode == TreeSelectionMode.Multiple)
        {
            if (!_selected.Remove(row.Key))
            {
                _selected.Add(row.Key);
            }

            var values = SelectedValuesForCurrent();
            await SelectedValuesChanged.InvokeAsync(values);
        }
        else
        {
            _selected.Clear();
            _selected.Add(row.Key);
            SelectedValue = row.Item.Value;
            await SelectedValueChanged.InvokeAsync(SelectedValue);
        }

        InvalidateRows();
        NotifyFieldChanged();
    }

    private IReadOnlyList<TValue> SelectedValuesForCurrent()
    {
        var values = new List<TValue>();
        foreach (var row in AllFlatRows)
        {
            if (_selected.Contains(row.Key))
            {
                values.Add(row.Item.Value!);
            }
        }

        return values;
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    private async Task HandleRowClickAsync(TreeRow row)
    {
        if (Disabled || row.Item.Disabled)
        {
            return;
        }

        _focusedKey = row.Key;
        _pendingFocus = row.Key;
        await SelectAsync(row);
        if (ItemClick.HasDelegate)
        {
            await ItemClick.InvokeAsync(row.Item);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task HandleContextMenuAsync(TreeRow row)
    {
        if (Disabled || row.Item.Disabled)
        {
            return;
        }

        if (ItemContextMenu.HasDelegate)
        {
            await ItemContextMenu.InvokeAsync(row.Item);
        }
    }

    private async Task HandleToggleClickAsync(TreeRow row)
    {
        await ToggleExpandAsync(row);
    }

    private async Task HandleCheckClickAsync(TreeRow row)
    {
        await ToggleCheckAsync(row);
    }

    /// <summary>Applies a typed query immediately and notifies <see cref="SearchTextChanged"/>.</summary>
    private async Task HandleSearchInputAsync(ChangeEventArgs args)
    {
        var value = args.Value?.ToString() ?? string.Empty;
        if (string.Equals(_searchText, value, StringComparison.Ordinal))
        {
            return;
        }

        _searchText = value;
        _searchCollapsed.Clear();
        _visibleRows = null;
        await SearchTextChanged.InvokeAsync(value);
    }

    /// <summary>Clears the query (the clear-search control).</summary>
    private async Task ClearSearchAsync()
    {
        if (_searchText.Length == 0)
        {
            return;
        }

        _searchText = string.Empty;
        _searchCollapsed.Clear();
        _visibleRows = null;
        await SearchTextChanged.InvokeAsync(string.Empty);
    }

    private void HandleFocusAsync(TreeRow row)
    {
        if (!Disabled && !row.Item.Disabled)
        {
            _focusedKey = row.Key;
        }
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled)
        {
            return;
        }

        var rows = FlatRows(VisibleRows);
        if (rows.Count == 0)
        {
            return;
        }

        var current = FindFlatRow(rows, _focusedKey)
                      ?? rows.FirstOrDefault(row => !row.Item.Disabled)
                      ?? rows[0];
        var index = rows.IndexOf(current);
        if (index < 0)
        {
            return;
        }

        switch (args.Key)
        {
            case "ArrowDown":
                MoveFocus(rows, current, 1);
                break;
            case "ArrowUp":
                MoveFocus(rows, current, -1);
                break;
            case "ArrowRight":
                await HandleArrowRightAsync(rows, current, index);
                break;
            case "ArrowLeft":
                await HandleArrowLeftAsync(current);
                break;
            case "Home":
                Focus(rows.FirstOrDefault(row => !row.Item.Disabled) ?? rows[0]);
                break;
            case "End":
                Focus(rows.LastOrDefault(row => !row.Item.Disabled) ?? rows[^1]);
                break;
            case "Enter":
                await SelectAsync(current);
                if (current.HasChildren)
                {
                    await ToggleExpandAsync(current);
                }
                else
                {
                    await InvokeAsync(StateHasChanged);
                }

                break;
            case " ":
            case "Space":
                await SelectAsync(current);
                if (Checkable)
                {
                    await ToggleCheckAsync(current);
                }
                else
                {
                    await InvokeAsync(StateHasChanged);
                }

                break;
            case "*":
                await ExpandSiblingsAsync(current);
                break;
            default:
                return;
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task HandleArrowRightAsync(IReadOnlyList<TreeRow> rows, TreeRow current, int index)
    {
        if (!current.HasChildren)
        {
            return;
        }

        if (!current.IsExpanded)
        {
            await EnsureExpandedAsync(current);
            await PublishExpandedAsync();
            Focus(current);
            return;
        }

        if (index + 1 < rows.Count && ReferenceEquals(rows[index + 1].Parent, current))
        {
            Focus(rows[index + 1]);
        }
    }

    private async Task HandleArrowLeftAsync(TreeRow current)
    {
        if (current.IsExpanded)
        {
            CollapseRow(current);
            await PublishExpandedAsync();
            Focus(current);
            return;
        }

        if (current.Parent is { } parent)
        {
            Focus(parent);
        }
    }

    private async Task ExpandSiblingsAsync(TreeRow current)
    {
        var siblings = SiblingsOf(current);
        foreach (var sibling in siblings)
        {
            if (!sibling.Item.Disabled && sibling.HasChildren)
            {
                await EnsureExpandedAsync(sibling);
            }
        }

        await PublishExpandedAsync();
    }

    private void MoveFocus(List<TreeRow> rows, TreeRow current, int direction)
    {
        if (rows.Count == 0)
        {
            return;
        }

        var index = rows.IndexOf(current);
        for (var step = 1; step <= rows.Count; step++)
        {
            var candidateIndex = ((index + (direction * step)) % rows.Count + rows.Count) % rows.Count;
            var candidate = rows[candidateIndex];
            if (!candidate.Item.Disabled)
            {
                Focus(candidate);
                return;
            }
        }
    }

    private void Focus(TreeRow row)
    {
        _focusedKey = row.Key;
        _pendingFocus = row.Key;
    }

    private IReadOnlyList<TreeRow> SiblingsOf(TreeRow row) =>
        row.Parent?.Children ?? Rows;

    private async Task PublishExpandedAsync()
    {
        await ExpandedIdsChanged.InvokeAsync(CurrentExpandedIds);
    }

    private void SeedFromItems(IReadOnlyList<TreeItem<TValue>>? items)
    {
        if (items is null)
        {
            return;
        }

        foreach (var item in Walk(items))
        {
            var key = KeyOf(item);
            // The item flags are the *initial* state. A later render often passes a fresh list (a
            // reload, a filter, `Items="@list.ToList()"`); re-applying the seeds there would undo
            // the user's expand/collapse/check and fight a controlled selection.
            if (!_seededKeys.Add(key))
            {
                continue;
            }

            if (item.IsExpanded)
            {
                _expanded.Add(key);
            }

            if (item.IsChecked)
            {
                _checked.Add(key);
            }

            if (item.IsSelected)
            {
                _selected.Add(key);
            }
        }
    }

    private IEnumerable<TreeItem<TValue>> Walk(IReadOnlyList<TreeItem<TValue>> items)
    {
        foreach (var item in items)
        {
            yield return item;
            foreach (var child in Walk(ChildrenOf(item)))
            {
                yield return child;
            }
        }
    }

    private IReadOnlyList<TreeItem<TValue>> ChildrenOf(TreeItem<TValue> item) =>
        _lazyChildren.TryGetValue(KeyOf(item), out var children) ? children : item.Children;

    private bool HasChildren(TreeItem<TValue> item)
    {
        var key = KeyOf(item);
        return item.HasChildren
               || item.Children.Count > 0
               || (_lazyChildren.TryGetValue(key, out var children) && children.Count > 0)
               || (ExpandAsync is not null && _loadedLazy.Contains(key) && _lazyChildren[key].Count > 0);
    }

    private TreeRow? FindRow(IEnumerable<TreeRow> rows, string? key)
    {
        if (key is null)
        {
            return null;
        }

        foreach (var row in rows)
        {
            if (string.Equals(row.Key, key, StringComparison.Ordinal))
            {
                return row;
            }

            if (FindRow(row.Children, key) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private string? FindKeyByValue(TValue? value)
    {
        foreach (var row in AllFlatRows)
        {
            if (EqualityComparer<TValue?>.Default.Equals(row.Item.Value, value))
            {
                return row.Key;
            }
        }

        return null;
    }

    private static List<TreeRow> FlattenAll(IReadOnlyList<TreeRow> rows)
    {
        var result = new List<TreeRow>();
        AddAll(rows, result);
        return result;
    }

    private static void AddAll(IReadOnlyList<TreeRow> rows, List<TreeRow> result)
    {
        foreach (var row in rows)
        {
            result.Add(row);
            AddAll(row.Children, result);
        }
    }

    private List<TreeRow> Flatten(IReadOnlyList<TreeRow> rows)
    {
        var result = new List<TreeRow>();
        AddVisible(rows, result);
        return result;
    }

    private static void AddVisible(IReadOnlyList<TreeRow> rows, List<TreeRow> result)
    {
        foreach (var row in rows)
        {
            result.Add(row);
            if (row.IsExpanded)
            {
                AddVisible(row.Children, result);
            }
        }
    }

    private List<TreeRow> BuildRows(
        IReadOnlyList<TreeItem<TValue>> items,
        int level,
        TreeRow? parent)
    {
        var rows = new List<TreeRow>(items.Count);
        foreach (var item in items)
        {
            var key = KeyOf(item);
            var row = new TreeRow(item, key, level, parent)
            {
                HasChildren = HasChildren(item),
                IsExpanded = _expanded.Contains(key),
                IsLoading = _loading.Contains(key),
            };

            var children = ChildrenOf(item);
            if (children.Count > 0)
            {
                row.Children = BuildRows(children, level + 1, row);
            }

            row.IsChecked = _checked.Contains(key);
            row.IsSelected = _selected.Contains(key);
            row.IsIndeterminate = item.IsIndeterminate
                || (AllowCheckParents && !row.IsChecked && row.HasChildren
                    && row.Children.Any(child => child.IsChecked || child.IsIndeterminate));
            rows.Add(row);
        }

        return rows;
    }

    /// <summary>
    /// Projects the full row tree onto the rows that survive a query. A row is kept when it
    /// matches itself or has a kept descendant; a branch with kept children is expanded while the
    /// search is active (unless <see cref="AutoExpandMatches"/> is off). The projection never
    /// touches the expand/check/select sets and never calls <see cref="ExpandAsync"/>.
    /// </summary>
    private IReadOnlyList<TreeRow> FilterRows(IReadOnlyList<TreeRow> rows, string query)
    {
        var result = new List<TreeRow>(rows.Count);
        foreach (var row in rows)
        {
            var children = FilterRows(row.Children, query);
            var selfMatch = MatchesFilter(row.Item, query);
            if (!selfMatch && children.Count == 0)
            {
                continue;
            }

            var clone = row.Clone(children);
            clone.Matched = selfMatch;
            // In the filtered projection only a branch with visible children keeps its toggle;
            // the rest render as leaves for the duration of the search.
            clone.HasChildren = children.Count > 0;
            clone.IsExpanded = children.Count > 0
                && !_searchCollapsed.Contains(row.Key)
                && (AutoExpandMatches || _expanded.Contains(row.Key));
            result.Add(clone);
        }

        return result;
    }

    private static string KeyOf(TreeItem<TValue> item) =>
        string.IsNullOrWhiteSpace(item.Id) ? item.Label : item.Id;

    private static string LabelOf(TreeItem<TValue> item) =>
        !string.IsNullOrWhiteSpace(item.Label)
            ? item.Label
            : item.Value?.ToString() ?? item.Id;

    private void RenderRows(RenderTreeBuilder builder, IReadOnlyList<TreeRow> rows)
    {
        foreach (var row in rows)
        {
            RenderRow(builder, row);
        }
    }

    private void RenderRow(RenderTreeBuilder builder, TreeRow row, bool includeChildren = true)
    {
        var sequence = 0;
        var tabindex = string.Equals(_renderedFocusKey, row.Key, StringComparison.Ordinal)
                       && !row.Item.Disabled
                       && !Disabled
            ? 0
            : -1;

        builder.OpenElement(sequence++, "div");
        builder.AddAttribute(sequence++, "role", "treeitem");
        builder.AddAttribute(sequence++, "data-slot", "tree-item");
        builder.AddAttribute(sequence++, "data-tree-key", row.Key);
        builder.AddAttribute(sequence++, "data-level", row.Level.ToString(CultureInfo.InvariantCulture));
        builder.AddAttribute(sequence++, "aria-level", row.Level.ToString(CultureInfo.InvariantCulture));
        if (row.HasChildren)
        {
            builder.AddAttribute(sequence++, "aria-expanded", row.IsExpanded ? "true" : "false");
        }

        if (SelectionMode != TreeSelectionMode.None)
        {
            builder.AddAttribute(sequence++, "aria-selected", row.IsSelected ? "true" : "false");
        }

        if (Checkable && row.Item.Checkable)
        {
            builder.AddAttribute(
                sequence++,
                "aria-checked",
                row.IsIndeterminate ? "mixed" : row.IsChecked ? "true" : "false");
        }

        if (row.Item.Disabled || Disabled)
        {
            builder.AddAttribute(sequence++, "aria-disabled", "true");
            builder.AddAttribute(sequence++, "data-disabled", "true");
        }

        builder.AddAttribute(sequence++, "tabindex", tabindex.ToString(CultureInfo.InvariantCulture));
        builder.AddAttribute(sequence++, "class", "cn-tree-item flex w-full flex-col outline-none");
        if (AllowDragDrop)
        {
            builder.AddAttribute(sequence++, "draggable", CanDragRow(row) ? "true" : "false");
            if (string.Equals(_draggedKey, row.Key, StringComparison.Ordinal))
            {
                builder.AddAttribute(sequence++, "data-dragging", "true");
            }

            if (string.Equals(_dropTargetKey, row.Key, StringComparison.Ordinal))
            {
                builder.AddAttribute(sequence++, "data-drop-target", "true");
                builder.AddAttribute(sequence++, "data-drop-position", _dropPosition switch
                {
                    TreeDropPosition.Before => "before",
                    TreeDropPosition.After => "after",
                    _ => "inside",
                });
            }

            builder.AddAttribute(
                sequence++,
                "ondragstart",
                EventCallback.Factory.Create<DragEventArgs>(this, _ => HandleDragStart(row)));
            builder.AddAttribute(
                sequence++,
                "ondragover",
                EventCallback.Factory.Create<DragEventArgs>(this, args => HandleDragOver(row, args)));
            builder.AddEventPreventDefaultAttribute(sequence++, "ondragover", true);
            builder.AddAttribute(
                sequence++,
                "ondrop",
                EventCallback.Factory.Create<DragEventArgs>(this, _ => HandleDropAsync(row)));
            builder.AddAttribute(
                sequence++,
                "ondragend",
                EventCallback.Factory.Create<DragEventArgs>(this, _ => HandleDragEnd()));
        }
        builder.AddAttribute(
            sequence++,
            "onclick",
            EventCallback.Factory.Create<MouseEventArgs>(this, () => HandleRowClickAsync(row)));
        builder.AddAttribute(
            sequence++,
            "oncontextmenu",
            EventCallback.Factory.Create<MouseEventArgs>(this, () => HandleContextMenuAsync(row)));
        if (ItemContextMenu.HasDelegate)
        {
            builder.AddEventPreventDefaultAttribute(sequence++, "oncontextmenu", true);
        }
        builder.AddAttribute(
            sequence++,
            "onfocus",
            EventCallback.Factory.Create<FocusEventArgs>(this, () => HandleFocusAsync(row)));
        builder.AddAttribute(
            sequence++,
            "onkeydown",
            EventCallback.Factory.Create<KeyboardEventArgs>(this, HandleKeyDownAsync));

        builder.OpenElement(sequence++, "span");
        builder.AddAttribute(sequence++, "data-slot", "tree-item-content");
        builder.AddAttribute(sequence++, "class", ContentClasses(row));
        builder.AddAttribute(
            sequence++,
            "style",
            $"padding-inline-start: {(row.Level * IndentPerLevel).ToString(CultureInfo.InvariantCulture)}px");

        if (row.HasChildren)
        {
            builder.OpenElement(sequence++, "button");
            builder.AddAttribute(sequence++, "type", "button");
            builder.AddAttribute(sequence++, "data-slot", "tree-item-toggle");
            builder.AddAttribute(sequence++, "tabindex", "-1");
            builder.AddAttribute(
                sequence++,
                "aria-label",
                ShadcnLocalizer.Get(row.IsExpanded ? "Collapse" : "Expand"));
            builder.AddAttribute(sequence++, "disabled", row.Item.Disabled || Disabled);
            builder.AddAttribute(
                sequence++,
                "class",
                "cn-tree-item-toggle inline-flex size-5 shrink-0 items-center justify-center rounded-sm text-muted-foreground hover:bg-accent hover:text-accent-foreground disabled:pointer-events-none disabled:opacity-50");
            builder.AddAttribute(
                sequence++,
                "onclick",
                EventCallback.Factory.Create<MouseEventArgs>(this, () => HandleToggleClickAsync(row)));
            builder.AddEventStopPropagationAttribute(sequence++, "onclick", true);

            if (row.IsLoading)
            {
                builder.OpenComponent<LoaderIcon>(sequence++);
                builder.AddAttribute(sequence++, "Class", "size-4 animate-spin");
                builder.AddAttribute(sequence++, "data-slot", "tree-loading");
                builder.CloseComponent();
            }
            else
            {
                builder.OpenComponent<ChevronRightIcon>(sequence++);
                builder.AddAttribute(
                    sequence++,
                    "Class",
                    row.IsExpanded ? "size-4 rotate-90 transition-transform" : "size-4 transition-transform");
                builder.CloseComponent();
            }

            builder.CloseElement();
        }
        else
        {
            builder.OpenElement(sequence++, "span");
            builder.AddAttribute(sequence++, "data-slot", "tree-item-spacer");
            builder.AddAttribute(sequence++, "aria-hidden", "true");
            builder.AddAttribute(sequence++, "class", "size-5 shrink-0");
            builder.CloseElement();
        }

        if (row.Item.Icon is { } icon)
        {
            builder.OpenElement(sequence++, "span");
            builder.AddAttribute(sequence++, "data-slot", "tree-item-icon");
            builder.AddAttribute(sequence++, "aria-hidden", "true");
            builder.AddAttribute(sequence++, "class", "cn-tree-item-icon inline-flex size-4 shrink-0 items-center justify-center text-muted-foreground");
            if (icon is RenderFragment fragment)
            {
                builder.AddContent(sequence++, fragment);
            }
            else
            {
                builder.AddContent(sequence++, icon.ToString());
            }

            builder.CloseElement();
        }

        builder.OpenElement(sequence++, "span");
        builder.AddAttribute(sequence++, "data-slot", "tree-item-label");
        builder.AddAttribute(sequence++, "class", "cn-tree-item-label min-w-0 flex-1 truncate");
        if (EffectiveItemTemplate is not null)
        {
            builder.AddContent(sequence++, EffectiveItemTemplate(row.Item));
        }
        else
        {
            builder.AddContent(sequence++, LabelOf(row.Item));
        }

        builder.CloseElement();

        if (Checkable && row.Item.Checkable)
        {
            builder.OpenElement(sequence++, "span");
            builder.AddAttribute(sequence++, "role", "checkbox");
            builder.AddAttribute(sequence++, "data-slot", "tree-checkbox");
            builder.AddAttribute(sequence++, "tabindex", "-1");
            builder.AddAttribute(
                sequence++,
                "aria-checked",
                row.IsIndeterminate ? "mixed" : row.IsChecked ? "true" : "false");
            builder.AddAttribute(
                sequence++,
                "data-state",
                row.IsIndeterminate ? "indeterminate" : row.IsChecked ? "checked" : "unchecked");
            builder.AddAttribute(
                sequence++,
                "class",
                "cn-tree-checkbox inline-flex size-4 shrink-0 items-center justify-center rounded-[4px] border border-input text-current");
            builder.AddAttribute(
                sequence++,
                "onclick",
                EventCallback.Factory.Create<MouseEventArgs>(this, () => HandleCheckClickAsync(row)));
            builder.AddEventStopPropagationAttribute(sequence++, "onclick", true);

            if (row.IsIndeterminate)
            {
                builder.OpenComponent<MinusIcon>(sequence++);
                builder.AddAttribute(sequence++, "Class", "size-3");
                builder.CloseComponent();
            }
            else if (row.IsChecked)
            {
                builder.OpenComponent<CheckIcon>(sequence++);
                builder.AddAttribute(sequence++, "Class", "size-3");
                builder.CloseComponent();
            }

            builder.CloseElement();
        }

        builder.CloseElement();
        builder.CloseElement();

        if (_lazyErrors.ContainsKey(row.Key))
        {
            builder.OpenElement(sequence++, "div");
            builder.AddAttribute(sequence++, "role", "none");
            builder.AddAttribute(sequence++, "data-slot", "tree-load-error-row");
            builder.AddAttribute(sequence++, "data-tree-key", row.Key);
            builder.AddAttribute(
                sequence++,
                "class",
                "cn-tree-load-error flex items-center gap-2 px-2 py-1 text-xs text-destructive");
            builder.AddAttribute(
                sequence++,
                "style",
                $"padding-inline-start: {((row.Level + 1) * IndentPerLevel).ToString(CultureInfo.InvariantCulture)}px");
            builder.OpenElement(sequence++, "span");
            builder.AddAttribute(sequence++, "data-slot", "tree-load-error");
            builder.AddContent(sequence++, EffectiveChildLoadErrorText);
            builder.CloseElement();
            builder.OpenElement(sequence++, "button");
            builder.AddAttribute(sequence++, "type", "button");
            builder.AddAttribute(sequence++, "data-slot", "tree-load-retry");
            builder.AddAttribute(
                sequence++,
                "class",
                "cn-tree-retry rounded-sm border border-border px-1.5 py-0.5 text-foreground hover:bg-accent");
            builder.AddAttribute(
                sequence++,
                "onclick",
                EventCallback.Factory.Create<MouseEventArgs>(this, () => RetryChildLoadAsync(row)));
            builder.AddEventStopPropagationAttribute(sequence++, "onclick", true);
            builder.AddContent(sequence++, ShadcnLocalizer.Get("Retry"));
            builder.CloseElement();
            builder.CloseElement();
        }

        if (includeChildren && row.IsExpanded && row.Children.Count > 0)
        {
            builder.OpenElement(sequence++, "div");
            builder.AddAttribute(sequence++, "role", "group");
            builder.AddAttribute(sequence++, "data-slot", "tree-group");
            builder.AddAttribute(
                sequence++,
                "class",
                ShowLines ? "cn-tree-group ms-4 border-l border-border/60 ps-1" : "cn-tree-group");
            RenderRows(builder, row.Children);
            builder.CloseElement();
        }
    }

    private static string ContentClasses(TreeRow row)
    {
        var classes = "cn-tree-item-content flex min-h-8 items-center gap-1.5 rounded-md px-2 py-1 select-none";
        if (row.IsSelected)
        {
            classes += " bg-accent text-accent-foreground";
        }
        else
        {
            classes += " hover:bg-accent/60";
        }

        if (row.Item.Disabled)
        {
            classes += " pointer-events-none opacity-50";
        }

        return classes;
    }

    private sealed class TreeRow(
        TreeItem<TValue> item,
        string key,
        int level,
        TreeRow? parent)
    {
        public TreeItem<TValue> Item { get; } = item;

        public string Key { get; } = key;

        public int Level { get; } = level;

        public TreeRow? Parent { get; } = parent;

        public List<TreeRow> Children { get; set; } = [];

        public bool HasChildren { get; set; }

        public bool IsExpanded { get; set; }

        public bool IsChecked { get; set; }

        public bool IsSelected { get; set; }

        public bool IsIndeterminate { get; set; }

        public bool IsLoading { get; set; }

        /// <summary>True when the row itself matched the active search query.</summary>
        public bool Matched { get; set; }

        /// <summary>Copies this row into a render-only row with a filtered child list.</summary>
        internal TreeRow Clone(IReadOnlyList<TreeRow> children)
        {
            var clone = new TreeRow(Item, Key, Level, Parent)
            {
                HasChildren = HasChildren,
                IsExpanded = IsExpanded,
                IsChecked = IsChecked,
                IsSelected = IsSelected,
                IsIndeterminate = IsIndeterminate,
                IsLoading = IsLoading,
            };
            clone.Children = children as List<TreeRow> ?? [.. children];
            return clone;
        }
    }
}
