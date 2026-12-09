using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PdfHeader : ShadcnComponent
{
    /// <summary>The organisation or document name; omitted when only a logo is used.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>A one-line subtitle under the title, e.g. the company tagline or address.</summary>
    [Parameter]
    public string? Subtitle { get; set; }

    /// <summary>An image URL for the logo; ignored when <see cref="Logo"/> is supplied.</summary>
    [Parameter]
    public string? LogoSrc { get; set; }

    /// <summary>Alt text for <see cref="LogoSrc"/>; empty by default because the title carries the name.</summary>
    [Parameter]
    public string? LogoAlt { get; set; }

    /// <summary>A custom logo fragment (an SVG, an <c>Avatar</c>, …), taking precedence over <see cref="LogoSrc"/>.</summary>
    [Parameter]
    public RenderFragment? Logo { get; set; }

    /// <summary>Label/value pairs rendered right-aligned, e.g. invoice number, date and due date.</summary>
    [Parameter]
    public IReadOnlyList<PdfMetaItem>? Meta { get; set; }

    /// <summary>Extra content under the title/subtitle.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-pdf-header flex items-start justify-between gap-6 border-b border-border pb-4 print:break-inside-avoid");
}
