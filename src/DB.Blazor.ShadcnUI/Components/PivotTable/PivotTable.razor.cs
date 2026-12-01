using System.Globalization;
using Microsoft.AspNetCore.Components;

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

    /// <summary>The rows to pivot.</summary>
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

    /// <summary>Adds a "Total" column with one cell per measure on every row group. Defaults to <c>true</c>.</summary>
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

    /// <summary>Row density; <see cref="DataTableDensity.Compact"/> tightens the cell padding like the data table.</summary>
    [Parameter]
    public DataTableDensity Density { get; set; } = DataTableDensity.Default;

    /// <summary>Text of the row spanning the table when there is nothing to aggregate.</summary>
    [Parameter]
    public string EmptyText { get; set; } = "No data.";

    /// <summary>The accessible name of the table (<c>aria-label</c>).</summary>
    [Parameter]
    public string AriaLabel { get; set; } = "Pivot table";

    /// <summary>
    /// Optional cell renderer. It receives the aggregated value and the items of the bucket and
    /// replaces the default formatted text in value, row-total and column-total cells. Totals set
    /// <see cref="PivotCellContext{TItem}.IsTotal"/>.
    /// </summary>
    [Parameter]
    public RenderFragment<PivotCellContext<TItem>>? CellTemplate { get; set; }

    private string? Classes => MergeClass("w-full");

    private string DensityName => Density == DataTableDensity.Compact ? "compact" : "default";

    private bool HasRowTotals => ShowRowTotals || ShowGrandTotal;

    private bool HasFooter => ShowColumnTotals || ShowGrandTotal;

    private int HeaderRowCount =>
        (Columns.Count == 0 ? 0 : Columns.Count) + (Measures.Count > 0 ? 1 : 0);

    private int MeasureHeaderRowIndex =>
        Measures.Count == 0 ? -1 : Columns.Count == 0 ? 0 : Columns.Count;

    private string TotalHeaderLabel => ShowRowTotals ? "Total" : "Grand total";

    private string? HeaderCellClass => Density == DataTableDensity.Compact ? "h-8 px-2" : null;

    private string? BodyCellClass => Density == DataTableDensity.Compact ? "px-2 py-1" : null;

    private static string HeaderCellStyle(int rowIndex) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"position: sticky; top: {rowIndex * 40}px; z-index: {30 - rowIndex}; background-color: var(--background);");

    private static string RowHeaderStyle(int depth) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"position: sticky; left: 0; z-index: 2; background-color: var(--background); padding-inline-start: {(depth * 18) + 8}px;");

    private static string NumericStyle => "font-variant-numeric: tabular-nums;";

    private PivotView BuildView()
    {
        var leaves = BuildLeaves();
        var roots = BuildRowNodes(leaves);
        var visible = new List<PivotRowNode>();
        foreach (var root in roots)
        {
            Flatten(root, visible);
        }

        return new PivotView(leaves, roots, visible);
    }

    /// <summary>Builds the column tree and flattens it into the rendered column leaves.</summary>
    private List<PivotColumnLeaf> BuildLeaves()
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
                leaves.Add(new PivotColumnLeaf([], [], Measures[index], index));
            }

            return leaves;
        }

        var keys = new List<string>(Columns.Count);
        var labels = new List<string>(Columns.Count);
        Walk(0, Items, keys, labels);

        return leaves;

        void Walk(int level, IReadOnlyList<TItem> subset, List<string> currentKeys, List<string> currentLabels)
        {
            if (level == Columns.Count)
            {
                for (var index = 0; index < Measures.Count; index++)
                {
                    leaves.Add(new PivotColumnLeaf([.. currentKeys], [.. currentLabels], Measures[index], index));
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
    private List<PivotRowNode> BuildRowNodes(IReadOnlyList<PivotColumnLeaf> leaves)
    {
        if (Rows.Count == 0)
        {
            var node = CreateNode(string.Empty, string.Empty, 0, [], Items, leaves);
            return [node];
        }

        return Walk(0, Items, [], []);

        List<PivotRowNode> Walk(int level, IReadOnlyList<TItem> subset, List<string> path, List<string> labels)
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
                    leaves);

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
        IReadOnlyList<TItem> items,
        IReadOnlyList<PivotColumnLeaf> leaves)
    {
        var values = new decimal?[leaves.Count];
        for (var index = 0; index < leaves.Count; index++)
        {
            var leaf = leaves[index];
            values[index] = ComputeAggregate(items, leaf.Measure, item => MatchesColumnKey(item, leaf.Keys));
        }

        var totals = new decimal?[Measures.Count];
        for (var index = 0; index < Measures.Count; index++)
        {
            totals[index] = ComputeAggregate(items, Measures[index]);
        }

        return new PivotRowNode
        {
            PathKey = pathKey,
            DisplayPath = string.Join("|", labels),
            Label = label,
            Labels = labels,
            Depth = depth,
            Items = items,
            Values = values,
            Totals = totals,
            Children = [],
        };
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
        IReadOnlyList<TItem> items,
        PivotField<TItem> field,
        PivotSortDirection direction)
    {
        var groups = new List<PivotGroup>();
        var byKey = new Dictionary<string, PivotGroup>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var key = field.Key(item) ?? NullKey;
            if (!byKey.TryGetValue(key, out var group))
            {
                var label = field.Label?.Invoke(item);
                group = new PivotGroup(key, string.IsNullOrEmpty(label) ? DisplayKey(key) : label, []);
                byKey.Add(key, group);
                groups.Add(group);
            }

            group.Items.Add(item);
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

    private static string DisplayKey(string key) => key == NullKey ? "(blank)" : key;

    private bool MatchesColumnKey(TItem item, IReadOnlyList<string> keys)
    {
        for (var index = 0; index < keys.Count; index++)
        {
            var key = Columns[index].Key(item) ?? NullKey;
            if (!string.Equals(key, keys[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private decimal? ComputeAggregate(
        IEnumerable<TItem> items,
        PivotMeasure<TItem> measure,
        Func<TItem, bool>? predicate = null)
    {
        var sum = 0m;
        var count = 0;
        decimal? min = null;
        decimal? max = null;

        foreach (var item in items)
        {
            if (predicate is not null && !predicate(item))
            {
                continue;
            }

            var value = measure.Value(item);
            if (value is null)
            {
                continue;
            }

            var number = value.Value;
            sum += number;
            count++;
            if (min is null || number < min)
            {
                min = number;
            }

            if (max is null || number > max)
            {
                max = number;
            }
        }

        return (measure.Aggregate ?? Aggregate) switch
        {
            PivotAggregate.Count => count,
            _ when count == 0 => null,
            PivotAggregate.Sum => sum,
            PivotAggregate.Average => sum / count,
            PivotAggregate.Min => min,
            PivotAggregate.Max => max,
            _ => null,
        };
    }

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
        decimal? value,
        bool isTotal)
    {
        var items = node.Items.Where(item => MatchesColumnKey(item, leaf.Keys)).ToList();
        return new PivotCellContext<TItem>
        {
            Items = items,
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
            Items = node.Items,
            Value = value,
            Measure = measure,
            RowPath = node.Labels,
            ColumnPath = [],
            RowDepth = node.Depth,
            IsTotal = isTotal,
            FormattedValue = FormatValue(value, measure),
        };
    }

    private PivotCellContext<TItem> CreateColumnTotalContext(PivotColumnLeaf leaf, decimal? value)
    {
        return new PivotCellContext<TItem>
        {
            Items = Items.Where(item => MatchesColumnKey(item, leaf.Keys)).ToList(),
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

    private IReadOnlyList<PivotHeaderGroup> HeaderGroups(int level, IReadOnlyList<PivotColumnLeaf> leaves)
    {
        var groups = new List<PivotHeaderGroup>();
        foreach (var leaf in leaves)
        {
            var key = string.Join(PathSeparator, leaf.Keys.Take(level + 1));
            if (groups.Count > 0 && groups[^1].Key == key)
            {
                groups[^1].Span++;
                continue;
            }

            groups.Add(new PivotHeaderGroup(key, leaf.Labels[level], 1, Columns[level]));
        }

        return groups;
    }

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
    }

    private void Flatten(PivotRowNode node, List<PivotRowNode> visible)
    {
        visible.Add(node);
        if (!IsExpanded(node))
        {
            return;
        }

        foreach (var child in node.Children)
        {
            Flatten(child, visible);
        }
    }

    private PivotSortDirection EffectiveRowSort(PivotField<TItem> field) =>
        _rowSorts.TryGetValue(field.Id, out var direction) ? direction : field.Sort;

    private PivotSortDirection EffectiveColumnSort(PivotField<TItem> field) =>
        _columnSorts.TryGetValue(field.Id, out var direction) ? direction : field.Sort;

    private void ToggleRowSort(PivotField<TItem> field)
    {
        _rowSorts[field.Id] = Next(EffectiveRowSort(field));
    }

    private void ToggleColumnSort(PivotField<TItem> field)
    {
        _columnSorts[field.Id] = Next(EffectiveColumnSort(field));
    }

    private void ToggleValueSort(PivotMeasure<TItem> measure)
    {
        var current = string.Equals(_valueSortMeasureId, measure.Id, StringComparison.Ordinal)
            ? _valueSortDirection
            : PivotSortDirection.None;

        var next = Next(current);
        _valueSortDirection = next;
        _valueSortMeasureId = next == PivotSortDirection.None ? null : measure.Id;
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

    private decimal? GrandTotal(PivotMeasure<TItem> measure) => ComputeAggregate(Items, measure);

    private decimal? ColumnTotal(PivotColumnLeaf leaf) =>
        ComputeAggregate(Items, leaf.Measure, item => MatchesColumnKey(item, leaf.Keys));

    private static string ColumnPath(PivotColumnLeaf leaf) => string.Join("|", leaf.Keys.Select(DisplayKey));

    private sealed class PivotGroup(string key, string label, List<TItem> items)
    {
        public string Key { get; } = key;

        public string Label { get; } = label;

        public List<TItem> Items { get; } = items;
    }

    private sealed record PivotColumnLeaf(
        IReadOnlyList<string> Keys,
        IReadOnlyList<string> Labels,
        PivotMeasure<TItem> Measure,
        int MeasureIndex);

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

        public required IReadOnlyList<TItem> Items { get; init; }

        public required decimal?[] Values { get; init; }

        public required decimal?[] Totals { get; init; }

        public List<PivotRowNode> Children { get; set; } = [];
    }

    private sealed record PivotView(
        IReadOnlyList<PivotColumnLeaf> Leaves,
        IReadOnlyList<PivotRowNode> Roots,
        IReadOnlyList<PivotRowNode> VisibleRows);
}
