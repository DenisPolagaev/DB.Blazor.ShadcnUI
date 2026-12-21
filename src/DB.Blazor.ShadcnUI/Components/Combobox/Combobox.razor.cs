#pragma warning disable CS8714 // TItem can be nullable; null values are filtered before dictionary use.
using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Combobox</c>: an input with a filtered listbox. Controlled or uncontrolled,
/// single or multiple, with the same combobox markup and keyboard model.
/// </summary>
/// <typeparam name="TItem">
/// The type of the selected value(s). For a value type use a nullable type (<c>int?</c>, <c>Guid?</c>)
/// so the "nothing selected" state can be represented.
/// </typeparam>
public partial class Combobox<TItem> : ShadcnFloatingFieldRoot, IComboboxContext, IDisposable
{
    private readonly List<ComboboxItem<TItem>> _items = [];
    private readonly List<TItem> _providedItems = [];
    private int? _providedTotalCount;
    private readonly List<TItem> _uncontrolledValues = [];
    private readonly List<TItem> _lastValues = [];
    private CancellationTokenSource? _filterCts;
    private int _filterVersion;
    private bool _isLoading;
    private bool _wasOpen;
    private string? _lastDescribedBy;
    private bool _lastFieldInvalid;
    private readonly EditContextValidationWatcher _validationWatcher;
    private TItem? _uncontrolledValue;
    private TItem? _lastValue;
    private bool _hasLastValue;
    private string? _query;
    private string? _filter;
    private bool _highlightOnOpen;
    private DateTime _focusOpenIgnoredUntil;
    private TItem? _highlightedValue;
    private string? _lastSearch;
    private Exception? _loadError;
    private int _itemsVersion;
    private int _providedVersion;
    private object? _normalizedItemsSource;
    private IReadOnlyList<TItem>? _normalizedItems;
    private IReadOnlyList<TItem>? _filteredItemsBase;
    private string? _filteredItemsText;
    private Func<TItem, string, bool>? _filteredItemsCustom;
    private Func<TItem?, string?>? _filteredItemsStringifier;
    private int _filteredItemsVersion = -1;
    private IReadOnlyList<TItem>? _filteredItems;
    private HashSet<TItem>? _selectedLookup;
    private object? _selectedLookupSource;
    private int _selectedLookupCount = -1;
    private IEqualityComparer<TItem>? _selectedLookupComparer;
    private (object? Source, int Version, Func<TItem, bool>? Disabled, string? Filter)? _candidatesKey;
    private IReadOnlyList<TItem>? _candidatesCache;
    private Dictionary<TItem, ComboboxItem<TItem>>? _itemLookup;
    private int _itemLookupVersion = -1;
    private IReadOnlyList<TItem>? _positionSource;
    private Dictionary<TItem, int>? _positions;
    private int? _nullPosition;

    /// <summary>Creates the root and its validation-state watcher.</summary>
    public Combobox()
    {
        _validationWatcher = new EditContextValidationWatcher(() =>
        {
            Changed?.Invoke();
            return InvokeAsync(StateHasChanged);
        });
    }

    event Action? IComboboxContext.Changed
    {
        add => Changed += value;
        remove => Changed -= value;
    }

    /// <summary>
    /// Raised when the value, the visible item set or the enclosing field's description/invalid
    /// state changes; items re-render from it.
    /// </summary>
    internal event Action? Changed;

    /// <summary>Notifies the shell parts after an open/close that bypassed their own path.</summary>
    public void NotifyChanged() => Changed?.Invoke();

    /// <inheritdoc />
    protected override void OnStateChanged()
    {
        base.OnStateChanged();
        Changed?.Invoke();
    }

    /// <summary>Allows selecting several values (chips).</summary>
    [Parameter]
    public bool Multiple { get; set; }

    /// <summary>Controlled single value.</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Single value change callback.</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>Initial value of an uncontrolled single combobox.</summary>
    [Parameter]
    public TItem? DefaultValue { get; set; }

    /// <summary>Controlled multiple values.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? Values { get; set; }

    /// <summary>Multiple values change callback.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<TItem>> ValuesChanged { get; set; }

    /// <summary>
    /// Expression for the single bound value when the combobox is used inside an <c>EditForm</c>.
    /// Ignored by a multiple combobox, which uses <see cref="ValuesExpression"/>.
    /// </summary>
    [Parameter]
    public Expression<Func<TItem?>>? ValueExpression { get; set; }

    /// <summary>Expression for the multiple bound values; see <see cref="ValueExpression"/>.</summary>
    [Parameter]
    public Expression<Func<IReadOnlyList<TItem>>>? ValuesExpression { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>
    /// The enclosing <c>Field</c> context, or <c>null</c> when the combobox is used standalone. The
    /// input reuses its control id and description ids, so a composition needs no hand-wired
    /// <c>Id</c>/<c>For</c>.
    /// </summary>
    [CascadingParameter]
    private FieldContext? FieldScope { get; set; }

    /// <summary>Initial values of an uncontrolled multiple combobox.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? DefaultValues { get; set; }

    /// <summary>
    /// Equality comparer for values (selection, duplicates, chips and keyboard highlight). Defaults
    /// to <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    /// <summary>
    /// Converts a value to the text used for filtering, the input display and chip defaults.
    /// Defaults to <see cref="object.ToString"/> when an item has no explicit <c>Text</c>.
    /// </summary>
    [Parameter]
    public Func<TItem?, string?>? ToStringFunc { get; set; }

    /// <summary>Controlled search text.</summary>
    [Parameter]
    public string? InputValue { get; set; }

    /// <summary>Search text change callback.</summary>
    [Parameter]
    public EventCallback<string?> InputValueChanged { get; set; }

    /// <summary>Highlights the first matching item while filtering.</summary>
    [Parameter]
    public bool AutoHighlight { get; set; }

    /// <summary>Raised when <see cref="ItemsProvider"/> fails; the panel then renders the error row.</summary>
    [Parameter]
    public EventCallback<Exception> LoadError { get; set; }

    /// <summary>
    /// Text of the provider error row; the localized “Could not load options.” when omitted.
    /// </summary>
    [Parameter]
    public string? ErrorText { get; set; }

    /// <summary>
    /// Allows creating values from the typed text. Only meaningful together with
    /// <see cref="Multiple"/>: a single combobox ignores it, like the source's tags input.
    /// </summary>
    [Parameter]
    public bool Creatable { get; set; }

    /// <summary>Format of the create option; <c>{0}</c> is replaced with the candidate value.</summary>
    [Parameter]
    public string CreateLabel { get; set; } = "Create \"{0}\"";

    /// <summary>
    /// Maps the typed text to the value that is created. Return <c>null</c> (or, for a string value,
    /// an empty/whitespace string) to reject it. When absent the trimmed input is used as-is, which
    /// only works for a <c>string</c> item type.
    /// </summary>
    [Parameter]
    public Func<string, TItem?>? OnCreate { get; set; }

    /// <summary>Maximum number of selected values; <c>null</c> means no limit.</summary>
    [Parameter]
    public int? MaxItems { get; set; }

    /// <summary>
    /// Renders a select-all row above the options of a multiple combobox. It toggles the currently
    /// loaded/filtered items and respects <see cref="MaxItems"/> and disabled options.
    /// </summary>
    [Parameter]
    public bool SelectAll { get; set; }

    /// <summary>
    /// Renders only the items inside the scroll viewport for large in-memory <see cref="Items"/>
    /// collections (<see langword="false"/> by default). Provider results are not virtualized.
    /// </summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>Estimated item height in pixels used by <see cref="Virtualize"/> before measuring (40 by default).</summary>
    [Parameter]
    public float VirtualizeItemSize { get; set; } = 40f;

    /// <summary>Separators that split pasted text into several values; <c>[","]</c> by default.</summary>
    [Parameter]
    public IReadOnlyList<string>? Delimiters { get; set; }

    /// <summary>
    /// Declarative items: when set, the list is generated from this collection instead of the
    /// <c>ComboboxItem</c> children. The manual children remain supported by leaving this <c>null</c>.
    /// </summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Item content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Disables an item generated from <see cref="Items"/>.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Placeholder used by the default shell when <see cref="Items"/> is set and no child content is given.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>
    /// How the typed text becomes the option list. <see cref="ComboboxFilterMode.Client"/> filters
    /// <see cref="Items"/> by label; <see cref="ComboboxFilterMode.Manual"/> leaves the list
    /// untouched; <see cref="ComboboxFilterMode.Server"/> calls <see cref="ItemsProvider"/>.
    /// Setting <see cref="ItemsProvider"/> implies server mode even when this parameter is left at
    /// its default.
    /// </summary>
    [Parameter]
    public ComboboxFilterMode FilterMode { get; set; } = ComboboxFilterMode.Client;

    /// <summary>Debounce before a server request is sent, in milliseconds (300 by default; 0 = immediate).</summary>
    [Parameter]
    public int FilterDelay { get; set; } = 300;

    /// <summary>
    /// Minimum non-whitespace characters before a server request is sent. Shorter input clears the
    /// provided results; opening the list with empty input still requests the first page.
    /// </summary>
    [Parameter]
    public int MinLength { get; set; } = 1;

    /// <summary>Opens the list when the input receives focus; <c>true</c> by default.</summary>
    [Parameter]
    public bool OpenOnFocus { get; set; } = true;

    /// <summary>Server-side options loader; setting it enables server filtering.</summary>
    [Parameter]
    public ComboboxItemsProvider<TItem>? ItemsProvider { get; set; }

    /// <summary>Maximum options requested from <see cref="ItemsProvider"/> per call (50 by default).</summary>
    [Parameter]
    public int ItemsProviderTake { get; set; } = 50;

    /// <summary>Custom client-side match; receives the item and the trimmed query.</summary>
    [Parameter]
    public Func<TItem, string, bool>? CustomFilter { get; set; }

    /// <summary>Text of the built-in empty state; localized “No results.” when omitted.</summary>
    [Parameter]
    public string? EmptyText { get; set; }

    /// <summary>Template for the built-in empty state; replaces <see cref="EmptyText"/> when set.</summary>
    [Parameter]
    public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>Text of the built-in loading state; localized “Loading” when omitted.</summary>
    [Parameter]
    public string? LoadingText { get; set; }

    /// <summary>Template for the built-in loading state; replaces the spinner/label when set.</summary>
    [Parameter]
    public RenderFragment? LoadingTemplate { get; set; }

    private static readonly string[] DefaultDelimiters = [","];

    /// <inheritdoc />
    protected override string SlotName => "combobox";

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        _uncontrolledValue = DefaultValue;
        if (DefaultValues is not null)
        {
            _uncontrolledValues.AddRange(DefaultValues);
        }
    }

    /// <summary>The selected value of a single combobox.</summary>
    public TItem? SelectedValue => ValueChanged.HasDelegate ? Value : _uncontrolledValue;

    /// <summary>The selected values of a multiple combobox.</summary>
    public IReadOnlyList<TItem> SelectedValues => ValuesChanged.HasDelegate
        ? Values ?? []
        : _uncontrolledValues;

    /// <summary>The current search text.</summary>
    public string? SearchValue => InputValueChanged.HasDelegate ? InputValue : _query;

    /// <summary>The text shown by the input: the typed query or the selected item's label.</summary>
    public string? InputText => SearchValue ?? (Multiple ? null : TextOf(SelectedValue));

    /// <summary>True when a server-side request is in flight.</summary>
    public bool IsLoading => _isLoading;

    /// <summary>The error row text: <see cref="ErrorText"/> or the localized fallback.</summary>
    private string LoadErrorText => ErrorText ?? ShadcnLocalizer.Get("Could not load options.");

    /// <summary>True when the component filters through <see cref="ItemsProvider"/>.</summary>
    private bool IsServerMode => FilterMode == ComboboxFilterMode.Server || ItemsProvider is not null;

    /// <summary>True when the consumer filters the list itself.</summary>
    private bool IsManualMode => FilterMode == ComboboxFilterMode.Manual && !IsServerMode;

    /// <summary>The items currently rendered: provider results in server mode, <see cref="Items"/> otherwise.</summary>
    private IReadOnlyList<TItem> EffectiveItems
    {
        get
        {
            if (IsServerMode)
            {
                return _providedItems;
            }

            var items = Items;
            if (items is null)
            {
                return Array.Empty<TItem>();
            }

            if (ReferenceEquals(_normalizedItemsSource, items) && _normalizedItems is not null)
            {
                return _normalizedItems;
            }

            var normalized = items as IReadOnlyList<TItem> ?? items.ToArray();
            _normalizedItemsSource = items;
            _normalizedItems = normalized;
            return normalized;
        }
    }

    /// <summary>True when no registered item matches the current query.</summary>
    public bool IsEmpty => !IsLoading && !_items.Any(item => Matches(item));

    /// <summary>True when the bound field currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, BoundExpression);

    /// <summary>
    /// The id of the input that receives focus: an explicit <see cref="ShadcnFloatingFieldRoot.Id"/>
    /// wins over the enclosing field's <see cref="FieldContext.ControlId"/>; <c>null</c> leaves the
    /// input without an id, because the positioned wrapper already renders the generated
    /// <see cref="ShadcnOpenRoot.TriggerId"/> and a duplicate id would be invalid markup.
    /// </summary>
    public string? ControlId => Id ?? FieldScope?.ControlId;

    /// <summary>
    /// The ids the enclosing <c>Field</c> registered for its description and error, or
    /// <c>null</c> when the combobox is standalone or the field has neither part — the value the
    /// input writes to <c>aria-describedby</c>.
    /// </summary>
    public string? DescribedBy => FieldScope?.DescribedBy;

    /// <summary>
    /// True when the combobox is invalid: the bound field has validation messages or the enclosing
    /// <c>Field</c> is invalid. Drives <c>aria-invalid</c> and <c>data-invalid</c> on the input.
    /// </summary>
    public bool EffectiveInvalid => IsInvalid || FieldScope?.Invalid == true;

    /// <summary>The expression the value notification uses, matching the single/multiple mode.</summary>
    private System.Linq.Expressions.Expression? BoundExpression =>
        Multiple
            ? (System.Linq.Expressions.Expression?)ValuesExpression ?? ValueExpression
            : (System.Linq.Expressions.Expression?)ValueExpression ?? ValuesExpression;

    /// <summary>True when at least one value is selected.</summary>
    public bool HasSelection => Multiple ? SelectedValues.Count > 0 : SelectedValue is not null;

    /// <summary>True when the item value is selected.</summary>
    public bool IsSelected(TItem? value) => Multiple
        ? SelectedLookup.Contains(value!)
        : ItemComparer.Equals(SelectedValue!, value!);

    private HashSet<TItem> SelectedLookup
    {
        get
        {
            var current = SelectedValues;
            var comparer = ItemComparer;
            if (_selectedLookup is not null
                && ReferenceEquals(_selectedLookupSource, current)
                && _selectedLookupCount == current.Count
                && ReferenceEquals(_selectedLookupComparer, comparer))
            {
                return _selectedLookup;
            }

            var lookup = new HashSet<TItem>(comparer);
            for (var index = 0; index < current.Count; index++)
            {
                lookup.Add(current[index]!);
            }

            _selectedLookup = lookup;
            _selectedLookupSource = current;
            _selectedLookupCount = current.Count;
            _selectedLookupComparer = comparer;
            return lookup;
        }
    }

    private void InvalidateSelectedLookup() => _selectedLookup = null;

    /// <summary>True when new values may be created from the typed text (multiple, enabled only).</summary>
    public bool CanCreate => Creatable && Multiple && !Disabled;

    /// <summary>The trimmed typed text that would become a new value, or <c>null</c> when empty.</summary>
    public string? CreateCandidate
    {
        get
        {
            var text = SearchValue?.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }
    }

    /// <summary>True when the selection has reached <see cref="MaxItems"/>.</summary>
    public bool IsAtMaxItems => MaxItems is { } max && SelectedValues.Count >= max;

    /// <summary>True when the create option is rendered in the empty state.</summary>
    public bool IsCreateVisible => CanCreate && IsEmpty && !IsAtMaxItems && !HasSelectedText(CreateCandidate);

    /// <summary>The text of the create option, built from <see cref="CreateLabel"/>.</summary>
    public string CreateText =>
        string.Format(CultureInfo.CurrentCulture, CreateLabel, CreateCandidate ?? string.Empty);

    /// <summary>The generated list for <see cref="Items"/> or <see cref="ItemsProvider"/>; <c>null</c> for manual children.</summary>
    public RenderFragment? ItemsContent =>
        Items is null && ItemsProvider is null ? null : BuildItemsContent;

    /// <summary>The values a select-all toggle applies to: the currently loaded/filtered, enabled items.</summary>
    private IReadOnlyList<TItem> SelectAllCandidates
    {
        get
        {
            IReadOnlyList<TItem> source;
            object sourceToken;
            int version;
            if (IsServerMode)
            {
                source = _providedItems;
                sourceToken = _providedItems;
                version = _providedVersion;
            }
            else if (Items is not null)
            {
                source = ClientFilteredItems;
                sourceToken = source;
                version = _providedVersion;
            }
            else
            {
                source = Array.Empty<TItem>();
                sourceToken = _items;
                version = _itemsVersion;
            }

            var key = ((object?)sourceToken, version, ItemDisabled, Items is null ? _filter : null);
            if (_candidatesKey is not null
                && _candidatesKey.Value.Source == key.Item1
                && _candidatesKey.Value.Version == key.Item2
                && ReferenceEquals(_candidatesKey.Value.Disabled, key.Item3)
                && string.Equals(_candidatesKey.Value.Filter, key.Item4, StringComparison.Ordinal)
                && _candidatesCache is not null)
            {
                return _candidatesCache;
            }

            List<TItem> values;
            if (IsServerMode || Items is not null)
            {
                var disabled = ItemDisabled;
                values = new List<TItem>(source.Count);
                for (var index = 0; index < source.Count; index++)
                {
                    var item = source[index];
                    if (!(disabled?.Invoke(item) ?? false))
                    {
                        values.Add(item);
                    }
                }
            }
            else
            {
                values = new List<TItem>(_items.Count);
                for (var index = 0; index < _items.Count; index++)
                {
                    var item = _items[index];
                    if (!item.Disabled && Matches(item))
                    {
                        values.Add(item.Value!);
                    }
                }
            }

            _candidatesKey = key;
            _candidatesCache = values;
            return values;
        }
    }

    /// <summary>True when the select-all row is meaningful and at least one option is selectable.</summary>
    public bool ShowSelectAll => Multiple && SelectAll && SelectAllCandidates.Count > 0;

    /// <summary>True when every currently loaded/filtered option is selected.</summary>
    public bool IsAllSelected
    {
        get
        {
            var candidates = SelectAllCandidates;
            if (candidates.Count == 0)
            {
                return false;
            }

            var lookup = SelectedLookup;
            for (var index = 0; index < candidates.Count; index++)
            {
                if (!lookup.Contains(candidates[index]!))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Toggles every currently loaded/filtered, enabled option of a multiple combobox. When all are
    /// selected the row clears them; otherwise it adds the missing values up to <see cref="MaxItems"/>.
    /// </summary>
    public async Task ToggleSelectAllAsync()
    {
        if (!Multiple || Disabled)
        {
            return;
        }

        var candidates = SelectAllCandidates;
        if (candidates.Count == 0)
        {
            return;
        }

        var next = SelectedValues.ToList();
        var selected = new HashSet<TItem>(next!, ItemComparer);
        var candidateSet = new HashSet<TItem>(candidates!, ItemComparer);
        if (candidates.All(candidate => selected.Contains(candidate!)))
        {
            next.RemoveAll(value => candidateSet.Contains(value!));
        }
        else
        {
            foreach (var candidate in candidates)
            {
                if (IsAtMaxItemsFor(next))
                {
                    break;
                }

                if (!selected.Contains(candidate!))
                {
                    next.Add(candidate);
                    selected.Add(candidate!);
                }
            }
        }

        if (ValuesChanged.HasDelegate)
        {
            Values = next;
        }
        else
        {
            _uncontrolledValues.Clear();
            _uncontrolledValues.AddRange(next);
        }

        InvalidateSelectedLookup();
        Changed?.Invoke();
        await ValuesChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The in-memory <see cref="Items"/> narrowed by the client-side query (all items in manual mode).</summary>
    private IReadOnlyList<TItem> ClientFilteredItems
    {
        get
        {
            var all = EffectiveItems;
            if (IsServerMode || IsManualMode || all.Count == 0)
            {
                return all;
            }

            var query = _filter;
            if (string.IsNullOrWhiteSpace(query))
            {
                return all;
            }

            var custom = CustomFilter;
            var stringifier = ToStringFunc;
            if (ReferenceEquals(_filteredItemsBase, all)
                && string.Equals(_filteredItemsText, query, StringComparison.Ordinal)
                && ReferenceEquals(_filteredItemsCustom, custom)
                && ReferenceEquals(_filteredItemsStringifier, stringifier)
                && _filteredItemsVersion == _itemsVersion
                && _filteredItems is not null)
            {
                return _filteredItems;
            }

            var trimmed = query.Trim();
            var filtered = new List<TItem>(all.Count);
            for (var index = 0; index < all.Count; index++)
            {
                var item = all[index];
                var matches = custom is not null
                    ? custom(item, trimmed)
                    : (TextOf(item) ?? string.Empty).Contains(trimmed, StringComparison.OrdinalIgnoreCase);
                if (matches)
                {
                    filtered.Add(item);
                }
            }

            _filteredItemsBase = all;
            _filteredItemsText = query;
            _filteredItemsCustom = custom;
            _filteredItemsStringifier = stringifier;
            _filteredItemsVersion = _itemsVersion;
            _filteredItems = filtered;
            return filtered;
        }
    }

    private bool MatchesValue(TItem item)
    {
        var query = _filter?.Trim() ?? string.Empty;
        return CustomFilter is not null
            ? CustomFilter(item, query)
            : (TextOf(item) ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void BuildItemsContent(RenderTreeBuilder builder)
    {
        var allItems = EffectiveItems;
        var visible = IsServerMode || IsManualMode ? allItems : ClientFilteredItems;
        var sequence = 0;

        if (Virtualize && !IsServerMode && Items is not null && visible.Count > 0)
        {
            // The virtualizer hands the template one item at a time, so the total is captured once
            // and the position is looked up per rendered item instead of materializing an index for
            // the whole list on every render.
            var total = visible.Count;
            builder.OpenComponent<Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<TItem>>(0);
            builder.AddAttribute(1, "Items", visible as ICollection<TItem> ?? visible.ToList());
            builder.AddAttribute(2, "ItemSize", VirtualizeItemSize);
            builder.AddAttribute(3, "OverscanCount", 3);
            builder.AddAttribute(4, "ChildContent", (RenderFragment<TItem>)(item =>
                content => AddItem(content, 0, item, total, PositionOf(visible, item))));
            builder.CloseComponent();
        }
        else
        {
            // The list keeps every generated option mounted and hides the non-matching ones
            // (ComboboxItem.Visible), so the reported size and position must follow the visible
            // subset: a client filter narrows it, a provider page is it, and a provider that also
            // reports a total gives the real set size.
            var setSize = IsServerMode ? _providedTotalCount ?? 0 : visible.Count;

            // ClientFilteredItems filters Items without reordering it, so the visible subset is a
            // subsequence of the rendered one and one forward cursor yields every position in O(n).
            var cursor = 0;
            for (var index = 0; index < allItems.Count; index++)
            {
                var position = 0;
                if (cursor < visible.Count
                    && EqualityComparer<TItem>.Default.Equals(visible[cursor], allItems[index]))
                {
                    position = ++cursor;
                }

                AddItem(builder, sequence, allItems[index], setSize, position);
                sequence += 10;
            }
        }

        if (_loadError is not null)
        {
            BuildLoadErrorContent(builder, sequence);
        }
        else if (IsLoading)
        {
            builder.OpenComponent<ComboboxLoading>(sequence);
            if (LoadingTemplate is not null)
            {
                builder.AddAttribute(sequence + 1, "ChildContent", LoadingTemplate);
            }

            if (LoadingText is not null)
            {
                builder.AddAttribute(sequence + 2, "Text", LoadingText);
            }

            builder.CloseComponent();
        }
        else if (IsEmpty)
        {
            builder.OpenComponent<ComboboxEmpty>(sequence);
            builder.AddAttribute(
                sequence + 1,
                "ChildContent",
                EmptyTemplate ?? (content => content.AddContent(0, EmptyText ?? ShadcnLocalizer.Get("NoResults"))));
            builder.CloseComponent();
        }
    }

    private void BuildLoadErrorContent(RenderTreeBuilder builder, int sequence)
    {
        builder.OpenElement(sequence, "div");
        builder.AddAttribute(sequence + 1, "data-slot", "combobox-error");
        builder.AddAttribute(sequence + 2, "role", "alert");
        builder.AddAttribute(
            sequence + 3,
            "class",
            "cn-combobox-error text-destructive flex items-center justify-between gap-2 px-2 py-1.5 text-sm");
        builder.OpenElement(sequence + 4, "span");
        builder.AddContent(sequence + 5, LoadErrorText);
        builder.CloseElement();
        builder.OpenElement(sequence + 6, "button");
        builder.AddAttribute(sequence + 7, "type", "button");
        builder.AddAttribute(sequence + 8, "data-slot", "combobox-retry");
        builder.AddAttribute(
            sequence + 9,
            "class",
            "text-foreground hover:bg-accent focus-visible:ring-ring/50 rounded-md px-1 font-medium outline-none transition-colors focus-visible:ring-2");
        builder.AddAttribute(
            sequence + 10,
            "onclick",
            EventCallback.Factory.Create<MouseEventArgs>(this, _ => RetryLoadAsync()));
        builder.AddContent(sequence + 11, ShadcnLocalizer.Get("Retry"));
        builder.CloseElement();
        builder.CloseElement();
    }

    private async Task RetryLoadAsync()
    {
        if (ItemsProvider is null)
        {
            return;
        }

        _loadError = null;
        _providedItems.Clear();
        _providedVersion++;
        QueueProviderRequest(SearchValue);
        await InvokeAsync(StateHasChanged);
    }

    private void AddItem(RenderTreeBuilder builder, int sequence, TItem item, int setSize, int position)
    {
        var text = TextOf(item);
        builder.OpenComponent<ComboboxItem<TItem>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", item);
        builder.AddAttribute(sequence + 2, "Text", text);
        builder.AddAttribute(sequence + 3, "Disabled", ItemDisabled?.Invoke(item) ?? false);
        builder.AddAttribute(sequence + 4, "ChildContent", RenderItemContent(item, text));
        builder.AddAttribute(sequence + 5, nameof(ComboboxItem<TItem>.AriaSetSize), setSize);
        builder.AddAttribute(sequence + 6, nameof(ComboboxItem<TItem>.AriaPosInSet), position);
        builder.CloseComponent();
    }

    /// <summary>The 1-based position of <paramref name="item"/> in the rendered list; 0 when it is absent.</summary>
    private int PositionOf(IReadOnlyList<TItem> items, TItem item)
    {
        if (!ReferenceEquals(_positionSource, items) || _positions is null || _positions.Count + (_nullPosition is null ? 0 : 1) != items.Count)
        {
            var positions = new Dictionary<TItem, int>(items.Count, EqualityComparer<TItem>.Default);
            _nullPosition = null;
            for (var index = 0; index < items.Count; index++)
            {
                if (items[index] is null)
                {
                    _nullPosition ??= index + 1;
                }
                else
                {
                    positions.TryAdd(items[index], index + 1);
                }
            }

            _positionSource = items;
            _positions = positions;
        }

        if (item is null)
        {
            return _nullPosition ?? 0;
        }

        return _positions.TryGetValue(item, out var position) ? position : 0;
    }

    private RenderFragment RenderItemContent(TItem item, string? text) =>
        ItemTemplate is not null
            ? ItemTemplate(item)
            : content => content.AddContent(0, text);

    /// <summary>True when <paramref name="value"/> is already selected.</summary>
    public bool HasValue(TItem? value) =>
        value is not null && SelectedLookup.Contains(value);

    /// <summary>True when <paramref name="text"/> is already represented by a selected value.</summary>
    private bool HasSelectedText(string? text)
    {
        if (text is null)
        {
            return false;
        }

        var values = SelectedValues;
        for (var index = 0; index < values.Count; index++)
        {
            if (string.Equals(TextOf(values[index]), text, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The label of the selected value, or <c>null</c>.</summary>
    public string? TextOf(TItem? value)
    {
        if (value is null)
        {
            return null;
        }

        if (Items is null && ItemsProvider is null)
        {
            EnsureItemLookup();
            if (_itemLookup!.TryGetValue(value, out var item))
            {
                return item.Label;
            }
        }

        return ToStringFunc?.Invoke(value) ?? value.ToString();
    }

    private void EnsureItemLookup()
    {
        if (_itemLookup is not null && _itemLookupVersion == _itemsVersion)
        {
            return;
        }

        var lookup = new Dictionary<TItem, ComboboxItem<TItem>>(ItemComparer);
        for (var index = 0; index < _items.Count; index++)
        {
            var item = _items[index];
            if (item.Value is not null)
            {
                lookup[item.Value] = item;
            }
        }

        _itemLookup = lookup;
        _itemLookupVersion = _itemsVersion;
    }

    /// <summary>True when the item matches the current query.</summary>
    public bool Matches(ComboboxItem<TItem> item)
    {
        // Server results and manually filtered lists are already the answer: re-filtering them by
        // label would hide provider matches whose label does not contain the query.
        if (IsServerMode || IsManualMode)
        {
            return true;
        }

        // The filter is a snapshot of the query, not the query itself: selecting an item clears the
        // input while the popup is still playing its exit animation, and the list must not re-expand
        // under the user during those 100 ms.
        var query = _filter;
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return CustomFilter is not null
            ? CustomFilter(item.Value!, query.Trim())
            : (item.Label ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when the item is the keyboard highlight.</summary>
    public bool IsHighlighted(ComboboxItem<TItem> item) =>
        _highlightedValue is not null && ItemComparer.Equals(_highlightedValue, item.Value!);

    internal void Register(ComboboxItem<TItem> item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        _itemsVersion++;
        if (AutoHighlight || _highlightOnOpen)
        {
            if (_highlightedValue is null)
            {
                _highlightedValue = VisibleEnabledItems().Select(item => item.Value).FirstOrDefault();
                _highlightOnOpen = false;
            }
        }

        Changed?.Invoke();
        _ = InvokeAsync(StateHasChanged);
    }

    internal void Unregister(ComboboxItem<TItem> item)
    {
        if (_items.Remove(item))
        {
            _itemsVersion++;
        }
    }

    /// <summary>Updates the search text and filters the list (locally, manually or through the provider).</summary>
    public async Task SetInputValueAsync(string? value)
    {
        if (InputValueChanged.HasDelegate)
        {
            InputValue = value;
        }
        else
        {
            _query = value;
        }

        _lastSearch = value;
        var search = value?.Trim() ?? string.Empty;

        if (IsServerMode)
        {
            _filter = null;
            if (search.Length < Math.Max(0, MinLength))
            {
                CancelProviderRequest();
                _providedItems.Clear();
                _providedVersion++;
                _isLoading = false;
                _loadError = null;
                _highlightedValue = default;
            }
            else
            {
                QueueProviderRequest(value);
            }
        }
        else if (IsManualMode)
        {
            _filter = null;
            CancelProviderRequest();
        }
        else
        {
            _filter = value;
            if (AutoHighlight)
            {
                _highlightedValue = VisibleEnabledItems().Select(item => item.Value).FirstOrDefault();
                _highlightOnOpen = _highlightedValue is null;
            }
        }

        Changed?.Invoke();
        await InputValueChanged.InvokeAsync(value);
        await ShowAsyncIfClosedAsync();
        Changed?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    private void CancelProviderRequest()
    {
        _filterVersion++;
        _providedTotalCount = null;
        _filterCts?.Cancel();
        _filterCts?.Dispose();
        _filterCts = null;
    }

    private void QueueProviderRequest(string? search)
    {
        if (ItemsProvider is null)
        {
            return;
        }

        CancelProviderRequest();
        var cancellation = new CancellationTokenSource();
        _filterCts = cancellation;
        var version = _filterVersion;
        _isLoading = true;
        _loadError = null;
        _highlightedValue = default;
        Changed?.Invoke();
        _ = LoadProviderItemsAsync(search, version, cancellation.Token);
    }

    private async Task LoadProviderItemsAsync(string? search, int version, CancellationToken cancellationToken)
    {
        try
        {
            if (FilterDelay > 0)
            {
                await Task.Delay(FilterDelay, cancellationToken);
            }

            var result = await ItemsProvider!.Invoke(
                new ComboboxItemsQuery(search ?? string.Empty, 0, Math.Max(1, ItemsProviderTake)),
                cancellationToken);

            if (cancellationToken.IsCancellationRequested || version != _filterVersion)
            {
                return;
            }

            _providedItems.Clear();
            _providedItems.AddRange(result.Items);
            _providedVersion++;
            _providedTotalCount = result.TotalCount;
            _isLoading = false;
            _loadError = null;
            if (AutoHighlight)
            {
                _highlightedValue = VisibleEnabledItems().Select(item => item.Value).FirstOrDefault();
                _highlightOnOpen = _highlightedValue is null;
            }

            Changed?.Invoke();
            await InvokeAsync(StateHasChanged);
        }
        catch (OperationCanceledException)
        {
            // A newer search or disposal replaced this request: never report a cancellation as
            // a load failure.
        }
        catch (Exception exception)
        {
            if (version != _filterVersion)
            {
                return;
            }

            _isLoading = false;
            _loadError = exception;
            await LoadError.InvokeAsync(exception);
            Changed?.Invoke();
            await InvokeAsync(StateHasChanged);
        }
    }

    /// <summary>Opens the list from a focus event.</summary>
    public Task OpenFromFocusAsync()
    {
        if (!OpenOnFocus)
        {
            return Task.CompletedTask;
        }

        // Closing the list returns focus to the input. That focus must not reopen it: the panel
        // would remount in the same frame the exit animation unmounts it, and the popup visibly
        // flickers back for one frame. Only a deliberate focus (Tab) or a click opens the list.
        if (DateTime.UtcNow < _focusOpenIgnoredUntil)
        {
            return Task.CompletedTask;
        }

        return OpenFromInputAsync();
    }

    /// <summary>Opens the list and highlights the first enabled item when <see cref="AutoHighlight"/> is set.</summary>
    /// <param name="highlightFirst">Highlights the first enabled item even without <see cref="AutoHighlight"/> (keyboard open).</param>
    public async Task OpenFromInputAsync(bool highlightFirst = false)
    {
        if (Disabled)
        {
            return;
        }

        // Base UI clears the input when the popup opens, so the full list is available again.
        // Only do it when the popup was closed: a click inside an already open popup must not
        // wipe what the user typed.
        if (!IsOpen)
        {
            await ResetSearchAsync();
            _highlightOnOpen = AutoHighlight || highlightFirst;
            if (IsServerMode)
            {
                _providedItems.Clear();
                _providedVersion++;
                QueueProviderRequest(null);
            }
        }

        await ShowAsync();
        Changed?.Invoke();
        if ((AutoHighlight || highlightFirst) && _highlightedValue is null)
        {
            _highlightedValue = VisibleEnabledItems().Select(item => item.Value).FirstOrDefault();
            _highlightOnOpen = _highlightedValue is null;
            Changed?.Invoke();
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Selects an item (single closes, multiple toggles and stays open).</summary>
    internal async Task SelectItemAsync(ComboboxItem<TItem> item)
    {
        if (item.Disabled || item.Value is null)
        {
            return;
        }

        if (Multiple)
        {
            var next = SelectedValues.ToList();
            var index = next.FindIndex(candidate => ItemComparer.Equals(candidate!, item.Value));
            if (index >= 0)
            {
                next.RemoveAt(index);
            }
            else
            {
                if (IsAtMaxItems)
                {
                    return;
                }

                next.Add(item.Value);
            }

            if (ValuesChanged.HasDelegate)
            {
                Values = next;
            }
            else
            {
                _uncontrolledValues.Clear();
                _uncontrolledValues.AddRange(next);
            }

            InvalidateSelectedLookup();
            _query = null;
            _filter = null;
            if (InputValueChanged.HasDelegate)
            {
                InputValue = null;
                await InputValueChanged.InvokeAsync(null);
            }

            _highlightedValue = default;
            Changed?.Invoke();
            await ValuesChanged.InvokeAsync(next);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
            await InvokeAsync(StateHasChanged);
            return;
        }

        if (ValueChanged.HasDelegate)
        {
            Value = item.Value;
        }
        else
        {
            _uncontrolledValue = item.Value;
        }

        if (InputValueChanged.HasDelegate)
        {
            InputValue = null;
            await InputValueChanged.InvokeAsync(null);
        }
        else
        {
            // The selected label is rendered by InputText from SelectedValue. The filter snapshot
            // stays untouched so the closing list keeps its size; ResetSearchAsync clears it when
            // the popup is opened again.
            _query = null;
        }

        _highlightedValue = default;
        Changed?.Invoke();
        await ValueChanged.InvokeAsync(item.Value);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);

        // Closing returns focus to the input; that focus must not reopen the list.
        _focusOpenIgnoredUntil = DateTime.UtcNow.AddMilliseconds(CloseAnimationMilliseconds + 500);
        await CloseAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Clears the selection and the search text.</summary>
    public async Task ClearAsync()
    {
        if (Multiple)
        {
            _uncontrolledValues.Clear();
            if (ValuesChanged.HasDelegate)
            {
                Values = [];
            }

            await ValuesChanged.InvokeAsync([]);
        }
        else
        {
            _uncontrolledValue = default;
            if (ValueChanged.HasDelegate)
            {
                Value = default;
            }

            await ValueChanged.InvokeAsync(default);
        }

        InvalidateSelectedLookup();
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);

        _query = null;
        _filter = null;
        if (InputValueChanged.HasDelegate)
        {
            InputValue = null;
            await InputValueChanged.InvokeAsync(null);
        }

        if (IsServerMode)
        {
            CancelProviderRequest();
            _providedItems.Clear();
            _providedVersion++;
            _isLoading = false;
            if (!Disabled)
            {
                QueueProviderRequest(null);
            }
        }

        _highlightedValue = default;
        Changed?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Removes one value from a multiple combobox (chip remove button).</summary>
    public async Task RemoveValueAsync(TItem? value)
    {
        if (!Multiple || value is null)
        {
            return;
        }

        var next = SelectedValues
            .Where(item => !ItemComparer.Equals(item!, value))
            .ToArray();
        if (ValuesChanged.HasDelegate)
        {
            Values = next;
        }
        else
        {
            _uncontrolledValues.Clear();
            _uncontrolledValues.AddRange(next);
        }

        InvalidateSelectedLookup();
        Changed?.Invoke();
        await ValuesChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>True when <paramref name="text"/> contains one of the configured <see cref="Delimiters"/>.</summary>
    public bool ContainsDelimiter(string? text) =>
        !string.IsNullOrEmpty(text)
        && EffectiveDelimiters.Any(delimiter => !string.IsNullOrEmpty(delimiter)
            && text.Contains(delimiter, StringComparison.Ordinal));

    /// <summary>Splits delimited text into trimmed, non-empty candidates.</summary>
    public IReadOnlyList<string> SplitValues(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var delimiters = EffectiveDelimiters.Where(delimiter => !string.IsNullOrEmpty(delimiter)).ToArray();
        string[] parts = delimiters.Length == 0
            ? [text]
            : text.Split(delimiters, StringSplitOptions.None);
        return parts.Select(part => part.Trim()).Where(part => part.Length > 0).ToArray();
    }

    /// <summary>Adds pasted text split by the delimiters; true when at least one value was added.</summary>
    public Task<bool> AddPastedTextAsync(string? text)
    {
        var values = SplitValues(text);
        return values.Count == 0 ? Task.FromResult(false) : AddCreatedValuesAsync(values);
    }

    /// <summary>
    /// Creates the given values: trims the typed text, applies <see cref="OnCreate"/>, drops
    /// rejected and duplicate values, respects <see cref="MaxItems"/> and notifies once per call.
    /// </summary>
    /// <returns>True when at least one value was added.</returns>
    public async Task<bool> AddCreatedValuesAsync(IEnumerable<string?> values)
    {
        if (!CanCreate || values is null)
        {
            return false;
        }

        var next = SelectedValues.ToList();
        var added = false;
        foreach (var raw in values)
        {
            if (IsAtMaxItemsFor(next))
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var candidate = raw.Trim();
            if (!TryCreateValue(candidate, out var normalized)
                || normalized is null
                || (normalized is string text && string.IsNullOrWhiteSpace(text))
                || next.Any(item => ItemComparer.Equals(item!, normalized)))
            {
                continue;
            }

            next.Add(normalized);
            added = true;
        }

        if (!added)
        {
            return false;
        }

        await CommitValuesAsync(next);
        return true;
    }

    /// <summary>Creates a value from the current input text (Enter or a create-option click).</summary>
    public Task<bool> CreateFromInputAsync() =>
        CreateCandidate is { } candidate ? AddCreatedValuesAsync([candidate]) : Task.FromResult(false);

    /// <summary>
    /// Handles Enter in a creatable input: selects an exact match, otherwise creates the typed text.
    /// Without <see cref="Creatable"/> it selects the keyboard highlight, like before.
    /// </summary>
    public async Task SubmitInputAsync()
    {
        if (CanCreate && CreateCandidate is { } candidate)
        {
            var exact = _items.FirstOrDefault(item => !item.Disabled && Matches(item)
                && string.Equals(item.Label, candidate, StringComparison.Ordinal));
            if (exact is not null)
            {
                if (IsSelected(exact.Value))
                {
                    await ResetSearchAsync();
                }
                else
                {
                    await SelectItemAsync(exact);
                }

                return;
            }

            // A rejected or duplicate value keeps the input, so the user can correct it.
            await CreateFromInputAsync();
            return;
        }

        await SelectHighlightedAsync();
    }

    /// <summary>Removes the last selected value (Backspace in an empty creatable input).</summary>
    public async Task RemoveLastValueAsync()
    {
        var values = SelectedValues;
        if (!Multiple || values.Count == 0)
        {
            return;
        }

        await RemoveValueAsync(values[^1]);
    }

    private IReadOnlyList<string> EffectiveDelimiters =>
        Delimiters is { Count: > 0 } ? Delimiters : DefaultDelimiters;

    private bool IsAtMaxItemsFor(IReadOnlyCollection<TItem> values) =>
        MaxItems is { } max && values.Count >= max;

    private bool TryCreateValue(string text, out TItem? value)
    {
        if (OnCreate is not null)
        {
            value = OnCreate(text);
            return value is not null;
        }

        if (text is TItem typed)
        {
            value = typed;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Stores the next set of values and clears the typed text; notifies exactly once.</summary>
    private async Task CommitValuesAsync(IReadOnlyList<TItem> next)
    {
        if (ValuesChanged.HasDelegate)
        {
            Values = next;
        }
        else
        {
            _uncontrolledValues.Clear();
            _uncontrolledValues.AddRange(next);
        }

        InvalidateSelectedLookup();
        _query = null;
        _filter = null;
        _highlightedValue = default;
        _highlightOnOpen = false;
        if (InputValueChanged.HasDelegate)
        {
            InputValue = null;
            await InputValueChanged.InvokeAsync(null);
        }

        Changed?.Invoke();
        await ValuesChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Moves the keyboard highlight through the matching enabled items.</summary>
    public async Task MoveHighlightAsync(int delta)
    {
        var visible = VisibleEnabledItems().ToList();
        if (visible.Count == 0)
        {
            return;
        }

        var index = visible.FindIndex(item => ItemComparer.Equals(item.Value!, _highlightedValue!));
        if (index < 0)
        {
            index = 0;
        }
        else
        {
            index = (index + delta + visible.Count) % visible.Count;
        }

        _highlightedValue = visible[index].Value;
        Changed?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Highlights the first/last matching enabled item (Home/End).</summary>
    public async Task MoveHighlightToEdgeAsync(bool last)
    {
        var visible = VisibleEnabledItems().ToList();
        if (visible.Count == 0)
        {
            return;
        }

        _highlightedValue = visible[last ? visible.Count - 1 : 0].Value;
        Changed?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Selects the highlighted item (Enter).</summary>
    public Task SelectHighlightedAsync()
    {
        var item = VisibleEnabledItems().FirstOrDefault(candidate =>
            ItemComparer.Equals(candidate.Value!, _highlightedValue!));
        return item is null ? Task.CompletedTask : SelectItemAsync(item);
    }

    /// <summary>Closes the list (Escape/Tab).</summary>
    public Task DismissAsync()
    {
        _focusOpenIgnoredUntil = DateTime.UtcNow.AddMilliseconds(CloseAnimationMilliseconds + 500);
        return CloseAsync();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        _validationWatcher.Attach(CurrentEditContext);
        NotifyFieldChange();
        var changed = false;

        var search = SearchValue;
        if (!string.Equals(_lastSearch, search, StringComparison.Ordinal))
        {
            _lastSearch = search;
            changed = true;
        }

        if (Multiple)
        {
            var current = SelectedValues;
            if (!ValuesEqual(_lastValues, current))
            {
                _lastValues.Clear();
                _lastValues.AddRange(current);
                InvalidateSelectedLookup();
                changed = true;
            }
        }
        else if (!_hasLastValue || !ItemComparer.Equals(_lastValue!, SelectedValue!))
        {
            _lastValue = SelectedValue;
            _hasLastValue = true;
            changed = true;
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Re-renders the parts when the enclosing field's description or invalid state changed. A part
    /// whose own parameters are unchanged (the input of the default shell) is skipped by the
    /// renderer, so it would otherwise keep the previous <c>aria-describedby</c>/<c>aria-invalid</c>
    /// after a <c>FieldDescription</c> registered or the field became invalid.
    /// </summary>
    private void NotifyFieldChange()
    {
        var describedBy = DescribedBy;
        var fieldInvalid = FieldScope?.Invalid == true;
        if (string.Equals(_lastDescribedBy, describedBy, StringComparison.Ordinal)
            && _lastFieldInvalid == fieldInvalid)
        {
            return;
        }

        _lastDescribedBy = describedBy;
        _lastFieldInvalid = fieldInvalid;
        Changed?.Invoke();
    }

    private bool ValuesEqual(IReadOnlyList<TItem> left, IReadOnlyList<TItem> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (!ItemComparer.Equals(left[index]!, right[index]!))
            {
                return false;
            }
        }

        return true;
    }

    private IEnumerable<ComboboxItem<TItem>> VisibleEnabledItems() =>
        _items.Where(item => !item.Disabled && Matches(item));

    /// <summary>Clears the typed query and the filter snapshot; the input falls back to the label.</summary>
    private async Task ResetSearchAsync()
    {
        if (string.IsNullOrEmpty(SearchValue) && _filter is null)
        {
            return;
        }

        _query = null;
        _filter = null;
        _highlightedValue = default;
        if (InputValueChanged.HasDelegate)
        {
            InputValue = null;
            await InputValueChanged.InvokeAsync(null);
        }

        Changed?.Invoke();
    }

    private async Task ShowAsyncIfClosedAsync()
    {
        if (!IsOpen && !Disabled)
        {
            await ShowAsync();
        }
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        var open = IsOpen;
        var search = SearchValue?.Trim() ?? string.Empty;
        var mayLoad = search.Length == 0 || search.Length >= Math.Max(0, MinLength);
        if (open && !_wasOpen && mayLoad && IsServerMode && !_isLoading && ItemsProvider is not null)
        {
            // Opening through the chevron does not go through OpenFromInputAsync; request the
            // initial page here so the first paint of the panel is not an empty list.
            QueueProviderRequest(SearchValue);
        }

        _wasOpen = open;
        return base.OnAfterRenderAsync(firstRender);
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        CancelProviderRequest();
        _validationWatcher.Dispose();
        base.Dispose();
        GC.SuppressFinalize(this);
    }
}
