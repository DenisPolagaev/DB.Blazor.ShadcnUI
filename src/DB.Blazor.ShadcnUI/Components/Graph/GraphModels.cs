namespace DB.Blazor.ShadcnUI.Components;

/// <summary>One labelled row of a <see cref="GraphHeatmap"/>.</summary>
public sealed record GraphHeatmapRow(string Label, IReadOnlyList<double> Values);

/// <summary>What a <see cref="GraphWaterfall"/> segment means.</summary>
public enum GraphWaterfallKind
{
    Start,
    In,
    Out,
    End,
}

/// <summary>One row of a <see cref="GraphWaterfall"/>: the first row is the start, the last the end.</summary>
public sealed record GraphWaterfallItem(
    string Label,
    double Value,
    string? Display = null,
    GraphWaterfallKind? Kind = null);

/// <summary>One stage of a <see cref="GraphFunnel"/>.</summary>
public sealed record GraphFunnelStep(string Label, double Value, string? Display = null);

/// <summary>One before/after row of a <see cref="GraphSlope"/>.</summary>
public sealed record GraphSlopeItem(string Label, double From, double To);

/// <summary>The status of one day in a <see cref="GraphUptime"/> strip.</summary>
public enum GraphUptimeStatus
{
    Ok,
    Degraded,
    Down,
    Empty,
}

/// <summary>The sign of a <see cref="GraphDiff"/> line.</summary>
public enum GraphDiffSign
{
    Add,
    Remove,
    Keep,
}

/// <summary>One line of a <see cref="GraphDiff"/>.</summary>
public sealed record GraphDiffRow(string Label, string Value, GraphDiffSign? Sign = null);

/// <summary>One party of a <see cref="GraphInvoice"/>.</summary>
public sealed record GraphInvoiceParty(string Name, IReadOnlyList<string>? Lines = null);

/// <summary>One metadata pair of a <see cref="GraphInvoice"/>.</summary>
public sealed record GraphInvoiceMeta(string Label, string Value);

/// <summary>One line item of a <see cref="GraphInvoice"/>.</summary>
public sealed record GraphInvoiceItem(
    string Description,
    string Amount,
    string? Qty = null,
    string? Rate = null);

/// <summary>One total of a <see cref="GraphInvoice"/>; an accent total is the amount due.</summary>
public sealed record GraphInvoiceTotal(string Label, string Value, bool Accent = false);

/// <summary>One side of a <see cref="GraphBars"/> comparison.</summary>
public sealed record GraphSeries(
    string Label,
    IReadOnlyList<double> Values,
    bool Large = false);

/// <summary>One segment of a <see cref="GraphStack"/> bar.</summary>
public sealed record GraphStackSegment(string Label, double Value);

/// <summary>One labelled bar of a <see cref="GraphStack"/>.</summary>
public sealed record GraphStackRow(string Label, IReadOnlyList<GraphStackSegment> Segments);

/// <summary>
/// A cell of a feature-comparison table: a flag (<c>true</c> draws ✓, <c>false</c> draws –) or a
/// literal string. Implicit conversions keep the data form readable.
/// </summary>
public readonly record struct GraphCompareCell(string? Text, bool? Flag = null)
{
    public static implicit operator GraphCompareCell(bool value) => new(null, value);

    public static implicit operator GraphCompareCell(string value) => new(value);

    public static implicit operator GraphCompareCell(int value) => new(GraphData.Number(value, 0));

    public static implicit operator GraphCompareCell(double value) => new(GraphData.Number(value, 1));
}

/// <summary>One labelled row of a <see cref="GraphCompare"/> table.</summary>
public sealed record GraphCompareRow(string Label, IReadOnlyList<GraphCompareCell> Values);

/// <summary>A numeric or textual matrix cell.</summary>
public readonly record struct GraphMatrixCell(double? Number, string? Text)
{
    public static implicit operator GraphMatrixCell(int value) => new(value, null);

    public static implicit operator GraphMatrixCell(double value) => new(value, null);

    public static implicit operator GraphMatrixCell(string value) => new(null, value);
}

/// <summary>One labelled row of a <see cref="GraphMatrix"/>.</summary>
public sealed record GraphMatrixRow(string Label, IReadOnlyList<GraphMatrixCell> Values);

/// <summary>One item of a <see cref="GraphStat"/> row.</summary>
public sealed record GraphStatItem(
    string Value,
    string? Label = null,
    string? Hint = null,
    bool Accent = false);

/// <summary>One row of a <see cref="GraphRank"/> ranking.</summary>
public sealed record GraphRankItem(string Label, double Value, string? Display = null);

/// <summary>One row of a <see cref="GraphScore"/> rating.</summary>
public sealed record GraphScoreRow(
    string Label,
    double Value,
    double? Max = null,
    bool Accent = false);

/// <summary>One row of a <see cref="GraphBullet"/>.</summary>
public sealed record GraphBulletItem(
    string Label,
    double Value,
    double? Target = null,
    double? Max = null,
    string? Display = null);

/// <summary>One labelled bitmap of a <see cref="GraphCells"/> figure.</summary>
public sealed record GraphCellGrid(string Label, IReadOnlyList<IReadOnlyList<double>> Cells);

/// <summary>One task of a <see cref="GraphCheck"/> list.</summary>
public sealed record GraphCheckItem(
    string Label,
    bool Done = false,
    string? Note = null,
    IReadOnlyList<GraphCheckItem>? Items = null);

/// <summary>One day of a <see cref="GraphActivity"/> calendar.</summary>
public sealed record GraphActivityDay(DateOnly Date, double Count);

/// <summary>The state of one <see cref="GraphTimeline"/> event.</summary>
public enum GraphTimelineState
{
    Done,
    Now,
    Next,
}

/// <summary>One event of a <see cref="GraphTimeline"/>.</summary>
public sealed record GraphTimelineEvent(
    string Date,
    string Label,
    GraphTimelineState State = GraphTimelineState.Done,
    string? Note = null);

/// <summary>One row of a <see cref="GraphTable"/>.</summary>
public sealed record GraphTableRow(IReadOnlyList<string> Cells);

/// <summary>One marked day of a <see cref="GraphCalendar"/>.</summary>
public sealed record GraphCalendarMark(int Day, string? Label = null, bool Accent = true);

/// <summary>How <see cref="GraphPlot"/> fills its columns.</summary>
public enum GraphPlotVariant
{
    Area,
    Line,
}

/// <summary>One label/value pair of a <see cref="GraphSpec"/>.</summary>
public sealed record GraphSpecRow(
    string Label,
    string Value,
    bool Accent = false,
    string? Note = null);

/// <summary>The state of one <see cref="GraphBoard"/> item.</summary>
public enum GraphBoardState
{
    Done,
    Now,
    Next,
}

/// <summary>One card of a <see cref="GraphBoard"/>.</summary>
public sealed record GraphBoardItem(
    string Label,
    string? Note = null,
    GraphBoardState State = GraphBoardState.Done);

/// <summary>One column of a <see cref="GraphBoard"/>.</summary>
public sealed record GraphBoardColumn(string Title, IReadOnlyList<GraphBoardItem> Items);

/// <summary>One bar of a <see cref="GraphGantt"/>; start/end are fractions of the track.</summary>
public sealed record GraphGanttItem(
    string Label,
    double Start,
    double End,
    double? Complete = null,
    bool Accent = false);

/// <summary>One node of a <see cref="GraphTree"/>.</summary>
public sealed record GraphTreeNode(
    string Label,
    string? Meta = null,
    bool Accent = false,
    IReadOnlyList<GraphTreeNode>? Children = null);

/// <summary>The tone of a <see cref="GraphFlow"/> node.</summary>
public enum GraphFlowTone
{
    Default,
    Accent,
    Muted,
}

/// <summary>One box of a <see cref="GraphFlow"/> path.</summary>
public sealed record GraphFlowNode(
    string Label,
    GraphFlowTone Tone = GraphFlowTone.Default,
    bool Stretch = false);

/// <summary>One row of a <see cref="GraphFlow"/>.</summary>
public sealed record GraphFlowRow(IReadOnlyList<GraphFlowNode> Nodes);

/// <summary>One section of a <see cref="GraphSheet"/>.</summary>
public sealed record GraphSheetSection(string Title, IReadOnlyList<GraphTableRow> Rows);

/// <summary>What a <see cref="GraphTimer"/> counts.</summary>
public enum GraphTimerKind
{
    Elapsed,
    Ago,
    Clock,
}
