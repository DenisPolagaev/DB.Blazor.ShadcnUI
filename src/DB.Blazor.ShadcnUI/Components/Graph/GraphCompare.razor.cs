using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphCompare : GraphComponentBase
{
    /// <summary>The option names across the top.</summary>
    [Parameter] public IReadOnlyList<string> Columns { get; set; } = [];

    /// <summary>The feature rows.</summary>
    [Parameter] public IReadOnlyList<GraphCompareRow> Rows { get; set; } = [];

    /// <summary>Accent one option and dim the others.</summary>
    [Parameter] public string? Accent { get; set; }

    private string Template => $"grid-template-columns: minmax(7rem,1fr) repeat({Math.Max(Columns.Count, 1)}, minmax(4rem, 7rem));";

    private string HeaderClass(string column, int index)
    {
        if (Palette != GraphPalette.Mono)
        {
            return $"text-right {GraphClasses.Series(Palette, index)}";
        }

        var focused = !string.IsNullOrWhiteSpace(Accent) && column == Accent;
        return focused ? "text-right text-graph-accent" : "text-right text-graph-muted";
    }

    private string CellClass(GraphCompareCell value, bool flag, bool on, bool focused, bool dim, int index)
    {
        var classes = new List<string> { "text-right" };
        if (!flag)
        {
            classes.Add("tabular-nums");
        }

        if (on)
        {
            classes.Add(Palette == GraphPalette.Mono
                ? (focused || string.IsNullOrWhiteSpace(Accent) ? "text-graph-accent" : "text-foreground")
                : GraphClasses.Series(Palette, index));
        }

        if (flag && !on)
        {
            classes.Add("text-graph-frame");
        }

        if (!flag && focused)
        {
            classes.Add("text-foreground");
        }

        if (!flag && dim)
        {
            classes.Add("text-graph-muted");
        }

        return string.Join(' ', classes);
    }

    private static string CellText(GraphCompareCell value) =>
        value.Flag is bool flag ? (flag ? "✓" : "–") : value.Text ?? string.Empty;
}
