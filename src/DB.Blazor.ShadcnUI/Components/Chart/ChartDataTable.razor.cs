using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The textual equivalent of a <see cref="Chart"/>: a visually hidden table with one row per
/// <see cref="ChartDatum"/> and one value column per <see cref="ChartSeries"/>.
/// </summary>
/// <remarks>
/// <para>
/// The SVG engine draws the marks and is exposed as a single <c>role="img"</c>; a screen reader
/// cannot read a bar out of it, so the chart renders this table next to the drawing. It is
/// <c>sr-only</c> by default and does not change the visual output.
/// </para>
/// <para>
/// Series labels resolve through the surrounding <see cref="ChartContainer"/> config exactly like
/// the tooltip and the legend, and values use the same format as the built-in tooltip
/// (<see cref="ChartText.FormatValue(double)"/>) unless <see cref="ValueFormatter"/> is passed.
/// </para>
/// </remarks>
public partial class ChartDataTable : ShadcnComponent
{
    /// <summary>The categories, in band order: one row each.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartDatum> Data { get; set; } = Array.Empty<ChartDatum>();

    /// <summary>The series, in drawing order: one value column each.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartSeries> Series { get; set; } = Array.Empty<ChartSeries>();

    /// <summary>
    /// An optional description of the data, rendered as the table's <c>caption</c>; the chart
    /// passes its <see cref="Chart.Title"/> here.
    /// </summary>
    [Parameter]
    public string? Caption { get; set; }

    /// <summary>
    /// Formats a cell value; <see langword="null"/> keeps the built-in tooltip format
    /// (<c>#,##0.###</c> in the current UI culture).
    /// </summary>
    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    /// <summary>The config-plus-id context of the surrounding <see cref="ChartContainer"/>.</summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    private string? Classes => MergeClass("sr-only");

    private string? CaptionText => string.IsNullOrWhiteSpace(Caption) ? null : Caption;

    private string LabelFor(ChartSeries series) =>
        Context?.LabelFor(series.DataKey, series.Label ?? series.DataKey)
        ?? series.Label
        ?? series.DataKey;

    /// <summary>The formatted value of one cell, or <see langword="null"/> when the datum has none.</summary>
    private string? CellText(ChartDatum datum, ChartSeries series)
    {
        if (datum[series.DataKey] is not { } value || !double.IsFinite(value))
        {
            return null;
        }

        return ValueFormatter?.Invoke(value) ?? ChartText.FormatValue(value);
    }
}
