using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The C# port of shadcn/ui's <c>ChartConfig</c>: a map from a data key (a series name or a pie
/// slice) to its human-readable label, color, light/dark theme pair and icon.
/// </summary>
/// <remarks>
/// The config is intentionally decoupled from the data: several charts may share one config, and a
/// config may outlive the chart it describes. <see cref="ChartContainer"/> turns every item with a
/// <see cref="ChartConfigItem.Color"/> or <see cref="ChartConfigItem.Theme"/> into a
/// <c>--color-&lt;key&gt;</c> custom property, exactly like the <c>ChartStyle</c> component in the
/// TypeScript source.
/// </remarks>
public sealed class ChartConfig : Dictionary<string, ChartConfigItem>
{
    /// <summary>Creates an empty config.</summary>
    public ChartConfig()
    {
    }

    /// <summary>Copies an existing map, for example a config shared between charts.</summary>
    public ChartConfig(IDictionary<string, ChartConfigItem> values)
        : base(values)
    {
    }

    /// <summary>Looks <paramref name="key"/> up without throwing.</summary>
    /// <param name="key">A data key; <see langword="null"/> yields <see langword="null"/>.</param>
    public ChartConfigItem? Find(string? key) =>
        key is not null && TryGetValue(key, out var item) ? item : null;
}

/// <summary>
/// One <see cref="ChartConfig"/> entry: <c>label</c>, <c>color</c> (or <c>theme</c>) and <c>icon</c>
/// from the shadcn/ui <c>ChartConfig</c> type.
/// </summary>
/// <remarks>
/// In the TypeScript source <c>color</c> and <c>theme</c> are mutually exclusive. The record keeps
/// both optional and lets <see cref="ChartContainer"/> prefer <see cref="Theme"/> when it is set, so
/// a mixed-up config still renders.
/// </remarks>
public sealed record ChartConfigItem
{
    /// <summary>The human-readable label shown in tooltips and legends.</summary>
    public string? Label { get; init; }

    /// <summary>A color in any CSS format (<c>#2563eb</c>, <c>oklch(…)</c>, <c>var(--chart-1)</c>).</summary>
    public string? Color { get; init; }

    /// <summary>Light and dark colors used instead of <see cref="Color"/>.</summary>
    public ChartTheme? Theme { get; init; }

    /// <summary>An optional icon rendered instead of the tooltip/legend swatch.</summary>
    public RenderFragment? Icon { get; init; }
}

/// <summary>The <c>theme</c> of a <see cref="ChartConfigItem"/>: one color per shadcn/ui theme.</summary>
public sealed record ChartTheme
{
    /// <summary>The color used outside <c>.dark</c>.</summary>
    public required string Light { get; init; }

    /// <summary>The color used under <c>.dark</c>.</summary>
    public required string Dark { get; init; }
}

/// <summary>
/// One category of a <see cref="Chart"/>: its axis label and a value per series data key.
/// </summary>
/// <remarks>
/// The port keeps the "any shape of data" promise of the TypeScript source by using a key/value
/// dictionary instead of a fixed record shape: a data key that a series asks for but the datum does
/// not contain is simply treated as missing (the bar/line/area is skipped, never rendered as NaN).
/// </remarks>
public sealed class ChartDatum
{
    /// <summary>Creates a datum from an existing value map.</summary>
    /// <param name="label">The category label shown on the X axis and in the tooltip header.</param>
    /// <param name="values">A value per series data key; <see langword="null"/> means no values.</param>
    /// <param name="texts">
    /// A string value per text key, for the payload fields Recharts copies verbatim: a per-datum
    /// <c>fill</c>, a <c>browser</c> name, a <c>date</c> or any other non-numeric field a custom
    /// shape, dot, label or tooltip formatter reads from <c>payload</c>.
    /// </param>
    public ChartDatum(
        string label,
        IReadOnlyDictionary<string, double>? values = null,
        IReadOnlyDictionary<string, string>? texts = null)
    {
        Label = label;
        Values = values ?? new Dictionary<string, double>();
        Texts = texts ?? new Dictionary<string, string>();
    }

    /// <summary>Creates a datum from inline <c>(key, value)</c> pairs.</summary>
    /// <param name="label">The category label shown on the X axis and in the tooltip header.</param>
    /// <param name="values">The values of this category, one per series data key.</param>
    public ChartDatum(string label, params (string Key, double Value)[] values)
        : this(label, values.ToDictionary(pair => pair.Key, pair => pair.Value))
    {
    }

    /// <summary>
    /// Creates a datum from inline numeric and text pairs, for the Recharts payload fields that are
    /// not numbers (a per-bar <c>fill</c>, the raw <c>date</c> of a formatter, and so on).
    /// </summary>
    /// <param name="label">The category label shown on the X axis and in the tooltip header.</param>
    /// <param name="values">The numeric values of this category.</param>
    /// <param name="texts">The text values of this category.</param>
    public ChartDatum(
        string label,
        (string Key, double Value)[] values,
        (string Key, string Value)[] texts)
        : this(
            label,
            values.ToDictionary(pair => pair.Key, pair => pair.Value),
            texts.ToDictionary(pair => pair.Key, pair => pair.Value))
    {
    }

    /// <summary>
    /// Creates a single-value, single-color datum: the shortest form of the Recharts demos that put
    /// a per-datum <c>fill</c> in the data (<c>{ browser: "chrome", visitors: 275, fill: … }</c>).
    /// </summary>
    /// <param name="label">The category label.</param>
    /// <param name="valueKey">The numeric data key, usually the series key.</param>
    /// <param name="value">The numeric value.</param>
    /// <param name="colorKey">The text key read by <see cref="ChartSeries.ColorKey"/> or <see cref="ChartSeries.DotColorKey"/>.</param>
    /// <param name="color">The per-datum color.</param>
    public static ChartDatum Colored(string label, string valueKey, double value, string colorKey, string color) =>
        new(
            label,
            new Dictionary<string, double> { [valueKey] = value },
            new Dictionary<string, string> { [colorKey] = color });

    /// <summary>The category label shown on the X axis and in the tooltip header.</summary>
    public string Label { get; }

    /// <summary>The value of this category per series data key.</summary>
    public IReadOnlyDictionary<string, double> Values { get; }

    /// <summary>The text value of this category per text key.</summary>
    public IReadOnlyDictionary<string, string> Texts { get; }

    /// <summary>Returns the value stored under <paramref name="key"/>, or <see langword="null"/>.</summary>
    /// <param name="key">A series data key.</param>
    public double? this[string key] => Get(key);

    /// <summary>Returns the value stored under <paramref name="key"/>, or <see langword="null"/>.</summary>
    /// <param name="key">A series data key.</param>
    public double? Get(string key) => Values.TryGetValue(key, out var value) ? value : null;

    /// <summary>Returns the text stored under <paramref name="key"/>, or <see langword="null"/>.</summary>
    /// <param name="key">A text key.</param>
    public string? Text(string key) => Texts.TryGetValue(key, out var value) ? value : null;
}

/// <summary>The scale of the value axis of a <see cref="Chart"/>.</summary>
public enum ChartScale
{
    /// <summary>Linear scale (the default).</summary>
    Linear,

    /// <summary>Base-10 logarithmic scale; non-positive values are clamped to the smallest positive tick.</summary>
    Log,
}

/// <summary>One directed link of a <see cref="ChartSeriesType.Sankey"/> diagram.</summary>
/// <param name="Source">The source node name.</param>
/// <param name="Target">The target node name.</param>
/// <param name="Value">The flow value (width of the link).</param>
public sealed record ChartSankeyLink(string Source, string Target, double Value);

/// <summary>The data returned by a <see cref="Chart.LoadData"/> callback.</summary>
/// <param name="Data">The categories of the chart.</param>
/// <param name="Series">The series drawn over the categories.</param>
public sealed record ChartLoadResult(IReadOnlyList<ChartDatum> Data, IReadOnlyList<ChartSeries> Series);

/// <summary>The kind of mark a <see cref="ChartSeries"/> draws.</summary>
public enum ChartSeriesType
{
    /// <summary>A bar; series with the same <see cref="ChartSeries.StackId"/> stack on top of each other.</summary>
    Bar,

    /// <summary>A polyline with a dot per datum.</summary>
    Line,

    /// <summary>A filled path down to the zero baseline.</summary>
    Area,

    /// <summary>A point cloud at the category/value position.</summary>
    Scatter,

    /// <summary>Like <see cref="Scatter"/> with a radius read from <see cref="ChartSeries.SizeKey"/>.</summary>
    Bubble,

    /// <summary>Running-total bars from the previous cumulative value to the next one.</summary>
    Waterfall,

    /// <summary>Open/high/low/close candles read from the series keys.</summary>
    Candlestick,

    /// <summary>Centered horizontal bars whose width is proportional to the value.</summary>
    Funnel,

    /// <summary>A grid of colored cells, one row per heatmap series and one column per datum.</summary>
    Heatmap,

    /// <summary>Proportional tiles across the plot width.</summary>
    Treemap,

    /// <summary>Sankey links/nodes driven by <see cref="Chart.SankeyLinks"/>.</summary>
    Sankey,

    /// <summary>Five-number box-and-whisker plots read from the box keys.</summary>
    BoxPlot,
}

/// <summary>
/// One series of a <see cref="Chart"/>: which data key it reads, which mark it draws and how it is
/// colored and labeled.
/// </summary>
public sealed class ChartSeries
{
    /// <summary>The data key read from every <see cref="ChartDatum"/>.</summary>
    public required string DataKey { get; init; }

    /// <summary>The mark drawn for this series; bars by default.</summary>
    public ChartSeriesType Type { get; init; } = ChartSeriesType.Bar;

    /// <summary>
    /// An override of <see cref="ChartConfigItem.Label"/>; the config label (then the data key) wins
    /// when this is <see langword="null"/>.
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    /// Bars with the same non-empty stack id are stacked; each other bar gets its own slot in the
    /// category band, like the grouped bars of a Recharts <c>BarChart</c>.
    /// </summary>
    public string? StackId { get; init; }

    /// <summary>
    /// An override of <see cref="ChartConfigItem.Color"/>; when neither is set the series falls back
    /// to <c>var(--chart-N)</c> like the shadcn/ui demos do.
    /// </summary>
    public string? Color { get; init; }

    /// <summary>The bar corner radius in SVG units, <c>4</c> by default (Recharts' <c>radius</c>).</summary>
    public double Radius { get; init; } = 4;

    /// <summary>
    /// Recharts' <c>radius={[tl, tr, br, bl]}</c>: per-corner radii for a bar. When set it wins over
    /// <see cref="Radius"/> and the bar is drawn as a rounded-corner path instead of a plain rect.
    /// </summary>
    public ChartBarCorners? Corners { get; init; }

    /// <summary>
    /// The interpolation of a line or area (Recharts' <c>type</c>): <c>linear</c> by default.
    /// </summary>
    public ChartCurveType Curve { get; init; } = ChartCurveType.Linear;

    /// <summary>
    /// The opacity of an area fill or gradient fill, and of a radar polygon (Recharts'
    /// <c>fillOpacity</c>). <see langword="null"/> keeps the per-chart default: <c>0.2</c> for a
    /// solid area, <c>1</c> for a gradient, <c>0.6</c> for a radar.
    /// </summary>
    public double? FillOpacity { get; init; }

    /// <summary>The stroke width of a line, area edge or radar polygon, <c>2</c> by default.</summary>
    public double StrokeWidth { get; init; } = 2;

    /// <summary>
    /// A vertical gradient for an area fill (the <c>&lt;linearGradient&gt;</c> the demos declare in
    /// <c>&lt;defs&gt;</c>). The id is scoped to the chart container so several galleries can reuse
    /// the same upstream ids.
    /// </summary>
    public ChartGradient? Gradient { get; init; }

    /// <summary>
    /// Reads a per-datum text value as the mark's color, like Recharts reading <c>payload.fill</c>
    /// for a <c>Bar</c> or a <c>Cell</c>.
    /// </summary>
    public string? ColorKey { get; init; }

    /// <summary>
    /// Renders a dot per datum; <see langword="null"/> keeps the per-chart default (<c>true</c> for
    /// a line, <c>false</c> for a radar).
    /// </summary>
    public bool? ShowDots { get; init; }

    /// <summary>
    /// The radius of a dot; <see langword="null"/> keeps the per-chart default (<c>2</c> for a line
    /// dot, <c>4</c> for a radar vertex).
    /// </summary>
    public double? DotRadius { get; init; }

    /// <summary>
    /// The radius of the active dot (Recharts' <c>activeDot.r</c>); <see langword="null"/> keeps
    /// <see cref="DotRadius"/>.
    /// </summary>
    public double? ActiveDotRadius { get; init; }

    /// <summary>The dot shape: a circle (the default) or the vertical git-commit glyph.</summary>
    public ChartLineDotShape DotShape { get; init; } = ChartLineDotShape.Circle;

    /// <summary>The size of a custom dot glyph in SVG units (the demos use <c>24</c>).</summary>
    public double DotSize { get; init; } = 24;

    /// <summary>Reads a per-datum text value as the fill of a dot (the dots-colors demo).</summary>
    public string? DotColorKey { get; init; }

    /// <summary>The fill of the custom ghost dot, <c>hsl(var(--background))</c> by default.</summary>
    public string? DotFill { get; init; }

    /// <summary>
    /// The <c>LabelList</c> labels drawn on this series' marks. A series may carry several, like the
    /// demos that place one label inside a horizontal bar and another to its right.
    /// </summary>
    public IReadOnlyList<ChartSeriesLabel>? Labels { get; init; }

    /// <summary>
    /// Recharts' custom <c>Bar shape</c>: the highlighted bar of the active demo (a translucent fill
    /// plus a dashed stroke taken from the datum).
    /// </summary>
    public ChartActiveBarShape? ActiveShape { get; init; }

    /// <summary>An explicit polygon outline color for a radar series (Recharts' <c>stroke</c>).</summary>
    public string? Stroke { get; init; }

    /// <summary>An explicit polygon fill color for a radar series (Recharts' <c>fill</c>).</summary>
    public string? Fill { get; init; }

    /// <summary>The fill opacity of a radar vertex dot, <c>1</c> by default.</summary>
    public double DotFillOpacity { get; init; } = 1;

    /// <summary>Data key read as the bubble size by a <see cref="ChartSeriesType.Bubble"/> series.</summary>
    public string? SizeKey { get; init; }

    /// <summary>Data key read as the open value of a candlestick; defaults to <c>open</c>.</summary>
    public string? OpenKey { get; init; }

    /// <summary>Data key read as the high value of a candlestick/box plot; defaults to <c>high</c>.</summary>
    public string? HighKey { get; init; }

    /// <summary>Data key read as the low value of a candlestick/box plot; defaults to <c>low</c>.</summary>
    public string? LowKey { get; init; }

    /// <summary>Data key read as the close value of a candlestick; defaults to <see cref="DataKey"/>.</summary>
    public string? CloseKey { get; init; }

    /// <summary>Data key read as the first quartile of a box plot; defaults to <c>q1</c>.</summary>
    public string? Q1Key { get; init; }

    /// <summary>Data key read as the median of a box plot; defaults to <c>median</c>.</summary>
    public string? MedianKey { get; init; }

    /// <summary>Data key read as the third quartile of a box plot; defaults to <c>q3</c>.</summary>
    public string? Q3Key { get; init; }
}

/// <summary>The interpolation of a line or area: Recharts' <c>type</c>.</summary>
public enum ChartCurveType
{
    /// <summary>Straight segments (Recharts' <c>linear</c>).</summary>
    Linear,

    /// <summary>A smooth Catmull-Rom spline (Recharts' <c>natural</c>).</summary>
    Natural,

    /// <summary>A monotone cubic spline (Recharts' <c>monotone</c>).</summary>
    Monotone,

    /// <summary>A mid-point step curve (Recharts' <c>step</c>).</summary>
    Step,
}

/// <summary>Where a category band runs: along X (the default) or along Y for a horizontal bar chart.</summary>
public enum ChartLayout
{
    /// <summary>Categories along the X axis, values up the Y axis.</summary>
    Horizontal,

    /// <summary>Categories down the Y axis, values along the X axis.</summary>
    Vertical,
}

/// <summary>Recharts' <c>stackOffset</c>.</summary>
public enum ChartStackOffset
{
    /// <summary>Stack absolute values (the default).</summary>
    None,

    /// <summary>Normalize each category stack to <c>1</c>.</summary>
    Expand,
}

/// <summary>The shape a line draws at each datum.</summary>
public enum ChartLineDotShape
{
    /// <summary>A circle.</summary>
    Circle,

    /// <summary>The vertical git-commit glyph used by the custom-dots demo.</summary>
    GitCommit,
}

/// <summary>The corners of a bar, in Recharts order: top-left, top-right, bottom-right, bottom-left.</summary>
/// <param name="TopLeft">The top-left radius.</param>
/// <param name="TopRight">The top-right radius.</param>
/// <param name="BottomRight">The bottom-right radius.</param>
/// <param name="BottomLeft">The bottom-left radius.</param>
public sealed record ChartBarCorners(
    double TopLeft = 0,
    double TopRight = 0,
    double BottomRight = 0,
    double BottomLeft = 0);

/// <summary>The highlighted-bar shape of the active-bar demo.</summary>
/// <param name="Index">The datum index drawn with the active shape.</param>
/// <param name="FillOpacity">The active bar's fill opacity, <c>0.8</c> by default.</param>
/// <param name="StrokeColorKey">The datum text key read for the dashed stroke (the demos use <c>fill</c>).</param>
/// <param name="StrokeWidth">The stroke width; <see langword="null"/> keeps the series width.</param>
/// <param name="StrokeDashArray">The dash length, <c>0</c> for a solid stroke.</param>
/// <param name="StrokeDashOffset">The dash offset.</param>
public sealed record ChartActiveBarShape(
    int Index,
    double FillOpacity = 0.8,
    string? StrokeColorKey = null,
    double? StrokeWidth = null,
    double StrokeDashArray = 0,
    double StrokeDashOffset = 0);

/// <summary>One <c>LabelList</c> of a series: which text to draw, where, and how.</summary>
public sealed record ChartSeriesLabel
{
    /// <summary>
    /// The text source: <see langword="null"/> draws the numeric value, <c>label</c> draws the
    /// datum label, any other key reads <see cref="ChartDatum.Text"/>.
    /// </summary>
    public string? TextKey { get; init; }

    /// <summary>Where the label sits relative to the bar or dot.</summary>
    public ChartLabelPosition Position { get; init; } = ChartLabelPosition.Top;

    /// <summary>The gap between the mark and the label, <c>12</c> by default.</summary>
    public double Offset { get; init; } = 12;

    /// <summary>A class list, usually <c>fill-foreground</c> or the label palette class.</summary>
    public string? ClassName { get; init; }

    /// <summary>An inline fill; wins over <see cref="ClassName"/>.</summary>
    public string? Fill { get; init; }

    /// <summary>The font size, <c>12</c> by default.</summary>
    public double FontSize { get; init; } = 12;

    /// <summary>Rewrites the text before it is rendered (Recharts' <c>formatter</c>).</summary>
    public Func<string, string>? Formatter { get; init; }
}

/// <summary>Where a label sits relative to its mark.</summary>
public enum ChartLabelPosition
{
    /// <summary>Above the bar or dot.</summary>
    Top,

    /// <summary>Below the bar or dot.</summary>
    Bottom,

    /// <summary>Right of the bar or dot.</summary>
    Right,

    /// <summary>Left of the bar or dot.</summary>
    Left,

    /// <summary>Inside the left edge of a horizontal bar.</summary>
    InsideLeft,
}

/// <summary>A stop of an area gradient.</summary>
/// <param name="Offset">The stop offset in percent, <c>0..100</c>.</param>
/// <param name="Color">The stop color.</param>
/// <param name="Opacity">The stop opacity, <c>1</c> by default.</param>
public sealed record ChartGradientStop(double Offset, string Color, double Opacity = 1);

/// <summary>A vertical area gradient (the <c>&lt;linearGradient&gt;</c> of a Recharts demo).</summary>
/// <param name="Id">The upstream gradient id; the engine prefixes it with the chart id.</param>
/// <param name="Stops">The gradient stops, top to bottom.</param>
public sealed record ChartGradient(string Id, IReadOnlyList<ChartGradientStop> Stops);

/// <summary>One slice of a <see cref="ChartPie"/>.</summary>
public sealed class ChartPieDatum
{
    /// <summary>Creates a slice.</summary>
    /// <param name="label">The slice label shown in the tooltip and legend.</param>
    /// <param name="value">The slice value; negative and non-finite values are ignored.</param>
    /// <param name="key">The <see cref="ChartConfig"/> key; defaults to <paramref name="label"/>.</param>
    public ChartPieDatum(string label, double value, string? key = null)
    {
        Label = label;
        Value = value;
        Key = key ?? label;
    }

    /// <summary>The slice label shown in the tooltip and legend.</summary>
    public string Label { get; }

    /// <summary>The slice value; the arc is <c>value / total * 360°</c>.</summary>
    public double Value { get; }

    /// <summary>The <see cref="ChartConfig"/> key used for the label, color and icon.</summary>
    public string Key { get; }
}

/// <summary>
/// One concentric ring of a <see cref="ChartPie"/>: the port's model of a Recharts <c>Pie</c>
/// child of a <c>PieChart</c>, which is how the upstream "stacked" examples draw two pies with
/// different radii in the same chart.
/// </summary>
public sealed class ChartPieSeries
{
    /// <summary>Creates a ring.</summary>
    /// <param name="data">The slices of the ring, in drawing order.</param>
    /// <param name="innerRadius">The hole radius of the ring; <c>0</c> renders a full pie.</param>
    /// <param name="outerRadius">The outer radius of the ring.</param>
    /// <param name="key">
    /// An optional series/config key: its config label becomes the tooltip header (Recharts'
    /// <c>Pie</c> <c>dataKey</c>, for example <c>desktop</c>).
    /// </param>
    /// <param name="paddingAngle">The gap between the sectors of the ring, in degrees.</param>
    public ChartPieSeries(
        IReadOnlyList<ChartPieDatum> data,
        double innerRadius = 0,
        double outerRadius = 80,
        string? key = null,
        double? paddingAngle = null)
    {
        Data = data;
        InnerRadius = innerRadius;
        OuterRadius = outerRadius;
        Key = key;
        PaddingAngle = paddingAngle;
    }

    /// <summary>The slices of the ring, in drawing order.</summary>
    public IReadOnlyList<ChartPieDatum> Data { get; }

    /// <summary>The hole radius of the ring; <c>0</c> renders a full pie.</summary>
    public double InnerRadius { get; }

    /// <summary>The outer radius of the ring.</summary>
    public double OuterRadius { get; }

    /// <summary>The optional series/config key of the ring, used as the tooltip header.</summary>
    public string? Key { get; }

    /// <summary>An overriding gap between the sectors of the ring, in degrees.</summary>
    public double? PaddingAngle { get; }
}

/// <summary>Where a <see cref="ChartPie"/> draws the label of a slice.</summary>
public enum ChartPieLabelPosition
{
    /// <summary>In the middle of the sector; the white-on-color labels of a label list.</summary>
    Inside,

    /// <summary>Outside the sector, with a short connector line by default.</summary>
    Outside,
}

/// <summary>What the built-in <see cref="ChartPie"/> slice label prints.</summary>
public enum ChartPieLabelMode
{
    /// <summary>No labels.</summary>
    None,

    /// <summary>The numeric value of the slice (Recharts' <c>label</c> default).</summary>
    Value,

    /// <summary>The resolved config label of the slice.</summary>
    Name,

    /// <summary>The share of the ring the slice covers, as a percentage.</summary>
    Percent,
}

/// <summary>
/// A slice as handed to a <see cref="ChartPie"/> <c>SliceLabelContent</c> fragment: enough to place
/// SVG <c>text</c> (or any other SVG mark) on the slice.
/// </summary>
/// <param name="Index">The zero-based index of the slice in the chart, across rings.</param>
/// <param name="Key">The config key of the slice.</param>
/// <param name="Label">The resolved config label of the slice.</param>
/// <param name="Value">The numeric value of the slice.</param>
/// <param name="Percent">The share of its ring the slice covers, from <c>0</c> to <c>1</c>.</param>
/// <param name="X">The label anchor X in the chart's coordinate system.</param>
/// <param name="Y">The label anchor Y in the chart's coordinate system.</param>
/// <param name="TextAnchor">The <c>text-anchor</c> that keeps the label on its side of the pie.</param>
/// <param name="Size">The label font size in chart units, already resolved.</param>
public sealed record ChartPieLabel(
    int Index,
    string Key,
    string Label,
    double Value,
    double Percent,
    double X,
    double Y,
    string TextAnchor,
    double Size);

/// <summary>One datum of a <see cref="ChartRadial"/> radial bar chart.</summary>
/// <remarks>
/// A datum with a single value becomes one concentric ring (Recharts draws one bar per data row);
/// a datum with several values is one ring split between stacked series (Recharts' <c>stackId</c>).
/// </remarks>
public sealed class ChartRadialDatum
{
    /// <summary>Creates a single-value datum, one ring per datum.</summary>
    /// <param name="label">The category label, shown by a label list and in the tooltip.</param>
    /// <param name="value">The value of the ring; negative and non-finite values are ignored.</param>
    /// <param name="key">The <see cref="ChartConfig"/> key; defaults to <paramref name="label"/>.</param>
    public ChartRadialDatum(string label, double value, string? key = null)
    {
        Label = label;
        Key = key ?? label;
        Values = new Dictionary<string, double> { [Key] = value };
    }

    /// <summary>Creates a stacked datum: one ring split between the given series keys.</summary>
    /// <param name="label">The category label, shown in the tooltip.</param>
    /// <param name="values">The value of every stacked series of this ring.</param>
    public ChartRadialDatum(string label, params (string Key, double Value)[] values)
    {
        Label = label;
        Key = label;
        Values = values.ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    /// <summary>The category label shown by a label list and in the tooltip.</summary>
    public string Label { get; }

    /// <summary>The <see cref="ChartConfig"/> key used for the label and color of a single-value ring.</summary>
    public string Key { get; }

    /// <summary>The value of this ring per series data key.</summary>
    public IReadOnlyDictionary<string, double> Values { get; }
}

/// <summary>The shape of the rings of a <see cref="ChartRadar"/> grid.</summary>
public enum ChartRadarGridType
{
    /// <summary>One polygon per grid level (Recharts' default).</summary>
    Polygon,

    /// <summary>One circle per grid level (Recharts' <c>gridType="circle"</c>).</summary>
    Circle,
}

/// <summary>
/// An angle-axis label as handed to a <see cref="ChartRadar"/> <c>AxisLabelContent</c> fragment:
/// enough to place SVG <c>text</c> (or any other SVG mark) on the radar.
/// </summary>
/// <param name="Index">The zero-based index of the axis, in data order.</param>
/// <param name="Label">The category label of the axis.</param>
/// <param name="Datum">The datum that produced the axis, so a custom tick can read its values.</param>
/// <param name="X">The label anchor X in the chart's coordinate system.</param>
/// <param name="Y">The label anchor Y in the chart's coordinate system.</param>
/// <param name="TextAnchor">The <c>text-anchor</c> that keeps the label on its side of the radar.</param>
public sealed record ChartRadarAxisLabel(
    int Index,
    string Label,
    ChartDatum Datum,
    double X,
    double Y,
    string TextAnchor);

/// <summary>The indicator drawn in front of a <see cref="ChartTooltipContent"/> row.</summary>
public enum ChartTooltipIndicator
{
    /// <summary>A small filled square (the shadcn/ui default).</summary>
    Dot,

    /// <summary>A short vertical line.</summary>
    Line,

    /// <summary>A dashed outline, used for "comparison" rows.</summary>
    Dashed,
}

/// <summary>Where a <see cref="ChartLegendContent"/> sits relative to the plot.</summary>
public enum ChartLegendVerticalAlign
{
    /// <summary>Above the plot; adds bottom padding (<c>pb-3</c>).</summary>
    Top,

    /// <summary>Below the plot; adds top padding (<c>pt-3</c>).</summary>
    Bottom,
}

/// <summary>One row of a <see cref="ChartTooltipContent"/>: already resolved against the chart config.</summary>
/// <param name="Key">The series data key (or the slice key for a pie).</param>
/// <param name="Label">The resolved series label.</param>
/// <param name="Value">The numeric value of the row.</param>
/// <param name="Color">The resolved series color.</param>
/// <param name="Datum">
/// The active datum, with every numeric and text value of the category, so a custom formatter can
/// add totals the way the Recharts demos read <c>item.payload</c>; <see langword="null"/> for a pie
/// tooltip.
/// </param>
/// <param name="Index">The series index of the row, <c>-1</c> for a pie row.</param>
public sealed record ChartTooltipItem(
    string Key,
    string Label,
    double Value,
    string Color,
    ChartDatum? Datum = null,
    int Index = -1);

/// <summary>
/// The payload handed to a custom <see cref="ChartTooltip"/> <c>Content</c> fragment: the category
/// label and one item per series that has a value in that category.
/// </summary>
public sealed record ChartTooltipPayload
{
    /// <summary>Creates a payload.</summary>
    /// <param name="label">The category label (the tooltip header).</param>
    /// <param name="items">The rows; may be empty, never <see langword="null"/>.</param>
    public ChartTooltipPayload(string? label, IReadOnlyList<ChartTooltipItem> items)
    {
        Label = label;
        Items = items;
    }

    /// <summary>The category label (the tooltip header).</summary>
    public string? Label { get; }

    /// <summary>The rows; may be empty, never <see langword="null"/>.</summary>
    public IReadOnlyList<ChartTooltipItem> Items { get; }
}

/// <summary>
/// One row of a <see cref="ChartLegendContent"/>: already resolved against the chart config.
/// </summary>
/// <param name="Key">The series data key (or the slice key for a pie).</param>
/// <param name="Label">The resolved series label.</param>
/// <param name="Color">The resolved series color.</param>
/// <param name="Icon">An optional icon rendered instead of the color swatch.</param>
public sealed record ChartLegendItem(string Key, string Label, string Color, RenderFragment? Icon = null);

/// <summary>
/// The text helpers shared by the chart engine, the <see cref="ChartDataTable"/> and the accessible
/// names of the SVG images.
/// </summary>
/// <remarks>
/// The tooltip, the hidden data table and the per-band <c>aria-label</c>s must read the same
/// numbers and names, so the value format and the derived image name live here instead of in each
/// renderer. Internal: this is an implementation detail of the chart family, not public API.
/// </remarks>
internal static class ChartText
{
    /// <summary>
    /// Formats a value the way the built-in tooltip does: up to three decimals with grouped
    /// thousands in the current UI culture, so both ratios (<c>0.034</c>) and counts
    /// (<c>12,486</c>) read correctly.
    /// </summary>
    /// <param name="value">The value to format; expected to be finite.</param>
    internal static string FormatValue(double value) =>
        value.ToString("#,##0.###", ShadcnLocalizer.CurrentCulture);

    /// <summary>
    /// Derives the accessible name of a chart whose consumer passed neither a title nor an
    /// <c>AriaLabel</c>, for example <c>"Sales, Revenue chart"</c>, so a <c>role="img"</c> SVG is
    /// never unnamed.
    /// </summary>
    /// <param name="labels">The resolved series or slice labels; blank names are ignored.</param>
    internal static string DerivedName(IEnumerable<string?> labels)
    {
        var names = labels
            .Where(label => !string.IsNullOrWhiteSpace(label))
            .Select(label => label!.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return names.Length == 0
            ? ShadcnLocalizer.Get("Chart")
            : ShadcnLocalizer.Format("{0} chart", string.Join(", ", names));
    }
}
