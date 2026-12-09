using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphTable : GraphComponentBase
{
    /// <summary>The column headings.</summary>
    [Parameter] public IReadOnlyList<string> Headers { get; set; } = [];

    /// <summary>The body rows.</summary>
    [Parameter] public IReadOnlyList<GraphTableRow> Rows { get; set; } = [];

    /// <summary>An optional total row under a rule.</summary>
    [Parameter] public IReadOnlyList<string>? Footer { get; set; }

    /// <summary>Per-column alignment; the first column is left and the rest right by default.</summary>
    [Parameter] public IReadOnlyList<string>? Align { get; set; }

    private string AlignClass(int index)
    {
        var align = index < (Align?.Count ?? 0)
            ? Align![index]
            : index == 0 ? "left" : "right";
        return align == "left" ? "text-left" : "text-right tabular-nums";
    }
}
