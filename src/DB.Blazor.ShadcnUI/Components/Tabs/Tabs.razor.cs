using Microsoft.AspNetCore.Components;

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
/// Radix implements roving focus with arrow keys; the triggers here register with the root and the
/// same key handling lives in <c>TabsTrigger</c> — Home/End, Arrow keys, wrap-around, and
/// skipping disabled tabs.
/// </remarks>
public partial class Tabs<TItem> : ShadcnComponent
{
    private readonly List<TabsTrigger<TItem>> _triggers = [];
    private readonly List<(TItem? Value, string TriggerId, string ContentId)> _ids = [];
    private TItem? _uncontrolledValue;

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

    /// <summary><c>TabsList</c> and <c>TabsContent</c> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>The currently selected value.</summary>
    public TItem? SelectedValue => ValueChanged.HasDelegate
        ? Value
        : _uncontrolledValue ?? DefaultValue;

    /// <summary>True when <paramref name="value"/> is the selected tab.</summary>
    public bool IsActive(TItem? value) => ItemComparer.Equals(SelectedValue!, value!);

    /// <summary>The DOM id of a trigger.</summary>
    public string TriggerId(TItem? value) => GetIds(value).TriggerId;

    /// <summary>The DOM id of a panel.</summary>
    public string ContentId(TItem? value) => GetIds(value).ContentId;

    internal void Register(TabsTrigger<TItem> trigger) => _triggers.Add(trigger);

    internal void Unregister(TabsTrigger<TItem> trigger) => _triggers.Remove(trigger);

    internal async Task SelectAsync(TItem? value)
    {
        if (IsActive(value))
        {
            return;
        }

        _uncontrolledValue = value;
        await ValueChanged.InvokeAsync(value);
        StateHasChanged();
    }

    /// <summary>Moves the selection to the next enabled trigger (roving focus).</summary>
    internal async Task MoveAsync(TItem? current, int delta)
    {
        if (_triggers.Count == 0)
        {
            return;
        }

        var index = _triggers.FindIndex(trigger => ItemComparer.Equals(trigger.Value!, current!));
        if (index < 0)
        {
            index = 0;
        }

        for (var step = 1; step <= _triggers.Count; step++)
        {
            var candidate = _triggers[((index + (delta * step)) % _triggers.Count + _triggers.Count) % _triggers.Count];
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
        var candidates = last ? Enumerable.Reverse(_triggers) : _triggers;
        foreach (var trigger in candidates)
        {
            if (!trigger.Disabled)
            {
                await trigger.ActivateAsync();
                return;
            }
        }
    }

    /// <summary>
    /// Returns the stable trigger/content id pair of a value. Ids are no longer derived from the
    /// value text, so a record or a struct cannot collide through <c>ToString()</c>.
    /// </summary>
    private (string TriggerId, string ContentId) GetIds(TItem? value)
    {
        var index = _ids.FindIndex(entry => ItemComparer.Equals(entry.Value!, value!));
        if (index < 0)
        {
            var id = ShadcnId.New("tabs");
            _ids.Add((value, $"{id}-trigger", $"{id}-content"));
            index = _ids.Count - 1;
        }

        var entry = _ids[index];
        return (entry.TriggerId, entry.ContentId);
    }
}
