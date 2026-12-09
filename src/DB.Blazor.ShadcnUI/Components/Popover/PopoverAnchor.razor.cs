using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PopoverAnchor : ShadcnComponent
{
    [CascadingParameter] private Popover? Root { get; set; }

    /// <summary>The element the popover is positioned against.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Root is not null)
        {
            Root.SetAnchorId(ElementId);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Root is not null && string.Equals(Root.AnchorId, ElementId, StringComparison.Ordinal))
        {
            Root.SetAnchorId(null);
        }

        GC.SuppressFinalize(this);
    }
}
