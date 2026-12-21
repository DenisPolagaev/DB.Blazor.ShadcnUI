using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Additional mark types of <see cref="Chart"/> built on the same band/value geometry as the core
/// bar/line/area renderer: scatter/bubble points, waterfall bars, candlesticks, funnel bars,
/// heatmap cells, treemap tiles, box plots and Sankey links/nodes.
/// </summary>
public partial class Chart
{
    /// <summary>Directed flows of a <see cref="ChartSeriesType.Sankey"/> diagram.</summary>
    [Parameter]
    public IReadOnlyList<ChartSankeyLink>? SankeyLinks { get; set; }

    /// <summary>A point mark of the extra series types.</summary>
    internal readonly record struct ExtraPoint(double X, double Y, double Radius, string Color, string Label);

    /// <summary>A rectangle mark of the extra series types.</summary>
    internal readonly record struct ExtraRect(double X, double Y, double Width, double Height, string Color, string Label, double Opacity = 1);

    /// <summary>A candlestick geometry in SVG coordinates.</summary>
    internal readonly record struct ExtraCandle(
        double CenterX, double Width, double OpenY, double CloseY, double HighY, double LowY, string Color, string Label);

    /// <summary>A box-and-whisker geometry in SVG coordinates.</summary>
    internal readonly record struct ExtraBox(
        double CenterX, double Width, double LowY, double Q1Y, double MedianY, double Q3Y, double HighY, string Label);

    /// <summary>A Sankey ribbon.</summary>
    internal readonly record struct ExtraLink(string Path, double Width, string Color);

    /// <summary>A Sankey node.</summary>
    internal readonly record struct ExtraNode(double X, double Y, double Width, double Height, string Label, string Color);

    // Memoized like the core Chart geometry: only parameters (Data/Series/SankeyLinks) or the
    // measured plot size invalidate these, while hover/focus re-renders reuse them.
    private IReadOnlyList<ExtraPoint>? _extraPoints;
    private IReadOnlyList<ExtraRect>? _waterfallBars;
    private IReadOnlyList<ExtraRect>? _funnelBars;
    private IReadOnlyList<ExtraCandle>? _candles;
    private IReadOnlyList<ExtraBox>? _boxes;
    private IReadOnlyList<ExtraRect>? _heatmapCells;
    private IReadOnlyList<ExtraRect>? _treemapTiles;
    private (IReadOnlyList<ExtraLink> Links, IReadOnlyList<ExtraNode> Nodes)? _sankey;

    private IReadOnlyList<ExtraPoint> ExtraPoints => _extraPoints ??= BuildExtraPoints();

    private IReadOnlyList<ExtraRect> WaterfallBars => _waterfallBars ??= BuildWaterfallBars();

    private IReadOnlyList<ExtraRect> FunnelBars => _funnelBars ??= BuildFunnelBars();

    private IReadOnlyList<ExtraCandle> Candles => _candles ??= BuildCandles();

    private IReadOnlyList<ExtraBox> Boxes => _boxes ??= BuildBoxes();

    private IReadOnlyList<ExtraRect> HeatmapCells => _heatmapCells ??= BuildHeatmapCells();

    private IReadOnlyList<ExtraRect> TreemapTiles => _treemapTiles ??= BuildTreemapTiles();

    private (IReadOnlyList<ExtraLink> Links, IReadOnlyList<ExtraNode> Nodes) SankeyGeometry
    {
        get
        {
            if (_sankey is not { } sankey)
            {
                sankey = BuildSankey();
                _sankey = sankey;
            }

            return sankey;
        }
    }

    private IReadOnlyList<ExtraLink> SankeyLinkMarks => SankeyGeometry.Links;

    private IReadOnlyList<ExtraNode> SankeyNodeMarks => SankeyGeometry.Nodes;

    internal static IEnumerable<string?> ExtraValueKeys(ChartSeries series)
    {
        switch (series.Type)
        {
            case ChartSeriesType.Candlestick:
                yield return series.OpenKey ?? "open";
                yield return series.HighKey ?? "high";
                yield return series.LowKey ?? "low";
                yield return series.CloseKey ?? series.DataKey;
                break;
            case ChartSeriesType.BoxPlot:
                yield return series.LowKey ?? "low";
                yield return series.HighKey ?? "high";
                yield return series.Q1Key ?? "q1";
                yield return series.MedianKey ?? "median";
                yield return series.Q3Key ?? "q3";
                break;
        }
    }

    private IReadOnlyList<ExtraPoint> BuildExtraPoints()
    {
        var result = new List<ExtraPoint>();
        if (Data.Count == 0 || PlotWidth <= 0 || PlotHeight <= 0)
        {
            return result;
        }

        for (var seriesIndex = 0; seriesIndex < Series.Count; seriesIndex++)
        {
            var series = Series[seriesIndex];
            if (series.Type is not (ChartSeriesType.Scatter or ChartSeriesType.Bubble))
            {
                continue;
            }

            var color = ResolveColor(series, seriesIndex);
            var maxSize = 0d;
            if (series.Type == ChartSeriesType.Bubble)
            {
                foreach (var datum in Data)
                {
                    var size = Math.Abs(BubbleSize(datum, series));
                    if (size > maxSize)
                    {
                        maxSize = size;
                    }
                }
            }

            for (var index = 0; index < Data.Count; index++)
            {
                var datum = Data[index];
                var value = datum[series.DataKey] ?? 0;
                if (!double.IsFinite(value))
                {
                    continue;
                }

                var radius = series.Type == ChartSeriesType.Bubble
                    ? 4 + 14 * Math.Sqrt(maxSize > 0 ? Math.Clamp(BubbleSize(datum, series) / maxSize, 0, 1) : 0)
                    : series.DotRadius ?? 4;
                result.Add(new ExtraPoint(BandCenter(index), Y(value), radius, color, datum.Label));
            }
        }

        return result;
    }

    private static double BubbleSize(ChartDatum datum, ChartSeries series) =>
        series.SizeKey is { Length: > 0 } key ? datum[key] ?? 0 : datum[series.DataKey] ?? 0;

    private IReadOnlyList<ExtraRect> BuildWaterfallBars()
    {
        var result = new List<ExtraRect>();
        if (Data.Count == 0 || PlotWidth <= 0 || PlotHeight <= 0)
        {
            return result;
        }

        for (var seriesIndex = 0; seriesIndex < Series.Count; seriesIndex++)
        {
            var series = Series[seriesIndex];
            if (series.Type != ChartSeriesType.Waterfall)
            {
                continue;
            }

            var color = ResolveColor(series, seriesIndex);
            var running = 0d;
            for (var index = 0; index < Data.Count; index++)
            {
                var value = Data[index][series.DataKey] ?? 0;
                if (!double.IsFinite(value))
                {
                    value = 0;
                }

                var next = running + value;
                var y1 = Y(running);
                var y2 = Y(next);
                var top = Math.Min(y1, y2);
                var height = Math.Max(1, Math.Abs(y2 - y1));
                result.Add(new ExtraRect(
                    BandCenter(index) - BandWidth * 0.3,
                    top,
                    Math.Max(1, BandWidth * 0.6),
                    height,
                    color,
                    Data[index].Label));
                running = next;
            }
        }

        return result;
    }

    private IReadOnlyList<ExtraRect> BuildFunnelBars()
    {
        var result = new List<ExtraRect>();
        if (Data.Count == 0 || PlotWidth <= 0 || PlotHeight <= 0)
        {
            return result;
        }

        for (var seriesIndex = 0; seriesIndex < Series.Count; seriesIndex++)
        {
            var series = Series[seriesIndex];
            if (series.Type != ChartSeriesType.Funnel)
            {
                continue;
            }

            var max = 0d;
            foreach (var datum in Data)
            {
                var value = datum[series.DataKey] ?? 0;
                if (double.IsFinite(value) && value > max)
                {
                    max = value;
                }
            }

            var color = ResolveColor(series, seriesIndex);
            for (var index = 0; index < Data.Count; index++)
            {
                var value = Math.Max(0, Data[index][series.DataKey] ?? 0);
                var width = max > 0 ? PlotWidth * (value / max) : 0;
                result.Add(new ExtraRect(
                    PlotLeft + (PlotWidth - width) / 2,
                    PlotTop + BandHeight * index + BandHeight * 0.15,
                    width,
                    Math.Max(1, BandHeight * 0.7),
                    color,
                    Data[index].Label));
            }
        }

        return result;
    }

    private IReadOnlyList<ExtraCandle> BuildCandles()
    {
        var result = new List<ExtraCandle>();
        if (Data.Count == 0 || PlotWidth <= 0 || PlotHeight <= 0)
        {
            return result;
        }

        for (var seriesIndex = 0; seriesIndex < Series.Count; seriesIndex++)
        {
            var series = Series[seriesIndex];
            if (series.Type != ChartSeriesType.Candlestick)
            {
                continue;
            }

            var up = ResolveColor(series, seriesIndex);
            var down = "var(--destructive)";
            for (var index = 0; index < Data.Count; index++)
            {
                var datum = Data[index];
                var close = datum[series.CloseKey ?? series.DataKey] ?? datum[series.DataKey] ?? 0;
                var open = datum[series.OpenKey ?? "open"] ?? close;
                var high = Math.Max(datum[series.HighKey ?? "high"] ?? Math.Max(open, close), Math.Max(open, close));
                var low = Math.Min(datum[series.LowKey ?? "low"] ?? Math.Min(open, close), Math.Min(open, close));
                result.Add(new ExtraCandle(
                    BandCenter(index),
                    Math.Max(2, BandWidth * 0.5),
                    Y(open),
                    Y(close),
                    Y(high),
                    Y(low),
                    close >= open ? up : down,
                    datum.Label));
            }
        }

        return result;
    }

    private IReadOnlyList<ExtraBox> BuildBoxes()
    {
        var result = new List<ExtraBox>();
        if (Data.Count == 0 || PlotWidth <= 0 || PlotHeight <= 0)
        {
            return result;
        }

        for (var seriesIndex = 0; seriesIndex < Series.Count; seriesIndex++)
        {
            var series = Series[seriesIndex];
            if (series.Type != ChartSeriesType.BoxPlot)
            {
                continue;
            }

            for (var index = 0; index < Data.Count; index++)
            {
                var datum = Data[index];
                var close = datum[series.DataKey] ?? 0;
                var low = datum[series.LowKey ?? "low"] ?? close;
                var high = datum[series.HighKey ?? "high"] ?? close;
                var q1 = datum[series.Q1Key ?? "q1"] ?? close;
                var median = datum[series.MedianKey ?? "median"] ?? close;
                var q3 = datum[series.Q3Key ?? "q3"] ?? close;
                result.Add(new ExtraBox(
                    BandCenter(index),
                    Math.Max(2, BandWidth * 0.5),
                    Y(low),
                    Y(q1),
                    Y(median),
                    Y(q3),
                    Y(high),
                    datum.Label));
            }
        }

        return result;
    }

    private IReadOnlyList<ExtraRect> BuildHeatmapCells()
    {
        var result = new List<ExtraRect>();
        if (Data.Count == 0 || PlotWidth <= 0 || PlotHeight <= 0)
        {
            return result;
        }

        var heatmapSeries = Series.Select((series, index) => (series, index))
            .Where(pair => pair.series.Type == ChartSeriesType.Heatmap)
            .ToList();
        if (heatmapSeries.Count == 0)
        {
            return result;
        }

        var max = 0d;
        foreach (var (series, _) in heatmapSeries)
        {
            foreach (var datum in Data)
            {
                var value = Math.Abs(datum[series.DataKey] ?? 0);
                if (double.IsFinite(value) && value > max)
                {
                    max = value;
                }
            }
        }

        var rows = heatmapSeries.Count;
        for (var row = 0; row < rows; row++)
        {
            var (series, seriesIndex) = heatmapSeries[row];
            var color = ResolveColor(series, seriesIndex);
            for (var index = 0; index < Data.Count; index++)
            {
                var value = Math.Abs(Data[index][series.DataKey] ?? 0);
                var opacity = max > 0 ? 0.15 + 0.85 * Math.Clamp(value / max, 0, 1) : 0.15;
                result.Add(new ExtraRect(
                    PlotLeft + BandWidth * index,
                    PlotTop + PlotHeight * row / rows,
                    BandWidth,
                    PlotHeight / rows,
                    color,
                    Data[index].Label,
                    opacity));
            }
        }

        return result;
    }

    private IReadOnlyList<ExtraRect> BuildTreemapTiles()
    {
        var result = new List<ExtraRect>();
        if (Data.Count == 0 || PlotWidth <= 0 || PlotHeight <= 0)
        {
            return result;
        }

        var entry = Series.Select((series, index) => (series, index))
            .FirstOrDefault(pair => pair.series.Type == ChartSeriesType.Treemap);
        if (entry.series is null)
        {
            return result;
        }

        var total = Data.Sum(datum => Math.Max(0, datum[entry.series.DataKey] ?? 0));
        if (total <= 0)
        {
            return result;
        }

        var color = ResolveColor(entry.series, entry.index);
        var x = PlotLeft;
        foreach (var datum in Data)
        {
            var value = Math.Max(0, datum[entry.series.DataKey] ?? 0);
            var width = PlotWidth * (value / total);
            result.Add(new ExtraRect(x, PlotTop, width, PlotHeight, color, datum.Label));
            x += width;
        }

        return result;
    }

    private (IReadOnlyList<ExtraLink> Links, IReadOnlyList<ExtraNode> Nodes) BuildSankey()
    {
        if (SankeyLinks is not { Count: > 0 } links || PlotWidth <= 0 || PlotHeight <= 0)
        {
            return ([], []);
        }

        var sources = links.Select(link => link.Source).Distinct(StringComparer.Ordinal).ToList();
        var targets = links.Select(link => link.Target).Distinct(StringComparer.Ordinal).ToList();
        var sourceTotals = sources.ToDictionary(
            source => source,
            source => links.Where(link => link.Source == source).Sum(link => Math.Max(0, link.Value)),
            StringComparer.Ordinal);
        var targetTotals = targets.ToDictionary(
            target => target,
            target => links.Where(link => link.Target == target).Sum(link => Math.Max(0, link.Value)),
            StringComparer.Ordinal);
        var maxTotal = Math.Max(
            sourceTotals.Values.DefaultIfEmpty(0).Max(),
            targetTotals.Values.DefaultIfEmpty(0).Max());
        if (maxTotal <= 0)
        {
            return ([], []);
        }

        const double nodeWidth = 12;
        const double gap = 4;
        var leftX = PlotLeft;
        var rightX = Math.Max(PlotLeft, PlotRight - nodeWidth);
        var sourceY = new Dictionary<string, double>(StringComparer.Ordinal);
        var targetY = new Dictionary<string, double>(StringComparer.Ordinal);
        var sourceHeight = new Dictionary<string, double>(StringComparer.Ordinal);
        var targetHeight = new Dictionary<string, double>(StringComparer.Ordinal);

        var availableHeight = Math.Max(0, PlotHeight - gap * Math.Max(0, Math.Max(sources.Count, targets.Count) - 1));
        var y = PlotTop;
        var nodes = new List<ExtraNode>();
        for (var index = 0; index < sources.Count; index++)
        {
            var height = Math.Max(2, availableHeight * sourceTotals[sources[index]] / maxTotal);
            sourceY[sources[index]] = y;
            sourceHeight[sources[index]] = height;
            nodes.Add(new ExtraNode(leftX, y, nodeWidth, height, sources[index], $"var(--chart-{index % 5 + 1})"));
            y += height + gap;
        }

        y = PlotTop;
        for (var index = 0; index < targets.Count; index++)
        {
            var height = Math.Max(2, availableHeight * targetTotals[targets[index]] / maxTotal);
            targetY[targets[index]] = y;
            targetHeight[targets[index]] = height;
            nodes.Add(new ExtraNode(rightX, y, nodeWidth, height, targets[index], $"var(--chart-{(index + sources.Count) % 5 + 1})"));
            y += height + gap;
        }

        var sourceOffsets = new Dictionary<string, double>(StringComparer.Ordinal);
        var targetOffsets = new Dictionary<string, double>(StringComparer.Ordinal);
        var marks = new List<ExtraLink>(links.Count);
        for (var index = 0; index < links.Count; index++)
        {
            var link = links[index];
            var value = Math.Max(0, link.Value);
            var thickness = Math.Max(1, Math.Min(PlotHeight * 0.15, value / maxTotal * Math.Min(PlotHeight * 0.35, 48)));
            var sourceAvailable = Math.Max(1, sourceHeight[link.Source] - 2);
            var targetAvailable = Math.Max(1, targetHeight[link.Target] - 2);
            var sourceSpan = sourceAvailable * (value / Math.Max(1e-9, sourceTotals[link.Source]));
            var targetSpan = targetAvailable * (value / Math.Max(1e-9, targetTotals[link.Target]));
            var sy = sourceY[link.Source] + 1 + (sourceOffsets.TryGetValue(link.Source, out var syOffset) ? syOffset : 0) + sourceSpan / 2;
            var ty = targetY[link.Target] + 1 + (targetOffsets.TryGetValue(link.Target, out var tyOffset) ? tyOffset : 0) + targetSpan / 2;
            sourceOffsets[link.Source] = (sourceOffsets.TryGetValue(link.Source, out syOffset) ? syOffset : 0) + sourceSpan;
            targetOffsets[link.Target] = (targetOffsets.TryGetValue(link.Target, out tyOffset) ? tyOffset : 0) + targetSpan;
            var x1 = leftX + nodeWidth;
            var x2 = rightX;
            var midX = (x1 + x2) / 2;
            var path = $"M {N(x1)} {N(sy)} C {N(midX)} {N(sy)}, {N(midX)} {N(ty)}, {N(x2)} {N(ty)}";
            marks.Add(new ExtraLink(path, thickness, $"var(--chart-{index % 5 + 1})"));
        }

        return (marks, nodes);
    }
}
