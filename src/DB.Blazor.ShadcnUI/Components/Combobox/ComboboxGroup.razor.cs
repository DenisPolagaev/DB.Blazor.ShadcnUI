using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxGroup : ShadcnComponent
{
    private readonly List<IComboboxItem> _items = [];

    [CascadingParameter] private IComboboxContext? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>True when at least one item of the group matches the current query.</summary>
    public bool HasVisibleItems => _items.Count == 0 || _items.Any(item => item.Visible);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Root is not null)
        {
            Root.Changed += OnRootChanged;
        }
    }

    internal void Register(IComboboxItem item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        _ = InvokeAsync(StateHasChanged);
    }

    internal void Unregister(IComboboxItem item) => _items.Remove(item);

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Root is not null)
        {
            Root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }
}
