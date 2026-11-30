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

    private IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>True when <paramref name="value"/> is selected.</summary>
    public bool IsSelected(TItem? value) => ItemComparer.Equals(Value!, value!);

    internal async Task SelectAsync(TItem? value)
    {
        Value = value;
        await ValueChanged.InvokeAsync(value);
    }
}
