using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the DatePicker/TimePicker parity additions: <c>DisabledDays</c>,
/// <c>DateRender</c>, <c>Inline</c>, <c>Multiple</c>/<c>Values</c>, <c>InitialViewDate</c>,
/// <c>YearRange</c>, custom <c>ParseInput</c>, and the TimePicker inline / OK-button modes. The
/// single-date/single-time defaults are asserted as regressions next to the new modes.
/// </summary>
public class DatePickerAdvancedTests : BunitContext
{
    public DatePickerAdvancedTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IElement Input(IRenderedComponent<DatePicker> cut) =>
        cut.Find("input[data-slot='date-picker-input']");

    private static void Type(IRenderedComponent<DatePicker> cut, string text) =>
        Input(cut).Input(new ChangeEventArgs { Value = text });

    private static void Enter(IRenderedComponent<DatePicker> cut) =>
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

    private static IElement Input(IRenderedComponent<TimePicker> cut) =>
        cut.Find("input[data-slot='time-picker-input']");

    [Fact]
    public void DatePicker_DisabledDaysDisablesOnlyTheMatchingDays()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.DisabledDays, date => date.DayOfWeek == DayOfWeek.Saturday));

        Assert.NotNull(cut.Find("button[data-day='11/21/2026']").GetAttribute("disabled"));
        Assert.Null(cut.Find("button[data-day='11/20/2026']").GetAttribute("disabled"));
    }

    [Fact]
    public void DatePicker_DateRenderAppendsContentToTheDayCell()
    {
        RenderFragment<DateOnly> render = date =>
            builder => builder.AddMarkupContent(0, $"<span data-day-render>{date.Day}</span>");

        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.DateRender, render));

        var content = cut.Find("button[data-day='11/20/2026'] [data-day-render]");
        Assert.Equal("20", content.TextContent);
    }

    [Fact]
    public void DatePicker_InlineRendersTheCalendarWithoutAPopover()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.Inline, true));

        Assert.NotNull(cut.Find("[data-slot='date-picker-inline']"));
        Assert.NotNull(cut.Find("[data-slot='calendar']"));
        Assert.Empty(cut.FindAll("[data-slot='popover-trigger']"));
        Assert.Empty(cut.FindAll("[data-slot='date-picker-trigger']"));

        cut.Find("button[data-day='11/20/2026']").Click();
        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value);
    }

    [Fact]
    public void DatePicker_MultipleTogglesValuesWithoutTouchingTheSingleValue()
    {
        var initial = new List<DateOnly> { new(2026, 11, 10) };
        List<IReadOnlyList<DateOnly>> published = [];

        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Multiple, true)
            .Add(picker => picker.Values, initial)
            .Add(picker => picker.Open, true)
            .Add(picker => picker.ValuesChanged, (IReadOnlyList<DateOnly> values) => published.Add(values)));

        Assert.Null(cut.Instance.Value);
        Assert.Equal("11/10/2026", Input(cut).GetAttribute("value"));
        Assert.NotNull(Input(cut).GetAttribute("readonly"));

        cut.Find("button[data-day='11/20/2026']").Click();

        var values = Assert.Single(published);
        Assert.Contains(new DateOnly(2026, 11, 10), values);
        Assert.Contains(new DateOnly(2026, 11, 20), values);
        Assert.Null(cut.Instance.Value);
    }

    [Fact]
    public void DatePicker_MultipleClearEmitsAnEmptySet()
    {
        List<IReadOnlyList<DateOnly>> published = [];

        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Multiple, true)
            .Add(picker => picker.Values, new List<DateOnly> { new(2026, 11, 10) })
            .Add(picker => picker.ValuesChanged, (IReadOnlyList<DateOnly> values) => published.Add(values)));

        cut.Find("[data-slot='date-picker-clear']").Click();

        Assert.Empty(Assert.Single(published));
    }

    [Fact]
    public void DatePicker_InitialViewDateControlsTheVisibleMonth()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.InitialViewDate, new DateOnly(2025, 3, 1))
            .Add(picker => picker.Inline, true));

        Assert.NotNull(cut.Find("button[data-day='3/15/2025']"));
        Assert.Empty(cut.FindAll("button[data-day='11/15/2026']"));
    }

    [Fact]
    public void DatePicker_YearRangeBoundsTheYearDropdown()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.InitialViewDate, new DateOnly(2021, 5, 1))
            .Add(picker => picker.YearRange, new CalendarYearRange(2020, 2022))
            .Add(picker => picker.Inline, true));

        var years = cut.FindAll("select[aria-label='Choose the Year'] option")
            .Select(option => int.Parse(option.GetAttribute("value")!))
            .ToArray();

        Assert.Equal(new[] { 2020, 2021, 2022 }, years);
    }

    [Fact]
    public void DatePicker_ParseInputOverridesTypedParsing()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.ParseInput, text =>
                string.Equals(text, "tomorrow-ish", StringComparison.OrdinalIgnoreCase)
                    ? new DateTime(2026, 12, 24)
                    : null));

        Type(cut, "tomorrow-ish");
        Enter(cut);

        Assert.Equal(new DateTime(2026, 12, 24), cut.Instance.Value);
        Assert.Equal("12/24/2026", Input(cut).GetAttribute("value"));

        Type(cut, "2026-12-31");
        Enter(cut);
        Assert.Equal(new DateTime(2026, 12, 24), cut.Instance.Value);
        Assert.Equal("12/24/2026", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_DefaultSingleModeStillPublishesTheValueAndNotValues()
    {
        List<DateTime?> values = [];
        List<IReadOnlyList<DateOnly>> sets = [];

        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.ValueChanged, (DateTime? value) => values.Add(value))
            .Add(picker => picker.ValuesChanged, (IReadOnlyList<DateOnly> set) => sets.Add(set)));

        cut.Find("button[data-day='11/20/2026']").Click();

        Assert.Equal(new DateTime(2026, 11, 20), Assert.Single(values));
        Assert.Empty(sets);
        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value);
    }

    [Fact]
    public void TimePicker_InlineRendersTheColumnsWithoutAPopover()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.Inline, true));

        Assert.NotNull(cut.Find("[data-slot='time-picker-inline']"));
        Assert.Equal(2, cut.FindAll("[data-slot='time-picker-column']").Count);
        Assert.Empty(cut.FindAll("[data-slot='popover-trigger']"));
        Assert.Empty(cut.FindAll("[data-slot='time-picker-trigger']"));
    }

    [Fact]
    public void TimePicker_InlineOkButtonPublishesTheDraft()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.Inline, true)
            .Add(picker => picker.ShowTimeOkButton, true));

        cut.Find("[data-slot='time-picker-column'][data-type='hour'] [data-slot='time-picker-option'][data-value='14']").Click();

        Assert.Equal(new TimeOnly(10, 30), cut.Instance.Value);
        Assert.Equal("true", cut.Find("[data-slot='time-picker-column'][data-type='hour'] [data-slot='time-picker-option'][data-value='14']").GetAttribute("aria-selected"));

        cut.Find("[data-slot='time-picker-ok']").Click();

        Assert.Equal(new TimeOnly(14, 30), cut.Instance.Value);
        Assert.Equal("14:30", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void TimePicker_ShowTimeOkButtonDefersThePopoverCommitUntilOk()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.ShowTimeOkButton, true));

        cut.Find("[data-slot='time-picker-column'][data-type='minute'] [data-slot='time-picker-option'][data-value='45']").Click();
        Assert.Equal(new TimeOnly(10, 30), cut.Instance.Value);

        cut.Find("[data-slot='time-picker-ok']").Click();

        Assert.Equal(new TimeOnly(10, 45), cut.Instance.Value);
        Assert.False(cut.Instance.Open);
    }

    [Fact]
    public void TimePicker_DefaultModeAutoCommitsAndHasNoOkButton()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.Open, true));

        Assert.Empty(cut.FindAll("[data-slot='time-picker-ok']"));

        cut.Find("[data-slot='time-picker-column'][data-type='hour'] [data-slot='time-picker-option'][data-value='14']").Click();

        Assert.Equal(new TimeOnly(14, 30), cut.Instance.Value);
    }

    [Fact]
    public void Calendar_YearRangeBoundsTheYearDropdown()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Month, new DateOnly(2021, 5, 1))
            .Add(calendar => calendar.CaptionLayout, CalendarCaptionLayout.Dropdown)
            .Add(calendar => calendar.YearRange, new CalendarYearRange(2019, 2023)));

        var years = cut.FindAll("select[aria-label='Choose the Year'] option")
            .Select(option => int.Parse(option.GetAttribute("value")!))
            .ToArray();

        Assert.Equal(new[] { 2019, 2020, 2021, 2022, 2023 }, years);
    }

    [Fact]
    public void CalendarYearRangeNormalizesInvertedBounds()
    {
        var range = new CalendarYearRange(2030, 2020);

        Assert.Equal(2020, range.Start);
        Assert.Equal(2030, range.End);
    }
}
