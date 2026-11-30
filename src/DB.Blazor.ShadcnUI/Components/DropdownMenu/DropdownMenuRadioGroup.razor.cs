using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Radio group inside a dropdown menu; owns the selected value for its items.</summary>
/// <typeparam name="TItem">The type of the selected value.</typeparam>
public partial class DropdownMenuRadioGroup<TItem> : ShadcnComponent
{
    /// <summary>Selected value (<c>@bind-Value</c>).</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Selection change callback.</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>Equality comparer for values; defaults to <see cref="EqualityComparer{T}.Default"/>.</summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    /// <summary><see cref="DropdownMenuRadioItem{TItem}"/> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Declarative items: when set, the group is generated from this collection instead of the
    /// <c>DropdownMenuRadioItem</c> children.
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

    /// <summary>True when <paramref name="value"/> is selected.</summary>
    public bool IsSelected(TItem? value) => ItemComparer.Equals(Value!, value!);

    internal async Task SelectAsync(TItem? value)
    {
        Value = value;
        await ValueChanged.InvokeAsync(value);
    }
}
