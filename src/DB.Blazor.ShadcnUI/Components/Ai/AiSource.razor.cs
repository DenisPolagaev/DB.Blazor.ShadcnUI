using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One source the agent cited, as a link. <see cref="AiSources"/> puts it in a list item; it can also
/// stand alone inside a paragraph or a card.
/// </summary>
/// <remarks>
/// The visible label is the page title (or the host of <see cref="Url"/> when the title is missing);
/// an external link opens in a new tab and carries screen-reader-only "(opens in a new tab)" text.
/// </remarks>
public partial class AiSource : ShadcnPart
{
    /// <summary>The URL of the page; absolute or relative.</summary>
    [Parameter]
    public string Url { get; set; } = string.Empty;

    /// <summary>The visible label; the host of <see cref="Url"/> when unset.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>An optional secondary line (a section, a snippet, a date).</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>Opens in a new tab (<c>target="_blank"</c>, <c>rel="noreferrer"</c>) and adds the
    /// screen-reader-only hint; on by default.</summary>
    [Parameter]
    public bool External { get; set; } = true;

    private string TitleText =>
        !string.IsNullOrWhiteSpace(Title) ? Title!
        : Uri.TryCreate(Url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host) ? uri.Host
        : Url;

    private string? Classes => MergeClass(
        "cn-ai-source flex min-w-0 items-baseline gap-1.5 text-sm text-foreground " +
        "underline-offset-4 hover:underline focus-visible:underline focus-visible:outline-none");
}
