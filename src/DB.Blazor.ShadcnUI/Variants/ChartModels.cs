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
    public ChartDatum(string label, IReadOnlyDictionary<string, double>? values = null)
    {
        Label = label;
        Values = values ?? new Dictionary<string, double>();
    }

    /// <summary>Creates a datum from inline <c>(key, value)</c> pairs.</summary>
    /// <param name="label">The category label shown on the X axis and in the tooltip header.</param>
    /// <param name="values">The values of this category, one per series data key.</param>
    public ChartDatum(string label, params (string Key, double Value)[] values)
        : this(label, values.ToDictionary(pair => pair.Key, pair => pair.Value))
    {
    }

    /// <summary>The category label shown on the X axis and in the tooltip header.</summary>
    public string Label { get; }

    /// <summary>The value of this category per series data key.</summary>
    public IReadOnlyDictionary<string, double> Values { get; }

    /// <summary>Returns the value stored under <paramref name="key"/>, or <see langword="null"/>.</summary>
    /// <param name="key">A series data key.</param>
    public double? this[string key] => Get(key);

    /// <summary>Returns the value stored under <paramref name="key"/>, or <see langword="null"/>.</summary>
    /// <param name="key">A series data key.</param>
    public double? Get(string key) => Values.TryGetValue(key, out var value) ? value : null;
}

/// <summary>The kind of mark a <see cref="ChartSeries"/> draws.</summary>
public enum ChartSeriesType
{
    /// <summary>A bar; series with the same <see cref="ChartSeries.StackId"/> stack on top of each other.</summary>
    Bar,

    /// <summary>A polyline with a dot per datum.</summary>
    Line,

    /// <summary>A filled path down to the zero baseline.</summary>
    Area,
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
    /// The opacity of the polygon fill of a radar series (Recharts' <c>fillOpacity</c>), <c>0.6</c>
    /// by default; <c>0</c> renders a lines-only radar.
    /// </summary>
    public double FillOpacity { get; init; } = 0.6;

    /// <summary>
    /// The stroke width of a radar polygon in SVG units (Recharts' <c>strokeWidth</c>), <c>2</c>
    /// by default.
    /// </summary>
    public double StrokeWidth { get; init; } = 2;

    /// <summary>An explicit polygon outline color for a radar series (Recharts' <c>stroke</c>).</summary>
    public string? Stroke { get; init; }

    /// <summary>An explicit polygon fill color for a radar series (Recharts' <c>fill</c>).</summary>
    public string? Fill { get; init; }

    /// <summary>Draws a dot on every radar vertex (Recharts' <c>dot</c>), <see langword="false"/> by default.</summary>
    public bool ShowDots { get; init; }

    /// <summary>The radius of a radar vertex dot in SVG units (Recharts' <c>dot.r</c>), <c>4</c> by default.</summary>
    public double DotRadius { get; init; } = 4;

    /// <summary>The fill opacity of a radar vertex dot, <c>1</c> by default.</summary>
    public double DotFillOpacity { get; init; } = 1;
}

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
public sealed record ChartTooltipItem(string Key, string Label, double Value, string Color);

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
