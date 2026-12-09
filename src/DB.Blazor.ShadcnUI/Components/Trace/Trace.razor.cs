using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Trace : ShadcnPart
{
    private string? Classes => MergeClass(
        "cn-trace flex w-full min-w-0 flex-col " +
        "*:has-[>[data-slot=trace-line]]:flex *:has-[>[data-slot=trace-line]]:w-fit " +
        "*:has-[>[data-slot=trace-line]]:max-w-full *:has-[>[data-slot=trace-line]]:min-w-0 " +
        "*:has-[>[data-slot=trace-line]]:text-left *:has-[>[data-slot=trace-line]]:outline-none");
}
