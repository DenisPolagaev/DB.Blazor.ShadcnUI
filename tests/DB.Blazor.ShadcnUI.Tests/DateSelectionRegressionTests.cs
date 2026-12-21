using System.Globalization;
using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;
using Calendar = DB.Blazor.ShadcnUI.Components.Calendar;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Regression coverage for the date-picker audit: keyboard navigation at bounds/month edges,
/// controlled range pending state, inverted bounds, range time publishing, TimePicker period
/// keyboard/controlled open, null clearing, and the Range/DatePicker parity additions.
/// </summary>
public class DateSelectionRegressionTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public DateSelectionRegressionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IElement Input<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : IComponent =>
        cut.Find("input[data-slot='date-picker-input']");

    private static void Type<TComponent>(IRenderedComponent<TComponent> cut, string text)
        where TComponent : IComponent =>
        Input(cut).Input(new ChangeEventArgs { Value = text });

    private static void Enter<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : IComponent =>
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

    private static void OpenRangePicker(IRenderedComponent<DateRangePicker> cut) =>
        cut.Find("[data-slot='date-picker-trigger']").Click();

    [Fact]
    public void Calendar_ArrowLeftAtFromDateKeepsFocusOnBoundary()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(c => c.Culture, English)
            .Add(c => c.Month, new DateOnly(2025, 1, 1))
            .Add(c => c.Selected, new DateOnly(2025, 1, 20))
            .Add(c => c.FromDate, new DateOnly(2025, 1, 10)));

        for (var i = 0; i < 10; i++)
        {
            cut.Find("button[data-day='1/20/2025']")
                .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowLeft" });
        }

        Assert.Equal("0", cut.Find("button[data-day='1/10/2025']").GetAttribute("tabindex"));

        cut.Find("button[data-day='1/10/2025']")
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowLeft" });

        Assert.Equal("0", cut.Find("button[data-day='1/10/2025']").GetAttribute("tabindex"));
        Assert.Equal("-1", cut.Find("button[data-day='1/20/2025']").GetAttribute("tabindex"));
    }

    [Fact]
    public void Calendar_ArrowRightAtToDateKeepsFocusOnBoundary()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(c => c.Culture, English)
            .Add(c => c.Month, new DateOnly(2025, 1, 1))
            .Add(c => c.Selected, new DateOnly(2025, 1, 10))
            .Add(c => c.ToDate, new DateOnly(2025, 1, 20)));

        for (var i = 0; i < 10; i++)
        {
            cut.Find("button[data-day='1/10/2025']")
                .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });
        }

        cut.Find("button[data-day='1/20/2025']")
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.Equal("0", cut.Find("button[data-day='1/20/2025']").GetAttribute("tabindex"));
    }

    [Fact]
    public void Calendar_ArrowLeftCrossesMonthBoundaryWhenOutsideDaysAreHidden()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(c => c.Culture, English)
            .Add(c => c.Month, new DateOnly(2025, 1, 1))
            .Add(c => c.Selected, new DateOnly(2025, 1, 1))
            .Add(c => c.ShowOutsideDays, false));

        cut.Find("button[data-day='1/1/2025']")
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowLeft" });

        Assert.Equal("December 2024", cut.Find(".cn-calendar-caption").TextContent.Trim());
        Assert.Equal("0", cut.Find("button[data-day='12/31/2024']").GetAttribute("tabindex"));
    }

    [Fact]
    public void Calendar_SecondMonthDropdownKeepsThePickedMonthInItsColumn()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(c => c.Culture, English)
            .Add(c => c.Month, new DateOnly(2025, 1, 1))
            .Add(c => c.NumberOfMonths, 2)
            .Add(c => c.CaptionLayout, CalendarCaptionLayout.Dropdown));

        var selects = cut.FindAll("select");
        Assert.Equal(4, selects.Count);
        selects[3].TriggerEvent("onchange", new ChangeEventArgs { Value = "2026" });

        Assert.NotNull(cut.Find("button[data-date='2026-01-01']"));
        Assert.NotEmpty(cut.FindAll("button[data-date='2026-02-01']"));
    }

    [Fact]
    public void DateRangePicker_InvertedMinMaxIsSwappedForCalendarAndTypedValues()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Min, new DateTime(2026, 11, 20))
            .Add(p => p.Max, new DateTime(2026, 11, 10))
            .Add(p => p.InitialViewDate, new DateOnly(2026, 11, 1))
            .Add(p => p.Open, true));

        Assert.Null(cut.Find("button[data-day='11/15/2026']").GetAttribute("disabled"));

        Type(cut, "2026-11-01 - 2026-11-25");
        Enter(cut);

        Assert.Equal(new DateTime(2026, 11, 10), cut.Instance.Value!.Start);
        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value!.End);
    }

    [Fact]
    public void DateRangePicker_CancelledFirstClickRestoresTheCommittedRange()
    {
        var values = new List<DateRange?>();
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Value, new DateRange(new DateTime(2026, 11, 10), new DateTime(2026, 11, 20)))
            .Add(p => p.ValueChanged, (DateRange? value) => values.Add(value)));

        OpenRangePicker(cut);
        cut.Find("button[data-day='11/12/2026']").Click();
        Assert.Empty(values);

        // Close through the popover callback (Escape/outside-click/trigger path).
        OpenRangePicker(cut);
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='date-picker-content']")),
            TimeSpan.FromMilliseconds(900));

        cut.Render(parameters => parameters.Add(picker => picker.Open, true));

        Assert.Equal("false", cut.Find("button[data-day='11/12/2026']").GetAttribute("data-range-start"));
        Assert.Equal("false", cut.Find("button[data-day='11/12/2026']").GetAttribute("data-range-start"));
        Assert.Equal("true", cut.Find("button[data-day='11/10/2026']").GetAttribute("data-range-start"));
        Assert.Equal("true", cut.Find("button[data-day='11/20/2026']").GetAttribute("data-range-end"));
    }

    [Fact]
    public void DateRangePicker_StartOnlyRangePublishesStartTimeChanges()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Value, new DateRange(new DateTime(2026, 11, 10, 9, 0, 0), null))
            .Add(p => p.Open, true)
            .Add(p => p.ShowTime, true));

        var start = cut.FindAll("input[data-slot='time-picker-input']")[0];
        start.Input(new ChangeEventArgs { Value = "10:15" });
        start.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new DateTime(2026, 11, 10, 10, 15, 0), cut.Instance.Value!.Start);
        Assert.Null(cut.Instance.Value!.End);
        Assert.Equal("11/10/2026 10:15", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DateRangePicker_SameDayTimeEditKeepsBothRowsChronological()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Value, new DateRange(
                new DateTime(2026, 11, 10, 9, 0, 0),
                new DateTime(2026, 11, 10, 17, 0, 0)))
            .Add(p => p.Open, true)
            .Add(p => p.ShowTime, true));

        var start = cut.FindAll("input[data-slot='time-picker-input']")[0];
        start.Input(new ChangeEventArgs { Value = "18:00" });
        start.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new DateTime(2026, 11, 10, 18, 0, 0), cut.Instance.Value!.Start);
        Assert.Equal(new DateTime(2026, 11, 10, 18, 0, 0), cut.Instance.Value!.End);
    }

    [Fact]
    public void DateRangePicker_SecondsStepAppliesToBothTimeRows()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Open, true)
            .Add(p => p.ShowTime, true)
            .Add(p => p.ShowSeconds, true)
            .Add(p => p.SecondsStep, 15));

        cut.FindAll("[data-slot='time-picker-trigger']")[0].ParentElement!.Click();

        var options = cut.FindAll(
            "[data-slot='time-picker-column'][data-type='second'] [data-slot='time-picker-option']");
        Assert.Equal(new[] { "0", "15", "30", "45" }, options.Select(o => o.GetAttribute("data-value")).ToArray());
    }

    [Fact]
    public void DateRangePicker_DisabledDaysDisablesMatchingDays()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Value, new DateRange(new DateTime(2026, 11, 10), new DateTime(2026, 11, 20)))
            .Add(p => p.Open, true)
            .Add(p => p.DisabledDays, day => day.DayOfWeek == DayOfWeek.Saturday));

        Assert.NotNull(cut.Find("button[data-day='11/21/2026']").GetAttribute("disabled"));
        Assert.Null(cut.Find("button[data-day='11/20/2026']").GetAttribute("disabled"));
    }

    [Fact]
    public void DateRangePicker_InlineRendersCalendarWithoutPopoverTrigger()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Value, new DateRange(new DateTime(2026, 11, 10), new DateTime(2026, 11, 20)))
            .Add(p => p.Inline, true));

        Assert.NotNull(cut.Find("[data-slot='date-picker-inline']"));
        Assert.NotNull(cut.Find("[data-slot='calendar']"));
        Assert.Empty(cut.FindAll("[data-slot='popover-trigger']"));
        Assert.Empty(cut.FindAll("[data-slot='date-picker-trigger']"));

        cut.Find("button[data-day='11/12/2026']").Click();
        cut.Find("button[data-day='11/18/2026']").Click();
        Assert.Equal(new DateRange(new DateTime(2026, 11, 12), new DateTime(2026, 11, 18)), cut.Instance.Value);
    }

    [Fact]
    public void DateRangePicker_ParseInputOverridesTypedParsing()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.ParseInput, text =>
                string.Equals(text, "weekend", StringComparison.OrdinalIgnoreCase)
                    ? new DateRange(new DateTime(2026, 11, 21), new DateTime(2026, 11, 23))
                    : null));

        Type(cut, "weekend");
        Enter(cut);

        Assert.Equal(new DateRange(new DateTime(2026, 11, 21), new DateTime(2026, 11, 23)), cut.Instance.Value);
        Assert.Equal("11/21/2026 - 11/23/2026", Input(cut).GetAttribute("value"));

        Type(cut, "2026-12-01 - 2026-12-02");
        Enter(cut);
        Assert.Equal(new DateRange(new DateTime(2026, 11, 21), new DateTime(2026, 11, 23)), cut.Instance.Value);
    }

    [Fact]
    public void DateRangePicker_DateRenderFooterAndYearRangeWork()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Inline, true)
            .Add(p => p.InitialViewDate, new DateOnly(2021, 5, 1))
            .Add(p => p.YearRange, new CalendarYearRange(2020, 2022))
            .Add(p => p.DateRender, (DateOnly date) =>
                builder => builder.AddMarkupContent(0, $"<span data-day-render>{date.Day}</span>"))
            .Add(p => p.FooterTemplate, builder => builder.AddMarkupContent(0, "<span data-range-footer>footer</span>")));

        Assert.NotNull(cut.Find("button[data-date='2021-05-01'] [data-day-render]"));
        Assert.Equal("footer", cut.Find("[data-range-footer]").TextContent.Trim());
        var years = cut.FindAll("select[aria-label='Choose the Year'] option")
            .Select(option => int.Parse(option.GetAttribute("value")!))
            .Distinct()
            .ToArray();
        Assert.Equal(new[] { 2020, 2021, 2022 }, years);
    }

    [Fact]
    public void TimePicker_PeriodColumnIsKeyboardSelectable()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(p => p.Value, new TimeOnly(22, 30))
            .Add(p => p.Use24Hour, false)
            .Add(p => p.Open, true));

        var options = cut.FindAll(
            "[data-slot='time-picker-column'][data-type='period'] [data-slot='time-picker-option']");
        Assert.Equal("-1", options[0].GetAttribute("tabindex"));
        Assert.Equal("0", options[1].GetAttribute("tabindex"));

        options[1].TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowDown" });

        Assert.Equal(new TimeOnly(10, 30), cut.Instance.Value);
        var updated = cut.FindAll(
            "[data-slot='time-picker-column'][data-type='period'] [data-slot='time-picker-option']");
        Assert.Equal("0", updated[0].GetAttribute("tabindex"));
        Assert.Equal("-1", updated[1].GetAttribute("tabindex"));
    }

    [Fact]
    public void TimePicker_ExternalOpenChangeResetsDraftText()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(p => p.Value, new TimeOnly(10, 30))
            .Add(p => p.Open, true));

        var input = cut.Find("input[data-slot='time-picker-input']");
        input.Input(new ChangeEventArgs { Value = "11:00" });
        Assert.Equal("11:00", input.GetAttribute("value"));

        cut.Render(parameters => parameters.Add(p => p.Open, false));
        cut.Render(parameters => parameters.Add(p => p.Open, true));

        Assert.Equal("10:30", cut.Find("input[data-slot='time-picker-input']").GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_ValuesNullClearsMultipleSelection()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(p => p.Multiple, true)
            .Add(p => p.Values, new List<DateOnly> { new(2026, 11, 10) }));

        Assert.Equal("11/10/2026", Input(cut).GetAttribute("value"));

        cut.Render(parameters => parameters.Add(p => p.Values, (IReadOnlyList<DateOnly>?)null));

        Assert.Equal(string.Empty, Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void Calendar_SelectedDatesNullClearsMultipleSelection()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(c => c.Culture, English)
            .Add(c => c.Month, new DateOnly(2025, 1, 1))
            .Add(c => c.Mode, CalendarMode.Multiple)
            .Add(c => c.SelectedDates, new List<DateOnly> { new(2025, 1, 10) }));

        Assert.Single(cut.FindAll("td[aria-selected='true']"));

        cut.Render(parameters => parameters.Add(c => c.SelectedDates, (IReadOnlyList<DateOnly>?)null));

        Assert.Empty(cut.FindAll("td[aria-selected='true']"));
    }

    [Fact]
    public void DatePicker_PendingTimeIsClearedWhenPopoverCloses()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(p => p.ShowTime, true)
            .Add(p => p.Open, true));

        var time = cut.Find("input[data-slot='time-picker-input']");
        time.Input(new ChangeEventArgs { Value = "14:45" });
        time.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("14:45", cut.Find("input[data-slot='time-picker-input']").GetAttribute("value"));

        cut.Render(parameters => parameters.Add(p => p.Open, false));
        cut.Render(parameters => parameters.Add(p => p.Open, true));

        Assert.Equal(string.Empty, cut.Find("input[data-slot='time-picker-input']").GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_UppercaseFAndQuotedLiteralsPreserveTime()
    {
        var formatted = new DateTime(2026, 11, 20, 15, 45, 0).ToString("F", English);
        var withF = Render<DatePicker>(parameters => parameters
            .Add(p => p.Value, new DateTime(2026, 11, 8, 8, 0, 0))
            .Add(p => p.ShowTime, true)
            .Add(p => p.Format, "F"));
        Type(withF, formatted);
        Enter(withF);
        Assert.Equal(new DateTime(2026, 11, 20, 15, 45, 0), withF.Instance.Value);

        var withLiteral = Render<DatePicker>(parameters => parameters
            .Add(p => p.Value, new DateTime(2026, 11, 8, 8, 15, 0))
            .Add(p => p.ShowTime, true)
            .Add(p => p.Format, "dd.MM.yyyy 'm'"));
        Type(withLiteral, "20.11.2026 m");
        Enter(withLiteral);
        Assert.Equal(new DateTime(2026, 11, 20, 8, 15, 0), withLiteral.Instance.Value);
    }

    [Fact]
    public void DatePicker_MultipleValuesNotifyTheEditFormField()
    {
        var model = new MultiDateFormModel();
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<DatePicker>(0);
                builder.AddAttribute(1, "Multiple", true);
                builder.AddAttribute(2, "Open", true);
                builder.AddAttribute(3, "Values", model.Dates);
                builder.AddAttribute(4, "ValuesChanged", EventCallback.Factory.Create<IReadOnlyList<DateOnly>>(
                    this, value => model.Dates = value));
                builder.AddAttribute(5, "ValuesExpression",
                    (Expression<Func<IReadOnlyList<DateOnly>>>)(() => model.Dates));
                builder.AddAttribute(6, "InitialViewDate", new DateOnly(2026, 11, 1));
                builder.CloseComponent();
            })));

        cut.Find("button[data-day='11/20/2026']").Click();

        Assert.NotNull(changed);
        Assert.Equal("Dates", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
        Assert.Contains(new DateOnly(2026, 11, 20), model.Dates);
    }

    [Fact]
    public void DatePickers_ExposeExpectedComboBoxAndRequiredSemantics()
    {
        var single = Render<DatePicker>(parameters => parameters
            .Add(p => p.Required, true));
        var singleInput = Input(single);
        Assert.Equal("combobox", singleInput.GetAttribute("role"));
        Assert.Equal("true", singleInput.GetAttribute("aria-required"));

        var range = Render<DateRangePicker>(parameters => parameters
            .Add(p => p.Required, true));
        var rangeInput = Input(range);
        Assert.Equal("combobox", rangeInput.GetAttribute("role"));
        Assert.Equal("true", rangeInput.GetAttribute("aria-required"));
    }

    private sealed class MultiDateFormModel
    {
        public IReadOnlyList<DateOnly> Dates { get; set; } = [new DateOnly(2026, 11, 10)];
    }
}
