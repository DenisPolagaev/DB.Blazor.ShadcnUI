using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectValue : ShadcnComponent
{
    private ISelectContext? _root;

    [CascadingParameter] private ISelectContext? Root { get; set; }

    /// <summary>Text shown while nothing is selected.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }
}
