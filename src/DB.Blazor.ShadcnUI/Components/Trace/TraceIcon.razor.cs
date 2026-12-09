using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceIcon : ShadcnComponent
{
    /// <summary>The icon glyph; decorative, so it is always hidden from assistive technology.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-trace-icon flex shrink-0 items-center justify-center [&_svg]:pointer-events-none");
}
