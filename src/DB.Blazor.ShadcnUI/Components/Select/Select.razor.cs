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
public partial class Select<TItem> : ShadcnFloatingRoot, ISelectContext, IDisposable
{
    private readonly List<SelectItem<TItem>> _items = [];
    private readonly Dictionary<SelectItem<TItem>, TItem?> _itemKeys = [];
    private readonly EditContextValidationWatcher _validationWatcher;
    private TItem? _uncontrolledValue;
    private bool _hasUncontrolledValue;
    private TItem? _notifiedValue;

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
    /// Raised when the selection or the item registry changes. Nested descendants
    /// (<c>SelectValue</c>, <c>SelectItem</c>) re-render from it: Blazor does not
    /// automatically refresh a component that is nested inside another component's render fragment.
    /// </summary>
    internal event Action? Changed;

    /// <summary>Controlled value (<c>@bind-Value</c>); may be <c>null</c> (nothing selected).</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Value change callback; when absent the select is uncontrolled.</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>
    /// Expression for the bound value when the select is used inside an <c>EditForm</c>. A selection
    /// notifies the field so validators run against the new value.
    /// </summary>
    [Parameter]
    public Expression<Func<TItem?>>? ValueExpression { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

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

    /// <summary>Disables the trigger and every item.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Marks the trigger <c>aria-required</c> and the native form value required.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>Accessible name of the trigger, applied as <c>aria-label</c>.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Shows a clear control on the trigger while something is selected; <c>false</c> by default.</summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>Renders a hidden native <c>&lt;select&gt;</c> with this name so plain forms post the value.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>The native select's <c>autocomplete</c>.</summary>
    [Parameter]
    public string? AutoComplete { get; set; }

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

    /// <summary>The currently selected value.</summary>
    public TItem? SelectedValue =>
        ValueChanged.HasDelegate
            ? Value
            : _hasUncontrolledValue ? _uncontrolledValue : DefaultValue;

    /// <summary>True when something is selected (drives <c>data-placeholder</c>).</summary>
    public bool HasValue => SelectedValue is not null;

    /// <summary>True when the bound field currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    /// <summary>True when <paramref name="value"/> is the selected value.</summary>
    public bool IsSelected(TItem? value) => ItemComparer.Equals(SelectedValue!, value!);

    /// <summary>The selected item's children, or <c>null</c> when nothing (or an unknown value) is selected.</summary>
    public RenderFragment? SelectedContent =>
        SelectedValue is not null && FindItem(SelectedValue) is { } item ? item.ChildContent : null;

    /// <summary>The generated list for <see cref="Items"/>; <c>null</c> for manual children.</summary>
    public RenderFragment? ItemsContent => Items is null ? null : BuildItemsContent;

    /// <summary>The text of an item generated from <see cref="Items"/>.</summary>
    internal string? TextOf(TItem item) =>
        ToStringFunc?.Invoke(item) ?? (item is null ? null : item.ToString());

    private void BuildItemsContent(RenderTreeBuilder builder)
    {
        var sequence = 0;
        foreach (var item in Items!)
        {
            builder.OpenComponent<SelectItem<TItem>>(sequence);
            builder.AddAttribute(sequence + 1, "Value", item);
            builder.AddAttribute(sequence + 2, "TextValue", TextOf(item));
            builder.AddAttribute(sequence + 3, "Disabled", ItemDisabled?.Invoke(item) ?? false);
            builder.AddAttribute(sequence + 4, "ChildContent", RenderItemContent(item));
            builder.CloseComponent();
            sequence += 10;
        }
    }

    private RenderFragment RenderItemContent(TItem item) =>
        ItemTemplate is not null
            ? ItemTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);

        if (!ItemComparer.Equals(_notifiedValue!, SelectedValue!))
        {
            _notifiedValue = SelectedValue;
            Changed?.Invoke();
        }
    }

    internal void Register(SelectItem<TItem> item)
    {
        var hadPrevious = _itemKeys.TryGetValue(item, out var previous);
        var valueChanged = hadPrevious && !ItemComparer.Equals(previous!, item.Value!);
        _itemKeys[item] = item.Value;

        if (!_items.Contains(item))
        {
            _items.Add(item);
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
        _items.Remove(item);

        if (removedValue)
        {
            Changed?.Invoke();
        }
    }

    internal async Task SelectAsync(TItem? value)
    {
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

    /// <summary>Clears the selection and notifies the bound value (the clear control does this).</summary>
    public async Task ClearAsync()
    {
        if (Disabled)
        {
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

    /// <summary>The text of a value for the hidden native select and other string-only attributes.</summary>
    internal string ValueText(TItem? value) => ToStringFunc?.Invoke(value) ?? value?.ToString() ?? string.Empty;

    private SelectItem<TItem>? FindItem(TItem value) =>
        _items.FindLast(item => ItemComparer.Equals(item.Value!, value));

    private Task HandleNativeChangeAsync(ChangeEventArgs args)
    {
        var text = args.Value?.ToString();
        if (ValueFactory is not null)
        {
            return SelectAsync(ValueFactory(text));
        }

        return text is TItem value ? SelectAsync(value) : Task.CompletedTask;
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        _validationWatcher.Dispose();
        base.Dispose();
        GC.SuppressFinalize(this);
    }
}
