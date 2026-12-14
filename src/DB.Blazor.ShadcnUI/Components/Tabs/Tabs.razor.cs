using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Tabs</c> root: uncontrolled like Radix (<see cref="DefaultValue"/>) or controlled
/// (<see cref="Value"/> + <see cref="ValueChanged"/>, i.e. <c>@bind-Value</c>).
/// </summary>
/// <typeparam name="TItem">
/// The type of the tab value. For a value type use a nullable type (<c>int?</c>, <c>Guid?</c>)
/// so the "no active tab" state can be represented.
/// </typeparam>
/// <remarks>
/// <para>
/// Radix implements roving focus with arrow keys; the triggers here register with the root and the
/// same key handling lives in <c>TabsTrigger</c>: Home/End, Arrow keys, wrap-around, and skipping
/// disabled, closed and overflow-hidden tabs.
/// </para>
/// <para>
/// The optional close, reorder and overflow features keep the same uncontrolled/controlled value
/// contract. Closing removes the trigger from the local order and, when the closed tab was active,
/// moves the selection to the nearest remaining tab. Reordering changes only the display order, so
/// the selection and the visited-panel state survive it. Overflow can be computed in JavaScript
/// (<c>dp-tabs.js</c>) or pinned with <see cref="MaxVisibleTabs"/> for server-rendered/static hosts.
/// Browser measurement targets horizontal lists; a vertical list should set
/// <see cref="MaxVisibleTabs"/> instead.
/// </para>
/// </remarks>
public partial class Tabs<TItem> : ShadcnPart, ITabsContext, IAsyncDisposable
{
    private const string JsModulePath = "./_content/DB.Blazor.ShadcnUI/dp-tabs.js";

    private readonly List<TabsTrigger<TItem>> _triggers = [];
    private Dictionary<object, (string TriggerId, string ContentId)>? _idsByValue;
    private (string TriggerId, string ContentId)? _nullIds;
    private readonly List<TItem?> _order = [];
    private readonly List<TItem?> _closed = [];
    private readonly List<TItem?> _hidden = [];
    private readonly List<TItem?> _visited = [];
    private readonly List<TItem?> _mountedPanels = [];
    private List<TItem?> _itemsSnapshot = [];
    private IEnumerable<TItem>? _itemsReference;
    private TItem? _uncontrolledValue;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Tabs<TItem>>? _self;
    private string? _boundSignature;
    private ElementReference _root;
    private bool _bound;
    private bool _disposed;

    /// <summary>Injected JS runtime used by <c>dp-tabs.js</c> for overflow measurement and drag reorder.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Controlled value; when <c>null</c> the component falls back to <see cref="DefaultValue"/>.</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Value change callback.</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>Initial value for an uncontrolled tab set.</summary>
    [Parameter]
    public TItem? DefaultValue { get; set; }

    /// <summary>
    /// Equality comparer for values. Defaults to <see cref="EqualityComparer{T}.Default"/>, so
    /// records and <c>IEquatable&lt;T&gt;</c> types work without extra configuration.
    /// </summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    /// <summary>Tab orientation, <c>horizontal</c> by default.</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>
    /// Declarative tabs: when set, the triggers and panels are generated from this collection
    /// instead of the manual <c>TabsTrigger</c>/<c>TabsContent</c> children.
    /// </summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Trigger content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Panel content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ContentTemplate { get; set; }

    /// <summary>Disables a generated trigger.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Converts a tab value to text for the default trigger, panel and "More" content.</summary>
    [Parameter]
    public Func<TItem?, string?>? ToStringFunc { get; set; }

    /// <summary>Renders a close control in every trigger.</summary>
    [Parameter]
    public bool Closable { get; set; }

    /// <summary>Alias of <see cref="Closable"/>; either spelling enables closing.</summary>
    [Parameter]
    public bool Closeable { get; set; }

    /// <summary>Raised after a tab is closed through the trigger button or <see cref="CloseAsync"/>.</summary>
    [Parameter]
    public EventCallback<TabsCloseEventArgs<TItem>> Closed { get; set; }

    /// <summary>Blocks closing individual tabs; a false result renders the close control disabled.</summary>
    [Parameter]
    public Func<TItem?, bool>? CanClose { get; set; }

    /// <summary>Reveals the close control only while the list is hovered or holds keyboard focus.</summary>
    [Parameter]
    public bool ShowCloseOnHover { get; set; }

    /// <summary>Enables pointer and <c>Alt+Arrow</c> keyboard reordering.</summary>
    [Parameter]
    public bool Reorderable { get; set; }

    /// <summary>Alias of <see cref="Reorderable"/>; either spelling enables reordering.</summary>
    [Parameter]
    public bool AllowReorder { get; set; }

    /// <summary>Raised after a pointer drop or keyboard reorder moves a tab.</summary>
    [Parameter]
    public EventCallback<TabsReorderEventArgs<TItem>> Reordered { get; set; }

    /// <summary>Moves overflowing triggers into a "More" dropdown.</summary>
    [Parameter]
    public TabsOverflowMode OverflowMode { get; set; } = TabsOverflowMode.None;

    /// <summary>
    /// Pins how many triggers stay visible before the rest move into the "More" dropdown. When
    /// <c>null</c> (the default) <c>dp-tabs.js</c> measures the list in the browser.
    /// </summary>
    [Parameter]
    public int? MaxVisibleTabs { get; set; }

    /// <summary>Generated triggers; <c>null</c> for manual children.</summary>
    public RenderFragment? TriggersContent => Items is null ? null : BuildTriggersContent;

    /// <summary>Generated panels; <c>null</c> for manual children.</summary>
    public RenderFragment? PanelsContent => Items is null ? null : BuildPanelsContent;

    /// <inheritdoc />
    public event Action? StateChanged;

    /// <summary>True when either <see cref="Closable"/> or <see cref="Closeable"/> is set.</summary>
    public bool CloseEnabled => Closable || Closeable;

    /// <summary>True when either <see cref="Reorderable"/> or <see cref="AllowReorder"/> is set.</summary>
    public bool ReorderEnabled => Reorderable || AllowReorder;

    /// <inheritdoc />
    public TabsOverflowMode Overflow => OverflowMode;

    /// <summary>True when at least one trigger is currently hidden behind the "More" dropdown.</summary>
    public bool HasOverflow => OverflowMode == TabsOverflowMode.More && _order.Exists(IsOverflowHidden);

    /// <summary><c>more</c> when the list overflows, otherwise <c>none</c>; rendered as <c>data-overflow</c>.</summary>
    public string OverflowDataValue => HasOverflow ? "more" : "none";

    /// <summary>The hidden tabs rendered by the "More" dropdown, in display order.</summary>
    public IReadOnlyList<TabsOverflowItem> OverflowItems
    {
        get
        {
            if (!HasOverflow)
            {
                return [];
            }

            var items = new List<TabsOverflowItem>();
            foreach (var value in _order)
            {
                if (!IsOverflowHidden(value))
                {
                    continue;
                }

                items.Add(new TabsOverflowItem
                {
                    Value = value,
                    Label = LabelOf(value),
                    Active = IsActive(value),
                    Disabled = TriggerOf(value)?.Disabled ?? false,
                });
            }

            return items;
        }
    }

    /// <summary>The currently selected value.</summary>
    public TItem? SelectedValue => ValueChanged.HasDelegate
        ? Value
        : _uncontrolledValue ?? DefaultValue;

    /// <summary>
    /// The close controls of the visible tabs, in display order. <c>TabsList</c> renders them in a
    /// layer that is absolutely positioned over the list, outside the tablist element.
    /// </summary>
    public IReadOnlyList<TabsCloseTarget> CloseTargets
    {
        get
        {
            if (!CloseEnabled)
            {
                return [];
            }

            var targets = new List<TabsCloseTarget>(_order.Count);
            foreach (var value in _order)
            {
                if (IsClosed(value))
                {
                    continue;
                }

                var trigger = TriggerOf(value);
                targets.Add(new TabsCloseTarget
                {
                    Label = CloseLabel(value),
                    Order = OrderOf(value),
                    Enabled = trigger is { Disabled: false } && IsCloseAllowed(value),
                    Visible = !IsOverflowHidden(value),
                    Close = () => CloseAsync(value),
                });
            }

            return targets;
        }
    }

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>True when <paramref name="value"/> is the selected tab.</summary>
    public bool IsActive(TItem? value) => ItemComparer.Equals(SelectedValue!, value!);

    /// <summary>
    /// The roving-focus tab stop: the active trigger, or — when nothing is selected (a nullable
    /// bound value, an uncontrolled root without a default) — the first enabled trigger. Without
    /// that fallback every trigger renders <c>tabindex="-1"</c> and the tab list is unreachable by
    /// keyboard.
    /// </summary>
    internal bool IsTabStop(TItem? value)
    {
        if (IsActive(value))
        {
            return true;
        }

        if (_triggers.Exists(trigger => !trigger.Disabled && !IsOverflowHidden(trigger.Value) && IsActive(trigger.Value)))
        {
            return false;
        }

        var first = _triggers.Find(trigger => !trigger.Disabled && !IsOverflowHidden(trigger.Value));
        return first is not null && ItemComparer.Equals(first.Value!, value!);
    }

    /// <summary>The DOM id of a trigger.</summary>
    public string TriggerId(TItem? value) => GetIds(value).TriggerId;

    /// <summary>The DOM id of a panel.</summary>
    public string ContentId(TItem? value) => GetIds(value).ContentId;

    /// <summary>
    /// The DOM id of a panel only while that panel is rendered. A lazy panel that has never been
    /// visited is not in the document, so its trigger must not point at it: a dangling
    /// <c>aria-controls</c> is a broken reference, and the attribute is optional.
    /// </summary>
    internal string? ContentIdIfMounted(TItem? value) =>
        IsPanelMounted(value) ? GetIds(value).ContentId : null;

    /// <summary>True when the panel of <paramref name="value"/> is currently mounted.</summary>
    internal bool IsPanelMounted(TItem? value) =>
        _mountedPanels.Exists(entry => ItemComparer.Equals(entry!, value!));

    /// <summary>Records that a panel mounted or unmounted; called by <c>TabsContent</c>.</summary>
    internal void SetPanelMounted(TItem? value, bool mounted)
    {
        if (_disposed || IsPanelMounted(value) == mounted)
        {
            return;
        }

        if (mounted)
        {
            _mountedPanels.Add(value);
        }
        else
        {
            _mountedPanels.RemoveAll(entry => ItemComparer.Equals(entry!, value!));
        }

        // The trigger rendered before its panel was created, so the aria-controls of the tab has to
        // be refreshed once the panel exists.
        NotifyChanged();
    }

    /// <summary>Forgets a panel without notifying; called from the panel's <c>Dispose</c>.</summary>
    internal void ForgetPanel(TItem? value) =>
        _mountedPanels.RemoveAll(entry => ItemComparer.Equals(entry!, value!));

    /// <summary>True when <paramref name="value"/> was closed and its trigger/panel must not render.</summary>
    public bool IsClosed(TItem? value) => _closed.Exists(entry => ItemComparer.Equals(entry!, value!));

    /// <summary>True when a lazy panel of <paramref name="value"/> has been selected at least once.</summary>
    public bool HasVisited(TItem? value) => _visited.Exists(entry => ItemComparer.Equals(entry!, value!));

    /// <summary>True when the trigger of <paramref name="value"/> is currently in overflow storage.</summary>
    public bool IsOverflowHidden(TItem? value)
    {
        if (OverflowMode != TabsOverflowMode.More || IsClosed(value) || IsActive(value))
        {
            return false;
        }

        if (MaxVisibleTabs is int max)
        {
            var index = _order.FindIndex(entry => ItemComparer.Equals(entry!, value!));
            return index >= Math.Max(0, max);
        }

        return _hidden.Exists(entry => ItemComparer.Equals(entry!, value!));
    }

    /// <summary>The zero-based display position of <paramref name="value"/>; <c>-1</c> when absent.</summary>
    public int OrderOf(TItem? value) =>
        _order.FindIndex(entry => ItemComparer.Equals(entry!, value!));

    /// <summary>The CSS <c>order</c> declaration that applies the current display position.</summary>
    public string? OrderStyle(TItem? value)
    {
        var index = OrderOf(value);
        return index < 0 ? null : $"order: {index}";
    }

    /// <summary>Marks a lazy panel as visited; called by <c>TabsContent</c> when it becomes active.</summary>
    public void MarkVisited(TItem? value)
    {
        if (_visited.Exists(entry => ItemComparer.Equals(entry!, value!)))
        {
            return;
        }

        _visited.Add(value);
    }

    /// <summary>Closes a tab programmatically.</summary>
    /// <param name="value">The tab value; ignored when the tab is already closed or closing is blocked.</param>
    public async Task CloseAsync(TItem? value)
    {
        if (_disposed || !CanCloseValue(value) || IsClosed(value))
        {
            return;
        }

        var index = OrderOf(value);
        var wasActive = IsActive(value);

        _closed.Add(value);
        _order.RemoveAll(entry => ItemComparer.Equals(entry!, value!));
        _mountedPanels.RemoveAll(entry => ItemComparer.Equals(entry!, value!));

        await Closed.InvokeAsync(new TabsCloseEventArgs<TItem>(value, index < 0 ? 0 : index));

        if (wasActive)
        {
            await SelectAsync(NextSelectable(index));
        }

        await InvokeAsync(NotifyChanged);
    }

    /// <summary>Reorders a tab by its display indices, preserving the selection.</summary>
    /// <param name="oldIndex">The zero-based position before the move.</param>
    /// <param name="newIndex">The zero-based destination position.</param>
    public async Task ReorderAsync(int oldIndex, int newIndex)
    {
        if (_disposed
            || !ReorderEnabled
            || oldIndex < 0
            || oldIndex >= _order.Count
            || newIndex < 0
            || newIndex >= _order.Count
            || oldIndex == newIndex)
        {
            return;
        }

        var value = _order[oldIndex];
        _order.RemoveAt(oldIndex);
        _order.Insert(newIndex, value);

        await Reordered.InvokeAsync(new TabsReorderEventArgs<TItem>(value, oldIndex, newIndex));
        await InvokeAsync(NotifyChanged);
    }

    /// <summary>Alias of <see cref="ReorderAsync"/> for hosts that prefer the event's name.</summary>
    /// <param name="oldIndex">The zero-based position before the move.</param>
    /// <param name="newIndex">The zero-based destination position.</param>
    public Task ReorderByAsync(int oldIndex, int newIndex) => ReorderAsync(oldIndex, newIndex);

    /// <summary>Selects a tab from the "More" dropdown.</summary>
    /// <param name="item">One of <see cref="OverflowItems"/>.</param>
    public async Task SelectOverflowItemAsync(TabsOverflowItem item)
    {
        if (item.Value is TItem value)
        {
            await SelectAsync(value);
        }
        else if (item.Value is null)
        {
            await SelectAsync(default);
        }
    }

    internal string? TextOf(TItem item) =>
        ToStringFunc?.Invoke(item) ?? (item is null ? null : item.ToString());

    internal void Register(TabsTrigger<TItem> trigger)
    {
        if (!_triggers.Contains(trigger))
        {
            _triggers.Add(trigger);
        }

        if (!_order.Exists(entry => ItemComparer.Equals(entry!, trigger.Value!)))
        {
            _order.Add(trigger.Value);
        }

        if ((OverflowMode == TabsOverflowMode.More || CloseEnabled) && !_disposed)
        {
            // TabsList renders before the child triggers register on the first pass and its
            // parameters do not change when the root overflow/close set does; notify it directly.
            // The close controls also read the trigger's Disabled flag, so they need this even when
            // the value is already in the order (the declarative Items mode).
            NotifyChanged();
        }
    }

    internal void Unregister(TabsTrigger<TItem> trigger)
    {
        _triggers.Remove(trigger);

        if (Items is not null)
        {
            return;
        }

        var stillRegistered = _triggers.Exists(other => ItemComparer.Equals(other.Value!, trigger.Value!));
        if (!stillRegistered)
        {
            _order.RemoveAll(entry => ItemComparer.Equals(entry!, trigger.Value!));
            if (trigger.Value is null)
            {
                _nullIds = null;
            }
            else
            {
                _idsByValue?.Remove(trigger.Value!);
            }
        }
    }

    internal async Task SelectAsync(TItem? value)
    {
        if (IsActive(value) || IsClosed(value))
        {
            return;
        }

        _uncontrolledValue = value;
        await ValueChanged.InvokeAsync(value);
        NotifyChanged();
    }

    /// <summary>Moves the selection to the next enabled trigger (roving focus).</summary>
    internal async Task MoveAsync(TItem? current, int delta)
    {
        var visible = NavigationTriggers();
        if (visible.Count == 0)
        {
            return;
        }

        var index = visible.FindIndex(trigger => ItemComparer.Equals(trigger.Value!, current!));
        if (index < 0)
        {
            index = 0;
        }

        for (var step = 1; step <= visible.Count; step++)
        {
            var candidate = visible[((index + (delta * step)) % visible.Count + visible.Count) % visible.Count];
            if (candidate.Disabled)
            {
                continue;
            }

            await candidate.ActivateAsync();
            return;
        }
    }

    /// <summary>Selects the first or last enabled trigger (Home / End).</summary>
    internal async Task MoveToEdgeAsync(bool last)
    {
        var candidates = NavigationTriggers();
        var sequence = last ? Enumerable.Reverse(candidates) : candidates;
        foreach (var trigger in sequence)
        {
            if (!trigger.Disabled)
            {
                await trigger.ActivateAsync();
                return;
            }
        }
    }

    /// <summary>Moves the current tab by <paramref name="delta"/> without changing the selection.</summary>
    internal Task MoveByAsync(TItem? value, int delta)
    {
        var index = OrderOf(value);
        var target = index + delta;
        return index < 0 || target < 0 || target >= _order.Count
            ? Task.CompletedTask
            : ReorderAsync(index, target);
    }

    /// <summary>The JS entry point: <c>DotNet.invokeMethodAsync("OnReorderAsync", oldIndex, newIndex)</c>.</summary>
    /// <param name="oldIndex">The index the tab had before the drag.</param>
    /// <param name="newIndex">The index the tab has after the drag.</param>
    [JSInvokable]
    public Task OnReorderAsync(int oldIndex, int newIndex) => ReorderAsync(oldIndex, newIndex);

    /// <summary>
    /// The JS overflow entry point: <c>DotNet.invokeMethodAsync("OnOverflowChangedAsync", hiddenIndices)</c>.
    /// The indices are display positions; the root translates them into values so a later reorder
    /// does not move the "More" contents to a different tab.
    /// </summary>
    /// <param name="hiddenIndices">Zero-based display positions the module measured as overflowing.</param>
    [JSInvokable]
    public async Task OnOverflowChangedAsync(int[]? hiddenIndices)
    {
        if (_disposed)
        {
            return;
        }

        var hidden = new List<TItem?>();
        if (hiddenIndices is not null)
        {
            foreach (var index in hiddenIndices)
            {
                if (index >= 0 && index < _order.Count)
                {
                    hidden.Add(_order[index]);
                }
            }
        }

        if (SameValues(_hidden, hidden))
        {
            return;
        }

        _hidden.Clear();
        _hidden.AddRange(hidden);
        await InvokeAsync(NotifyChanged);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Items is null)
        {
            if (_itemsReference is not null)
            {
                _itemsReference = null;
                _itemsSnapshot = [];
                _order.Clear();
                _order.AddRange(_triggers.Select(trigger => trigger.Value));
                _closed.Clear();
                _hidden.Clear();
                _visited.Clear();
                _mountedPanels.Clear();
                _idsByValue?.Clear();
                _nullIds = null;
            }

            return;
        }

        var items = Items.Select(item => (TItem?)item).ToList();
        if (_itemsReference is not null && SameValues(_itemsSnapshot, items))
        {
            // A host may pass a new array with the same values; that is not an external reorder.
            _itemsReference = Items;
            return;
        }

        _itemsReference = Items;
        _itemsSnapshot = items;
        _order.Clear();
        _order.AddRange(items);
        _closed.Clear();
        _hidden.Clear();
        _visited.Clear();
        _mountedPanels.Clear();
        _idsByValue?.Clear();
        _nullIds = null;
        StateChanged?.Invoke();
    }

    private void BuildTriggersContent(RenderTreeBuilder builder)
    {
        var sequence = 0;
        foreach (var item in _order)
        {
            if (item is null && default(TItem) is not null)
            {
                continue;
            }

            builder.OpenComponent<TabsTrigger<TItem>>(sequence);
            builder.SetKey(item);
            builder.AddAttribute(sequence + 1, "Value", item);
            builder.AddAttribute(sequence + 2, "Disabled", ItemDisabled?.Invoke(item!) ?? false);
            builder.AddAttribute(sequence + 3, "ChildContent", RenderItemContent(item!));
            builder.CloseComponent();
            sequence += 10;
        }
    }

    private void BuildPanelsContent(RenderTreeBuilder builder)
    {
        var sequence = 0;
        foreach (var item in _order)
        {
            if (item is null && default(TItem) is not null)
            {
                continue;
            }

            builder.OpenComponent<TabsContent<TItem>>(sequence);
            builder.SetKey(item);
            builder.AddAttribute(sequence + 1, "Value", item);
            builder.AddAttribute(sequence + 2, "ChildContent", RenderContent(item!));
            builder.CloseComponent();
            sequence += 10;
        }
    }

    private RenderFragment RenderItemContent(TItem item) =>
        ItemTemplate is not null
            ? ItemTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    private RenderFragment RenderContent(TItem item) =>
        ContentTemplate is not null
            ? ContentTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    private TItem? NextSelectable(int index)
    {
        for (var offset = 0; offset < _order.Count; offset++)
        {
            var candidate = _order[(index + offset) % _order.Count];
            var trigger = TriggerOf(candidate);
            if (trigger is { Disabled: false } && !IsOverflowHidden(candidate))
            {
                return candidate;
            }
        }

        return default;
    }

    private List<TabsTrigger<TItem>> NavigationTriggers()
    {
        var result = new List<TabsTrigger<TItem>>(_order.Count);
        foreach (var value in _order)
        {
            var trigger = TriggerOf(value);
            if (trigger is not null && !trigger.Disabled && !IsOverflowHidden(value))
            {
                result.Add(trigger);
            }
        }

        return result;
    }

    private TabsTrigger<TItem>? TriggerOf(TItem? value) =>
        _triggers.Find(trigger => ItemComparer.Equals(trigger.Value!, value!));

    /// <summary>True when <paramref name="value"/> may be closed right now.</summary>
    internal bool IsCloseAllowed(TItem? value) =>
        CloseEnabled && (CanClose?.Invoke(value) ?? true);

    /// <summary>The accessible name of the close control of <paramref name="value"/>.</summary>
    internal string CloseLabel(TItem? value)
    {
        var label = LabelOf(value);
        return string.IsNullOrWhiteSpace(label)
            ? ShadcnLocalizer.Get("Close")
            : ShadcnLocalizer.Format("Close {0}", label);
    }

    private bool CanCloseValue(TItem? value) => IsCloseAllowed(value);

    private string LabelOf(TItem? value) =>
        TextOf(value!) ?? value?.ToString() ?? string.Empty;

    private static bool SameValues(IReadOnlyList<TItem?> left, IReadOnlyList<TItem?> right)
    {
        if (left.Count != right.Count)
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

    private bool ShouldBind =>
        ReorderEnabled || (OverflowMode == TabsOverflowMode.More && MaxVisibleTabs is null);

    private void NotifyChanged()
    {
        StateChanged?.Invoke();
        if (!_disposed)
        {
            StateHasChanged();
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (!ShouldBind)
        {
            await UnbindAsync();
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, JsModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindTabs", _root, _self, new
            {
                reorderable = ReorderEnabled,
                overflowMode = OverflowMode == TabsOverflowMode.More ? "more" : "none",
                maxVisibleTabs = MaxVisibleTabs,
                orientation = Orientation.ToDataValue(),
                moreLabel = ShadcnLocalizer.Get("More"),
            });

            _bound = true;
            _boundSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    private async Task UnbindAsync()
    {
        if (!_bound || _module is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindTabs", _root);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }

        _bound = false;
        _boundSignature = null;
    }

    private string BuildSignature()
    {
        var builder = new StringBuilder();
        builder.Append(Orientation.ToDataValue())
            .Append('|').Append(ReorderEnabled ? '1' : '0')
            .Append('|').Append(OverflowMode == TabsOverflowMode.More ? "more" : "none")
            .Append('|').Append(MaxVisibleTabs?.ToString() ?? string.Empty);

        foreach (var value in _order)
        {
            builder.Append('|').Append(LabelOf(value));
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await UnbindAsync();
        _self?.Dispose();
        GC.SuppressFinalize(this);
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    /// <summary>
    /// Returns the stable trigger/content id pair of a value. Ids are no longer derived from the
    /// value text, so a record or a struct cannot collide through <c>ToString()</c>.
    /// </summary>
    private (string TriggerId, string ContentId) GetIds(TItem? value)
    {
        if (value is null)
        {
            return _nullIds ??= NewIds();
        }

        var ids = _idsByValue ??= new Dictionary<object, (string TriggerId, string ContentId)>(new IdComparer(ItemComparer));
        if (!ids.TryGetValue(value!, out var entry))
        {
            entry = NewIds();
            ids[value!] = entry;
        }

        return entry;
    }

    private static (string TriggerId, string ContentId) NewIds()
    {
        var id = ShadcnId.New("tabs");
        return ($"{id}-trigger", $"{id}-content");
    }

    private sealed class IdComparer(IEqualityComparer<TItem> comparer) : IEqualityComparer<object>
    {
        public new bool Equals(object? x, object? y) =>
            comparer.Equals((TItem)x!, (TItem)y!);

        public int GetHashCode(object obj) => comparer.GetHashCode((TItem)obj);
    }


    private string? Classes => MergeClass("cn-tabs group/tabs flex data-horizontal:flex-col");

}
