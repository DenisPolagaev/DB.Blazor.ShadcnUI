using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PdfSection : ShadcnComponent
{
    /// <summary>The section heading; optional.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Supporting text under the heading; optional.</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>Number of content columns, clamped to 1–4; <c>1</c> by default.</summary>
    [Parameter]
    public int Columns { get; set; } = 1;

    /// <summary>The section content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private int EffectiveColumns => Columns switch
    {
        < 1 => 1,
        > 4 => 4,
        _ => Columns,
    };

    private string? Classes => MergeClass(
        "cn-pdf-section flex flex-col gap-3 print:break-inside-avoid");

    private string? ContentClasses => Cx(
        "cn-pdf-section-content grid gap-6",
        EffectiveColumns switch
        {
            2 => "grid-cols-1 sm:grid-cols-2",
            3 => "grid-cols-1 sm:grid-cols-3",
            4 => "grid-cols-1 sm:grid-cols-2 md:grid-cols-4",
            _ => "grid-cols-1",
        });
}
