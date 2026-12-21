#pragma warning disable CS8714 // TItem can be nullable; null values are filtered before dictionary use.
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Select</c> root: the cascading context of a listbox select. It holds the selected
/// value and the open state, and collects the items so that <c>SelectValue</c> can render
/// the selected item while the list is closed.
/// </summary>
/// <typeparam name="TItem">
/// The type of the selected value. For a value type use a nullable type (<c>int?</c>, <c>Guid?</c>)
/// so the "nothing selected" state can be represented.
/// </typeparam>
/// <remarks>
/// Radix keeps the items mounted in a detached fragment while the list is closed (their text and
/// native options must stay available); here the list is rendered with <c>hidden</c> when closed,
/// which gives the same effect without a document fragment.
/// </remarks>
public partial class Select<TItem> : ShadcnFloatingFieldRoot, ISelectContext, IDisposable
{
    private readonly List<SelectItem<TItem>> _items = [];
    private readonly Dictionary<SelectItem<TItem>, TItem?> _itemKeys = [];
    private readonly List<TItem> _uncontrolledValues = [];
    private readonly List<TItem> _lastValues = [];
    private readonly List<TItem> _providedItems = [];
    private int? _providedTotalCount;
    private readonly EditContextValidationWatcher _validationWatcher;
    private TItem? _uncontrolledValue;
    private bool _hasUncontrolledValue;
    private TItem? _notifiedValue;
    private CancellationTokenSource? _filterCts;
    private int _filterVersion;
    private bool _isLoading;
    private bool _wasOpen;
    private string? _lastDescribedBy;
    private bool _lastFieldInvalid;
    private string? _filter;
    private Exception? _loadError;
    private int _itemsVersion;
    private int _providedVersion;
    private object? _normalizedItemsSource;
    private IReadOnlyList<TItem>? _normalizedItems;
    private IReadOnlyList<TItem>? _filteredItemsBase;
    private string? _filteredItemsText;
    private Func<TItem?, string?>? _filteredItemsStringifier;
    private IReadOnlyList<TItem>? _filteredItems;
    private HashSet<TItem>? _selectedLookup;
    private object? _selectedLookupSource;
    private int _selectedLookupCount = -1;
    private IEqualityComparer<TItem>? _selectedLookupComparer;
    private (object? Source, int Version, Func<TItem, bool>? Disabled, string? Filter)? _selectableKey;
    private IReadOnlyList<TItem>? _selectableCache;
    private IReadOnlyList<TItem>? _positionSource;
    private Dictionary<TItem, int>? _positions;
    private int? _nullPosition;

    /// <summary>Creates the root and its validation-state watcher.</summary>
    public Select()
    {
        _validationWatcher = new EditContextValidationWatcher(() =>
        {
            Changed?.Invoke();
            return InvokeAsync(StateHasChanged);
        });
    }

    event Action? ISelectContext.Changed
    {
        add => Changed += value;
        remove => Changed -= value;
    }

    /// <summary>
    /// Raised when the selection, the item registry or the enclosing field's description/invalid
    /// state changes. Nested descendants (<c>SelectValue</c>, <c>SelectItem</c>) re-render from it:
    /// Blazor does not automatically refresh a component that is nested inside another component's
    /// render fragment.
    /// </summary>
    internal event Action? Changed;

    /// <inheritdoc />
    protected override void OnStateChanged()
    {
        base.OnStateChanged();
        Changed?.Invoke();
    }

    /// <summary>Controlled value (<c>@bind-Value</c>); may be <c>null</c> (nothing selected).</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Value change callback; when absent the select is uncontrolled.</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>
    /// Allows selecting several values (chips in the trigger). A multiple select uses
    /// <see cref="Values"/>/<see cref="ValuesChanged"/> instead of <see cref="Value"/>.
    /// </summary>
    [Parameter]
    public bool Multiple { get; set; }

    /// <summary>Controlled multiple values; used only when <see cref="Multiple"/> is <c>true</c>.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? Values { get; set; }

    /// <summary>Multiple value change callback; when absent the multiple select is uncontrolled.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<TItem>> ValuesChanged { get; set; }

    /// <summary>Initial values of an uncontrolled multiple select.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? DefaultValues { get; set; }

    /// <summary>
    /// Expression for the multiple bound values when the select is used inside an <c>EditForm</c>;
    /// a toggle notifies the field so validators run against the new list.
    /// </summary>
    [Parameter]
    public Expression<Func<IReadOnlyList<TItem>>>? ValuesExpression { get; set; }

    /// <summary>
    /// Maximum number of value chips shown in a multiple trigger; the remaining values collapse
    /// into a <c>+N</c> badge. <c>null</c> shows every chip.
    /// </summary>
    [Parameter]
    public int? MaxSelectedLabels { get; set; }

    /// <summary>
    /// Renders a select-all row above the options of a multiple select. It toggles the currently
    /// loaded/filtered items, excluding disabled options.
    /// </summary>
    [Parameter]
    public bool SelectAll { get; set; }

    /// <summary>
    /// Shows a search field in the content when <see cref="Items"/> or <see cref="ItemsProvider"/>
    /// is used. Filtering is local for <see cref="Items"/> and delegated to the provider otherwise.
    /// </summary>
    [Parameter]
    public bool AllowFiltering { get; set; }

    /// <summary>
    /// Renders only the items inside the scroll viewport for large in-memory <see cref="Items"/>
    /// collections (<see langword="false"/> by default).
    /// </summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>Estimated item height in pixels used by <see cref="Virtualize"/> before measuring (32 by default).</summary>
    [Parameter]
    public float VirtualizeItemSize { get; set; } = 32f;

    /// <summary>
    /// Server-side options loader used with <see cref="AllowFiltering"/>. When set, the content
    /// shows its results instead of <see cref="Items"/>.
    /// </summary>
    [Parameter]
    public SelectItemsProvider<TItem>? ItemsProvider { get; set; }

    /// <summary>Maximum options requested from <see cref="ItemsProvider"/> per call (50 by default).</summary>
    [Parameter]
    public int ItemsProviderTake { get; set; } = 50;

    /// <summary>Text of the loading row shown while <see cref="ItemsProvider"/> is running; localized “Loading” when omitted.</summary>
    [Parameter]
    public string? LoadingText { get; set; }

    /// <summary>Text of the empty row shown when a provider or the filter returns nothing; localized “No results.” when omitted.</summary>
    [Parameter]
    public string? EmptyText { get; set; }

    /// <summary>
    /// Expression for the bound value when the select is used inside an <c>EditForm</c>. A selection
    /// notifies the field so validators run against the new value.
    /// </summary>
    [Parameter]
    public Expression<Func<TItem?>>? ValueExpression { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>
    /// The enclosing <c>Field</c> context, or <c>null</c> when the select is used standalone. The
    /// trigger reuses its control id and description ids, so a composition needs no hand-wired
    /// <c>Id</c>/<c>For</c>.
    /// </summary>
    [CascadingParameter]
    private FieldContext? FieldScope { get; set; }

    /// <summary>Initial value of an uncontrolled select.</summary>
    [Parameter]
    public TItem? DefaultValue { get; set; }

    /// <summary>
    /// Equality comparer for values (a selected item, a renamed item and a duplicate). Defaults to
    /// <see cref="EqualityComparer{T}.Default"/>, so records and <c>IEquatable&lt;T&gt;</c> types work
    /// without extra configuration.
    /// </summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    /// <summary>
    /// Converts a value to the string used by the hidden native <c>&lt;select&gt;</c> and by
    /// <c>data-value</c>-style attributes. Defaults to <see cref="object.ToString"/>.
    /// </summary>
    [Parameter]
    public Func<TItem?, string?>? ToStringFunc { get; set; }

    /// <summary>
    /// Converts the hidden native select's text back to a value. Needed for a typed select that posts
    /// with a plain form; when omitted only a <c>string</c> value can be restored.
    /// </summary>
    [Parameter]
    public Func<string?, TItem?>? ValueFactory { get; set; }

    /// <summary>Shows a clear control on the trigger while something is selected; <c>false</c> by default.</summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>The native select's <c>autocomplete</c>.</summary>
    [Parameter]
    public string? AutoComplete { get; set; }

    /// <summary>
    /// Opts the select out of the enclosing <c>Field</c> context: the trigger then renders neither the
    /// field's <c>aria-describedby</c>/<c>aria-invalid</c> nor its control id. Used by a composite
    /// field (the phone input's country selector) whose own control carries the field's ARIA, so the
    /// nested select does not describe the field twice. Standalone behaviour is unchanged and
    /// <c>false</c> by default.
    /// </summary>
    [Parameter]
    public bool IgnoreFieldContext { get; set; }

    /// <summary>
    /// Declarative items: when set, the list is generated from this collection instead of the
    /// <c>SelectItem</c> children. The manual children remain supported by leaving this <c>null</c>.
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

    /// <inheritdoc />
    protected override string SlotName => "select";

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>The currently selected value of a single select; use <see cref="SelectedValues"/> in multiple mode.</summary>
    public TItem? SelectedValue =>
        ValueChanged.HasDelegate
            ? Value
            : _hasUncontrolledValue ? _uncontrolledValue : DefaultValue;

    /// <summary>The currently selected values of a multiple select.</summary>
    public IReadOnlyList<TItem> SelectedValues => ValuesChanged.HasDelegate
        ? Values ?? []
        : _uncontrolledValues;

    /// <summary>True when something is selected (drives <c>data-placeholder</c>).</summary>
    public bool HasValue => Multiple ? SelectedValues.Count > 0 : SelectedValue is not null;

    /// <summary>True when the bound field currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, BoundExpression);

    /// <summary>
    /// The id of the element that receives focus: an explicit <see cref="ShadcnFloatingFieldRoot.Id"/>
    /// wins over the enclosing field's <see cref="FieldContext.ControlId"/>, and the generated
    /// <see cref="ShadcnOpenRoot.TriggerId"/> remains the fallback for a standalone select (and for an
    /// <see cref="IgnoreFieldContext"/> select).
    /// </summary>
    public string ControlId => Id ?? (IgnoreFieldContext ? null : FieldScope?.ControlId) ?? TriggerId;

    private string? _triggerElementId;

    /// <summary>The DOM id of the trigger actually rendered, including an explicit trigger id.</summary>
    public string TriggerElementId => _triggerElementId ?? ControlId;

    /// <summary>Records the explicit trigger element id rendered by <c>SelectTrigger</c>.</summary>
    public void RegisterTriggerElementId(string? id)
    {
        if (string.Equals(_triggerElementId, id, StringComparison.Ordinal))
        {
            return;
        }

        _triggerElementId = id;
        Changed?.Invoke();
    }

    /// <summary>
    /// The ids the enclosing <c>Field</c> registered for its description and error, or
    /// <c>null</c> when the select is standalone, ignores the field context or the field has neither
    /// part — the value the trigger writes to <c>aria-describedby</c>.
    /// </summary>
    public string? DescribedBy => IgnoreFieldContext ? null : FieldScope?.DescribedBy;

    /// <summary>
    /// True when the select is invalid: the bound field has validation messages or the enclosing
    /// <c>Field</c> is invalid. Drives <c>aria-invalid</c> and <c>data-invalid</c> on the trigger. An
    /// <see cref="IgnoreFieldContext"/> select only reports its own validation state.
    /// </summary>
    public bool EffectiveInvalid =>
        IsInvalid || (!IgnoreFieldContext && FieldScope?.Invalid == true);

    /// <summary>The expression the value notification uses, matching the single/multiple mode.</summary>
    private Expression? BoundExpression =>
        Multiple
            ? (Expression?)ValuesExpression ?? ValueExpression
            : (Expression?)ValueExpression ?? ValuesExpression;

    /// <summary>True when <paramref name="value"/> is selected (one of the values in multiple mode).</summary>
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

    /// <summary>The selected item's content, or the chips of a multiple select; <c>null</c> when nothing is selected.</summary>
    public RenderFragment? SelectedContent
    {
        get
        {
            if (Multiple)
            {
                return SelectedValues.Count == 0 ? null : BuildSelectedChips;
            }

            if (SelectedValue is null)
            {
                return null;
            }

            if (FindItem(SelectedValue) is { } item)
            {
                return item.ChildContent;
            }

            // A filtered, virtualized or provider-backed list can have its selected item outside
            // the rendered window; the label still comes from the same TextOf conversion. An
            // ordinary generated list keeps the old placeholder fallback for an unknown value.
            return Virtualize || CanFilter || ItemsProvider is not null
                ? content => content.AddContent(0, TextOf(SelectedValue))
                : null;
        }
    }

    /// <summary>The generated list for <see cref="Items"/> or <see cref="ItemsProvider"/>; <c>null</c> for manual children.</summary>
    public RenderFragment? ItemsContent =>
        Items is null && ItemsProvider is null ? null : BuildItemsContent;

    /// <summary>The text of an item generated from <see cref="Items"/>.</summary>
    internal string? TextOf(TItem item) =>
        ToStringFunc?.Invoke(item) ?? (item is null ? null : item.ToString());

    /// <summary>True when a search field is rendered and there is an item source to filter.</summary>
    public bool CanFilter => AllowFiltering && (Items is not null || ItemsProvider is not null);

    /// <summary>The current search text of an <see cref="AllowFiltering"/> select.</summary>
    public string? FilterText => _filter;

    /// <summary>The items the content renders: provider results, or the filtered in-memory list.</summary>
    private IReadOnlyList<TItem> EffectiveItems
    {
        get
        {
            if (ItemsProvider is not null)
            {
                return _providedItems;
            }

            var items = Items;
            if (items is null)
            {
                return Array.Empty<TItem>();
            }

            IReadOnlyList<TItem> normalized;
            if (ReferenceEquals(_normalizedItemsSource, items) && _normalizedItems is not null)
            {
                normalized = _normalizedItems;
            }
            else
            {
                _normalizedItemsSource = items;
                normalized = items as IReadOnlyList<TItem> ?? items.ToArray();
                _normalizedItems = normalized;
            }

            if (string.IsNullOrWhiteSpace(_filter))
            {
                return normalized;
            }

            if (ReferenceEquals(_filteredItemsBase, normalized)
                && string.Equals(_filteredItemsText, _filter, StringComparison.Ordinal)
                && ReferenceEquals(_filteredItemsStringifier, ToStringFunc)
                && _filteredItems is not null)
            {
                return _filteredItems;
            }

            var query = _filter.Trim();
            var stringifier = ToStringFunc;
            var filtered = new List<TItem>(normalized.Count);
            for (var index = 0; index < normalized.Count; index++)
            {
                var item = normalized[index];
                var text = stringifier?.Invoke(item) ?? (item is null ? null : item.ToString());
                if ((text ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    filtered.Add(item);
                }
            }

            _filteredItemsBase = normalized;
            _filteredItemsText = _filter;
            _filteredItemsStringifier = stringifier;
            _filteredItems = filtered;
            return filtered;
        }
    }

    /// <summary>The values a select-all toggle applies to: the currently loaded/filtered, enabled items.</summary>
    private IReadOnlyList<TItem> SelectableValues
    {
        get
        {
            IReadOnlyList<TItem> source;
            object sourceToken;
            if (ItemsProvider is not null)
            {
                source = _providedItems;
                sourceToken = _providedItems;
            }
            else if (Items is not null)
            {
                source = EffectiveItems;
                sourceToken = source;
            }
            else
            {
                source = Array.Empty<TItem>();
                sourceToken = _items;
            }

            var key = (
                (object?)sourceToken,
                ItemsProvider is not null || Items is not null ? _providedVersion : _itemsVersion,
                ItemDisabled,
                Items is null ? _filter : null);
            if (_selectableKey is not null
                && _selectableKey.Value.Source == key.Item1
                && _selectableKey.Value.Version == key.Item2
                && ReferenceEquals(_selectableKey.Value.Disabled, key.Item3)
                && string.Equals(_selectableKey.Value.Filter, key.Item4, StringComparison.Ordinal)
                && _selectableCache is not null)
            {
                return _selectableCache;
            }

            List<TItem> values;
            if (ItemsProvider is not null || Items is not null)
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
                    if (!item.Disabled && item.Value is not null)
                    {
                        values.Add(item.Value!);
                    }
                }
            }

            _selectableKey = key;
            _selectableCache = values;
            return values;
        }
    }

    /// <summary>True when the select-all row is meaningful and at least one option is selectable.</summary>
    public bool ShowSelectAll => Multiple && SelectAll && SelectableValues.Count > 0;

    /// <summary>True when every currently loaded/filtered option is selected.</summary>
    public bool IsAllSelected
    {
        get
        {
            var candidates = SelectableValues;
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

    private string? ChipText(TItem value) =>
        FindItem(value)?.TextValue ?? TextOf(value);

    private void BuildSelectedChips(RenderTreeBuilder builder)
    {
        var values = SelectedValues;
        var limit = MaxSelectedLabels is { } max ? Math.Max(0, max) : values.Count;
        var shown = Math.Min(limit, values.Count);
        var sequence = 0;
        for (var index = 0; index < shown; index++)
        {
            var value = values[index];
            builder.OpenElement(sequence, "span");
            builder.AddAttribute(sequence + 1, "data-slot", "select-chip");
            builder.AddAttribute(sequence + 2, "data-value", ValueText(value));
            builder.AddAttribute(sequence + 3, "class", "cn-select-chip");
            builder.OpenElement(sequence + 4, "span");
            builder.AddContent(sequence + 5, ChipText(value));
            builder.CloseElement();

            if (!Disabled)
            {
                builder.OpenComponent<SelectChipRemove>(sequence + 6);
                builder.AddComponentParameter(
                    sequence + 7,
                    nameof(SelectChipRemove.OnRemove),
                    EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(
                        this,
                        _ => RemoveValueAsync(value)));
                builder.AddComponentParameter(
                    sequence + 8,
                    nameof(SelectChipRemove.ChildContent),
                    (RenderFragment)(child => child.AddContent(0, "×")));
                builder.CloseComponent();
            }

            builder.CloseElement();
            sequence += 20;
        }

        if (values.Count > shown)
        {
            builder.OpenElement(sequence, "span");
            builder.AddAttribute(sequence + 1, "data-slot", "select-chip-overflow");
            builder.AddAttribute(sequence + 2, "class", "cn-select-chip-overflow");
            builder.AddContent(sequence + 3, $"+{values.Count - shown}");
            builder.CloseElement();
        }
    }

    private void BuildItemsContent(RenderTreeBuilder builder)
    {
        if (ItemsProvider is not null)
        {
            if (_loadError is not null)
            {
                BuildStateRow(builder, 0, "select-error", ShadcnLocalizer.Get("Could not load options."));
                return;
            }

            if (_isLoading && _providedItems.Count == 0)
            {
                BuildStateRow(builder, 0, "select-loading", LoadingText ?? ShadcnLocalizer.Get("Loading"));
                return;
            }
        }

        var items = EffectiveItems;
        if (Virtualize && ItemsProvider is null && items.Count > 0)
        {
            BuildVirtualizedItems(builder, items);
        }
        else
        {
            // A provider returns one page: the total is only known when the provider reports it, and
            // a made-up total would make a screen reader announce a wrong "n of N".
            var setSize = ItemsProvider is null ? items.Count : _providedTotalCount ?? 0;
            var sequence = 0;
            for (var index = 0; index < items.Count; index++)
            {
                AddItem(builder, sequence, items[index], setSize, index + 1);
                sequence += 10;
            }
        }

        var showEmpty = _loadError is null
            && !_isLoading
            && items.Count == 0
            && (ItemsProvider is not null || !string.IsNullOrWhiteSpace(_filter));
        if (showEmpty)
        {
            BuildStateRow(builder, 100000, "select-empty", EmptyText ?? ShadcnLocalizer.Get("NoResults"));
        }
    }

    private void BuildVirtualizedItems(RenderTreeBuilder builder, IReadOnlyList<TItem> items)
    {
        // The virtualizer hands the template one item at a time, so the total is captured once and
        // the position is looked up per rendered item instead of materializing an index for the
        // whole list on every render.
        var total = items.Count;
        builder.OpenComponent<Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<TItem>>(0);
        builder.AddAttribute(1, "Items", items as ICollection<TItem> ?? items.ToList());
        builder.AddAttribute(2, "ItemSize", VirtualizeItemSize);
        builder.AddAttribute(3, "OverscanCount", 3);
        builder.AddAttribute(4, "ChildContent", (RenderFragment<TItem>)(item =>
            content => AddItem(content, 0, item, total, PositionOf(items, item))));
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

    private void AddItem(RenderTreeBuilder builder, int sequence, TItem item, int setSize, int position)
    {
        var text = TextOf(item);
        builder.OpenComponent<SelectItem<TItem>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", item);
        builder.AddAttribute(sequence + 2, "TextValue", text);
        builder.AddAttribute(sequence + 3, "Disabled", ItemDisabled?.Invoke(item) ?? false);
        builder.AddAttribute(sequence + 4, "ChildContent", RenderItemContent(item, text));
        builder.AddAttribute(sequence + 5, nameof(SelectItem<TItem>.AriaSetSize), setSize);
        builder.AddAttribute(sequence + 6, nameof(SelectItem<TItem>.AriaPosInSet), position);
        builder.CloseComponent();
    }

    private static void BuildStateRow(RenderTreeBuilder builder, int sequence, string slot, string text)
    {
        builder.OpenElement(sequence, "div");
        builder.AddAttribute(sequence + 1, "data-slot", slot);
        builder.AddAttribute(sequence + 2, "class", $"cn-{slot} text-muted-foreground px-2 py-1.5 text-sm");
        builder.AddContent(sequence + 3, text);
        builder.CloseElement();
    }

    private RenderFragment RenderItemContent(TItem item, string? text) =>
        ItemTemplate is not null
            ? ItemTemplate(item)
            : content => content.AddContent(0, text);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        if (DefaultValues is not null)
        {
            _uncontrolledValues.AddRange(DefaultValues);
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);
        NotifyFieldChange();

        if (Multiple)
        {
            var current = SelectedValues;
            if (!ValuesEqual(_lastValues, current))
            {
                _lastValues.Clear();
                _lastValues.AddRange(current);
                InvalidateSelectedLookup();
                Changed?.Invoke();
            }

            return;
        }

        if (!ItemComparer.Equals(_notifiedValue!, SelectedValue!))
        {
            _notifiedValue = SelectedValue;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Re-renders the parts when the enclosing field's description or invalid state changed. A part
    /// whose own parameters are unchanged is skipped by the renderer, so the trigger would otherwise
    /// keep the previous <c>aria-describedby</c>/<c>aria-invalid</c> after a <c>FieldDescription</c>
    /// registered or the field became invalid.
    /// </summary>
    private void NotifyFieldChange()
    {
        var describedBy = DescribedBy;
        var fieldInvalid = !IgnoreFieldContext && FieldScope?.Invalid == true;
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

    internal void Register(SelectItem<TItem> item)
    {
        var hadPrevious = _itemKeys.TryGetValue(item, out var previous);
        var valueChanged = hadPrevious && !ItemComparer.Equals(previous!, item.Value!);
        _itemKeys[item] = item.Value;

        if (!_items.Contains(item))
        {
            _items.Add(item);
            _itemsVersion++;
        }

        if (!hadPrevious || valueChanged)
        {
            // The trigger is rendered before the list, so the selected item's content appears
            // without waiting for a user interaction, and a renamed item cannot leave a stale
            // label behind (the selected value may no longer exist after the rename).
            Changed?.Invoke();
            _ = InvokeAsync(StateHasChanged);
        }
    }

    internal void Unregister(SelectItem<TItem> item)
    {
        var removedValue = _itemKeys.Remove(item);
        if (_items.Remove(item))
        {
            _itemsVersion++;
        }

        if (removedValue)
        {
            Changed?.Invoke();
        }
    }

    internal async Task SelectAsync(TItem? value)
    {
        if (Multiple)
        {
            if (value is null)
            {
                return;
            }

            var next = SelectedValues.ToList();
            var index = next.FindIndex(candidate => ItemComparer.Equals(candidate!, value));
            if (index >= 0)
            {
                next.RemoveAt(index);
            }
            else
            {
                next.Add(value);
            }

            await SetValuesAsync(next);
            return;
        }

        if (value is null || IsSelected(value))
        {
            await CloseAsync();
            return;
        }

        if (ValueChanged.HasDelegate)
        {
            Value = value;
        }
        else
        {
            _uncontrolledValue = value;
            _hasUncontrolledValue = true;
        }

        _notifiedValue = value;
        Changed?.Invoke();

        await ValueChanged.InvokeAsync(value);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        await CloseAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Removes one value from a multiple select (the chip remove button does this).</summary>
    /// <param name="value">The value to remove.</param>
    public async Task RemoveValueAsync(TItem? value)
    {
        if (!Multiple || value is null)
        {
            return;
        }

        await SetValuesAsync(SelectedValues
            .Where(candidate => !ItemComparer.Equals(candidate!, value))
            .ToArray());
    }

    /// <summary>
    /// Toggles every currently loaded/filtered, enabled option of a multiple select. When all are
    /// selected the row clears them; otherwise it adds the missing values.
    /// </summary>
    public async Task ToggleSelectAllAsync()
    {
        if (!Multiple || Disabled)
        {
            return;
        }

        var candidates = SelectableValues;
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
                if (!selected.Contains(candidate!))
                {
                    next.Add(candidate);
                    selected.Add(candidate!);
                }
            }
        }

        await SetValuesAsync(next);
    }

    /// <summary>Updates the search text and filters the local list or the provider results.</summary>
    /// <param name="value">The search text, or <c>null</c> to clear it.</param>
    public async Task SetFilterTextAsync(string? value)
    {
        _filter = value;
        if (ItemsProvider is not null)
        {
            QueueProviderRequest(value);
        }
        else
        {
            Changed?.Invoke();
            await InvokeAsync(StateHasChanged);
        }
    }

    private async Task SetValuesAsync(IReadOnlyList<TItem> next)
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

        _lastValues.Clear();
        _lastValues.AddRange(next);
        InvalidateSelectedLookup();
        Changed?.Invoke();

        await ValuesChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Clears the selection and notifies the bound value (the clear control does this).</summary>
    public async Task ClearAsync()
    {
        if (Disabled)
        {
            return;
        }

        if (Multiple)
        {
            await SetValuesAsync([]);
            await CloseAsync();
            return;
        }

        if (ValueChanged.HasDelegate)
        {
            Value = default;
        }
        else
        {
            _uncontrolledValue = default;
            _hasUncontrolledValue = true;
        }

        _notifiedValue = default;
        Changed?.Invoke();

        await ValueChanged.InvokeAsync(default);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        await CloseAsync();
        await InvokeAsync(StateHasChanged);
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
        Changed?.Invoke();
        _ = LoadProviderItemsAsync(search, version, cancellation.Token);
    }

    private async Task LoadProviderItemsAsync(string? search, int version, CancellationToken cancellationToken)
    {
        try
        {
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
            Changed?.Invoke();
            await InvokeAsync(StateHasChanged);
        }
        catch (OperationCanceledException)
        {
            // A newer request or disposal replaced this one.
        }
        catch (Exception exception)
        {
            if (version != _filterVersion)
            {
                return;
            }

            _isLoading = false;
            _loadError = exception;
            Changed?.Invoke();
            await InvokeAsync(StateHasChanged);
        }
    }

    private void CancelProviderRequest()
    {
        _filterVersion++;
        _providedTotalCount = null;
        _filterCts?.Cancel();
        _filterCts?.Dispose();
        _filterCts = null;
    }

    /// <summary>The text of a value for the hidden native select and other string-only attributes.</summary>
    internal string ValueText(TItem? value) => ToStringFunc?.Invoke(value) ?? value?.ToString() ?? string.Empty;

    private SelectItem<TItem>? FindItem(TItem value) =>
        _items.FindLast(item => ItemComparer.Equals(item.Value!, value));

    private Task HandleNativeChangeAsync(ChangeEventArgs args)
    {
        if (Multiple)
        {
            var texts = args.Value switch
            {
                string[] array => array,
                null => Array.Empty<string>(),
                var single => new[] { single.ToString() ?? string.Empty },
            };

            var values = new List<TItem>();
            foreach (var textValue in texts)
            {
                var itemValue = ValueFactory is not null
                    ? ValueFactory(textValue)
                    : textValue is TItem typed ? typed : default;
                if (itemValue is not null)
                {
                    values.Add(itemValue);
                }
            }

            return SetValuesAsync(values);
        }

        var text = args.Value?.ToString();
        if (ValueFactory is not null)
        {
            return SelectAsync(ValueFactory(text));
        }

        return text is TItem value ? SelectAsync(value) : Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        var open = IsOpen;
        if (open && !_wasOpen && ItemsProvider is not null && !_isLoading)
        {
            QueueProviderRequest(_filter);
        }

        _wasOpen = open;
        return Task.CompletedTask;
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
