using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AlertDescription : ShadcnPart
{
    private string? Classes => MergeClass("cn-alert-description [&_a]:underline [&_a]:underline-offset-3 [&_a]:hover:text-foreground");
}
