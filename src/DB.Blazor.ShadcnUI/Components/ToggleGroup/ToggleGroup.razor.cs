using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Radix's <c>ToggleGroup type</c>: <c>single</c> keeps one value, <c>multiple</c> a list.
/// </summary>
/// <typeparam name="TItem">
/// The type of the item values. For a value type use a nullable type (<c>int?</c>, <c>Guid?</c>)
/// so the "nothing pressed" state can be represented.
/// </typeparam>
public partial class ToggleGroup<TItem> : ShadcnComponent
{
    private readonly List<TItem> _uncontrolledValues = [];
    private TItem? _uncontrolledValue;

    /// <summary><c>single</c> (default) or <c>multiple</c>.</summary>
    [Parameter]
    public ToggleGroupType Type { get; set; } = ToggleGroupType.Single;

    /// <summary>Controlled value for a single group.</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Initial value of an uncontrolled single group.</summary>
    [Parameter]
    public TItem? DefaultValue { get; set; }

    /// <summary>Single value change callback.</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>Controlled values for a multiple group.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? Values { get; set; }

    /// <summary>Initial values of an uncontrolled multiple group.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? DefaultValues { get; set; }

    /// <summary>Multiple values change callback.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<TItem>> ValuesChanged { get; set; }

    /// <summary>
    /// Equality comparer for values. Defaults to <see cref="EqualityComparer{T}.Default"/>, so
    /// records and <c>IEquatable&lt;T&gt;</c> types work without extra configuration.
    /// </summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    /// <summary>Item variant, inherited by the items.</summary>
    [Parameter]
    public ToggleVariant Variant { get; set; } = ToggleVariant.Default;

    /// <summary>Item size, inherited by the items.</summary>
    [Parameter]
    public ToggleSize Size { get; set; } = ToggleSize.Default;

    /// <summary>Gap between the items (Radix's <c>spacing</c>, 0 by default).</summary>
    [Parameter]
    public int Spacing { get; set; }

    /// <summary>Layout direction (Radix's <c>orientation</c>, horizontal by default).</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>Disables every item.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary><c>ToggleGroupItem</c> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>True when <paramref name="value"/> is pressed.</summary>
    public bool IsPressed(TItem? value) => Type == ToggleGroupType.Multiple
        ? (ValuesChanged.HasDelegate ? Values : _uncontrolledValues)?.Any(item => ItemComparer.Equals(item!, value!)) == true
        : ItemComparer.Equals(ValueChanged.HasDelegate ? Value : _uncontrolledValue, value!);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _uncontrolledValue = DefaultValue;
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

        if (Type == ToggleGroupType.Multiple)
        {
            var current = (ValuesChanged.HasDelegate ? Values : _uncontrolledValues)?.ToList() ?? [];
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

        var currentValue = ValueChanged.HasDelegate ? Value : _uncontrolledValue;
        var nextValue = ItemComparer.Equals(currentValue!, value) ? default : value;
        if (!ValueChanged.HasDelegate)
        {
            _uncontrolledValue = nextValue;
        }

        await ValueChanged.InvokeAsync(nextValue);
        StateHasChanged();
    }
}
