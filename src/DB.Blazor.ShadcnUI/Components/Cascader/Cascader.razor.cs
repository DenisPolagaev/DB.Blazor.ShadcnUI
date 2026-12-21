using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components.Web.Virtualization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>Cascader</c>: a hierarchical multi-column picker with drill-down, a
/// breadcrumb trail, search, tags, asynchronous levels and keyboard navigation.
/// </summary>
/// <typeparam name="TItem">The value type committed by the picker.</typeparam>
/// <remarks>
/// <para>
/// The component is a port of ReUI's <c>cascader</c> (columns mode). Nodes are supplied as a
/// nested <see cref="CascaderOption{TItem}"/> list; a node with children is a branch, a branch
/// with <see cref="CascaderOption{TItem}.HasChildren"/> set is loaded lazily through
/// <see cref="AsyncLoader"/> (or <see cref="LoadData"/>).
/// </para>
/// <para>
/// Single selection uses <c>Value</c> and <c>ValueChanged</c>; set
/// <see cref="Multiple"/> and bind <see cref="Values"/> / <see cref="ValuesChanged"/> for tags.
/// A branch is committed only when <see cref="ChangeOnSelect"/> is set or the branch is a leaf;
/// otherwise clicking it opens the next column. <see cref="Open"/> is two-way when
/// <see cref="OpenChanged"/> is bound.
/// </para>
/// </remarks>
public partial class Cascader<TItem> : ShadcnEditableValueBase<TItem>
{
    private bool _open;
    private bool _lastOpenParameter;
    private bool _lastNotifiedOpen;
    private bool _wasOpen;
    private string _query = string.Empty;
    private string _searchText = string.Empty;
    private CancellationTokenSource? _searchDebounce;
    private List<string> _path = [];
    private readonly List<string> _selectedKeys = [];
    private string? _highlightedKey;
    private TItem? _lastValue;
    private IReadOnlyList<TItem> _lastValues = [];
    private bool _hasLastValue;
    private bool _hasLastValues;
    private readonly Dictionary<string, IReadOnlyList<CascaderOption<TItem>>> _loadedChildren =
        new(StringComparer.Ordinal);
    private readonly HashSet<string> _loading = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _requested = new(StringComparer.Ordinal);
    private Dictionary<string, CascaderOption<TItem>> _byKey = new(StringComparer.Ordinal);
    private Dictionary<string, string?> _parentKey = new(StringComparer.Ordinal);
    private List<CascaderOption<TItem>> _all = [];
    private IReadOnlyList<CascaderOption<TItem>>? _indexedOptions;
    private int _indexVersion;
    private int _indexedVersion = -1;
    private int _pathVersion;
    private int _selectionVersion;
    private IReadOnlyList<CascaderOption<TItem>>? _columnsOptions;
    private IReadOnlyList<CascaderOption<TItem>>? _selectedOptionsSource;
    private IReadOnlyList<CascaderOption<TItem>>? _breadcrumbSource;
    private IReadOnlyList<CascaderOption<TItem>>? _pathLabelSource;
    private int _columnsIndexVersion = -1;
    private int _columnsPathVersion = -1;
    private IReadOnlyList<CascaderColumn>? _columnsCache;
    private string? _searchCacheQuery;
    private int _searchCacheMax = -1;
    private int _searchCacheIndexVersion = -1;
    private IReadOnlyList<CascaderOption<TItem>>? _searchCacheOptions;
    private IReadOnlyList<CascaderOption<TItem>>? _searchCache;
    private int _selectedOptionsIndexVersion = -1;
    private int _selectedOptionsSelectionVersion = -1;
    private IReadOnlyList<CascaderOption<TItem>>? _selectedOptionsCache;
    private int _breadcrumbIndexVersion = -1;
    private int _breadcrumbPathVersion = -1;
    private IReadOnlyList<CascaderOption<TItem>>? _breadcrumbCache;
    private int _pathLabelIndexVersion = -1;
    private Dictionary<string, string>? _pathLabelCache;
    private Popover? _popover;
    private ElementReference _searchInput;

    /// <summary>The ambient form context, used to notify <c>EditForm</c> after a change.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The nested option tree. A node with children (or <c>HasChildren</c>) is a branch.</summary>
    [Parameter]
    public IReadOnlyList<CascaderOption<TItem>> Options { get; set; } = [];

    /// <summary>Enables tags and multi-selection.</summary>
    [Parameter]
    public bool Multiple { get; set; }

    /// <summary>The selected values when <see cref="Multiple"/> is set.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? Values { get; set; }

    /// <summary>Fires with the new multi-selection, in selection order.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<TItem>> ValuesChanged { get; set; }

    /// <summary>Controlled open state; bind <see cref="OpenChanged"/> to keep it in sync.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Fires when the popover opens or closes.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Text shown when nothing is selected.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Shows the search field and filters the tree by label. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool Searchable { get; set; } = true;

    /// <summary>Shows the clear control when something is selected. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool Clearable { get; set; } = true;

    /// <summary>
    /// Allows committing a branch. When <c>false</c> a branch opens the next column; when
    /// <c>true</c> clicking it selects it and the chevron opens the next column.
    /// </summary>
    [Parameter]
    public bool ChangeOnSelect { get; set; }

    /// <summary>Shows the ancestor trail instead of the bare leaf label. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool ShowPath { get; set; } = true;

    /// <summary>Maximum tags shown before a <c>+N</c> counter; <c>0</c> shows every tag.</summary>
    [Parameter]
    public int MaxTagCount { get; set; } = 3;

    /// <summary>Loads the children of a branch on first drill-down.</summary>
    [Parameter]
    public Func<CascaderOption<TItem>, Task<IReadOnlyList<CascaderOption<TItem>>>>? AsyncLoader { get; set; }

    /// <summary>Alias of <see cref="AsyncLoader"/> for hosts that call the callback <c>LoadData</c>.</summary>
    [Parameter]
    public Func<CascaderOption<TItem>, Task<IReadOnlyList<CascaderOption<TItem>>>>? LoadData { get; set; }

    /// <summary>Alias of <c>ValueExpression</c>; either one participates in <c>EditForm</c> validation.</summary>
    [Parameter]
    public Expression<Func<TItem?>>? Expression { get; set; }

    /// <summary>Raised when an asynchronous level loader throws; the level keeps its retry row.</summary>
    [Parameter]
    public EventCallback<Exception> LoadError { get; set; }

    /// <summary>Text shown in an empty column; defaults to <c>No options</c>.</summary>
    [Parameter]
    public string? EmptyText { get; set; }

    /// <summary>Search-field placeholder; defaults to the localized <c>Search</c>.</summary>
    [Parameter]
    public string? SearchPlaceholder { get; set; }

    /// <summary>
    /// Minimum number of characters a query needs before the search results replace the columns.
    /// Defaults to <c>1</c>; <c>0</c> behaves like <c>1</c> because an empty query never searches.
    /// </summary>
    [Parameter]
    public int SearchMinLength { get; set; } = 1;

    /// <summary>
    /// Delay in milliseconds between the last keystroke and the search results. Defaults to
    /// <c>0</c>, which applies each keystroke immediately (the existing behaviour).
    /// </summary>
    [Parameter]
    public int SearchDebounce { get; set; }

    /// <summary>
    /// Maximum number of search rows rendered. <c>0</c> (the default) means unlimited; a positive
    /// value caps the result list after the label/id match.
    /// </summary>
    [Parameter]
    public int MaxSearchResults { get; set; }

    /// <summary>
    /// Text shown when the search matches nothing. Defaults to <see cref="EmptyText"/> (the
    /// localized <c>No options</c>).
    /// </summary>
    [Parameter]
    public string? SearchEmptyText { get; set; }

    /// <summary>
    /// Renders the column and search-result lists through Blazor's <c>Virtualize</c>. Defaults to
    /// <c>false</c>. Asynchronous levels keep loading through <see cref="AsyncLoader"/> as before;
    /// their loaded children are then rendered in the same virtualized column.
    /// </summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>Estimated row height in pixels used by <see cref="Virtualize"/> before measuring.</summary>
    [Parameter]
    public float VirtualizeItemSize { get; set; } = 32f;

    /// <inheritdoc />
    protected override string SlotName => "cascader";

    /// <summary>True when at least one value is selected and resolvable.</summary>
    public bool HasValue => _selectedKeys.Count > 0;

    /// <summary>The selected values, in selection order.</summary>
    public IReadOnlyList<TItem?> SelectedValues
    {
        get
        {
            var options = SelectedOptions;
            var values = new List<TItem?>(options.Count);
            for (var index = 0; index < options.Count; index++)
            {
                values.Add(options[index].Value);
            }

            return values;
        }
    }

    private Expression<Func<TItem?>>? EffectiveValueExpression => ValueExpression ?? Expression;

    private Func<CascaderOption<TItem>, Task<IReadOnlyList<CascaderOption<TItem>>>>? Loader =>
        AsyncLoader ?? LoadData;

    private string TriggerId => Id is null ? $"{ElementId}-trigger" : $"{Id}-trigger";

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes => FormAttributeSplat.Root(AdditionalAttributes);

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Select option");

    private string EffectivePlaceholder => Placeholder ?? ShadcnLocalizer.Get("Select option");

    private string EffectiveEmptyText => EmptyText ?? ShadcnLocalizer.Get("No options");

    private string EffectiveSearchPlaceholder => SearchPlaceholder ?? ShadcnLocalizer.Get("Search");

    private string EffectiveSearchEmptyText => SearchEmptyText ?? EffectiveEmptyText;

    private string RootLevelLabel => ShadcnLocalizer.Get("Options");

    private string ClearLabel => ShadcnLocalizer.Get("Clear");

    private string LoadingText => ShadcnLocalizer.Get("Loading");

    private string RetryText => ShadcnLocalizer.Get("Retry");

    private bool IsSearching =>
        Searchable
        && !string.IsNullOrWhiteSpace(_query)
        && _query.Trim().Length >= Math.Max(0, SearchMinLength);

    private bool IsInvalid
    {
        get
        {
            if (AdditionalAttributes is { } attributes &&
                attributes.TryGetValue("aria-invalid", out var invalid) &&
                string.Equals(invalid?.ToString(), "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return EffectiveValueExpression is not null &&
                   CurrentEditContext?.GetValidationMessages(
                       FieldIdentifier.Create(EffectiveValueExpression)).Any() == true;
        }
    }

    private string? Classes => MergeClass("cn-cascader relative inline-flex w-full flex-col");

    private string? TriggerClasses => Cn.Join(
        "cn-cascader-trigger flex min-h-9 w-full items-center justify-between gap-2 rounded-md " +
        "border border-input bg-transparent px-3 py-1 text-sm shadow-xs outline-none " +
        "transition-colors focus-visible:border-ring focus-visible:ring-[3px] " +
        "focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50",
        HasValue ? null : "text-muted-foreground",
        IsInvalid ? "border-destructive ring-destructive/20" : null);

    private string BodyClasses =>
        "cn-cascader-body flex min-h-0 items-stretch overflow-x-auto";

    private static string ChipClasses =>
        "cn-cascader-chip flex h-5 w-fit items-center gap-1 rounded-sm bg-muted px-1.5 " +
        "text-xs font-medium text-foreground";

    private static string? CheckboxClasses(bool selected) => Cn.Join(
        "flex size-4 shrink-0 items-center justify-center rounded-sm border transition-colors",
        selected
            ? "border-primary bg-primary text-primary-foreground"
            : "border-input");

    private string? RowClasses(CascaderOption<TItem> option, bool highlighted, bool active) => Cn.Join(
        "cn-cascader-item relative flex w-full items-center gap-2 rounded-sm px-2 py-1.5 " +
        "text-left text-sm outline-none transition-colors hover:bg-accent hover:text-accent-foreground " +
        "disabled:pointer-events-none disabled:opacity-50",
        highlighted ? "bg-accent text-accent-foreground" : null,
        option.Disabled ? "opacity-50" : null,
        active ? "cursor-default" : "cursor-pointer");

    private string? ColumnClasses(int index) => Cn.Join(
        "cn-cascader-column flex w-56 shrink-0 flex-col p-1",
        index > 0 ? "border-l border-border/60" : null);

    private string SearchColumnClasses => "cn-cascader-column flex w-56 shrink-0 flex-col p-1";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Open != _lastOpenParameter)
        {
            _lastOpenParameter = Open;
            _open = Open;
        }

        EnsureIndex();

        if (!_hasLastValue ||
            !EqualityComparer<TItem?>.Default.Equals(Value, _lastValue))
        {
            _hasLastValue = true;
            _lastValue = Value;
            if (!Multiple)
            {
                AdoptSingleValue(Value);
            }
        }

        if (!_hasLastValues ||
            !SequenceEqual(Values, _lastValues))
        {
            _hasLastValues = true;
            _lastValues = Values ?? [];
            if (Multiple)
            {
                AdoptValues(_lastValues);
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_open == _wasOpen)
        {
            return;
        }

        _wasOpen = _open;
        if (!_open || !Searchable)
        {
            return;
        }

        try
        {
            await _searchInput.FocusAsync();
        }
        catch (Exception exception) when (
            exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private async Task ToggleAsync()
    {
        if (Disabled)
        {
            return;
        }

        await SetOpenAsync(!_open);
    }

    private async Task SetOpenAsync(bool value)
    {
        if (Disabled)
        {
            return;
        }

        if (_popover is null)
        {
            _open = value;
            await NotifyOpenAsync(value);
            return;
        }

        _popover.SetAnchorId(TriggerId);
        if (value)
        {
            await _popover.ShowAsync();
        }
        else
        {
            await _popover.CloseAsync();
        }
    }

    private async Task OnPopoverOpenChangedAsync()
    {
        var value = _open;
        if (value == _lastNotifiedOpen)
        {
            return;
        }

        _lastNotifiedOpen = value;
        if (value)
        {
            PrepareOpen();
        }

        await NotifyOpenAsync(value);
    }

    private async Task NotifyOpenAsync(bool value)
    {
        Open = value;
        await OpenChanged.InvokeAsync(value);
    }

    private void PrepareOpen()
    {
        CancelSearchDebounce();
        _query = string.Empty;
        _searchText = string.Empty;

        if (Multiple || _selectedKeys.Count == 0)
        {
            return;
        }

        if (FindByKey(_selectedKeys[0]) is not { } selected)
        {
            return;
        }

        _path = AncestorKeys(selected);
        _pathVersion++;
        _highlightedKey = selected.Key;
    }

    private async Task HandleTriggerKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled)
        {
            return;
        }

        if (args.Key is "ArrowDown" or "ArrowUp" && !_open)
        {
            await SetOpenAsync(true);
        }
        else if (args.Key is "Enter" or " ")
        {
            await SetOpenAsync(!_open);
        }
        else if (args.Key == "Escape" && _open)
        {
            await SetOpenAsync(false);
        }
    }

    private async Task HandlePanelKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled)
        {
            return;
        }

        switch (args.Key)
        {
            case "Escape":
                await SetOpenAsync(false);
                break;
            case "ArrowDown":
                MoveHighlight(1);
                break;
            case "ArrowUp":
                MoveHighlight(-1);
                break;
            case "Home":
                MoveHighlightToEdge(first: true);
                break;
            case "End":
                MoveHighlightToEdge(first: false);
                break;
            case "Enter":
                await ActivateHighlightedAsync();
                break;
            case "Backspace" when string.IsNullOrEmpty(_query) && _path.Count > 0:
                await PopLevelAsync();
                break;
            case "ArrowLeft" when string.IsNullOrEmpty(_query) && _path.Count > 0:
                await PopLevelAsync();
                break;
            case "ArrowRight":
                await DrillHighlightedAsync();
                break;
        }
    }

    private void MoveHighlight(int delta)
    {
        var rows = CurrentRows();
        if (rows.Count == 0)
        {
            return;
        }

        var current = _highlightedKey is null
            ? -1
            : rows.ToList().FindIndex(option => string.Equals(option.Key, _highlightedKey, StringComparison.Ordinal));

        var index = current;
        for (var step = 0; step < rows.Count; step++)
        {
            index = index < 0
                ? (delta > 0 ? 0 : rows.Count - 1)
                : (index + delta + rows.Count) % rows.Count;

            if (!rows[index].Disabled)
            {
                _highlightedKey = rows[index].Key;
                return;
            }
        }
    }

    private void MoveHighlightToEdge(bool first)
    {
        var rows = CurrentRows();
        if (rows.Count == 0)
        {
            return;
        }

        if (first)
        {
            var option = rows.FirstOrDefault(entry => !entry.Disabled);
            _highlightedKey = option?.Key;
        }
        else
        {
            var option = rows.LastOrDefault(entry => !entry.Disabled);
            _highlightedKey = option?.Key;
        }
    }

    private async Task ActivateHighlightedAsync()
    {
        var rows = CurrentRows();
        var option = _highlightedKey is null
            ? rows.FirstOrDefault(entry => !entry.Disabled)
            : rows.FirstOrDefault(entry => string.Equals(entry.Key, _highlightedKey, StringComparison.Ordinal));

        if (option is not null)
        {
            await ActivateOptionAsync(option, IsSearching ? -1 : Math.Max(0, BuildColumns().Count - 1));
        }
    }

    private async Task DrillHighlightedAsync()
    {
        if (_highlightedKey is null)
        {
            return;
        }

        if (FindByKey(_highlightedKey) is { } option && IsBranch(option))
        {
            if (IsSearching)
            {
                await DrillFromSearchAsync(option);
            }
            else
            {
                await DrillAsync(option, Math.Max(0, BuildColumns().Count - 1));
            }
        }
    }

    private async Task ActivateOptionAsync(CascaderOption<TItem> option, int columnIndex)
    {
        if (option.Disabled)
        {
            return;
        }

        if (columnIndex < 0)
        {
            if (IsBranch(option) && !ChangeOnSelect)
            {
                await DrillFromSearchAsync(option);
                return;
            }

            await CommitOptionAsync(option);
            return;
        }

        if (IsBranch(option) && !ChangeOnSelect)
        {
            await DrillAsync(option, columnIndex);
            return;
        }

        await CommitOptionAsync(option);
    }

    private async Task DrillAsync(CascaderOption<TItem> option, int columnIndex)
    {
        if (option.Disabled)
        {
            return;
        }

        var path = new List<string>(columnIndex + 1);
        for (var index = 0; index < columnIndex && index < _path.Count; index++)
        {
            path.Add(_path[index]);
        }

        path.Add(option.Key);
        _path = path;
        _pathVersion++;
        _query = string.Empty;
        _searchText = string.Empty;
        _highlightedKey = null;
        StartLoad(option);
        await InvokeAsync(StateHasChanged);
    }

    private async Task DrillFromSearchAsync(CascaderOption<TItem> option)
    {
        if (option.Disabled)
        {
            return;
        }

        _path = [.. AncestorKeys(option), option.Key];
        _pathVersion++;
        _query = string.Empty;
        _searchText = string.Empty;
        _highlightedKey = null;
        StartLoad(option);
        await InvokeAsync(StateHasChanged);
    }

    private async Task PopLevelAsync()
    {
        if (_path.Count == 0)
        {
            return;
        }

        _path.RemoveAt(_path.Count - 1);
        _pathVersion++;
        _query = string.Empty;
        _searchText = string.Empty;
        _highlightedKey = null;
        await InvokeAsync(StateHasChanged);
    }

    private async Task GoToDepthAsync(int depth)
    {
        if (depth < 0 || depth >= _path.Count)
        {
            return;
        }

        _path = _path.Take(depth + 1).ToList();
        _pathVersion++;
        _query = string.Empty;
        _searchText = string.Empty;
        _highlightedKey = null;
        await InvokeAsync(StateHasChanged);
    }

    private async Task CommitOptionAsync(CascaderOption<TItem> option)
    {
        if (option.Disabled || ReadOnly)
        {
            return;
        }

        if (!Multiple)
        {
            _selectedKeys.Clear();
            _selectedKeys.Add(option.Key);
            _selectionVersion++;
            _lastValue = option.Value;
            _hasLastValue = true;
            Value = option.Value;
            await ValueChanged.InvokeAsync(option.Value);
            NotifyFieldChanged();
            await SetOpenAsync(false);
            return;
        }

        if (_selectedKeys.Remove(option.Key))
        {
            // The value was removed from the list above.
            _selectionVersion++;
        }
        else
        {
            _selectedKeys.Add(option.Key);
            _selectionVersion++;
        }

        await EmitValuesAsync();
    }

    private async Task RemoveKeyAsync(string key)
    {
        if (ReadOnly)
        {
            return;
        }

        if (_selectedKeys.Remove(key))
        {
            _selectionVersion++;
            await EmitValuesAsync();
        }
    }

    private async Task EmitValuesAsync()
    {
        var values = new List<TItem>();
        foreach (var option in SelectedOptions)
        {
            if (option.Value is not null)
            {
                values.Add(option.Value);
            }
        }

        _lastValues = values;
        _hasLastValues = true;
        Values = values;
        await ValuesChanged.InvokeAsync(values);
        NotifyFieldChanged();
    }

    private async Task ClearAsync()
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _selectedKeys.Clear();
        _selectionVersion++;
        _highlightedKey = null;

        if (Multiple)
        {
            _lastValues = Array.Empty<TItem>();
            _hasLastValues = true;
            Values = Array.Empty<TItem>();
            await ValuesChanged.InvokeAsync(Array.Empty<TItem>());
        }
        else
        {
            _lastValue = default;
            _hasLastValue = true;
            Value = default;
            await ValueChanged.InvokeAsync(default);
        }

        NotifyFieldChanged();
    }

    private async Task ClearSearchAsync()
    {
        CancelSearchDebounce();
        _searchText = string.Empty;
        _query = string.Empty;
        _highlightedKey = null;
        await InvokeAsync(StateHasChanged);
    }

    private void HandleSearchInput(ChangeEventArgs args)
    {
        var value = args.Value?.ToString() ?? string.Empty;
        _searchText = value;
        _highlightedKey = null;

        if (SearchDebounce > 0)
        {
            CancelSearchDebounce();
            var cts = new CancellationTokenSource();
            _searchDebounce = cts;
            _ = DebounceSearchAsync(value, cts);
            return;
        }

        _query = value;
    }

    /// <summary>
    /// Waits for <see cref="SearchDebounce"/> and then applies the latest query. Superseded delays
    /// are cancelled, so typing never renders an intermediate result.
    /// </summary>
    private async Task DebounceSearchAsync(string value, CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(SearchDebounce, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await InvokeAsync(() =>
        {
            if (cts.IsCancellationRequested)
            {
                return;
            }

            _query = value;
            StateHasChanged();
        });
    }

    private void CancelSearchDebounce()
    {
        if (_searchDebounce is not { } cts)
        {
            return;
        }

        _searchDebounce = null;
        cts.Cancel();
        cts.Dispose();
    }

    private void SetHighlight(CascaderOption<TItem> option) => _highlightedKey = option.Key;

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && EffectiveValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(EffectiveValueExpression));
        }
    }

    private void AdoptSingleValue(TItem? value)
    {
        _selectedKeys.Clear();
        _selectionVersion++;
        if (value is null)
        {
            return;
        }

        _selectedKeys.Add(FindKeyByValue(value));
    }

    private void AdoptValues(IReadOnlyList<TItem> values)
    {
        _selectedKeys.Clear();
        _selectionVersion++;
        foreach (var value in values)
        {
            if (value is not null)
            {
                _selectedKeys.Add(FindKeyByValue(value));
            }
        }
    }

    private string FindKeyByValue(TItem value)
    {
        EnsureIndex();
        foreach (var option in _all)
        {
            if (EqualityComparer<TItem?>.Default.Equals(option.Value, value))
            {
                return option.Key;
            }
        }

        return value?.ToString() ?? string.Empty;
    }

    private bool IsBranch(CascaderOption<TItem> option)
    {
        if (option.Children.Count > 0 || option.HasChildren == true)
        {
            return true;
        }

        return false;
    }

    private bool CanLoad(CascaderOption<TItem> option) =>
        Loader is not null &&
        IsBranch(option) &&
        ChildrenOf(option).Count == 0 &&
        !_loadedChildren.ContainsKey(option.Key);

    private void StartLoad(CascaderOption<TItem> option)
    {
        if (!CanLoad(option) || !_requested.Add(option.Key))
        {
            return;
        }

        _loading.Add(option.Key);
        _failed.Remove(option.Key);
        _ = LoadChildrenAsync(option);
    }

    private async Task LoadChildrenAsync(CascaderOption<TItem> option)
    {
        try
        {
            var loader = Loader;
            if (loader is null)
            {
                return;
            }

            var children = await loader(option);
            _loadedChildren[option.Key] = children;
            _indexVersion++;
        }
        catch (Exception exception)
        {
            _failed.Add(option.Key);
            await LoadError.InvokeAsync(exception);
        }
        finally
        {
            _loading.Remove(option.Key);
            _requested.Remove(option.Key);
            await InvokeAsync(StateHasChanged);
        }
    }

    private async Task RetryAsync(CascaderOption<TItem> option)
    {
        if (!_failed.Remove(option.Key))
        {
            return;
        }

        _requested.Remove(option.Key);
        _loading.Remove(option.Key);
        StartLoad(option);
        await InvokeAsync(StateHasChanged);
    }

    private bool IsLoading(CascaderOption<TItem>? option) =>
        option is not null && _loading.Contains(option.Key);

    private bool IsFailed(CascaderOption<TItem>? option) =>
        option is not null && _failed.Contains(option.Key);

    private IReadOnlyList<CascaderOption<TItem>> ChildrenOf(CascaderOption<TItem> option) =>
        _loadedChildren.TryGetValue(option.Key, out var children) ? children : option.Children;

    private void EnsureIndex()
    {
        if (ReferenceEquals(_indexedOptions, Options) && _indexedVersion == _indexVersion)
        {
            return;
        }

        _byKey = new Dictionary<string, CascaderOption<TItem>>(StringComparer.Ordinal);
        _parentKey = new Dictionary<string, string?>(StringComparer.Ordinal);
        _all = [];

        Walk(Options, null);

        _indexedOptions = Options;
        _indexedVersion = _indexVersion;

        void Walk(IReadOnlyList<CascaderOption<TItem>> items, string? parent)
        {
            foreach (var item in items)
            {
                if (!_byKey.ContainsKey(item.Key))
                {
                    _byKey[item.Key] = item;
                }

                _parentKey[item.Key] = parent;
                _all.Add(item);
                Walk(ChildrenOf(item), item.Key);
            }
        }
    }

    private CascaderOption<TItem>? FindByKey(string key)
    {
        EnsureIndex();
        return _byKey.TryGetValue(key, out var option) ? option : null;
    }

    private IReadOnlyList<CascaderOption<TItem>> SelectedOptions
    {
        get
        {
            EnsureIndex();
            if (_selectedOptionsCache is not null
                && ReferenceEquals(_selectedOptionsSource, Options)
                && _selectedOptionsIndexVersion == _indexVersion
                && _selectedOptionsSelectionVersion == _selectionVersion)
            {
                return _selectedOptionsCache;
            }

            var options = new List<CascaderOption<TItem>>(_selectedKeys.Count);
            foreach (var key in _selectedKeys)
            {
                options.Add(FindByKey(key) ?? new CascaderOption<TItem> { Id = key, Label = key });
            }

            _selectedOptionsSource = Options;
            _selectedOptionsIndexVersion = _indexVersion;
            _selectedOptionsSelectionVersion = _selectionVersion;
            _selectedOptionsCache = options;
            return options;
        }
    }

    private bool IsSelected(CascaderOption<TItem> option) =>
        _selectedKeys.Contains(option.Key, StringComparer.Ordinal);

    private IReadOnlyList<CascaderOption<TItem>> PathOf(CascaderOption<TItem> option)
    {
        EnsureIndex();
        var chain = new List<CascaderOption<TItem>>();
        CascaderOption<TItem>? current = option;
        var guard = 0;

        while (current is not null && guard++ < 64)
        {
            chain.Insert(0, current);
            if (!_parentKey.TryGetValue(current.Key, out var parent) || parent is null)
            {
                break;
            }

            current = FindByKey(parent);
        }

        return chain;
    }

    private List<string> AncestorKeys(CascaderOption<TItem> option)
    {
        var path = PathOf(option);
        return path.Take(Math.Max(0, path.Count - 1)).Select(entry => entry.Key).ToList();
    }

    private IReadOnlyList<CascaderOption<TItem>> BreadcrumbOptions
    {
        get
        {
            EnsureIndex();
            if (_breadcrumbCache is not null
                && ReferenceEquals(_breadcrumbSource, Options)
                && _breadcrumbIndexVersion == _indexVersion
                && _breadcrumbPathVersion == _pathVersion)
            {
                return _breadcrumbCache;
            }

            var options = new List<CascaderOption<TItem>>(_path.Count);
            foreach (var key in _path)
            {
                if (FindByKey(key) is { } option)
                {
                    options.Add(option);
                }
            }

            _breadcrumbSource = Options;
            _breadcrumbIndexVersion = _indexVersion;
            _breadcrumbPathVersion = _pathVersion;
            _breadcrumbCache = options;
            return options;
        }
    }

    private IReadOnlyList<CascaderOption<TItem>> SearchResults
    {
        get
        {
            EnsureIndex();
            var max = MaxSearchResults;
            if (ReferenceEquals(_searchCacheOptions, Options)
                && _searchCacheIndexVersion == _indexVersion
                && string.Equals(_searchCacheQuery, _query, StringComparison.Ordinal)
                && _searchCacheMax == max
                && _searchCache is not null)
            {
                return _searchCache;
            }

            if (string.IsNullOrWhiteSpace(_query))
            {
                _searchCacheOptions = Options;
                _searchCacheIndexVersion = _indexVersion;
                _searchCacheQuery = _query;
                _searchCacheMax = max;
                _searchCache = [];
                return _searchCache;
            }

            var limit = max > 0 ? max : int.MaxValue;
            var query = _query;
            var results = new List<CascaderOption<TItem>>();
            for (var index = 0; index < _all.Count && results.Count < limit; index++)
            {
                var option = _all[index];
                if (option.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                    (!string.IsNullOrEmpty(option.Id) &&
                     option.Id.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
                {
                    results.Add(option);
                }
            }

            _searchCacheOptions = Options;
            _searchCacheIndexVersion = _indexVersion;
            _searchCacheQuery = query;
            _searchCacheMax = max;
            _searchCache = results;
            return results;
        }
    }

    private IReadOnlyList<CascaderOption<TItem>> CurrentRows() =>
        IsSearching ? SearchResults : BuildColumns()[^1].Items;

    private IReadOnlyList<CascaderColumn> BuildColumns()
    {
        EnsureIndex();
        if (_columnsCache is not null
            && ReferenceEquals(_columnsOptions, Options)
            && _columnsIndexVersion == _indexVersion
            && _columnsPathVersion == _pathVersion)
        {
            return _columnsCache;
        }

        var columns = new List<CascaderColumn>();
        IReadOnlyList<CascaderOption<TItem>> items = Options;
        CascaderOption<TItem>? parent = null;
        var depth = 0;

        while (true)
        {
            columns.Add(new CascaderColumn(parent, items, depth));

            if (depth >= _path.Count)
            {
                break;
            }

            var parentKey = _path[depth];
            CascaderOption<TItem>? branch = null;
            for (var index = 0; index < items.Count; index++)
            {
                if (string.Equals(items[index].Key, parentKey, StringComparison.Ordinal))
                {
                    branch = items[index];
                    break;
                }
            }

            if (branch is null)
            {
                break;
            }

            parent = branch;
            items = ChildrenOf(branch);
            depth++;
        }

        _columnsOptions = Options;
        _columnsIndexVersion = _indexVersion;
        _columnsPathVersion = _pathVersion;
        _columnsCache = columns;
        return columns;
    }

    private RenderFragment HighlightedLabel(string label) => builder =>
    {
        var index = label.IndexOf(_query, StringComparison.CurrentCultureIgnoreCase);
        if (index < 0 || _query.Length == 0)
        {
            builder.AddContent(0, label);
            return;
        }

        builder.AddContent(0, label[..index]);
        builder.OpenElement(1, "mark");
        builder.AddAttribute(2, "class", "rounded-sm bg-accent px-0.5 text-accent-foreground");
        builder.AddContent(3, label.Substring(index, _query.Length));
        builder.CloseElement();
        builder.AddContent(4, label[(index + _query.Length)..]);
    };

    private string PathLabel(CascaderOption<TItem> option)
    {
        EnsureIndex();
        if (_pathLabelCache is null
            || _pathLabelIndexVersion != _indexVersion
            || !ReferenceEquals(_pathLabelSource, Options))
        {
            _pathLabelCache = new Dictionary<string, string>(StringComparer.Ordinal);
            _pathLabelIndexVersion = _indexVersion;
            _pathLabelSource = Options;
        }

        if (_pathLabelCache.TryGetValue(option.Key, out var cached))
        {
            return cached;
        }

        var path = PathOf(option);
        var labels = new string[path.Count];
        for (var index = 0; index < path.Count; index++)
        {
            labels[index] = path[index].Label;
        }

        var label = string.Join(" / ", labels);
        _pathLabelCache[option.Key] = label;
        return label;
    }

    private static ICollection<CascaderOption<TItem>> AsVirtualItems(IReadOnlyList<CascaderOption<TItem>> items) =>
        items as ICollection<CascaderOption<TItem>> ?? items.ToList();

    private (IReadOnlyList<CascaderOption<TItem>> Tags, int Remaining) VisibleTags()
    {
        var selected = SelectedOptions;
        if (MaxTagCount <= 0 || selected.Count <= MaxTagCount)
        {
            return (selected, 0);
        }

        return (selected.Take(MaxTagCount).ToList(), selected.Count - MaxTagCount);
    }

    private string FormValue
    {
        get
        {
            if (Multiple)
            {
                var parts = new List<string>(_selectedKeys.Count);
                foreach (var value in SelectedValues)
                {
                    if (value is not null)
                    {
                        parts.Add(value.ToString() ?? string.Empty);
                    }
                }

                return string.Join(",", parts);
            }

            return Value?.ToString() ?? string.Empty;
        }
    }

    private sealed record CascaderColumn(
        CascaderOption<TItem>? Parent,
        IReadOnlyList<CascaderOption<TItem>> Items,
        int Depth);

    private static bool SequenceEqual(
        IReadOnlyList<TItem>? left,
        IReadOnlyList<TItem>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (!EqualityComparer<TItem?>.Default.Equals(left[index], right[index]))
            {
                return false;
            }
        }

        return true;
    }
}
