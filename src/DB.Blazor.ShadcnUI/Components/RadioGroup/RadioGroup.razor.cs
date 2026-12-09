using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>RadioGroup</c> root: a cascading context holding the selected value, the same role
/// Radix's context plays. Items are plain buttons with <c>role="radio"</c> and <c>data-state</c>.
/// </summary>
/// <typeparam name="TItem">
/// The type of the selected value. For a value type use a nullable type (<c>int?</c>, <c>Guid?</c>)
/// so the "nothing selected" state can be represented.
/// </typeparam>
public partial class RadioGroup<TItem> : ShadcnComponent, IDisposable
{
    private readonly List<RadioGroupItem<TItem>> _items = [];
    private readonly EditContextValidationWatcher _validationWatcher;
    private TItem? _uncontrolledValue;
    private TItem? _lastValue;
    private bool _hasLastValue;

    /// <summary>Creates the group and its validation-state watcher.</summary>
    public RadioGroup()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>
    /// Raised when the selected value changes, so every <c>RadioGroupItem</c> re-renders.
    /// Blazor does not re-render a child whose parameters did not change, and the items read the
    /// value from this root; without the event the previously checked item stayed checked.
    /// </summary>
    internal event Action? Changed;

    /// <summary>Controlled value (<c>@bind-Value</c>); may be <c>null</c> (nothing selected).</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Selection change callback; when absent the group is uncontrolled.</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>
    /// Expression for the bound value when the group is used inside an <c>EditForm</c>. A selection
    /// notifies the field so validators run against the new value.
    /// </summary>
    [Parameter]
    public Expression<Func<TItem?>>? ValueExpression { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Initial value of an uncontrolled group.</summary>
    [Parameter]
    public TItem? DefaultValue { get; set; }

    /// <summary>
    /// Equality comparer for values. Defaults to <see cref="EqualityComparer{T}.Default"/>, so
    /// records and <c>IEquatable&lt;T&gt;</c> types work without extra configuration.
    /// </summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    /// <summary>
    /// Converts the value to the string posted by the hidden native input. Defaults to
    /// <see cref="object.ToString"/>.
    /// </summary>
    [Parameter]
    public Func<TItem?, string?>? ToStringFunc { get; set; }

    /// <summary>Disables every item in the group.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Layout direction of the group (Tailwind classes decide the visual order).</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>The <c>RadioGroupItem</c> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Declarative items: when set, the group is generated from this collection instead of the
    /// <c>RadioGroupItem</c> children. The manual children remain supported by leaving this <c>null</c>.
    /// </summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Item content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Disables an item generated from <see cref="Items"/>.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    internal string? TextOf(TItem item) =>
        ToStringFunc?.Invoke(item) ?? (item is null ? null : item.ToString());

    internal RenderFragment RenderItemContent(TItem item) =>
        ItemTemplate is not null
            ? ItemTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>The currently selected value.</summary>
    public TItem? SelectedValue =>
        ValueChanged.HasDelegate ? Value : _uncontrolledValue ?? DefaultValue;

    /// <summary>True when <paramref name="value"/> is the selected value.</summary>
    public bool IsSelected(TItem? value) => ItemComparer.Equals(SelectedValue!, value!);

    /// <summary>True when the bound field currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    /// <summary>The value text posted by the hidden native input.</summary>
    internal string? ValueText =>
        SelectedValue is null ? null : ToStringFunc?.Invoke(SelectedValue) ?? SelectedValue.ToString();

    /// <summary>Roving tabindex: the checked item, or the first enabled item, is in the tab order.</summary>
    internal string TabIndexFor(RadioGroupItem<TItem> item)
    {
        var target = _items.FirstOrDefault(candidate => candidate.IsSelected && candidate.IsEnabled)
            ?? _items.FirstOrDefault(candidate => candidate.IsEnabled);
        return ReferenceEquals(target, item) ? "0" : "-1";
    }

    internal void Register(RadioGroupItem<TItem> item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        Changed?.Invoke();
        _ = InvokeAsync(StateHasChanged);
    }

    internal void Unregister(RadioGroupItem<TItem> item) => _items.Remove(item);

    /// <summary>Called by an item when it is activated.</summary>
    internal async Task SelectAsync(TItem? value)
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
        _hasLastValue = true;
        Changed?.Invoke();

        await ValueChanged.InvokeAsync(value);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Arrow-key movement between enabled items, like Radix's roving focus.</summary>
    internal async Task MoveAsync(RadioGroupItem<TItem> from, int delta)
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
        _validationWatcher.Attach(CurrentEditContext);
        var selected = SelectedValue;
        if (_hasLastValue && ItemComparer.Equals(_lastValue!, selected!))
        {
            return;
        }

        _lastValue = selected;
        _hasLastValue = true;
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }


    /// <summary>Native form field name; the selected value posts with the form while one is selected.</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>Exposes the group as required through <c>aria-required="true"</c>.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Accessible name of the <c>radiogroup</c>.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the group, for <c>Label.For</c> and ARIA wiring. A splatted
    /// <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass("cn-radio-group w-full"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", Id),
        ("aria-label", AriaLabel),
        ("aria-required", Required ? "true" : null),
        ("class", Classes),
        ("style", Styles));

}
