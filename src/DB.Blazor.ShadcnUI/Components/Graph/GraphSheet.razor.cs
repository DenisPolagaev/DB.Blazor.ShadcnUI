using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphSheet : GraphComponentBase
{
    /// <summary>The column headings.</summary>
    [Parameter] public IReadOnlyList<string> Headers { get; set; } = [];

    /// <summary>The titled sections.</summary>
    [Parameter] public IReadOnlyList<GraphSheetSection> Sections { get; set; } = [];

    /// <summary>An optional total row under a rule.</summary>
    [Parameter] public IReadOnlyList<string>? Footer { get; set; }

    /// <summary>Per-column alignment; the first column is left and the rest right by default.</summary>
    [Parameter] public IReadOnlyList<string>? Align { get; set; }

    private int Columns => Math.Max(Headers.Count, 1);

    private string AlignClass(int index)
    {
        var align = index < (Align?.Count ?? 0) ? Align![index] : index == 0 ? "left" : "right";
        return align == "left" ? "text-left" : "text-right tabular-nums";
    }
}
