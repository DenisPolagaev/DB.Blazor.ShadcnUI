using System.Globalization;
using Calendar = DB.Blazor.ShadcnUI.Components.Calendar;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>Calendar</c> contract: the DayPicker DOM (root slot, grid, cells, nav), the three
/// selection models, the culture-driven week order and week numbers, the dropdown caption and the
/// disabled/limit rules — all without react-day-picker and without JS.
/// </summary>
public class CalendarTests : BunitContext
{
    private static readonly CultureInfo EnUs = new("en-US");
    private static readonly CultureInfo RuRu = new("ru-RU");
    private static readonly DateOnly January2025 = new(2025, 1, 1);

    private IRenderedComponent<Calendar> RenderJanuary(Action<ComponentParameterCollectionBuilder<Calendar>>? configure = null) =>
        Render<Calendar>(parameters =>
        {
            parameters.Add(calendar => calendar.Culture, EnUs);
            parameters.Add(calendar => calendar.Month, January2025);
            configure?.Invoke(parameters);
        });

    private static void Click(IRenderedComponent<Calendar> cut, string dataDay) =>
        cut.Find($"button[data-day='{dataDay}']").TriggerEvent("onclick", new MouseEventArgs());

    [Fact]
    public void Calendar_RendersTheRootSlotAndTheShadcnClasses()
    {
        var cut = RenderJanuary();

        var root = cut.Find("div[data-slot='calendar']");
        Assert.Contains("cn-calendar", root.ClassName);
        Assert.Contains("group/calendar", root.ClassName);
        Assert.Contains("bg-background", root.ClassName);
        Assert.Contains("in-data-[slot=card-content]:bg-transparent", root.ClassName);
        Assert.Contains("in-data-[slot=popover-content]:bg-transparent", root.ClassName);
        Assert.Contains("rdp-root", root.ClassName);
        Assert.Contains("rtl:**:[.rdp-button_next>svg]:rotate-180", root.ClassName);
        Assert.Contains("rtl:**:[.rdp-button_previous>svg]:rotate-180", root.ClassName);

        // One nav for the whole calendar, both arrows are shadcn Buttons (data-slot stays "button").
        var nav = cut.FindAll("nav button");
        Assert.Equal(2, nav.Count);
        Assert.All(nav, button => Assert.Equal("button", button.GetAttribute("data-slot")));
        Assert.All(nav, button => Assert.Equal("ghost", button.GetAttribute("data-variant")));
        Assert.Contains("cn-button-variant-ghost", nav[0].ClassName);
        Assert.Contains("size-(--cell-size)", nav[0].ClassName);
        Assert.Contains("rdp-button_previous", nav[0].ClassName);
        Assert.Contains("rdp-button_next", nav[1].ClassName);

        // The chevrons carry the RTL flip hook of the preset.
        Assert.Contains("cn-rtl-flip", cut.Find("nav button svg").ClassName);
        Assert.Contains("size-4", cut.Find("nav button svg").ClassName);
    }

    [Fact]
    public void Calendar_RendersASundayFirstGridForEnUs()
    {
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.WeekStartsOn, DayOfWeek.Sunday));

        var weekdays = cut.FindAll("th[scope='col']");
        Assert.Equal(7, weekdays.Count);
        Assert.Equal("Sun", weekdays[0].TextContent.Trim());
        Assert.Equal("Mon", weekdays[1].TextContent.Trim());
        Assert.Equal("Sat", weekdays[6].TextContent.Trim());

        // January 2025 starts on a Wednesday: 3 leading days + 31 days => 34 cells => 5 week rows.
        var grid = cut.Find("table[role='grid']");
        Assert.Contains("rdp-month_grid", grid.ClassName);
        Assert.Equal(5, cut.FindAll("tr.rdp-week").Count);

        var days = cut.FindAll("button[data-day]");
        Assert.Equal(35, days.Count);
        Assert.Equal(new DateOnly(2024, 12, 29), DateOnly.Parse(days[0].GetAttribute("data-day")!, EnUs));
        Assert.Equal(new DateOnly(2025, 2, 1), DateOnly.Parse(days[^1].GetAttribute("data-day")!, EnUs));

        Assert.Equal("January 2025", cut.Find(".cn-calendar-caption").TextContent.Trim());
    }

    [Fact]
    public void Calendar_RendersAMondayFirstGridForRuRu()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Culture, RuRu)
            .Add(calendar => calendar.Month, January2025));

        // ru-RU's DateTimeFormat.FirstDayOfWeek is Monday, so the default WeekStartsOn is Monday.
        var weekdays = cut.FindAll("th[scope='col']");
        Assert.Equal(7, weekdays.Count);
        Assert.Equal(RuRu.DateTimeFormat.AbbreviatedDayNames[(int)DayOfWeek.Monday], weekdays[0].TextContent.Trim());
        Assert.NotEqual(RuRu.DateTimeFormat.AbbreviatedDayNames[(int)DayOfWeek.Sunday], weekdays[0].TextContent.Trim());

        // Monday 30 December 2024 leads the January 2025 grid.
        var days = cut.FindAll("button[data-day]");
        Assert.Equal(35, days.Count);
        Assert.Equal("30.12.2024", days[0].GetAttribute("data-day"));

        // Month names come from the culture, day attributes use the culture's short date pattern.
        Assert.Equal("январь 2025", cut.Find(".cn-calendar-caption").TextContent.Trim());
        Assert.Equal("15.01.2025", cut.FindAll("button[data-day]")[16].GetAttribute("data-day"));
    }

    [Fact]
    public void Calendar_SelectedDayRendersDataSelectedSingleAndPrimaryClasses()
    {
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.Selected, new DateOnly(2025, 1, 15)));

        var button = cut.Find("button[data-day='1/15/2025']");
        Assert.Equal("true", button.GetAttribute("data-selected-single"));
        Assert.Equal("false", button.GetAttribute("data-range-start"));
        Assert.Equal("false", button.GetAttribute("data-range-end"));
        Assert.Equal("false", button.GetAttribute("data-range-middle"));
        Assert.Contains("cn-calendar-day-button", button.ClassName);
        Assert.Contains("data-[selected-single=true]:bg-primary", button.ClassName);
        Assert.Contains("data-[selected-single=true]:text-primary-foreground", button.ClassName);

        // The cell carries the gridcell semantics and the `data-selected` hook the tsx styles key off.
        var cell = cut.Find("td[role='gridcell'][aria-selected='true']");
        Assert.Equal("true", cell.GetAttribute("data-selected"));
        Assert.Contains("rdp-selected", cell.ClassName);
        Assert.Contains("group/day", cell.ClassName);
        Assert.Contains("[&:last-child[data-selected=true]_button]:rounded-r-(--cell-radius)", cell.ClassName);
        Assert.Contains("[&:first-child[data-selected=true]_button]:rounded-l-(--cell-radius)", cell.ClassName);

        // Day cells keep the Button slot and are native buttons (Enter/Space activate them for free).
        Assert.Equal("button", cut.Find("button[data-day='1/15/2025']").GetAttribute("data-slot"));
        Assert.Equal("button", cut.Find("button[data-day='1/15/2025']").GetAttribute("type"));
        Assert.Equal("ghost", cut.Find("button[data-day='1/15/2025']").GetAttribute("data-variant"));
        Assert.Equal("icon", cut.Find("button[data-day='1/15/2025']").GetAttribute("data-size"));
    }

    [Fact]
    public void Calendar_ClickingDayRaisesSelectedChangedAndRendersTheSelection()
    {
        DateOnly? selected = null;
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.SelectedChanged, (DateOnly? value) => selected = value));

        Click(cut, "1/10/2025");

        Assert.Equal(new DateOnly(2025, 1, 10), selected);
        Assert.Equal("true", cut.Find("button[data-day='1/10/2025']").GetAttribute("data-selected-single"));
        Assert.Single(cut.FindAll("td[aria-selected='true']"));

        // Clicking the selected day again clears it (DayPicker's required: false default).
        Click(cut, "1/10/2025");

        Assert.Null(selected);
        Assert.Equal("false", cut.Find("button[data-day='1/10/2025']").GetAttribute("data-selected-single"));
    }

    [Fact]
    public void Calendar_MultipleTogglesDates()
    {
        IReadOnlyList<DateOnly> dates = [];
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Mode, CalendarMode.Multiple)
            .Add(calendar => calendar.SelectedDatesChanged, (IReadOnlyList<DateOnly> value) => dates = value));

        Click(cut, "1/6/2025");
        Click(cut, "1/8/2025");

        Assert.Equal(2, dates.Count);
        Assert.Contains(new DateOnly(2025, 1, 6), dates);
        Assert.Contains(new DateOnly(2025, 1, 8), dates);
        Assert.Equal("true", cut.Find("button[data-day='1/6/2025']").GetAttribute("data-selected-single"));
        Assert.Equal("true", cut.Find("button[data-day='1/8/2025']").GetAttribute("data-selected-single"));
        Assert.Equal(2, cut.FindAll("td[aria-selected='true']").Count);
        Assert.Equal("true", cut.Find("table[role='grid']").GetAttribute("aria-multiselectable"));

        Click(cut, "1/6/2025");

        Assert.Single(dates);
        Assert.Equal("false", cut.Find("button[data-day='1/6/2025']").GetAttribute("data-selected-single"));
    }

    [Fact]
    public void Calendar_RangeSetsStartThenEndAndMarksTheMiddleDay()
    {
        var range = new CalendarRange();
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Mode, CalendarMode.Range)
            .Add(calendar => calendar.SelectedRangeChanged, (CalendarRange value) => range = value));

        Click(cut, "1/13/2025");

        Assert.Equal(new DateOnly(2025, 1, 13), range.From);
        Assert.Null(range.To);
        Assert.Equal("true", cut.Find("button[data-day='1/13/2025']").GetAttribute("data-range-start"));
        Assert.Equal("false", cut.Find("button[data-day='1/13/2025']").GetAttribute("data-range-end"));

        Click(cut, "1/20/2025");

        Assert.Equal(new DateOnly(2025, 1, 13), range.From);
        Assert.Equal(new DateOnly(2025, 1, 20), range.To);
        Assert.Equal("true", cut.Find("button[data-day='1/13/2025']").GetAttribute("data-range-start"));
        Assert.Equal("true", cut.Find("button[data-day='1/20/2025']").GetAttribute("data-range-end"));
        Assert.Equal("true", cut.Find("button[data-day='1/15/2025']").GetAttribute("data-range-middle"));

        var middle = cut.Find("td.rdp-range_middle");
        Assert.Contains("rounded-none", middle.ClassName);
        Assert.Equal("1/14/2025", cut.Find("td.rdp-range_middle button").GetAttribute("data-day"));
        Assert.Contains("data-[range-middle=true]:bg-muted", cut.Find("button[data-day='1/14/2025']").ClassName);

        // A third click starts the next range.
        Click(cut, "1/27/2025");

        Assert.Equal(new DateOnly(2025, 1, 27), range.From);
        Assert.Null(range.To);
    }

    [Fact]
    public void Calendar_RangeSwapsTheEndsWhenTheSecondClickIsEarlier()
    {
        var range = new CalendarRange();
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Mode, CalendarMode.Range)
            .Add(calendar => calendar.SelectedRangeChanged, (CalendarRange value) => range = value));

        Click(cut, "1/20/2025");
        Click(cut, "1/13/2025");

        Assert.Equal(new DateOnly(2025, 1, 13), range.From);
        Assert.Equal(new DateOnly(2025, 1, 20), range.To);
        Assert.Equal("true", cut.Find("button[data-day='1/13/2025']").GetAttribute("data-range-start"));
        Assert.Equal("true", cut.Find("button[data-day='1/20/2025']").GetAttribute("data-range-end"));
    }

    [Fact]
    public void Calendar_OutsideDayRendersOutsideClassesAndSelectsItsOwnDate()
    {
        DateOnly? selected = null;
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.SelectedChanged, (DateOnly? value) => selected = value));

        var outside = cut.Find("td.rdp-outside");
        Assert.Contains("text-muted-foreground", outside.ClassName);
        Assert.Contains("aria-selected:text-muted-foreground", outside.ClassName);
        Assert.Equal("12/29/2024", cut.Find("td.rdp-outside button").GetAttribute("data-day"));

        Click(cut, "12/29/2024");

        Assert.Equal(new DateOnly(2024, 12, 29), selected);
        Assert.Equal("true", cut.Find("button[data-day='12/29/2024']").GetAttribute("data-selected-single"));
    }

    [Fact]
    public void Calendar_ShowOutsideDaysFalseHidesThemAndTheyDoNotSelect()
    {
        var fired = false;
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.ShowOutsideDays, false)
            .Add(calendar => calendar.SelectedChanged, (DateOnly? _) => fired = true));

        var hidden = cut.Find("td.rdp-hidden button");
        Assert.True(hidden.HasAttribute("disabled"));
        Assert.Contains("invisible", cut.Find("td.rdp-hidden").ClassName);

        hidden.TriggerEvent("onclick", new MouseEventArgs());

        Assert.False(fired);
    }

    [Fact]
    public void Calendar_DisabledDaysAreNotSelectableAndDoNotFire()
    {
        DateOnly? selected = null;
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.DisabledDays, (DateOnly day) => day.Day == 10)
            .Add(calendar => calendar.SelectedChanged, (DateOnly? value) => selected = value));

        var button = cut.Find("button[data-day='1/10/2025']");
        Assert.True(button.HasAttribute("disabled"));
        Assert.Equal("true", button.GetAttribute("aria-disabled"));
        Assert.Equal("-1", button.GetAttribute("tabindex"));

        var cell = cut.Find("td.rdp-disabled");
        Assert.Contains("text-muted-foreground", cell.ClassName);
        Assert.Contains("opacity-50", cell.ClassName);
        Assert.Equal("1/10/2025", cut.Find("td.rdp-disabled button").GetAttribute("data-day"));

        button.TriggerEvent("onclick", new MouseEventArgs());

        Assert.Null(selected);
        Assert.Equal("false", button.GetAttribute("data-selected-single"));
    }

    [Fact]
    public void Calendar_RechecksPredicateModifiersAfterParentRender()
    {
        var disableTenth = false;
        Func<DateOnly, bool> predicate = day => disableTenth && day.Day == 10;
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.DisabledDays, predicate));
        var button = cut.Find("button[data-day='1/10/2025']");

        Assert.False(button.HasAttribute("disabled"));

        disableTenth = true;
        cut.Render(parameters => parameters.Add(calendar => calendar.DisabledDays, predicate));

        Assert.True(cut.Find("button[data-day='1/10/2025']").HasAttribute("disabled"));
    }

    [Fact]
    public void Calendar_ArrowsMoveTheMonthAndRespectTheDateBounds()
    {
        var months = new List<DateOnly>();
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Culture, EnUs)
            .Add(calendar => calendar.Month, January2025)
            .Add(calendar => calendar.FromDate, new DateOnly(2025, 1, 1))
            .Add(calendar => calendar.ToDate, new DateOnly(2025, 3, 31))
            .Add(calendar => calendar.MonthChanged, (DateOnly? value) => months.Add(value.GetValueOrDefault())));

        Assert.Equal("true", cut.FindAll("nav button")[0].GetAttribute("aria-disabled"));
        Assert.Null(cut.FindAll("nav button")[1].GetAttribute("aria-disabled"));

        cut.FindAll("nav button")[1].TriggerEvent("onclick", new MouseEventArgs());
        Assert.Equal("February 2025", cut.Find(".cn-calendar-caption").TextContent.Trim());

        cut.FindAll("nav button")[1].TriggerEvent("onclick", new MouseEventArgs());
        Assert.Equal("March 2025", cut.Find(".cn-calendar-caption").TextContent.Trim());

        // March is the last month the upper bound allows.
        Assert.Equal("true", cut.FindAll("nav button")[1].GetAttribute("aria-disabled"));
        cut.FindAll("nav button")[1].TriggerEvent("onclick", new MouseEventArgs());
        Assert.Equal("March 2025", cut.Find(".cn-calendar-caption").TextContent.Trim());

        cut.FindAll("nav button")[0].TriggerEvent("onclick", new MouseEventArgs());
        Assert.Equal("February 2025", cut.Find(".cn-calendar-caption").TextContent.Trim());

        Assert.Equal(new[] { new DateOnly(2025, 2, 1), new DateOnly(2025, 3, 1), new DateOnly(2025, 2, 1) }, months);
    }

    [Fact]
    public void Calendar_CaptionDropdownRendersMonthAndYearSelectsAndChangesTheMonth()
    {
        var months = new List<DateOnly>();
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.CaptionLayout, CalendarCaptionLayout.Dropdown)
            .Add(calendar => calendar.MonthChanged, (DateOnly? value) => months.Add(value.GetValueOrDefault())));

        var selects = cut.FindAll("select");
        Assert.Equal(2, selects.Count);
        Assert.Equal(2, cut.FindAll(".cn-calendar-dropdown-root").Count);
        Assert.Contains("cn-calendar-dropdown-root", cut.FindAll(".cn-calendar-dropdown-root")[0].ClassName);
        Assert.Contains("bg-popover", selects[0].ClassName);
        Assert.Contains("opacity-0", selects[0].ClassName);
        Assert.Equal("Choose the Month", selects[0].GetAttribute("aria-label"));
        Assert.Equal("Choose the Year", selects[1].GetAttribute("aria-label"));
        Assert.Equal(
            "Wednesday, January 1, 2025",
            cut.Find("button[data-date='2025-01-01']").GetAttribute("aria-label"));

        // The dropdown label uses the tsx's `formatMonthDropdown` (short month names).
        Assert.Equal("Jan", cut.Find("select option").TextContent.Trim());
        Assert.Equal("Jan", cut.FindAll(".cn-calendar-caption-label")[0].TextContent.Trim());
        Assert.Equal("2025", cut.FindAll(".cn-calendar-caption-label")[1].TextContent.Trim());

        cut.FindAll("select")[0].TriggerEvent("onchange", new ChangeEventArgs { Value = "5" });

        Assert.Equal("Jun", cut.FindAll(".cn-calendar-caption-label")[0].TextContent.Trim());
        Assert.Equal(new DateOnly(2025, 6, 1), months[0]);
        Assert.Equal("6/1/2025", cut.Find("button[data-day]").GetAttribute("data-day"));

        cut.FindAll("select")[1].TriggerEvent("onchange", new ChangeEventArgs { Value = "2026" });

        Assert.Equal("2026", cut.FindAll(".cn-calendar-caption-label")[1].TextContent.Trim());
        Assert.Equal(new DateOnly(2026, 6, 1), months[1]);
    }

    [Fact]
    public void Calendar_ShowWeekNumberRendersIsoWeekNumbers()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Culture, RuRu)
            .Add(calendar => calendar.Month, January2025)
            .Add(calendar => calendar.ShowWeekNumber, true));

        Assert.Single(cut.FindAll("th.rdp-week_number_header"));
        Assert.NotNull(cut.Find("th.rdp-week_number_header"));
        Assert.Contains("w-(--cell-size)", cut.Find("th.rdp-week_number_header").ClassName);

        // Monday 30 December 2024 opens ISO week 1 of 2025; January 2025 spans five ISO weeks.
        var numbers = cut.FindAll("td.rdp-week_number").Select(cell => cell.TextContent.Trim()).ToArray();
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, numbers);

        // The week-number column shifts the first/last rounding rule of the day class.
        var day = cut.Find("td.rdp-day");
        Assert.Contains("[&:nth-child(2)[data-selected=true]_button]:rounded-l-(--cell-radius)", day.ClassName);
        Assert.DoesNotContain("[&:first-child[data-selected=true]_button]:rounded-l-(--cell-radius)", day.ClassName);
    }

    [Fact]
    public void Calendar_NumberOfMonthsRendersTwoGridsSideBySide()
    {
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.NumberOfMonths, 2));

        Assert.Equal(2, cut.FindAll("table[role='grid']").Count);
        Assert.Equal(2, cut.FindAll("nav button").Count);
        Assert.Contains("md:flex-row", cut.Find(".rdp-months").ClassName);
        Assert.Equal(70, cut.FindAll("td.rdp-day").Count);

        var captions = cut.FindAll(".cn-calendar-caption").Select(caption => caption.TextContent.Trim()).ToArray();
        Assert.Equal(new[] { "January 2025", "February 2025" }, captions);
    }

    [Fact]
    public void Calendar_NumberOfMonthsRendersThreeGrids()
    {
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.NumberOfMonths, 3));

        Assert.Equal(3, cut.FindAll("table[role='grid']").Count);
        var captions = cut.FindAll(".cn-calendar-caption").Select(caption => caption.TextContent.Trim()).ToArray();
        Assert.Equal(new[] { "January 2025", "February 2025", "March 2025" }, captions);
    }

    [Fact]
    public void Calendar_HideWeekdaysVisuallyHidesTheHeaderButKeepsTheColumnNames()
    {
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.HideWeekdays, true));

        Assert.Equal("true", cut.Find("div[data-slot='calendar']").GetAttribute("data-hide-weekdays"));
        var header = cut.Find("thead");
        Assert.Contains("sr-only", header.ClassName);
        Assert.Equal(7, header.QuerySelectorAll("th[scope='col']").Length);
        Assert.Equal(35, cut.FindAll("td.rdp-day").Count);
    }

    [Fact]
    public void Calendar_ReverseMonthsOrdersTheWindowDescendingAndKeepsDropdownPicksInTheirColumn()
    {
        var months = new List<DateOnly>();
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.NumberOfMonths, 3)
            .Add(calendar => calendar.ReverseMonths, true)
            .Add(calendar => calendar.CaptionLayout, CalendarCaptionLayout.Dropdown)
            .Add(calendar => calendar.MonthChanged, (DateOnly? value) => months.Add(value.GetValueOrDefault())));

        Assert.Equal("true", cut.Find("div[data-slot='calendar']").GetAttribute("data-reverse-months"));
        var captionLabels = cut.FindAll(".cn-calendar-caption-label").Select(label => label.TextContent.Trim()).ToArray();
        Assert.Equal(new[] { "Mar", "2025", "Feb", "2025", "Jan", "2025" }, captionLabels);

        // Picking May in the first (latest) column keeps May in that column: the anchor becomes March.
        cut.FindAll("select")[0].TriggerEvent("onchange", new ChangeEventArgs { Value = "4" });

        Assert.Equal(new DateOnly(2025, 3, 1), months[0]);
        var updated = cut.FindAll(".cn-calendar-caption-label").Select(label => label.TextContent.Trim()).ToArray();
        Assert.Equal(new[] { "May", "2025", "Apr", "2025", "Mar", "2025" }, updated);
    }

    [Fact]
    public void Calendar_DirRtlMirrorsTheArrowKeys()
    {
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Dir, "rtl")
            .Add(calendar => calendar.Selected, new DateOnly(2025, 1, 15)));

        Assert.Equal("rtl", cut.Find("div[data-slot='calendar']").GetAttribute("dir"));
        Assert.Equal("0", cut.Find("button[data-day='1/15/2025']").GetAttribute("tabindex"));

        cut.Find("button[data-day='1/15/2025']").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowLeft" });
        Assert.Equal("0", cut.Find("button[data-day='1/16/2025']").GetAttribute("tabindex"));

        cut.Find("button[data-day='1/16/2025']").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Equal("0", cut.Find("button[data-day='1/15/2025']").GetAttribute("tabindex"));
    }

    [Fact]
    public void Calendar_PersianSystemUsesJalaliMonthsAndDayNumbers()
    {
        // 2025-03-21 is 1 Farvardin 1404 (Nowruz).
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Culture, EnUs)
            .Add(calendar => calendar.Month, new DateOnly(2025, 3, 21))
            .Add(calendar => calendar.CalendarSystem, CalendarSystem.Persian));

        Assert.Equal("persian", cut.Find("div[data-slot='calendar']").GetAttribute("data-calendar-system"));
        Assert.Equal("فروردین 1404", cut.Find(".cn-calendar-caption").TextContent.Trim());
        Assert.Contains("1", cut.Find("button[data-date='2025-03-21']").TextContent);
        Assert.Contains("rdp-outside", cut.Find("button[data-date='2025-03-20']").ParentElement!.ClassName);
        Assert.Contains("31", cut.Find("button[data-date='2025-04-20']").TextContent);
        Assert.Contains("rdp-outside", cut.Find("button[data-date='2025-04-21']").ParentElement!.ClassName);
    }

    [Fact]
    public void Calendar_DayContentAppendsCustomMarkupToEveryDay()
    {
        var cut = RenderJanuary(parameters => parameters.Add(
            calendar => calendar.DayContent,
            (CalendarDay day) => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddContent(1, day.Date.Day % 2 == 0 ? "$120" : "$100");
                builder.CloseElement();
            }));

        var button = cut.Find("button[data-day='1/14/2025']");
        Assert.Contains("14", button.TextContent);
        Assert.Contains("$120", button.TextContent);
        Assert.DoesNotContain("$100", button.TextContent);
        Assert.Contains("$100", cut.Find("button[data-day='1/15/2025']").TextContent);
    }

    [Fact]
    public void Calendar_MonthDropdownFormatFormatsTheCaptionAndOptions()
    {
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.CaptionLayout, CalendarCaptionLayout.Dropdown)
            .Add(calendar => calendar.MonthDropdownFormat, (DateOnly month) => month.ToString("MMMM", EnUs)));

        Assert.Equal("January", cut.FindAll(".cn-calendar-caption-label")[0].TextContent.Trim());
        Assert.Equal("January", cut.Find("select option").TextContent.Trim());
    }

    [Fact]
    public void Calendar_KeyboardMovesTheRovingTabIndexAndTheMonth()
    {
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Selected, new DateOnly(2025, 1, 15)));

        Assert.Equal("0", cut.Find("button[data-day='1/15/2025']").GetAttribute("tabindex"));
        Assert.Equal("-1", cut.Find("button[data-day='1/16/2025']").GetAttribute("tabindex"));

        cut.Find("button[data-day='1/15/2025']").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.Equal("-1", cut.Find("button[data-day='1/15/2025']").GetAttribute("tabindex"));
        Assert.Equal("0", cut.Find("button[data-day='1/16/2025']").GetAttribute("tabindex"));
        Assert.Contains("rdp-focused", cut.Find("td[role='gridcell'].rdp-focused").ClassName);

        // Home goes to the first day of the week (Sunday for en-US).
        cut.Find("button[data-day='1/16/2025']").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Home" });
        Assert.Equal("0", cut.Find("button[data-day='1/12/2025']").GetAttribute("tabindex"));

        // PageDown moves a month and keeps the roving tab stop inside the new grid.
        cut.Find("button[data-day='1/12/2025']").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "PageDown" });
        Assert.Equal("February 2025", cut.Find(".cn-calendar-caption").TextContent.Trim());
        Assert.Equal("0", cut.Find("button[data-day='2/12/2025']").GetAttribute("tabindex"));
    }

    [Fact]
    public void Calendar_ShiftArrowExtendsTheRange()
    {
        var range = new CalendarRange();
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Mode, CalendarMode.Range)
            .Add(calendar => calendar.SelectedRangeChanged, (CalendarRange value) => range = value));

        Click(cut, "1/13/2025");
        cut.Find("button[data-day='1/13/2025']").TriggerEvent("onkeydown", new KeyboardEventArgs
        {
            Key = "ArrowRight",
            ShiftKey = true,
        });

        Assert.Equal(new DateOnly(2025, 1, 13), range.From);
        Assert.Equal(new DateOnly(2025, 1, 14), range.To);
        Assert.Equal("true", cut.Find("button[data-day='1/14/2025']").GetAttribute("data-range-end"));

        cut.Find("button[data-day='1/13/2025']").TriggerEvent("onkeydown", new KeyboardEventArgs
        {
            Key = "ArrowDown",
            ShiftKey = true,
        });

        Assert.Equal(new DateOnly(2025, 1, 13), range.From);
        Assert.Equal(new DateOnly(2025, 1, 21), range.To);
    }

    [Fact]
    public void Calendar_HoverPreviewsThePendingRangeMiddle()
    {
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Mode, CalendarMode.Range)
            .Add(calendar => calendar.SelectedRange, new CalendarRange(new DateOnly(2025, 1, 13), null)));

        cut.Find("button[data-day='1/20/2025']").TriggerEvent("onmouseenter", new MouseEventArgs());

        Assert.Equal("true", cut.Find("button[data-day='1/15/2025']").GetAttribute("data-range-middle"));
        Assert.Equal("true", cut.Find("button[data-day='1/20/2025']").GetAttribute("data-range-end"));

        cut.Find("table[role='grid']").TriggerEvent("onmouseleave", new MouseEventArgs());

        Assert.Equal("false", cut.Find("button[data-day='1/15/2025']").GetAttribute("data-range-middle"));
    }

    [Fact]
    public void Calendar_DefaultMonthAndDefaultSelectedDriveAnUncontrolledCalendar()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Culture, EnUs)
            .Add(calendar => calendar.DefaultMonth, new DateOnly(2024, 12, 1))
            .Add(calendar => calendar.DefaultSelected, new DateOnly(2024, 12, 24)));

        Assert.Equal("December 2024", cut.Find(".cn-calendar-caption").TextContent.Trim());
        Assert.Equal("true", cut.Find("button[data-day='12/24/2024']").GetAttribute("data-selected-single"));
    }

    [Fact]
    public void Calendar_MarksTodayWithAriaCurrent()
    {
        var cut = Render<Calendar>(parameters => parameters.Add(calendar => calendar.Culture, EnUs));

        Assert.Single(cut.FindAll("td[aria-current='date']"));
        Assert.Single(cut.FindAll("button[aria-current='date']"));
        Assert.Contains("rdp-today", cut.Find("td.rdp-today").ClassName);
        Assert.Contains("bg-muted", cut.Find("td.rdp-today").ClassName);
        Assert.Equal(
            DateOnly.FromDateTime(DateTime.Today).ToString("d", EnUs),
            cut.Find("button[aria-current='date']").GetAttribute("data-day"));
    }

    [Fact]
    public void Calendar_PredicateModifierDecoratesTheDayCell()
    {
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.Modifiers, new[]
        {
            new CalendarModifier("booked", day => day.Day is 10 or 11)
            {
                Class = "[&>button]:line-through opacity-100",
                Style = "color: rgb(255, 0, 0)",
                DataAttributes = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["data-booked"] = "true",
                },
            },
        }));

        var cell = cut.Find("button[data-day='1/10/2025']").ParentElement!;
        Assert.Contains("[&>button]:line-through", cell.ClassName);
        Assert.Contains("opacity-100", cell.ClassName);
        Assert.Equal("color: rgb(255, 0, 0)", cell.GetAttribute("style"));
        Assert.Equal("true", cell.GetAttribute("data-booked"));

        var other = cut.Find("button[data-day='1/12/2025']").ParentElement!;
        Assert.DoesNotContain("[&>button]:line-through", other.ClassName);
        Assert.Null(other.GetAttribute("style"));
        Assert.Null(other.GetAttribute("data-booked"));
    }

    [Fact]
    public void Calendar_DateListModifierMatchesExactlyTheListedDays()
    {
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.Modifiers, new[]
        {
            new CalendarModifier("booked", new[]
            {
                new DateOnly(2025, 1, 6),
                new DateOnly(2025, 1, 8),
            })
            {
                Class = "booked-day",
            },
        }));

        Assert.Contains("booked-day", cut.Find("button[data-day='1/6/2025']").ParentElement!.ClassName);
        Assert.Contains("booked-day", cut.Find("button[data-day='1/8/2025']").ParentElement!.ClassName);
        Assert.DoesNotContain("booked-day", cut.Find("button[data-day='1/7/2025']").ParentElement!.ClassName);
    }

    [Fact]
    public void Calendar_DayContentTemplateAppendsToTheDayNumber()
    {
        var cut = RenderJanuary(parameters => parameters.Add(
            calendar => calendar.DayContent,
            (RenderFragment<CalendarDay>)(day => builder =>
                builder.AddContent(0, $"${(day.Date.Day % 2 == 0 ? 120 : 100)}"))));

        Assert.Equal("10$120", cut.Find("button[data-day='1/10/2025']").TextContent.Trim());
        Assert.Equal("11$100", cut.Find("button[data-day='1/11/2025']").TextContent.Trim());
    }

    [Fact]
    public void Calendar_DayContentSeesTheActiveModifierNames()
    {
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Selected, new DateOnly(2025, 1, 10))
            .Add(calendar => calendar.Modifiers, new[]
            {
                new CalendarModifier("booked", day => day.Day == 10),
            })
            .Add(calendar => calendar.DayContent, (RenderFragment<CalendarDay>)(day =>
                builder => builder.AddContent(0, string.Join(",", day.Modifiers)))));

        var text = cut.Find("button[data-day='1/10/2025']").TextContent;
        Assert.Contains("selected", text);
        Assert.Contains("focused", text);
        Assert.Contains("booked", text);
        Assert.DoesNotContain("outside", text);
    }

    [Fact]
    public void Calendar_DayButtonTemplateKeepsTheSelectionWiring()
    {
        DateOnly? selected = null;
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.DayButton, (RenderFragment<CalendarDayButtonContext>)(day => builder =>
            {
                builder.OpenComponent<Button>(0);
                builder.AddAttribute(1, "Variant", ButtonVariant.Ghost);
                builder.AddAttribute(2, "Size", ButtonSize.Icon);
                builder.AddAttribute(3, "Class", day.Class);
                builder.AddAttribute(4, "Disabled", day.Disabled);
                builder.AddAttribute(5, "OnClick", day.OnClick);
                builder.AddMultipleAttributes(6, day.Attributes);
                builder.AddAttribute(7, "ChildContent", (RenderFragment)(content =>
                    content.AddContent(0, $"custom {day.Text}")));
                builder.CloseComponent();
            }))
            .Add(calendar => calendar.SelectedChanged, (DateOnly? value) => selected = value));

        Assert.Equal("custom 10", cut.Find("button[data-day='1/10/2025']").TextContent.Trim());

        cut.Find("button[data-day='1/10/2025']").TriggerEvent("onclick", new MouseEventArgs());

        Assert.Equal(new DateOnly(2025, 1, 10), selected);
        Assert.Equal("true", cut.Find("button[data-day='1/10/2025']").GetAttribute("data-selected-single"));
    }

    [Fact]
    public void Calendar_MonthCaptionTemplateReplacesTheCaption()
    {
        var cut = RenderJanuary(parameters => parameters.Add(
            calendar => calendar.MonthCaption,
            (RenderFragment<CalendarMonth>)(month => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-caption");
                builder.AddAttribute(2, "id", month.CaptionId);
                builder.AddContent(3, $"{month.Label} #{month.DisplayIndex}");
                builder.CloseElement();
            })));

        Assert.Equal("January 2025 #0", cut.Find(".custom-caption").TextContent.Trim());
        Assert.Empty(cut.FindAll(".cn-calendar-caption"));
    }

    [Fact]
    public void Calendar_ChevronTemplateReplacesTheNavigationIcons()
    {
        var cut = RenderJanuary(parameters => parameters.Add(
            calendar => calendar.Chevron,
            (RenderFragment<CalendarChevronOrientation>)(orientation => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-chevron");
                builder.AddContent(2, orientation.ToString());
                builder.CloseElement();
            })));

        var chevrons = cut.FindAll(".custom-chevron");
        Assert.Equal(2, chevrons.Count);
        Assert.Equal("Left", chevrons[0].TextContent);
        Assert.Equal("Right", chevrons[1].TextContent);
    }

    [Fact]
    public void Calendar_ChevronTemplateAlsoReplacesTheDropdownIcons()
    {
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.CaptionLayout, CalendarCaptionLayout.Dropdown)
            .Add(calendar => calendar.Chevron, (RenderFragment<CalendarChevronOrientation>)(orientation =>
                builder => builder.AddContent(0, orientation.ToString()))));

        Assert.Equal(2, cut.FindAll(".cn-calendar-caption-label")
            .Select(label => label.TextContent.Trim())
            .Count(text => text.Contains("Down", StringComparison.Ordinal)));
    }

    [Fact]
    public void Calendar_WeekNumberTemplateReplacesTheCellContent()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Culture, RuRu)
            .Add(calendar => calendar.Month, January2025)
            .Add(calendar => calendar.ShowWeekNumber, true)
            .Add(calendar => calendar.WeekNumber, (RenderFragment<CalendarWeekNumber>)(week =>
                builder => builder.AddContent(0, $"W{week.Number:00}"))));

        var numbers = cut.FindAll("td.rdp-week_number .flex")
            .Select(cell => cell.TextContent.Trim())
            .ToArray();
        Assert.Equal(new[] { "W01", "W02", "W03", "W04", "W05" }, numbers);
    }

    [Fact]
    public void Calendar_FormattersDriveDayCaptionDropdownWeekdayYearAndWeekNumberLabels()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Culture, EnUs)
            .Add(calendar => calendar.Month, January2025)
            .Add(calendar => calendar.CaptionLayout, CalendarCaptionLayout.Dropdown)
            .Add(calendar => calendar.ShowWeekNumber, true)
            .Add(calendar => calendar.FormatDay, (DateOnly day) => $"D{day.Day}")
            .Add(calendar => calendar.FormatCaption, (DateOnly month) => month.ToString("MM/yyyy", CultureInfo.InvariantCulture))
            .Add(calendar => calendar.FormatMonthDropdown, (DateOnly month) => month.ToString("MMMM", CultureInfo.InvariantCulture))
            .Add(calendar => calendar.FormatWeekdayName, (DayOfWeek day) => day.ToString()[..2].ToUpperInvariant())
            .Add(calendar => calendar.FormatYearDropdown, (int year) => $"Y{year}")
            .Add(calendar => calendar.FormatWeekNumber, (int number) => $"W{number:00}"));

        Assert.Equal("D1", cut.Find("button[data-day='1/1/2025']").TextContent.Trim());
        Assert.Equal("January", cut.FindAll(".cn-calendar-caption-label")[0].TextContent.Trim());
        Assert.Equal("January", cut.Find("select option").TextContent.Trim());
        Assert.Equal("Y2025", cut.FindAll(".cn-calendar-caption-label")[1].TextContent.Trim());
        Assert.Contains("Y2025", cut.FindAll("select")[1].TextContent);
        Assert.Equal("WE", cut.FindAll("th[scope='col']")[3].TextContent.Trim());
        // Sunday-first January 2025 opens on 29 December 2024, ISO week 52.
        Assert.Equal("W52", cut.Find("td.rdp-week_number .flex").TextContent.Trim());
    }

    [Fact]
    public void Calendar_RootCarriesTheDayPickerModeAttributes()
    {
        var cut = RenderJanuary(parameters => parameters
            .Add(calendar => calendar.Mode, CalendarMode.Range)
            .Add(calendar => calendar.NumberOfMonths, 2)
            .Add(calendar => calendar.ShowWeekNumber, true));

        var root = cut.Find("div[data-slot='calendar']");
        Assert.Equal("range", root.GetAttribute("data-mode"));
        Assert.Equal("true", root.GetAttribute("data-multiple-months"));
        Assert.Equal("true", root.GetAttribute("data-week-numbers"));
        Assert.Equal("en-US", root.GetAttribute("lang"));
    }

    [Fact]
    public void Calendar_DefaultFormatterCaptionStillRendersForASelectedTemplate()
    {
        // A predicate modifier with no class/style/data attributes is allowed and inert.
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.Modifiers, new[]
        {
            new CalendarModifier("odd", day => day.Day % 2 == 1),
        }));

        Assert.Equal("January 2025", cut.Find(".cn-calendar-caption").TextContent.Trim());
        Assert.False(cut.Find("button[data-day='1/1/2025']").ParentElement!.HasAttribute("data-odd"));
    }

    [Fact]
    public void Calendar_ConsumerClassMergesWithTheRootClasses()
    {
        var cut = RenderJanuary(parameters => parameters.Add(calendar => calendar.Class, "rounded-lg border"));

        var tokens = cut.Find("div[data-slot='calendar']").ClassName!.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("rounded-lg", tokens);
        Assert.Contains("border", tokens);
        Assert.Contains("cn-calendar", tokens);
        Assert.Contains("w-fit", tokens);
    }
}
