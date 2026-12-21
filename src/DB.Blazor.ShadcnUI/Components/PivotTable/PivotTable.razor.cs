using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A data-driven pivot table: it groups <see cref="Items"/> by the distinct keys of
/// <see cref="Rows"/> and <see cref="Columns"/> and aggregates every <see cref="Measures"/> entry in
/// the resulting cells.
/// </summary>
/// <remarks>
/// <para>
/// The component replaces Radzen's <c>RadzenPivotDataGrid</c> with the shadcn Table tokens: the
/// nested row and column headers are built from the data (there are no declarative row/column
/// groups), rows expand and collapse, headers sort, and row, column and grand totals are optional.
/// </para>
/// <para>
/// It renders no JavaScript: sticky headers, the expander chevron rotation and the numeric
/// alignment are inline style/CSS only. Cells, headers and totals keep the
/// <c>pivot-table</c>/<c>pivot-row-header</c>/<c>pivot-column-header</c>/<c>pivot-cell</c>/<c>pivot-total</c>/<c>pivot-expander</c>
/// slots, and the markup is a real <c>&lt;table&gt;</c>, so <c>scope</c>, <c>aria-sort</c> and
/// <c>aria-expanded</c> are exposed to assistive technology.
/// </para>
/// <para>
/// The grouping tree is built once per data/parameter change and cached; expanding or collapsing a
/// row only re-flattens the visible rows. Every node aggregates its items in a single pass (one
/// accumulator per leaf, filled by the item's own column path) instead of scanning the node once per
/// leaf, which keeps a render proportional to <c>items × measures</c> rather than
/// <c>items × measures × leaves</c>.
/// </para>
/// </remarks>
/// <typeparam name="TItem">The row item type.</typeparam>
public partial class PivotTable<TItem> : ShadcnComponent
{
    private const string NullKey = "\u0000";
    private const string PathSeparator = "\u001F";

    private readonly Dictionary<string, bool> _expansionOverrides = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PivotSortDirection> _rowSorts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PivotSortDirection> _columnSorts = new(StringComparer.Ordinal);
    private string? _valueSortMeasureId;
    private PivotSortDirection _valueSortDirection = PivotSortDirection.None;

    private readonly KeyedHandlers<PivotField<TItem>, MouseEventArgs> _rowSortHandlers = new();
    private readonly KeyedHandlers<PivotField<TItem>, MouseEventArgs> _columnSortHandlers = new();
    private readonly KeyedHandlers<PivotMeasure<TItem>, MouseEventArgs> _valueSortHandlers = new();
    private readonly KeyedHandlers<PivotRowNode, MouseEventArgs> _rowToggleHandlers = new();
    private Action<PivotField<TItem>, MouseEventArgs>? _rowSortDelegate;
    private Action<PivotField<TItem>, MouseEventArgs>? _columnSortDelegate;
    private Action<PivotMeasure<TItem>, MouseEventArgs>? _valueSortDelegate;
    private Action<PivotRowNode, MouseEventArgs>? _rowToggleDelegate;

    private PivotView? _view;
    private List<PivotVisibleRow>? _visibleRows;
    private IReadOnlyList<TItem>? _viewItems;
    private IReadOnlyList<PivotField<TItem>>? _viewRows;
    private IReadOnlyList<PivotField<TItem>>? _viewColumns;
    private IReadOnlyList<PivotMeasure<TItem>>? _viewMeasures;
    private RenderFragment<PivotCellContext<TItem>>? _viewCellTemplate;
    private RenderFragment<PivotVisibleRow>? _pivotRowTemplate;
    private DataTableDensity _viewDensity;
    private PivotAggregate _viewAggregate;

    /// <summary>The rows to pivot.</summary>
    /// <remarks>
    /// A new list instance invalidates the cached grouping tree automatically. Call
    /// <see cref="Refresh"/> after mutating the same list in place.
    /// </remarks>
    [Parameter]
    public IReadOnlyList<TItem> Items { get; set; } = Array.Empty<TItem>();

    /// <summary>The row fields, outermost first. Every field nests one more level of row groups.</summary>
    [Parameter]
    public IReadOnlyList<PivotField<TItem>> Rows { get; set; } = Array.Empty<PivotField<TItem>>();

    /// <summary>The column fields, outermost first. Every field nests one more level of column groups.</summary>
    [Parameter]
    public IReadOnlyList<PivotField<TItem>> Columns { get; set; } = Array.Empty<PivotField<TItem>>();

    /// <summary>The measures aggregated in every cell. With more than one the header gets a measure row.</summary>
    [Parameter]
    public IReadOnlyList<PivotMeasure<TItem>> Measures { get; set; } = Array.Empty<PivotMeasure<TItem>>();

    /// <summary>
    /// The default aggregate of every measure. A <see cref="PivotMeasure{TItem}.Aggregate"/> overrides
    /// it per measure. Defaults to <see cref="PivotAggregate.Sum"/>.
    /// </summary>
    [Parameter]
    public PivotAggregate Aggregate { get; set; } = PivotAggregate.Sum;

    /// <summary>
    /// Adds a "Total" column with one cell per measure on every row group. Defaults to <c>true</c>.
    /// When it is <c>false</c> but <see cref="ShowGrandTotal"/> is on, the column still renders
    /// (the grand total lives in its intersection) and shows the row aggregates.
    /// </summary>
    [Parameter]
    public bool ShowRowTotals { get; set; } = true;

    /// <summary>Adds a footer row with the aggregate of every column. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool ShowColumnTotals { get; set; } = true;

    /// <summary>
    /// Shows the overall aggregate in the intersection of the total row and the total column.
    /// It implies the row-total column (the only place the intersection can live). Defaults to
    /// <c>true</c>.
    /// </summary>
    [Parameter]
    public bool ShowGrandTotal { get; set; } = true;

    /// <summary>
    /// Renders clickable row, column and measure headers that cycle the sort ascending → descending
    /// → none. <see cref="PivotField{TItem}.Sort"/> still sets the initial order when this is off.
    /// Defaults to <c>true</c>.
    /// </summary>
    [Parameter]
    public bool Sortable { get; set; } = true;

    /// <summary>
    /// Renders the expander of a row group and hides the descendants of a collapsed group. When off,
    /// every row level is rendered and no expander appears. Defaults to <c>true</c>.
    /// </summary>
    [Parameter]
    public bool Expandable { get; set; } = true;

    /// <summary>
    /// How many row levels start expanded: a group at depth <c>d</c> is open while
    /// <c>d &lt; DefaultExpandedDepth</c>. <c>0</c> (the default) shows only the outermost row level,
    /// <c>int.MaxValue</c> expands every level.
    /// </summary>
    [Parameter]
    public int DefaultExpandedDepth { get; set; }

    /// <summary>
    /// Renders only the visible rows inside a scrolling ancestor (<c>Virtualize</c> instead of a
    /// plain row loop). The DOM gets the framework's spacer <c>tr</c> elements, so the table needs
    /// a scroll container (the consumer's wrapper or the document root). Off by default: a pivot is
    /// usually small enough, and virtualization changes the DOM.
    /// </summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>Estimated row height in pixels used by <see cref="Virtualize"/> before measuring.</summary>
    [Parameter]
    public float VirtualizeItemSize { get; set; } = 40f;

    /// <summary>Extra rows rendered above and below the viewport by <see cref="Virtualize"/>.</summary>
    [Parameter]
    public int VirtualizeOverscanCount { get; set; } = 3;

    /// <summary>Row density; <see cref="DataTableDensity.Compact"/> tightens the cell padding like the data table.</summary>
    [Parameter]
    public DataTableDensity Density { get; set; } = DataTableDensity.Default;

    /// <summary>Text of the row spanning the table when there is nothing to aggregate.</summary>
    [Parameter]
    public string? EmptyText { get; set; }

    /// <summary>The accessible name of the table (<c>aria-label</c>).</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Optional cell renderer. It receives the aggregated value and the items of the bucket and
    /// replaces the default formatted text in value, row-total and column-total cells. Totals set
    /// <see cref="PivotCellContext{TItem}.IsTotal"/>.
    /// </summary>
    [Parameter]
    public RenderFragment<PivotCellContext<TItem>>? CellTemplate { get; set; }

    private string? Classes => MergeClass("w-full");

    private string DensityName => Density == DataTableDensity.Compact ? "compact" : "default";

    private string EffectiveEmptyText => EmptyText ?? ShadcnLocalizer.Get("No data.");

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Pivot table");

    private bool HasRowTotals => ShowRowTotals || ShowGrandTotal;

    private bool HasFooter => ShowColumnTotals || ShowGrandTotal;

    private int HeaderRowCount =>
        (Columns.Count == 0 ? 0 : Columns.Count) + (Measures.Count > 0 ? 1 : 0);

    private int MeasureHeaderRowIndex =>
        Measures.Count == 0 ? -1 : Columns.Count == 0 ? 0 : Columns.Count;

    private string TotalHeaderLabel => ShadcnLocalizer.Get("Total");

    private PivotView View => _view ??= BuildView();

    private IReadOnlyList<PivotVisibleRow> VisibleRows => _visibleRows ??= BuildVisibleRows();

    /// <summary>The visible rows as a collection: <c>Virtualize.Items</c> takes <see cref="ICollection{T}"/>.</summary>
    private ICollection<PivotVisibleRow> VirtualRows => _visibleRows ??= BuildVisibleRows();

    /// <summary>
    /// Drops the cached grouping tree. Call it after mutating <see cref="Items"/> in place; a new
    /// list instance, or a new field/measure list, invalidates the cache automatically.
    /// </summary>
    public void Refresh()
    {
        InvalidateView();
        StateHasChanged();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_viewItems, Items) ||
            !ReferenceEquals(_viewRows, Rows) ||
            !ReferenceEquals(_viewColumns, Columns) ||
            !ReferenceEquals(_viewMeasures, Measures) ||
            !ReferenceEquals(_viewCellTemplate, CellTemplate) ||
            _viewDensity != Density ||
            _viewAggregate != Aggregate)
        {
            _viewItems = Items;
            _viewRows = Rows;
            _viewColumns = Columns;
            _viewMeasures = Measures;
            _viewCellTemplate = CellTemplate;
            _viewDensity = Density;
            _viewAggregate = Aggregate;
            InvalidateView();
        }

        // Expansion/expandable/default-depth live in dictionaries and parameters, so the visible
        // rows are cheap to re-flatten on every parameter set while the tree stays cached.
        _visibleRows = null;
    }

    private string? HeaderCellClass => Density == DataTableDensity.Compact ? "h-8 px-2" : null;

    private string? BodyCellClass => Density == DataTableDensity.Compact ? "px-2 py-1" : null;

    private string HeaderHeight => Density == DataTableDensity.Compact ? "2" : "2.5";

    private static string NumericStyle => "font-variant-numeric: tabular-nums;";

    private string HeaderCellStyle(int rowIndex)
    {
        var top = (Density == DataTableDensity.Compact ? 2d : 2.5d) * rowIndex;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"position: sticky; top: {top:0.###}rem; height: {HeaderHeight}rem; z-index: {30 - rowIndex}; background-color: var(--background);");
    }

    private static string RowHeaderStyle(int depth) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"position: sticky; left: 0; z-index: 2; background-color: var(--background); padding-inline-start: {(depth * 18) + 8}px;");

    private PivotView BuildView()
    {
        var itemRefs = new List<ItemRef>(Items.Count);
        for (var index = 0; index < Items.Count; index++)
        {
            itemRefs.Add(new ItemRef(Items[index], index));
        }

        var leafBase = new int[Items.Count];
        var leaves = BuildLeaves(itemRefs, leafBase);
        var roots = BuildRowNodes(itemRefs, leaves, leafBase);
        var headerGroups = BuildHeaderGroups(leaves);
        var (columnTotals, grandTotals) = BuildTotals(leaves, leafBase);
        var columnItems = BuildColumnItems(leaves, leafBase);

        var headerStyles = new string[HeaderRowCount];
        for (var index = 0; index < headerStyles.Length; index++)
        {
            headerStyles[index] = HeaderCellStyle(index);
        }

        var rowHeaderStyles = new string[Math.Max(1, Rows.Count)];
        for (var index = 0; index < rowHeaderStyles.Length; index++)
        {
            rowHeaderStyles[index] = RowHeaderStyle(index);
        }

        var firstHeaderStyle = headerStyles.Length == 0
            ? RowHeaderStyle(0)
            : headerStyles[0] + " left: 0; z-index: 40;";

        return new PivotView(
            leaves,
            roots,
            headerGroups,
            headerStyles,
            rowHeaderStyles,
            firstHeaderStyle,
            columnItems,
            columnTotals,
            grandTotals,
            Cx("cn-table-head align-bottom", HeaderCellClass) ?? string.Empty,
            Cx("cn-table-head text-right", HeaderCellClass) ?? string.Empty,
            Cx("cn-table-head font-normal", HeaderCellClass) ?? string.Empty,
            Cx("cn-table-head", HeaderCellClass) ?? string.Empty,
            Cx("cn-table-cell text-right", BodyCellClass) ?? string.Empty,
            Cx("cn-table-cell text-right font-medium", BodyCellClass) ?? string.Empty,
            Cx("cn-table-head font-medium", HeaderCellClass) ?? string.Empty,
            Cx("cn-table-cell text-right font-medium", BodyCellClass) ?? string.Empty,
            Rows.Count + leaves.Count + (HasRowTotals ? Measures.Count : 0));
    }

    /// <summary>Builds the column tree and flattens it into the rendered column leaves.</summary>
    private List<PivotColumnLeaf> BuildLeaves(IReadOnlyList<ItemRef> items, int[] leafBase)
    {
        var leaves = new List<PivotColumnLeaf>();
        if (Measures.Count == 0)
        {
            return leaves;
        }

        if (Columns.Count == 0)
        {
            for (var index = 0; index < Measures.Count; index++)
            {
                leaves.Add(new PivotColumnLeaf(
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    Measures[index],
                    index,
                    0,
                    string.Empty,
                    Array.Empty<string>()));
            }

            return leaves;
        }

        var keys = new List<string>(Columns.Count);
        var labels = new List<string>(Columns.Count);
        Walk(0, items, keys, labels);

        return leaves;

        void Walk(int level, IReadOnlyList<ItemRef> subset, List<string> currentKeys, List<string> currentLabels)
        {
            if (level == Columns.Count)
            {
                var baseIndex = leaves.Count;
                var prefixes = new string[currentKeys.Count];
                for (var index = 0; index < currentKeys.Count; index++)
                {
                    prefixes[index] = string.Join(PathSeparator, currentKeys.Take(index + 1));
                }

                var displayPath = string.Join("|", currentKeys.Select(DisplayKey));
                for (var index = 0; index < Measures.Count; index++)
                {
                    leaves.Add(new PivotColumnLeaf(
                        [.. currentKeys],
                        [.. currentLabels],
                        Measures[index],
                        index,
                        baseIndex,
                        displayPath,
                        prefixes));
                }

                foreach (var itemRef in subset)
                {
                    leafBase[itemRef.Index] = baseIndex;
                }

                return;
            }

            var field = Columns[level];
            foreach (var group in GroupItems(subset, field, EffectiveColumnSort(field)))
            {
                currentKeys.Add(group.Key);
                currentLabels.Add(group.Label);
                Walk(level + 1, group.Items, currentKeys, currentLabels);
                currentKeys.RemoveAt(currentKeys.Count - 1);
                currentLabels.RemoveAt(currentLabels.Count - 1);
            }
        }
    }

    /// <summary>Builds the nested row groups, computes their cells and applies the value sort.</summary>
    private List<PivotRowNode> BuildRowNodes(
        IReadOnlyList<ItemRef> items,
        IReadOnlyList<PivotColumnLeaf> leaves,
        int[] leafBase)
    {
        var leafScratch = new Accumulator[leaves.Count];
        var totalScratch = new Accumulator[Measures.Count];

        if (Rows.Count == 0)
        {
            return [CreateNode(string.Empty, string.Empty, 0, [], items, leaves, leafBase, leafScratch, totalScratch)];
        }

        return Walk(0, items, [], []);

        List<PivotRowNode> Walk(int level, IReadOnlyList<ItemRef> subset, List<string> path, List<string> labels)
        {
            var field = Rows[level];
            var nodes = new List<PivotRowNode>();
            foreach (var group in GroupItems(subset, field, EffectiveRowSort(field)))
            {
                path.Add(group.Key);
                labels.Add(group.Label);
                var node = CreateNode(
                    string.Join(PathSeparator, path),
                    group.Label,
                    level,
                    [.. labels],
                    group.Items,
                    leaves,
                    leafBase,
                    leafScratch,
                    totalScratch);

                if (level + 1 < Rows.Count)
                {
                    node.Children = Walk(level + 1, group.Items, path, labels);
                }

                path.RemoveAt(path.Count - 1);
                labels.RemoveAt(labels.Count - 1);
                nodes.Add(node);
            }

            SortByValue(nodes);
            return nodes;
        }
    }

    private PivotRowNode CreateNode(
        string pathKey,
        string label,
        int depth,
        IReadOnlyList<string> labels,
        IReadOnlyList<ItemRef> items,
        IReadOnlyList<PivotColumnLeaf> leaves,
        int[] leafBase,
        Accumulator[] leafAccumulators,
        Accumulator[] totalAccumulators)
    {
        Array.Clear(leafAccumulators);
        Array.Clear(totalAccumulators);

        for (var index = 0; index < items.Count; index++)
        {
            var itemRef = items[index];
            var baseIndex = leafBase[itemRef.Index];
            for (var measureIndex = 0; measureIndex < Measures.Count; measureIndex++)
            {
                var value = Measures[measureIndex].Value(itemRef.Item);
                if (value is null)
                {
                    continue;
                }

                var aggregate = Measures[measureIndex].Aggregate ?? Aggregate;
                leafAccumulators[baseIndex + measureIndex].Add(value.Value, aggregate);
                totalAccumulators[measureIndex].Add(value.Value, aggregate);
            }
        }

        var values = new decimal?[leaves.Count];
        for (var index = 0; index < leaves.Count; index++)
        {
            values[index] = leafAccumulators[index].Resolve(leaves[index].Measure.Aggregate ?? Aggregate);
        }

        var totals = new decimal?[Measures.Count];
        for (var index = 0; index < Measures.Count; index++)
        {
            totals[index] = totalAccumulators[index].Resolve(Measures[index].Aggregate ?? Aggregate);
        }

        return new PivotRowNode
        {
            PathKey = pathKey,
            DisplayPath = string.Join("|", labels),
            Label = label,
            Labels = labels,
            Depth = depth,
            ItemRefs = items,
            Values = values,
            Totals = totals,
            LeafItems = CellTemplate is null ? null : BuildNodeLeafItems(items, leaves, leafBase),
            Children = [],
        };
    }

    private TItem[]?[]? BuildNodeLeafItems(
        IReadOnlyList<ItemRef> items,
        IReadOnlyList<PivotColumnLeaf> leaves,
        int[] leafBase)
    {
        var buckets = new Dictionary<int, List<TItem>>();
        foreach (var itemRef in items)
        {
            var baseIndex = leafBase[itemRef.Index];
            if (!buckets.TryGetValue(baseIndex, out var bucket))
            {
                bucket = [];
                buckets.Add(baseIndex, bucket);
            }

            bucket.Add(itemRef.Item);
        }

        var leafItems = new TItem[]?[leaves.Count];
        for (var index = 0; index < leaves.Count; index++)
        {
            leafItems[index] = buckets.TryGetValue(leaves[index].BaseIndex, out var bucket) ? [.. bucket] : null;
        }

        return leafItems;
    }

    private IReadOnlyList<IReadOnlyList<TItem>> BuildColumnItems(
        IReadOnlyList<PivotColumnLeaf> leaves,
        int[] leafBase)
    {
        if (CellTemplate is null || leaves.Count == 0)
        {
            return Array.Empty<IReadOnlyList<TItem>>();
        }

        var buckets = new Dictionary<int, List<TItem>>();
        for (var index = 0; index < Items.Count; index++)
        {
            var baseIndex = leafBase[index];
            if (!buckets.TryGetValue(baseIndex, out var bucket))
            {
                bucket = [];
                buckets.Add(baseIndex, bucket);
            }

            bucket.Add(Items[index]);
        }

        var result = new IReadOnlyList<TItem>[leaves.Count];
        for (var index = 0; index < leaves.Count; index++)
        {
            result[index] = buckets.TryGetValue(leaves[index].BaseIndex, out var bucket)
                ? bucket
                : Array.Empty<TItem>();
        }

        return result;
    }

    private (IReadOnlyList<decimal?> ColumnTotals, IReadOnlyList<decimal?> GrandTotals) BuildTotals(
        IReadOnlyList<PivotColumnLeaf> leaves,
        int[] leafBase)
    {
        if (leaves.Count == 0)
        {
            return (Array.Empty<decimal?>(), Array.Empty<decimal?>());
        }

        // Both totals are always computed: the one pass is cheap and the footer can be toggled
        // without rebuilding the grouping tree.
        var columnAccumulators = new Accumulator[leaves.Count];
        var grandAccumulators = new Accumulator[Measures.Count];

        for (var index = 0; index < Items.Count; index++)
        {
            var baseIndex = leafBase[index];
            for (var measureIndex = 0; measureIndex < Measures.Count; measureIndex++)
            {
                var value = Measures[measureIndex].Value(Items[index]);
                if (value is null)
                {
                    continue;
                }

                var aggregate = Measures[measureIndex].Aggregate ?? Aggregate;
                columnAccumulators[baseIndex + measureIndex].Add(value.Value, aggregate);
                grandAccumulators[measureIndex].Add(value.Value, aggregate);
            }
        }

        var columnTotals = new decimal?[leaves.Count];
        for (var index = 0; index < leaves.Count; index++)
        {
            columnTotals[index] = columnAccumulators[index].Resolve(leaves[index].Measure.Aggregate ?? Aggregate);
        }

        var grandTotals = new decimal?[Measures.Count];
        for (var index = 0; index < Measures.Count; index++)
        {
            grandTotals[index] = grandAccumulators[index].Resolve(Measures[index].Aggregate ?? Aggregate);
        }

        return (columnTotals, grandTotals);
    }

    private IReadOnlyList<IReadOnlyList<PivotHeaderGroup>> BuildHeaderGroups(
        IReadOnlyList<PivotColumnLeaf> leaves)
    {
        var result = new IReadOnlyList<PivotHeaderGroup>[Columns.Count];
        for (var level = 0; level < Columns.Count; level++)
        {
            var groups = new List<PivotHeaderGroup>();
            foreach (var leaf in leaves)
            {
                var key = leaf.KeyPrefixes[level];
                if (groups.Count > 0 && groups[^1].Key == key)
                {
                    groups[^1].Span++;
                    continue;
                }

                groups.Add(new PivotHeaderGroup(key, leaf.Labels[level], 1, Columns[level]));
            }

            result[level] = groups;
        }

        return result;
    }

    private List<PivotVisibleRow> BuildVisibleRows()
    {
        var rows = new List<PivotVisibleRow>();
        foreach (var root in View.Roots)
        {
            Flatten(root, rows);
        }

        return rows;
    }

    private void SortByValue(List<PivotRowNode> nodes)
    {
        if (_valueSortMeasureId is null || _valueSortDirection == PivotSortDirection.None)
        {
            return;
        }

        var measureIndex = IndexOfMeasure(_valueSortMeasureId);
        if (measureIndex < 0)
        {
            return;
        }

        var ascending = _valueSortDirection == PivotSortDirection.Ascending;
        var sorted = (ascending
                ? nodes.OrderBy(node => node.Totals[measureIndex] ?? decimal.MaxValue)
                : nodes.OrderByDescending(node => node.Totals[measureIndex] ?? decimal.MinValue))
            .ThenBy(node => node.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        nodes.Clear();
        nodes.AddRange(sorted);
    }

    private int IndexOfMeasure(string id)
    {
        for (var index = 0; index < Measures.Count; index++)
        {
            if (string.Equals(Measures[index].Id, id, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Groups the items by the field key, keeping the first-seen order and applying the field sort.</summary>
    private static List<PivotGroup> GroupItems(
        IReadOnlyList<ItemRef> items,
        PivotField<TItem> field,
        PivotSortDirection direction)
    {
        var groups = new List<PivotGroup>();
        var byKey = new Dictionary<string, PivotGroup>(StringComparer.Ordinal);
        foreach (var itemRef in items)
        {
            var key = field.Key(itemRef.Item) ?? NullKey;
            if (!byKey.TryGetValue(key, out var group))
            {
                var label = field.Label?.Invoke(itemRef.Item);
                group = new PivotGroup(key, string.IsNullOrEmpty(label) ? DisplayKey(key) : label, []);
                byKey.Add(key, group);
                groups.Add(group);
            }

            group.Items.Add(itemRef);
        }

        if (direction == PivotSortDirection.None)
        {
            return groups;
        }

        var comparer = StringComparer.CurrentCultureIgnoreCase;
        return direction == PivotSortDirection.Ascending
            ? [.. groups.OrderBy(group => group.Label, comparer)]
            : [.. groups.OrderByDescending(group => group.Label, comparer)];
    }

    private static string DisplayKey(string key) =>
        key == NullKey ? ShadcnLocalizer.Get("(blank)") : key;

    private string FormatValue(decimal? value, PivotMeasure<TItem> measure)
    {
        if (value is null)
        {
            return "\u2014";
        }

        if (measure.Formatter is { } formatter)
        {
            return formatter(value.Value);
        }

        var aggregate = measure.Aggregate ?? Aggregate;
        var format = measure.Format ?? (aggregate == PivotAggregate.Count ? "0" : "0.##");
        return value.Value.ToString(format, ShadcnLocalizer.CurrentCulture);
    }

    private PivotCellContext<TItem> CreateCellContext(
        PivotRowNode node,
        PivotColumnLeaf leaf,
        int leafIndex,
        decimal? value,
        bool isTotal)
    {
        return new PivotCellContext<TItem>
        {
            Items = node.LeafItems?[leafIndex] ?? Array.Empty<TItem>(),
            Value = value,
            Measure = leaf.Measure,
            RowPath = node.Labels,
            ColumnPath = leaf.Labels,
            RowDepth = node.Depth,
            IsTotal = isTotal,
            FormattedValue = FormatValue(value, leaf.Measure),
        };
    }

    private PivotCellContext<TItem> CreateTotalContext(
        PivotRowNode node,
        PivotMeasure<TItem> measure,
        decimal? value,
        bool isTotal)
    {
        return new PivotCellContext<TItem>
        {
            Items = NodeItems(node),
            Value = value,
            Measure = measure,
            RowPath = node.Labels,
            ColumnPath = [],
            RowDepth = node.Depth,
            IsTotal = isTotal,
            FormattedValue = FormatValue(value, measure),
        };
    }

    private PivotCellContext<TItem> CreateColumnTotalContext(
        PivotColumnLeaf leaf,
        int leafIndex,
        decimal? value)
    {
        return new PivotCellContext<TItem>
        {
            Items = View.ColumnItems.Count > leafIndex ? View.ColumnItems[leafIndex] : Array.Empty<TItem>(),
            Value = value,
            Measure = leaf.Measure,
            RowPath = [],
            ColumnPath = leaf.Labels,
            RowDepth = 0,
            IsTotal = true,
            FormattedValue = FormatValue(value, leaf.Measure),
        };
    }

    private PivotCellContext<TItem> CreateGrandTotalContext(PivotMeasure<TItem> measure, decimal? value)
    {
        return new PivotCellContext<TItem>
        {
            Items = Items,
            Value = value,
            Measure = measure,
            RowPath = [],
            ColumnPath = [],
            RowDepth = 0,
            IsTotal = true,
            FormattedValue = FormatValue(value, measure),
        };
    }

    private IReadOnlyList<TItem> NodeItems(PivotRowNode node) =>
        node.ItemsCache ??= [.. node.ItemRefs.Select(itemRef => itemRef.Item)];

    private bool IsExpanded(PivotRowNode node)
    {
        if (!Expandable || node.Children.Count == 0)
        {
            return true;
        }

        if (_expansionOverrides.TryGetValue(node.PathKey, out var overridden))
        {
            return overridden;
        }

        return node.Depth < DefaultExpandedDepth;
    }

    private void ToggleRow(PivotRowNode node)
    {
        _expansionOverrides[node.PathKey] = !IsExpanded(node);
        _visibleRows = null;
    }

    private void Flatten(PivotRowNode node, List<PivotVisibleRow> rows)
    {
        var expanded = IsExpanded(node);
        rows.Add(new PivotVisibleRow(node, expanded, Expandable && node.Children.Count > 0));
        if (!expanded)
        {
            return;
        }

        foreach (var child in node.Children)
        {
            Flatten(child, rows);
        }
    }

    private PivotSortDirection EffectiveRowSort(PivotField<TItem> field) =>
        _rowSorts.TryGetValue(field.Id, out var direction) ? direction : field.Sort;

    private PivotSortDirection EffectiveColumnSort(PivotField<TItem> field) =>
        _columnSorts.TryGetValue(field.Id, out var direction) ? direction : field.Sort;

    private void ToggleRowSort(PivotField<TItem> field)
    {
        _rowSorts[field.Id] = Next(EffectiveRowSort(field));
        InvalidateView();
    }

    private void ToggleColumnSort(PivotField<TItem> field)
    {
        _columnSorts[field.Id] = Next(EffectiveColumnSort(field));
        InvalidateView();
    }

    private void ToggleValueSort(PivotMeasure<TItem> measure)
    {
        var current = string.Equals(_valueSortMeasureId, measure.Id, StringComparison.Ordinal)
            ? _valueSortDirection
            : PivotSortDirection.None;

        var next = Next(current);
        _valueSortDirection = next;
        _valueSortMeasureId = next == PivotSortDirection.None ? null : measure.Id;
        InvalidateView();
    }

    private Action<MouseEventArgs> RowSortHandler(PivotField<TItem> field) =>
        _rowSortHandlers.ForAction(field, _rowSortDelegate ??= HandleRowSort);

    private void HandleRowSort(PivotField<TItem> field, MouseEventArgs args) => ToggleRowSort(field);

    private Action<MouseEventArgs> ColumnSortHandler(PivotField<TItem> field) =>
        _columnSortHandlers.ForAction(field, _columnSortDelegate ??= HandleColumnSort);

    private void HandleColumnSort(PivotField<TItem> field, MouseEventArgs args) => ToggleColumnSort(field);

    private Action<MouseEventArgs> ValueSortHandler(PivotMeasure<TItem> measure) =>
        _valueSortHandlers.ForAction(measure, _valueSortDelegate ??= HandleValueSort);

    private void HandleValueSort(PivotMeasure<TItem> measure, MouseEventArgs args) => ToggleValueSort(measure);

    private Action<MouseEventArgs> RowToggleHandler(PivotRowNode node) =>
        _rowToggleHandlers.ForAction(node, _rowToggleDelegate ??= HandleRowToggle);

    private void HandleRowToggle(PivotRowNode node, MouseEventArgs args) => ToggleRow(node);

    private void InvalidateView()
    {
        _view = null;
        _visibleRows = null;
        _rowToggleHandlers.Clear();
        _rowSortHandlers.Clear();
        _columnSortHandlers.Clear();
        _valueSortHandlers.Clear();
    }

    private static PivotSortDirection Next(PivotSortDirection direction) => direction switch
    {
        PivotSortDirection.None => PivotSortDirection.Ascending,
        PivotSortDirection.Ascending => PivotSortDirection.Descending,
        _ => PivotSortDirection.None,
    };

    private PivotSortDirection EffectiveValueSort(PivotMeasure<TItem> measure) =>
        string.Equals(_valueSortMeasureId, measure.Id, StringComparison.Ordinal)
            ? _valueSortDirection
            : PivotSortDirection.None;

    private static string? AriaSort(PivotSortDirection direction) => direction switch
    {
        PivotSortDirection.Ascending => "ascending",
        PivotSortDirection.Descending => "descending",
        _ => "none",
    };

    private static string SortLabel(string header) => ShadcnLocalizer.Format("Sort by {0}", header);

    private static string ExpandLabel(string label) => ShadcnLocalizer.Format("Expand {0}", label);

    private static string CollapseLabel(string label) => ShadcnLocalizer.Format("Collapse {0}", label);

    private readonly record struct ItemRef(TItem Item, int Index);

    private struct Accumulator
    {
        private decimal _sum;
        private int _count;
        private decimal? _min;
        private decimal? _max;

        public void Add(decimal value, PivotAggregate aggregate)
        {
            switch (aggregate)
            {
                case PivotAggregate.Count:
                    _count++;
                    break;
                case PivotAggregate.Sum:
                case PivotAggregate.Average:
                    _sum += value;
                    _count++;
                    break;
                case PivotAggregate.Min:
                    _min = _min is null || value < _min ? value : _min;
                    break;
                case PivotAggregate.Max:
                    _max = _max is null || value > _max ? value : _max;
                    break;
            }
        }

        public decimal? Resolve(PivotAggregate aggregate) => aggregate switch
        {
            PivotAggregate.Count => _count,
            PivotAggregate.Sum when _count > 0 => _sum,
            PivotAggregate.Average when _count > 0 => _sum / _count,
            PivotAggregate.Min => _min,
            PivotAggregate.Max => _max,
            _ => null,
        };
    }

    private sealed class PivotGroup(string key, string label, List<ItemRef> items)
    {
        public string Key { get; } = key;

        public string Label { get; } = label;

        public List<ItemRef> Items { get; } = items;
    }

    private sealed record PivotColumnLeaf(
        IReadOnlyList<string> Keys,
        IReadOnlyList<string> Labels,
        PivotMeasure<TItem> Measure,
        int MeasureIndex,
        int BaseIndex,
        string DisplayPath,
        IReadOnlyList<string> KeyPrefixes);

    private sealed class PivotHeaderGroup(string key, string label, int span, PivotField<TItem> field)
    {
        public string Key { get; } = key;

        public string Label { get; } = label;

        public int Span { get; set; } = span;

        public PivotField<TItem> Field { get; } = field;
    }

    private sealed class PivotRowNode
    {
        public required string PathKey { get; init; }

        public required string DisplayPath { get; init; }

        public required string Label { get; init; }

        public required IReadOnlyList<string> Labels { get; init; }

        public required int Depth { get; init; }

        public required IReadOnlyList<ItemRef> ItemRefs { get; init; }

        public required decimal?[] Values { get; init; }

        public required decimal?[] Totals { get; init; }

        public required TItem[]?[]? LeafItems { get; init; }

        public IReadOnlyList<TItem>? ItemsCache { get; set; }

        public List<PivotRowNode> Children { get; set; } = [];
    }

    private sealed record PivotVisibleRow(PivotRowNode Node, bool Expanded, bool CanExpand);

    private sealed record PivotView(
        IReadOnlyList<PivotColumnLeaf> Leaves,
        IReadOnlyList<PivotRowNode> Roots,
        IReadOnlyList<IReadOnlyList<PivotHeaderGroup>> HeaderGroups,
        IReadOnlyList<string> HeaderStyles,
        IReadOnlyList<string> RowHeaderStyles,
        string FirstHeaderStyle,
        IReadOnlyList<IReadOnlyList<TItem>> ColumnItems,
        IReadOnlyList<decimal?> ColumnTotals,
        IReadOnlyList<decimal?> GrandTotals,
        string HeaderClass,
        string ColumnHeaderClass,
        string RowHeaderClass,
        string EmptyRowHeaderClass,
        string CellClass,
        string TotalCellClass,
        string FooterLabelClass,
        string FooterCellClass,
        int ColumnCount);
}
