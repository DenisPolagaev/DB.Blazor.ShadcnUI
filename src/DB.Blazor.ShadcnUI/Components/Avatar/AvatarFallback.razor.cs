using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AvatarFallback : ShadcnPart
{
    [CascadingParameter] private Avatar? Owner { get; set; }

    private string? Classes => MergeClass("cn-avatar-fallback flex size-full items-center justify-center text-sm group-data-[size=sm]/avatar:text-xs");
}
