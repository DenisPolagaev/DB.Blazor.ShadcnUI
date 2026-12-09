using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxTrigger : ShadcnComponent
{
    private IComboboxContext? _root;

    [CascadingParameter] private IComboboxContext? Root { get; set; }

    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Button variant of the trigger.</summary>
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Outline;

    /// <summary>Button size of the trigger.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.Default;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private async Task ToggleAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs _)
    {
        if (Root is not null)
        {
            await Root.ToggleAsync();
        }
    }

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
