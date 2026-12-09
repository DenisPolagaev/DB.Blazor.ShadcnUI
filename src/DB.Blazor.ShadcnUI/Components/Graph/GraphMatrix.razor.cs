using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphMatrix : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>The column headings.</summary>
    [Parameter] public IReadOnlyList<string> Columns { get; set; } = [];

    /// <summary>The rows.</summary>
    [Parameter] public IReadOnlyList<GraphMatrixRow> Rows { get; set; } = [];

    /// <summary>Accent one row and dim the rest.</summary>
    [Parameter] public string? Accent { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private string Template =>
        $"grid-template-columns: minmax(6rem, 1fr) repeat({Math.Max(Columns.Count, 1)}, minmax(4.5rem, 7rem));";

    private static string Format(GraphMatrixCell cell) =>
        cell.Number is double number ? GraphData.Number(number, 1) : cell.Text ?? string.Empty;
}
