using System.Globalization;
using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>DatePicker</c>/<c>DateRangePicker</c> contract: the date-picker slots, the
/// culture-aware format/parse helpers, manual input (Enter/blur/Escape), the calendar popover,
/// day and range selection, the optional time rows, min/max clamping, clear, disabled/read-only,
/// keyboard shortcuts and <c>EditForm</c> integration.
/// </summary>
public class DatePickerTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    public DatePickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IElement Input<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        cut.Find("input[data-slot='date-picker-input']");

    private static void Open<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        cut.Find("[data-slot='date-picker-trigger']").ParentElement!.Click();

    private static void Toggle<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        cut.Find("[data-slot='date-picker-trigger']").ParentElement!.Click();

    private static void Type<TComponent>(IRenderedComponent<TComponent> cut, string text)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        Input(cut).Input(new ChangeEventArgs { Value = text });

    private static void Enter<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

    [Fact]
    public void DatePicker_RendersTheRootInputTriggerAndClearSlots()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 20)));

        var root = cut.Find("div[data-slot='date-picker']");
        Assert.Contains("cn-date-picker", root.ClassName);

        var input = Input(cut);
        Assert.Equal("11/20/2026", input.GetAttribute("value"));
        Assert.Equal("Pick a date", input.GetAttribute("placeholder"));

        var trigger = cut.Find("[data-slot='date-picker-trigger']");
        Assert.Equal("date-picker-trigger", trigger.GetAttribute("data-slot"));
        Assert.NotNull(cut.Find("[data-slot='date-picker-clear']"));
        Assert.NotNull(cut.Find("[data-slot='popover-trigger']"));
    }

    [Fact]
    public void DatePicker_FormatsWithTheCultureAndTheCustomPattern()
    {
        var value = new DateTime(2026, 11, 20);

        Assert.Equal("11/20/2026", DatePicker.FormatDate(value, English));
        Assert.Equal("20.11.2026", DatePicker.FormatDate(value, Russian));
        Assert.Equal("20.11.2026", DatePicker.FormatDate(value, English, "dd.MM.yyyy"));
        Assert.Equal("11/20/2026 14:30", DatePicker.FormatDate(value.AddHours(14).AddMinutes(30), English, showTime: true));
        Assert.Equal("11/20/2026 14:30:45", DatePicker.FormatDate(
            new DateTime(2026, 11, 20, 14, 30, 45), English, showTime: true, showSeconds: true));
        Assert.Equal("11/20/2026 2:30 PM", DatePicker.FormatDate(
            new DateTime(2026, 11, 20, 14, 30, 0), English, showTime: true, use24Hour: false));
        Assert.Equal(string.Empty, DatePicker.FormatDate(null, English));
    }

    [Fact]
    public void DatePicker_ParsesCultureCommonAndIsoDates()
    {
        Assert.True(DatePicker.TryParse("20.11.2026", Russian, out var russian));
        Assert.Equal(new DateTime(2026, 11, 20), russian);

        Assert.True(DatePicker.TryParse("20.11.2026", English, out var dotted));
        Assert.Equal(new DateTime(2026, 11, 20), dotted);

        Assert.True(DatePicker.TryParse("2026-11-20 14:30", English, out var iso));
        Assert.Equal(new DateTime(2026, 11, 20, 14, 30, 0), iso);

        Assert.True(DatePicker.TryParse("11/20/2026 2:30 PM", English, out var american));
        Assert.Equal(new DateTime(2026, 11, 20, 14, 30, 0), american);

        Assert.True(DatePicker.TryParse("2026-11-20T14:30:15", English, out var isoSeconds));
        Assert.Equal(new DateTime(2026, 11, 20, 14, 30, 15), isoSeconds);

        Assert.True(DatePicker.TryParse("November 20, 2026", English, out var textual));
        Assert.Equal(new DateTime(2026, 11, 20), textual);

        Assert.False(DatePicker.TryParse("14:30", English, out _));
        Assert.False(DatePicker.TryParse("2:30 PM", English, out _));
        Assert.False(DatePicker.TryParse("not a date", English, out _));
        Assert.False(DatePicker.TryParse(string.Empty, English, out _));
    }

    [Fact]
    public void DatePicker_TypedTextCommitsOnEnter()
    {
        var values = new List<DateTime?>();
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.ValueChanged, (DateTime? value) => values.Add(value)));

        Type(cut, "2026-12-24");
        Enter(cut);

        Assert.Equal(new DateTime(2026, 12, 24), cut.Instance.Value);
        Assert.Equal(new DateTime(2026, 12, 24), Assert.Single(values));
        Assert.Equal("12/24/2026", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_TypedTextCommitsOnBlur()
    {
        var values = new List<DateTime?>();
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.ValueChanged, (DateTime? value) => values.Add(value)));

        Type(cut, "20.11.2026");
        Input(cut).Blur(new FocusEventArgs());

        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value);
        Assert.Equal(new DateTime(2026, 11, 20), Assert.Single(values));
        Assert.Equal("11/20/2026", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_EscapeRevertsTheTextAndLeavesTheValue()
    {
        var values = new List<DateTime?>();
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 8))
            .Add(picker => picker.ValueChanged, (DateTime? value) => values.Add(value)));

        Type(cut, "2026-11-11");
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.Equal(new DateTime(2026, 11, 8), cut.Instance.Value);
        Assert.Equal("11/8/2026", Input(cut).GetAttribute("value"));
        Assert.Empty(values);
    }

    [Fact]
    public void DatePicker_InvalidTextOnBlurRevertsWithoutNotifying()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 8)));

        Type(cut, "not a date");
        Input(cut).Blur(new FocusEventArgs());

        Assert.Equal(new DateTime(2026, 11, 8), cut.Instance.Value);
        Assert.Equal("11/8/2026", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_OpensThePopoverAndRendersTheCalendar()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15)));

        Open(cut);

        Assert.NotNull(cut.Find("[data-slot='date-picker-content']"));
        Assert.NotNull(cut.Find("[data-slot='calendar']"));
        Assert.NotNull(cut.Find("button[data-day='11/20/2026']"));
    }

    [Fact]
    public void DatePicker_SelectingADayPublishesAndCloses()
    {
        var values = new List<DateTime?>();
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.ValueChanged, (DateTime? value) => values.Add(value)));

        Open(cut);
        cut.Find("button[data-day='11/20/2026']").Click();

        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value);
        Assert.Equal(new DateTime(2026, 11, 20), Assert.Single(values));
        Assert.Equal("11/20/2026", Input(cut).GetAttribute("value"));
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='date-picker-content']")),
            TimeSpan.FromMilliseconds(900));
    }

    [Fact]
    public void DatePicker_ShowTimeKeepsThePopoverOpenAndPreservesTheTime()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15, 9, 30, 0))
            .Add(picker => picker.ShowTime, true));

        Open(cut);
        cut.Find("button[data-day='11/20/2026']").Click();

        Assert.Equal(new DateTime(2026, 11, 20, 9, 30, 0), cut.Instance.Value);
        Assert.True(cut.Instance.Open);
        Assert.NotNull(cut.Find("[data-slot='date-picker-content']"));
        Assert.NotNull(cut.Find("[data-slot='date-picker-time']"));
    }

    [Fact]
    public void DatePicker_TimeRowCommitsTheTime()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15, 9, 30, 0))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.ShowTime, true));

        var time = cut.Find("input[data-slot='time-picker-input']");
        Assert.Equal("09:30", time.GetAttribute("value"));

        time.Input(new ChangeEventArgs { Value = "14:45" });
        time.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new DateTime(2026, 11, 15, 14, 45, 0), cut.Instance.Value);
        Assert.Equal("11/15/2026 14:45", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_TypedTextWithTimeCommitsBothParts()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 8, 8, 0, 0))
            .Add(picker => picker.ShowTime, true));

        Type(cut, "2026-11-20 16:20");
        Enter(cut);

        Assert.Equal(new DateTime(2026, 11, 20, 16, 20, 0), cut.Instance.Value);
        Assert.Equal("11/20/2026 16:20", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_TypedDateKeepsTheExistingTimeWhenOnlyADateIsEntered()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 8, 8, 15, 0))
            .Add(picker => picker.ShowTime, true));

        Type(cut, "2026-11-20");
        Enter(cut);

        Assert.Equal(new DateTime(2026, 11, 20, 8, 15, 0), cut.Instance.Value);
    }

    [Fact]
    public void DatePicker_ClearButtonEmitsNull()
    {
        var values = new List<DateTime?>();
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 20))
            .Add(picker => picker.ValueChanged, (DateTime? value) => values.Add(value)));

        cut.Find("[data-slot='date-picker-clear']").Click();

        Assert.Null(cut.Instance.Value);
        Assert.Null(Assert.Single(values));
        Assert.Equal(string.Empty, Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DatePicker_ClearableFalseHidesTheClearButton()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 20))
            .Add(picker => picker.Clearable, false));

        Assert.Empty(cut.FindAll("[data-slot='date-picker-clear']"));
    }

    [Fact]
    public void DatePicker_DisabledBlocksTypingAndOpening()
    {
        var values = new List<DateTime?>();
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 20))
            .Add(picker => picker.ValueChanged, (DateTime? value) => values.Add(value))
            .Add(picker => picker.Disabled, true));

        Assert.NotNull(Input(cut).GetAttribute("disabled"));
        Assert.NotNull(cut.Find("[data-slot='date-picker-trigger']").GetAttribute("disabled"));

        Type(cut, "2026-12-01");
        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value);
        Assert.Empty(values);

        Open(cut);
        Assert.Empty(cut.FindAll("[data-slot='date-picker-content']"));
    }

    [Fact]
    public void DatePicker_ReadOnlyBlocksTypingAndDayPicks()
    {
        var values = new List<DateTime?>();
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.ValueChanged, (DateTime? value) => values.Add(value))
            .Add(picker => picker.ReadOnly, true));

        Assert.NotNull(Input(cut).GetAttribute("readonly"));

        Type(cut, "2026-12-01");
        Assert.Equal(new DateTime(2026, 11, 15), cut.Instance.Value);

        cut.Find("[data-slot='date-picker-trigger']").ParentElement!.Click();
        cut.Find("button[data-day='11/20/2026']").Click();
        Assert.Equal(new DateTime(2026, 11, 15), cut.Instance.Value);
        Assert.Empty(values);
    }

    [Fact]
    public void DatePicker_AllowManualInputFalseKeepsTheCalendarUsable()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.AllowManualInput, false));

        Assert.NotNull(Input(cut).GetAttribute("readonly"));

        Type(cut, "2026-12-01");
        Assert.Equal(new DateTime(2026, 11, 15), cut.Instance.Value);

        Open(cut);
        cut.Find("button[data-day='11/20/2026']").Click();
        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value);
    }

    [Fact]
    public void DatePicker_ClampsTypedValuesToMinAndMax()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.Min, new DateTime(2026, 11, 10))
            .Add(picker => picker.Max, new DateTime(2026, 11, 20)));

        Type(cut, "2026-11-05");
        Enter(cut);
        Assert.Equal(new DateTime(2026, 11, 10), cut.Instance.Value);

        Type(cut, "2026-11-25");
        Enter(cut);
        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value);
    }

    [Fact]
    public void DatePicker_MinAndMaxDisableCalendarDays()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateTime(2026, 11, 15))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.Min, new DateTime(2026, 11, 10))
            .Add(picker => picker.Max, new DateTime(2026, 11, 20)));

        Assert.NotNull(cut.Find("button[data-day='11/5/2026']").GetAttribute("disabled"));
        Assert.NotNull(cut.Find("button[data-day='11/25/2026']").GetAttribute("disabled"));
        Assert.Null(cut.Find("button[data-day='11/15/2026']").GetAttribute("disabled"));
    }

    [Fact]
    public void DatePicker_NotifiesTheEditFormField()
    {
        var model = new DateFormModel { Date = new DateTime(2026, 11, 8) };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<DatePicker>(0);
                builder.AddAttribute(1, "Value", model.Date);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<DateTime?>(
                    this, value => model.Date = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<DateTime?>>)(() => model.Date));
                builder.CloseComponent();
            })));

        var input = cut.Find("input[data-slot='date-picker-input']");
        input.Input(new ChangeEventArgs { Value = "2026-11-20" });
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new DateTime(2026, 11, 20), model.Date);
        Assert.NotNull(changed);
        Assert.Equal("Date", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void DatePicker_ValidationMessageMarksTheInputInvalid()
    {
        var model = new DateFormModel { Date = null };
        var context = new EditContext(model);
        var store = new ValidationMessageStore(context);
        store.Add(FieldIdentifier.Create(() => model.Date), "Date is required.");
        context.NotifyValidationStateChanged();

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<DatePicker>(0);
                builder.AddAttribute(1, "Value", model.Date);
                builder.AddAttribute(2, "ValueExpression", (Expression<Func<DateTime?>>)(() => model.Date));
                builder.CloseComponent();
            })));

        var input = cut.Find("input[data-slot='date-picker-input']");
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("true", input.GetAttribute("data-invalid"));
        Assert.Equal("true", cut.Find("[data-slot='date-picker']").GetAttribute("data-invalid"));
    }

    [Fact]
    public void DatePicker_AnInvalidAttributeMarksTheInput()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .AddUnmatched("aria-invalid", "true"));

        var input = Input(cut);
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("true", input.GetAttribute("data-invalid"));
        Assert.Equal("true", cut.Find("[data-slot='date-picker']").GetAttribute("data-invalid"));
    }

    [Fact]
    public void DatePicker_ClickingTheTriggerButtonOpensThePopover()
    {
        var cut = Render<DatePicker>();

        cut.Find("[data-slot='date-picker-trigger']").Click();

        Assert.True(cut.Instance.Open);
        Assert.NotNull(cut.Find("[data-slot='date-picker-content']"));
    }

    [Fact]
    public void DatePicker_OpenIsTwoWayBindableAndAltArrowDownOpens()
    {
        var states = new List<bool>();
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.OpenChanged, (bool open) => states.Add(open)));

        Toggle(cut);
        Assert.True(cut.Instance.Open);

        Toggle(cut);
        Assert.False(cut.Instance.Open);
        Assert.Equal(new[] { true, false }, states);

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowDown", AltKey = true });
        Assert.True(cut.Instance.Open);
        Assert.NotNull(cut.Find("[data-slot='date-picker-content']"));
    }

    [Fact]
    public void DateRangePicker_RendersTheRangeSlotsAndFormattedValue()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateRange(
                new DateTime(2026, 11, 10),
                new DateTime(2026, 11, 20))));

        var root = cut.Find("div[data-slot='date-picker-range']");
        Assert.Contains("cn-date-picker", root.ClassName);
        Assert.Contains("cn-date-range-picker", root.ClassName);

        Assert.Equal("11/10/2026 - 11/20/2026", Input(cut).GetAttribute("value"));
        Assert.Equal("Pick a date range", Input(cut).GetAttribute("placeholder"));
        Assert.NotNull(cut.Find("[data-slot='date-picker-trigger']"));
        Assert.NotNull(cut.Find("[data-slot='date-picker-clear']"));
    }

    [Fact]
    public void DateRangePicker_FormatsAndParsesRanges()
    {
        var range = new DateRange(new DateTime(2026, 11, 10), new DateTime(2026, 11, 20));

        Assert.Equal("11/10/2026 - 11/20/2026", DateRangePicker.FormatRange(range, English));
        Assert.Equal("10.11.2026 - 20.11.2026", DateRangePicker.FormatRange(range, Russian));
        Assert.Equal("10.11.2026 - 20.11.2026", DateRangePicker.FormatRange(range, English, "dd.MM.yyyy"));
        Assert.Equal(string.Empty, DateRangePicker.FormatRange(null, English));

        Assert.True(DateRangePicker.TryParseRange("2026-11-10 - 2026-11-20", English, out var parsed));
        Assert.Equal(new DateTime(2026, 11, 10), parsed.Start);
        Assert.Equal(new DateTime(2026, 11, 20), parsed.End);

        Assert.True(DateRangePicker.TryParseRange("20.11.2026 – 10.11.2026", English, out var swapped));
        Assert.Equal(new DateTime(2026, 11, 10), swapped.Start);
        Assert.Equal(new DateTime(2026, 11, 20), swapped.End);

        Assert.True(DateRangePicker.TryParseRange("2026-11-10", English, out var single));
        Assert.Equal(new DateTime(2026, 11, 10), single.Start);
        Assert.Null(single.End);

        Assert.False(DateRangePicker.TryParseRange("not a range", English, out _));
    }

    [Fact]
    public void DateRangePicker_TypedTextCommitsBothEnds()
    {
        var values = new List<DateRange?>();
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.ValueChanged, (DateRange? value) => values.Add(value)));

        Type(cut, "2026-12-01 - 2026-12-10");
        Enter(cut);

        Assert.Equal(new DateRange(new DateTime(2026, 12, 1), new DateTime(2026, 12, 10)), cut.Instance.Value);
        Assert.Equal(new DateRange(new DateTime(2026, 12, 1), new DateTime(2026, 12, 10)), Assert.Single(values));
        Assert.Equal("12/1/2026 - 12/10/2026", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DateRangePicker_TypedReversedRangeIsNormalized()
    {
        var cut = Render<DateRangePicker>();

        Type(cut, "2026-12-10 - 2026-12-01");
        Enter(cut);

        Assert.NotNull(cut.Instance.Value);
        Assert.Equal(new DateTime(2026, 12, 1), cut.Instance.Value!.Start);
        Assert.Equal(new DateTime(2026, 12, 10), cut.Instance.Value!.End);
        Assert.Equal("12/1/2026 - 12/10/2026", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DateRangePicker_FirstClickKeepsThePopoverOpenAndDoesNotPublish()
    {
        var values = new List<DateRange?>();
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateRange(
                new DateTime(2026, 11, 10),
                new DateTime(2026, 11, 20)))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.ValueChanged, (DateRange? value) => values.Add(value)));

        cut.Find("button[data-day='11/12/2026']").Click();

        Assert.Empty(values);
        Assert.True(cut.Instance.Open);
        Assert.NotNull(cut.Find("[data-slot='date-picker-content']"));
        Assert.Equal("true", cut.Find("button[data-day='11/12/2026']").ParentElement!
            .GetAttribute("data-selected"));
    }

    [Fact]
    public void DateRangePicker_SecondClickPublishesAndCloses()
    {
        var values = new List<DateRange?>();
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateRange(
                new DateTime(2026, 11, 10),
                new DateTime(2026, 11, 20)))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.ValueChanged, (DateRange? value) => values.Add(value)));

        cut.Find("button[data-day='11/12/2026']").Click();
        cut.Find("button[data-day='11/18/2026']").Click();

        Assert.Equal(new DateRange(new DateTime(2026, 11, 12), new DateTime(2026, 11, 18)), cut.Instance.Value);
        Assert.Equal(new DateRange(new DateTime(2026, 11, 12), new DateTime(2026, 11, 18)), Assert.Single(values));
        Assert.False(cut.Instance.Open);
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='date-picker-content']")),
            TimeSpan.FromMilliseconds(900));
    }

    [Fact]
    public void DateRangePicker_ClampsBothEndsToMinAndMax()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Min, new DateTime(2026, 11, 10))
            .Add(picker => picker.Max, new DateTime(2026, 11, 20)));

        Type(cut, "2026-11-01 - 2026-11-25");
        Enter(cut);

        Assert.NotNull(cut.Instance.Value);
        Assert.Equal(new DateTime(2026, 11, 10), cut.Instance.Value!.Start);
        Assert.Equal(new DateTime(2026, 11, 20), cut.Instance.Value!.End);
    }

    [Fact]
    public void DateRangePicker_ClearButtonEmitsNull()
    {
        var values = new List<DateRange?>();
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateRange(
                new DateTime(2026, 11, 10),
                new DateTime(2026, 11, 20)))
            .Add(picker => picker.ValueChanged, (DateRange? value) => values.Add(value)));

        cut.Find("[data-slot='date-picker-clear']").Click();

        Assert.Null(cut.Instance.Value);
        Assert.Null(Assert.Single(values));
        Assert.Equal(string.Empty, Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DateRangePicker_DisabledBlocksTypingAndOpening()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateRange(
                new DateTime(2026, 11, 10),
                new DateTime(2026, 11, 20)))
            .Add(picker => picker.Disabled, true));

        Assert.NotNull(Input(cut).GetAttribute("disabled"));
        Type(cut, "2026-12-01 - 2026-12-10");
        Assert.Equal(new DateTime(2026, 11, 10), cut.Instance.Value!.Start);

        Open(cut);
        Assert.Empty(cut.FindAll("[data-slot='date-picker-content']"));
    }

    [Fact]
    public void DateRangePicker_ReadOnlyBlocksTypingAndDayPicks()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateRange(
                new DateTime(2026, 11, 10),
                new DateTime(2026, 11, 20)))
            .Add(picker => picker.ReadOnly, true));

        Assert.NotNull(Input(cut).GetAttribute("readonly"));
        Type(cut, "2026-12-01 - 2026-12-10");
        Assert.Equal(new DateTime(2026, 11, 10), cut.Instance.Value!.Start);

        Open(cut);
        cut.Find("button[data-day='11/12/2026']").Click();
        Assert.Equal(new DateTime(2026, 11, 10), cut.Instance.Value!.Start);
    }

    [Fact]
    public void DateRangePicker_AllowManualInputFalseKeepsTheCalendarUsable()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateRange(
                new DateTime(2026, 11, 10),
                new DateTime(2026, 11, 20)))
            .Add(picker => picker.AllowManualInput, false)
            .Add(picker => picker.Open, true));

        Assert.NotNull(Input(cut).GetAttribute("readonly"));

        cut.Find("button[data-day='11/12/2026']").Click();
        cut.Find("button[data-day='11/18/2026']").Click();

        Assert.Equal(new DateRange(new DateTime(2026, 11, 12), new DateTime(2026, 11, 18)), cut.Instance.Value);
    }

    [Fact]
    public void DateRangePicker_TimeRowsCommitBothTimes()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .Add(picker => picker.Value, new DateRange(
                new DateTime(2026, 11, 10, 9, 0, 0),
                new DateTime(2026, 11, 20, 17, 0, 0)))
            .Add(picker => picker.Open, true)
            .Add(picker => picker.ShowTime, true));

        Assert.NotNull(cut.Find("[data-slot='date-picker-time']"));
        var inputs = cut.FindAll("input[data-slot='time-picker-input']");
        Assert.Equal(2, inputs.Count);
        Assert.Equal("09:00", inputs[0].GetAttribute("value"));
        Assert.Equal("17:00", inputs[1].GetAttribute("value"));

        var start = cut.FindAll("input[data-slot='time-picker-input']")[0];
        start.Input(new ChangeEventArgs { Value = "10:15" });
        start.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new DateTime(2026, 11, 10, 10, 15, 0), cut.Instance.Value!.Start);
        Assert.Equal(new DateTime(2026, 11, 20, 17, 0, 0), cut.Instance.Value!.End);

        var end = cut.FindAll("input[data-slot='time-picker-input']")[1];
        end.Input(new ChangeEventArgs { Value = "18:30" });
        end.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new DateTime(2026, 11, 20, 18, 30, 0), cut.Instance.Value!.End);
    }

    [Fact]
    public void DateRangePicker_NotifiesTheEditFormField()
    {
        var model = new RangeFormModel
        {
            Range = new DateRange(new DateTime(2026, 11, 10), new DateTime(2026, 11, 20)),
        };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<DateRangePicker>(0);
                builder.AddAttribute(1, "Value", model.Range);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<DateRange?>(
                    this, value => model.Range = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<DateRange?>>)(() => model.Range));
                builder.CloseComponent();
            })));

        var input = cut.Find("input[data-slot='date-picker-input']");
        input.Input(new ChangeEventArgs { Value = "2026-12-01 - 2026-12-10" });
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.NotNull(model.Range);
        Assert.Equal(new DateTime(2026, 12, 1), model.Range!.Start);
        Assert.NotNull(changed);
        Assert.Equal("Range", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void DateRangePicker_AnInvalidAttributeMarksTheInput()
    {
        var cut = Render<DateRangePicker>(parameters => parameters
            .AddUnmatched("aria-invalid", "true"));

        var input = Input(cut);
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("true", input.GetAttribute("data-invalid"));
        Assert.Equal("true", cut.Find("[data-slot='date-picker-range']").GetAttribute("data-invalid"));
    }

    private sealed class DateFormModel
    {
        public DateTime? Date { get; set; }
    }

    private sealed class RangeFormModel
    {
        public DateRange? Range { get; set; }
    }
}
