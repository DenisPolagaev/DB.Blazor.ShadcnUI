using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Xunit;
using Calendar = DB.Blazor.ShadcnUI.Components.Calendar;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>@key</c> contract of the item collections whose identity has to survive a reorder or
/// a month change: a keyed item keeps its component instance (and with it its DOM node, its focus
/// and its local state), while an unkeyed diff re-binds the new values onto the old instances
/// position by position.
/// </summary>
public class KeysTests : BunitContext
{
    private static readonly CultureInfo EnUs = new("en-US");

    public KeysTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Accordion_KeyedItemsKeepTheirInstanceWhenTheListReorders()
    {
        var cut = Render<Accordion<string>>(parameters => parameters
            .Add(accordion => accordion.Items, new[] { "alpha", "beta", "gamma" })
            .Add(accordion => accordion.ItemTemplate, ItemProbeTemplate));

        var before = cut.FindComponents<ItemProbe>();
        Assert.Equal(new[] { "alpha", "beta", "gamma" }, before.Select(probe => probe.Instance.Born));

        cut.Render(parameters => parameters
            .Add(accordion => accordion.Items, new[] { "gamma", "alpha", "beta" }));

        var after = cut.FindComponents<ItemProbe>();

        // Every probe still renders the value it was created with: the key moved the whole
        // AccordionItem subtree instead of re-binding "gamma" onto the instance born as "alpha".
        Assert.Equal(new[] { "gamma", "alpha", "beta" }, after.Select(probe => probe.Instance.Born));
        Assert.Equal(new[] { "gamma", "alpha", "beta" }, after.Select(probe => probe.Instance.Value));
        Assert.All(before, probe =>
            Assert.Contains(after, candidate => ReferenceEquals(candidate.Instance, probe.Instance)));
    }

    [Fact]
    public void ToggleGroup_KeyedItemsKeepTheirInstanceWhenTheListReorders()
    {
        var cut = Render<ToggleGroup<string>>(parameters => parameters
            .Add(group => group.Items, new[] { "left", "center", "right" })
            .Add(group => group.ItemTemplate, ItemProbeTemplate));

        cut.Render(parameters => parameters
            .Add(group => group.Items, new[] { "right", "left", "center" }));

        var after = cut.FindComponents<ItemProbe>();

        Assert.Equal(new[] { "right", "left", "center" }, after.Select(probe => probe.Instance.Born));
        Assert.Equal(new[] { "right", "left", "center" }, after.Select(probe => probe.Instance.Value));
    }

    [Fact]
    public void Calendar_KeyedDayCellsKeepTheirComponentWhenTheMonthChanges()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Month, new DateOnly(2025, 1, 1))
            .Add(calendar => calendar.Culture, EnUs)
            .Add(calendar => calendar.DayButton, DayProbeTemplate));

        var january = ProbesByDate(cut);

        cut.FindAll("nav button")[1].TriggerEvent("onclick", new MouseEventArgs());

        var february = ProbesByDate(cut);
        var shared = january.Keys.Intersect(february.Keys).ToArray();

        // January's last row (Jan 26 - Feb 1) is also February's first row: every date both grids
        // show is still drawn by the same component instance, so the browser node behind it (and the
        // focus and hover state it carries) is not handed to another date.
        Assert.Contains(new DateOnly(2025, 2, 1), shared);
        Assert.All(shared, date => Assert.Same(january[date], february[date]));
    }

    private static RenderFragment<string> ItemProbeTemplate => value => builder =>
    {
        builder.OpenComponent<ItemProbe>(0);
        builder.AddAttribute(1, nameof(ItemProbe.Value), value);
        builder.CloseComponent();
    };

    private static RenderFragment<CalendarDayButtonContext> DayProbeTemplate => context => builder =>
    {
        builder.OpenComponent<CalendarDayProbe>(0);
        builder.AddAttribute(1, nameof(CalendarDayProbe.Day), context.Day);
        builder.CloseComponent();
    };

    private static Dictionary<DateOnly, CalendarDayProbe> ProbesByDate(IRenderedComponent<Calendar> cut) =>
        cut.FindComponents<CalendarDayProbe>()
            .ToDictionary(probe => probe.Instance.Day.Date, probe => probe.Instance);

    /// <summary>Remembers the value it first rendered, so a reorder reveals positional reuse.</summary>
    public sealed class ItemProbe : ComponentBase
    {
        /// <summary>The current item value.</summary>
        [Parameter]
        public string Value { get; set; } = string.Empty;

        /// <summary>The value the probe was created with.</summary>
        public string Born { get; private set; } = string.Empty;

        /// <inheritdoc />
        protected override void OnInitialized() => Born = Value;

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "data-probe", Value);
            builder.AddContent(2, Born);
            builder.CloseElement();
        }
    }

    /// <summary>Renders the day it receives, so its instance can be tracked across a month change.</summary>
    public sealed class CalendarDayProbe : ComponentBase
    {
        /// <summary>The day being rendered.</summary>
        [Parameter]
        public CalendarDay Day { get; set; } = default!;

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "type", "button");
            builder.AddAttribute(2, "data-day", Day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            builder.AddContent(3, Day.Date.Day);
            builder.CloseElement();
        }
    }
}
