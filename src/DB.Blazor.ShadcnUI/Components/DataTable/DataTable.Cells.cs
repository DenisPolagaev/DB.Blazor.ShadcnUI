using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The built-in cell renderers of <see cref="DataTable{TItem}"/>: the scalar value renderers plus
/// the presentational <see cref="DataTableColumnType.Badge"/>, <see cref="DataTableColumnType.Code"/>,
/// <see cref="DataTableColumnType.Bar"/>, <see cref="DataTableColumnType.Heatmap"/>,
/// <see cref="DataTableColumnType.Gauge"/>, <see cref="DataTableColumnType.Star"/> and
/// <see cref="DataTableColumnType.Timestamp"/> renderers.
/// </summary>
public partial class DataTable<TItem>
{
    private const double DefaultRangeMaximum = 100d;
    private const int StarCount = 5;

    private static bool IsNumericCellType(DataTableColumnType? type) =>
        type is DataTableColumnType.Number or DataTableColumnType.Bar or DataTableColumnType.Heatmap
            or DataTableColumnType.Gauge or DataTableColumnType.Star;

    private static void BuildDefaultCell(RenderTreeBuilder builder, DataTableColumn<TItem> column, TItem item)
    {
        var raw = AggregateSource(column, item);
        var text = DefaultCellText(column, raw);
        switch (column.Type)
        {
            case DataTableColumnType.Badge:
                builder.OpenComponent<Badge>(0);
                builder.AddAttribute(1, nameof(Badge.Variant), BadgeVariant.Secondary);
                builder.AddAttribute(2, nameof(Badge.ChildContent), (RenderFragment)(content => content.AddContent(0, text)));
                builder.CloseComponent();
                return;

            case DataTableColumnType.Code:
                builder.OpenElement(0, "code");
                builder.AddAttribute(1, "class", "rounded bg-muted px-1.5 py-0.5 font-mono text-xs");
                builder.AddContent(2, text);
                builder.CloseElement();
                return;

            case DataTableColumnType.Bar:
                BuildMeter(builder, column, raw, text, showValue: false);
                return;

            case DataTableColumnType.Gauge:
                BuildMeter(builder, column, raw, text, showValue: true);
                return;

            case DataTableColumnType.Heatmap:
                var percent = CellPercent(column, raw);
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "inline-flex rounded px-1.5 py-0.5 text-xs font-medium tabular-nums");
                builder.AddAttribute(2, "style",
                    "background-color: color-mix(in oklab, var(--primary) " +
                    percent.ToString("0.#", CultureInfo.InvariantCulture) + "%, transparent)");
                builder.AddContent(3, text);
                builder.CloseElement();
                return;

            case DataTableColumnType.Star:
                BuildStars(builder, raw);
                return;

            case DataTableColumnType.Timestamp:
                if (TryCellDate(raw, out var date))
                {
                    builder.OpenElement(0, "time");
                    builder.AddAttribute(1, "datetime", date.ToString("O", CultureInfo.InvariantCulture));
                    builder.AddAttribute(2, "title", date.ToString("O", CultureInfo.InvariantCulture));
                    builder.AddContent(3, column.Format is null
                        ? date.ToString(date.TimeOfDay == TimeSpan.Zero ? "d" : "g", ShadcnLocalizer.CurrentCulture)
                        : date.ToString(column.Format, ShadcnLocalizer.CurrentCulture));
                    builder.CloseElement();
                    return;
                }

                builder.AddContent(0, text);
                return;

            default:
                builder.AddContent(0, text);
                return;
        }
    }

    private static void BuildMeter(
        RenderTreeBuilder builder,
        DataTableColumn<TItem> column,
        object? raw,
        string text,
        bool showValue)
    {
        var percent = CellPercent(column, raw);
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "flex items-center gap-2");
        builder.OpenElement(2, "div");
        builder.AddAttribute(3, "class", "h-1.5 w-16 overflow-hidden rounded-full bg-muted");
        builder.OpenElement(4, "div");
        builder.AddAttribute(5, "class", "h-full rounded-full bg-primary");
        builder.AddAttribute(6, "style", "width: " + percent.ToString("0.#", CultureInfo.InvariantCulture) + "%");
        builder.CloseElement();
        builder.CloseElement();
        if (showValue)
        {
            builder.OpenElement(7, "span");
            builder.AddAttribute(8, "class", "text-xs tabular-nums text-muted-foreground");
            builder.AddContent(9, text);
            if (!string.IsNullOrEmpty(column.Unit))
            {
                builder.AddContent(10, " " + column.Unit);
            }

            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private static void BuildStars(RenderTreeBuilder builder, object? raw)
    {
        var value = CellNumber(raw);
        var rounded = (int)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0d, StarCount);
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "class", "inline-flex items-center gap-0.5 align-middle text-sm leading-none");
        builder.AddAttribute(2, "role", "img");
        builder.AddAttribute(3, "aria-label", value.ToString("0.#", CultureInfo.InvariantCulture) + " / " + StarCount.ToString(CultureInfo.InvariantCulture));
        for (var index = 0; index < StarCount; index++)
        {
            builder.OpenElement(4 + index, "span");
            builder.AddAttribute(5 + index, "aria-hidden", "true");
            builder.AddAttribute(6 + index, "class", index < rounded ? "text-amber-500" : "text-muted-foreground/40");
            builder.AddContent(7 + index, index < rounded ? "★" : "☆");
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private static double CellPercent(DataTableColumn<TItem> column, object? raw)
    {
        var value = CellNumber(raw);
        var minimum = column.Min ?? 0d;
        var maximum = column.Max ?? DefaultRangeMaximum;
        if (maximum <= minimum)
        {
            return 0d;
        }

        return Math.Clamp((value - minimum) / (maximum - minimum) * 100d, 0d, 100d);
    }

    private static double CellNumber(object? raw)
    {
        if (raw is null)
        {
            return 0d;
        }

        if (raw is sbyte or byte or short or ushort or int or uint or long or ulong)
        {
            return Convert.ToDouble(raw, CultureInfo.InvariantCulture);
        }

        if (raw is float or double or decimal)
        {
            return Convert.ToDouble(raw, CultureInfo.InvariantCulture);
        }

        return double.TryParse(raw.ToString(), NumberStyles.Float, ShadcnLocalizer.CurrentCulture, out var value) ||
               double.TryParse(raw.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            ? value
            : 0d;
    }

    private static bool TryCellDate(object? raw, out DateTime value)
    {
        switch (raw)
        {
            case DateTime date:
                value = date;
                return true;
            case DateTimeOffset offset:
                value = offset.DateTime;
                return true;
            case DateOnly only:
                value = only.ToDateTime(TimeOnly.MinValue);
                return true;
            case string text when DateTime.TryParse(text, ShadcnLocalizer.CurrentCulture, DateTimeStyles.None, out var parsed) ||
                                  DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed):
                value = parsed;
                return true;
            default:
                value = default;
                return false;
        }
    }
}
