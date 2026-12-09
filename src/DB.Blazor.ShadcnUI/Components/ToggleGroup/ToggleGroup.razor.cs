using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Radix's <c>ToggleGroup type</c>: <c>single</c> keeps one value, <c>multiple</c> a list.
/// </summary>
/// <typeparam name="TItem">
/// The type of the item values. For a value type use a nullable type (<c>int?</c>, <c>Guid?</c>)
/// so the "nothing pressed" state can be represented.
/// </typeparam>
public partial class ToggleGroup<TItem> : ShadcnComponent, IDisposable
{
    private readonly List<TItem> _uncontrolledValues = [];
    private readonly EditContextValidationWatcher _validationWatcher;
    private TItem? _uncontrolledValue;

    /// <summary>Creates the group and its validation-state watcher.</summary>
    public ToggleGroup()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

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

    /// <summary>Expression for the single bound value when the group is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<TItem?>>? ValueExpression { get; set; }

    /// <summary>Expression for the multiple bound values; see <see cref="ValueExpression"/>.</summary>
    [Parameter]
    public Expression<Func<IReadOnlyList<TItem>>>? ValuesExpression { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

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

    /// <summary>
    /// Declarative items: when set, the group is generated from this collection instead of the
    /// <c>ToggleGroupItem</c> children. The manual children remain supported by leaving this <c>null</c>.
    /// </summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Item content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Disables an item generated from <see cref="Items"/>.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Converts an item to text for the default item content.</summary>
    [Parameter]
    public Func<TItem?, string?>? ToStringFunc { get; set; }

    internal string? TextOf(TItem item) =>
        ToStringFunc?.Invoke(item) ?? (item is null ? null : item.ToString());

    internal RenderFragment RenderItemContent(TItem item) =>
        ItemTemplate is not null
            ? ItemTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>True when <paramref name="value"/> is pressed.</summary>
    public bool IsPressed(TItem? value) => Type == ToggleGroupType.Multiple
        ? (ValuesChanged.HasDelegate ? Values : _uncontrolledValues)?.Any(item => ItemComparer.Equals(item!, value!)) == true
        : ItemComparer.Equals(ValueChanged.HasDelegate ? Value : _uncontrolledValue, value!);

    /// <summary>True when the bound field currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, BoundExpression);

    /// <summary>The expression the value notification uses, matching the single/multiple mode.</summary>
    private System.Linq.Expressions.Expression? BoundExpression =>
        Type == ToggleGroupType.Multiple
            ? (System.Linq.Expressions.Expression?)ValuesExpression ?? ValueExpression
            : (System.Linq.Expressions.Expression?)ValueExpression ?? ValuesExpression;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _uncontrolledValue = DefaultValue;
        if (DefaultValues is not null)
        {
            _uncontrolledValues.AddRange(DefaultValues);
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);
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
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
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
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
        StateHasChanged();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }


    private string? Classes => MergeClass("cn-toggle-group group/toggle-group flex w-fit flex-row items-center gap-[--spacing(var(--gap))] data-vertical:flex-col data-vertical:items-stretch");

}
