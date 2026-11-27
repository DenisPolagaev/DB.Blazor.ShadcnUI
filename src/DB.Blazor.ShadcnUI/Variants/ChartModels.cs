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
