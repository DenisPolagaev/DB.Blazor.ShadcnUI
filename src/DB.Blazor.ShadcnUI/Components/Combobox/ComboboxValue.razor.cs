using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxValue<TItem> : ShadcnComponent
{
    private Combobox<TItem>? _root;

    [CascadingParameter] private Combobox<TItem>? Root { get; set; }

    /// <summary>Custom rendering for a multiple selection (the source's function child).</summary>
    [Parameter] public RenderFragment<IReadOnlyList<TItem>>? MultipleContent { get; set; }

    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    public void Dispose()
    {
        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }
}
