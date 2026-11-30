using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Radix's <c>Accordion.Root type</c>.</summary>
public enum AccordionType
{
    /// <summary>Only one item open at a time (<c>collapsible</c> governs closing it).</summary>
    Single,
    /// <summary>Any number of items open.</summary>
    Multiple,
}

/// <summary>
/// shadcn/ui <c>Accordion</c> root. Controlled (<see cref="Value"/>/<see cref="Values"/>) or
/// uncontrolled (<see cref="DefaultValue"/>/<see cref="DefaultValues"/>), like Radix.
/// </summary>
/// <typeparam name="TItem">
/// The type of the item value. For a value type use a nullable type (<c>int?</c>, <c>Guid?</c>)
/// so the "all closed" state can be represented.
/// </typeparam>
public partial class Accordion<TItem> : ShadcnComponent
{
    private readonly List<TItem> _uncontrolledValues = [];
    private TItem? _uncontrolledValue;
    private bool _hasUncontrolledValue;

    /// <summary><c>single</c> (default) or <c>multiple</c>.</summary>
    [Parameter]
    public AccordionType Type { get; set; } = AccordionType.Single;

    /// <summary>For <c>single</c>: whether the open item can be closed again.</summary>
    [Parameter]
    public bool Collapsible { get; set; }

    /// <summary>Controlled single value.</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Single value change callback.</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>Controlled multiple values.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? Values { get; set; }

    /// <summary>Multiple value change callback.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<TItem>> ValuesChanged { get; set; }

    /// <summary>Initial single value for an uncontrolled accordion.</summary>
    [Parameter]
    public TItem? DefaultValue { get; set; }

    /// <summary>Initial values for an uncontrolled <c>multiple</c> accordion.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? DefaultValues { get; set; }

    /// <summary>
    /// Equality comparer for values. Defaults to <see cref="EqualityComparer{T}.Default"/>, so
    /// records and <c>IEquatable&lt;T&gt;</c> types work without extra configuration.
    /// </summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    /// <summary><c>AccordionItem</c> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Declarative items: when set, the accordion is generated from this collection instead of the
    /// <c>AccordionItem</c> children. The manual children remain supported by leaving this <c>null</c>.
    /// </summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Trigger content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Panel content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ContentTemplate { get; set; }

    /// <summary>Disables an item generated from <see cref="Items"/>.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Converts an item to text for the default trigger and panel content.</summary>
    [Parameter]
    public Func<TItem?, string?>? ToStringFunc { get; set; }

    internal string? TextOf(TItem item) =>
        ToStringFunc?.Invoke(item) ?? (item is null ? null : item.ToString());

    internal RenderFragment RenderItemContent(TItem item) =>
        ItemTemplate is not null
            ? ItemTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    internal RenderFragment RenderContent(TItem item) =>
        ContentTemplate is not null
            ? ContentTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>Root class list for the <c>nova</c> style.</summary>
    internal string? RootClasses => Cn.Merge("cn-accordion flex w-full flex-col", Class);

    /// <summary>True when the item with <paramref name="value"/> is expanded.</summary>
    public bool IsOpen(TItem? value)
    {
        if (value is null)
        {
            return false;
        }

        return Type == AccordionType.Multiple
            ? CurrentValues.Any(item => ItemComparer.Equals(item!, value))
            : ItemComparer.Equals(CurrentSingle!, value);
    }

    private IReadOnlyList<TItem> CurrentValues => ValuesChanged.HasDelegate ? Values ?? [] : _uncontrolledValues;

    private TItem? CurrentSingle =>
        ValueChanged.HasDelegate ? Value : _hasUncontrolledValue ? _uncontrolledValue : DefaultValue;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        // `defaultValue` of an uncontrolled multiple accordion: Radix opens these on first render.
        if (DefaultValues is not null)
        {
            _uncontrolledValues.AddRange(DefaultValues);
        }
    }

    internal async Task ToggleAsync(TItem? value)
    {
        if (value is null)
        {
            return;
        }

        if (Type == AccordionType.Multiple)
        {
            var current = CurrentValues.ToList();
            var index = current.FindIndex(item => ItemComparer.Equals(item!, value));
            if (index >= 0)
            {
                current.RemoveAt(index);
            }
            else
            {
                current.Add(value);
            }

            if (!ValuesChanged.HasDelegate)
            {
                _uncontrolledValues.Clear();
                _uncontrolledValues.AddRange(current);
            }

            await ValuesChanged.InvokeAsync(current);
            StateHasChanged();
            return;
        }

        if (IsOpen(value))
        {
            if (!Collapsible)
            {
                return;
            }

            if (ValueChanged.HasDelegate)
            {
                Value = default;
            }
            else
            {
                _hasUncontrolledValue = true;
                _uncontrolledValue = default;
            }

            await ValueChanged.InvokeAsync(default);
            StateHasChanged();
            return;
        }

        if (ValueChanged.HasDelegate)
        {
            Value = value;
        }
        else
        {
            _hasUncontrolledValue = true;
            _uncontrolledValue = value;
        }

        await ValueChanged.InvokeAsync(value);
        StateHasChanged();
    }
}
