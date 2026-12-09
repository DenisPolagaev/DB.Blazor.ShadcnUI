using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PdfAddressBlock : ShadcnComponent
{
    /// <summary>The uppercase block label, e.g. <c>From</c> or <c>Bill to</c>.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>The party name, rendered in medium weight.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Address, e-mail or phone lines; blank lines are skipped.</summary>
    [Parameter]
    public IReadOnlyList<string?>? Lines { get; set; }

    /// <summary>Extra content under the lines.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-pdf-address-block flex min-w-0 flex-col gap-1");
}
