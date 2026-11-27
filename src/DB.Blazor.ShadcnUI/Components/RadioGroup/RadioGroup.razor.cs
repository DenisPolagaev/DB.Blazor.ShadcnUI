using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>RadioGroup</c> root: a cascading context holding the selected value, the same role
/// Radix's context plays. Items are plain buttons with <c>role="radio"</c> and <c>data-state</c>.
/// </summary>
public partial class RadioGroup : ShadcnComponent
{
    private readonly List<RadioGroupItem> _items = [];
    private string? _uncontrolledValue;
    private string? _lastValue;

    /// <summary>
    /// Raised when the selected value changes, so every <see cref="RadioGroupItem"/> re-renders.
    /// Blazor does not re-render a child whose parameters did not change, and the items read the
    /// value from this root; without the event the previously checked item stayed checked.
    /// </summary>
    internal event Action? Changed;

    /// <summary>Controlled value (<c>@bind-Value</c>); may be <c>null</c> (nothing selected).</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Selection change callback; when absent the group is uncontrolled.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Initial value of an uncontrolled group.</summary>
    [Parameter]
    public string? DefaultValue { get; set; }

    /// <summary>Disables every item in the group.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Layout direction of the group (Tailwind classes decide the visual order).</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>The <see cref="RadioGroupItem"/> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The currently selected value.</summary>
    public string? SelectedValue =>
        ValueChanged.HasDelegate ? Value : _uncontrolledValue ?? DefaultValue;

    /// <summary>True when <paramref name="value"/> is the selected value.</summary>
    public bool IsSelected(string? value) => string.Equals(SelectedValue, value, StringComparison.Ordinal);

    /// <summary>Roving tabindex: the checked item, or the first enabled item, is in the tab order.</summary>
    internal string TabIndexFor(RadioGroupItem item)
    {
        var target = _items.FirstOrDefault(candidate => candidate.IsSelected && candidate.IsEnabled)
            ?? _items.FirstOrDefault(candidate => candidate.IsEnabled);
        return ReferenceEquals(target, item) ? "0" : "-1";
    }

    internal void Register(RadioGroupItem item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        Changed?.Invoke();
        _ = InvokeAsync(StateHasChanged);
    }

    internal void Unregister(RadioGroupItem item) => _items.Remove(item);

    /// <summary>Called by an item when it is activated.</summary>
    internal async Task SelectAsync(string? value)
    {
        if (IsSelected(value))
        {
            return;
        }

        if (ValueChanged.HasDelegate)
        {
            Value = value;
        }
        else
        {
            _uncontrolledValue = value;
        }

        _lastValue = value;
        Changed?.Invoke();

        await ValueChanged.InvokeAsync(value);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Arrow-key movement between enabled items, like Radix's roving focus.</summary>
    internal async Task MoveAsync(RadioGroupItem from, int delta)
    {
        var enabled = _items.Where(item => item.IsEnabled).ToList();
        if (enabled.Count == 0)
        {
            return;
        }

        var index = enabled.IndexOf(from);
        if (index < 0)
        {
            index = 0;
        }

        var next = (index + delta + enabled.Count) % enabled.Count;
        await enabled[next].ActivateAsync();
    }

    /// <summary>Home/End move to the first/last enabled item.</summary>
    internal async Task MoveToEdgeAsync(bool last)
    {
        var enabled = _items.Where(item => item.IsEnabled).ToList();
        if (enabled.Count == 0)
        {
            return;
        }

        await enabled[last ? enabled.Count - 1 : 0].ActivateAsync();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var selected = SelectedValue;
        if (string.Equals(_lastValue, selected, StringComparison.Ordinal))
        {
            return;
        }

        _lastValue = selected;
        Changed?.Invoke();
    }
}
