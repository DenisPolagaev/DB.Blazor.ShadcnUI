using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DirectionProvider : ShadcnComponent
{
    /// <summary>The direction of this subtree; a nested provider inherits the parent value when omitted.</summary>
    [Parameter]
    public ShadcnDirection? Direction { get; set; }

    /// <summary>Raw <c>dir</c> attribute (Radix's <c>dir</c> prop); overrides <see cref="Direction"/> when set.</summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <summary>The subtree that reads the direction.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [CascadingParameter]
    private ShadcnDirection? ParentDirection { get; set; }

    /// <summary>The resolved direction: the raw <c>Dir</c>, the explicit value, the parent's, or LTR.</summary>
    public ShadcnDirection Effective =>
        Dir is not null ? Dir.ToDirection() : Direction ?? ParentDirection ?? ShadcnDirection.Ltr;
}
