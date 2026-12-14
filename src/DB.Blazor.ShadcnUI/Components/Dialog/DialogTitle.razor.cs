using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogTitle : ShadcnPart, IDisposable
{
    private bool _registered;

    [CascadingParameter] private Dialog? Root { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        _registered = Root is not null;
        Root?.RegisterTitle();
    }

    /// <summary>Removes this title from the root so the panel stops pointing at it.</summary>
    public void Dispose()
    {
        if (!_registered)
        {
            return;
        }

        _registered = false;
        Root?.UnregisterTitle();
        GC.SuppressFinalize(this);
    }

    private string? Classes => MergeClass("cn-dialog-title cn-font-heading");
}
