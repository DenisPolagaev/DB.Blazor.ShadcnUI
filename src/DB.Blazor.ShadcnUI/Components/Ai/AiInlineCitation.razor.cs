using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A source in the sentence it supports. It is an anchor with the citation number, styled like a
/// secondary badge; the accessible name is the source title, or "Source {n}" when no title is
/// given. For a list of sources after the reply, use <c>AiSources</c>.
/// </summary>
public partial class AiInlineCitation : ShadcnPart
{
    /// <summary>The URL of the source; the citation renders as an anchor with this <c>href</c>.</summary>
    [Parameter]
    [EditorRequired]
    public string Href { get; set; } = string.Empty;

    /// <summary>The citation number shown inside the badge.</summary>
    [Parameter]
    public int Number { get; set; }

    /// <summary>The source title, used as the accessible name.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Opens the source in a new tab and adds <c>rel="noreferrer"</c>; on by default.</summary>
    [Parameter]
    public bool NewTab { get; set; } = true;

    private string? Target => NewTab ? "_blank" : null;

    private string? Rel => NewTab ? "noreferrer" : null;

    private string EffectiveLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Title))
            {
                return ShadcnLocalizer.Format("Source {0}", Number);
            }

            return NewTab
                ? ShadcnLocalizer.Format("{0} (opens in a new tab)", Title)
                : Title;
        }
    }

    private string? Classes => MergeClass(
        "inline-flex h-5 min-w-5 items-center justify-center self-start rounded-full border border-border " +
        "bg-secondary px-1 align-super text-[0.7em] font-medium text-secondary-foreground " +
        "transition-colors hover:bg-secondary/80 focus-visible:ring-3 focus-visible:ring-ring/50 " +
        "focus-visible:outline-none");
}
