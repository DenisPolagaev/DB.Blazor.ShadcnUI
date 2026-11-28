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
    /// Recharts' <c>radius={[tl, tr, br, bl]}</c>: per-corner radii for a bar. When set it wins over
    /// <see cref="Radius"/> and the bar is drawn as a rounded-corner path instead of a plain rect.
    /// </summary>
    public ChartBarCorners? Corners { get; init; }

    /// <summary>
    /// The interpolation of a line or area (Recharts' <c>type</c>): <c>linear</c> by default.
    /// </summary>
    public ChartCurveType Curve { get; init; } = ChartCurveType.Linear;

    /// <summary>
    /// The opacity of an area fill, or of a gradient fill. <see langword="null"/> keeps the engine
    /// default (<c>0.2</c> for a solid area, <c>1</c> for a gradient), the demos pass Recharts'
    /// <c>0.4</c>.
    /// </summary>
    public double? FillOpacity { get; init; }

    /// <summary>The stroke width of a line or area edge, <c>2</c> by default.</summary>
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

    /// <summary>Renders a dot per datum; <see langword="true"/> by default for a line.</summary>
    public bool ShowDots { get; init; } = true;

    /// <summary>The radius of a line dot, <c>2</c> by default (Recharts' <c>dot.r</c>).</summary>
    public double DotRadius { get; init; } = 2;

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
