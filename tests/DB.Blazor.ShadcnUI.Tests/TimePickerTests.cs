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
/// Pins the <c>TimePicker</c> contract: the root/trigger/column slots, public parse/format helpers,
/// typed commits (Enter/blur/Escape), steps and bounds, 12/24-hour and seconds modes, the popover
/// column selection, clear, disabled/read-only behaviour and <c>EditForm</c> notification.
/// </summary>
public class TimePickerTests : BunitContext
{
    public TimePickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IElement Input(IRenderedComponent<TimePicker> cut) =>
        cut.Find("input[data-slot='time-picker-input']");

    private static void Open(IRenderedComponent<TimePicker> cut) =>
        cut.Find("[data-slot='popover-trigger']").Click();

    [Fact]
    public void TimePicker_RendersTheRootSlotTheInputAndTheTrigger()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30)));

        var root = cut.Find("div[data-slot='time-picker']");
        Assert.Contains("cn-time-picker", root.ClassName);

        var input = Input(cut);
        Assert.Equal("10:30", input.GetAttribute("value"));
        Assert.Equal("--:--", input.GetAttribute("placeholder"));

        var trigger = cut.Find("[data-slot='time-picker-trigger']");
        Assert.Equal("time-picker-trigger", trigger.GetAttribute("data-slot"));
        Assert.NotNull(cut.Find("[data-slot='popover-trigger']"));
    }

    [Fact]
    public void TimePicker_FormatAndParseRoundTrip()
    {
        Assert.Equal("09:05", TimePicker.Format(new TimeOnly(9, 5)));
        Assert.Equal("09:05:07", TimePicker.Format(new TimeOnly(9, 5, 7), use24Hour: true, showSeconds: true));
        Assert.Equal("09:05 AM", TimePicker.Format(new TimeOnly(9, 5), use24Hour: false));
        Assert.Equal("09:05:07 PM", TimePicker.Format(new TimeOnly(21, 5, 7), use24Hour: false, showSeconds: true));
        Assert.Equal(string.Empty, TimePicker.Format(null));

        Assert.True(TimePicker.TryParse("09:05", use24Hour: true, out var hhmm));
        Assert.Equal(new TimeOnly(9, 5), hhmm);
        Assert.True(TimePicker.TryParse("9:05", use24Hour: true, out var hmm));
        Assert.Equal(new TimeOnly(9, 5), hmm);
        Assert.True(TimePicker.TryParse("09:05:07", use24Hour: true, out var hhmmss));
        Assert.Equal(new TimeOnly(9, 5, 7), hhmmss);
        Assert.True(TimePicker.TryParse("9:05 PM", use24Hour: false, out var pm));
        Assert.Equal(new TimeOnly(21, 5), pm);
        Assert.True(TimePicker.TryParse("12:00 AM", use24Hour: false, out var midnight));
        Assert.Equal(new TimeOnly(0, 0), midnight);
        Assert.True(TimePicker.TryParse("12:00 PM", use24Hour: false, out var noon));
        Assert.Equal(new TimeOnly(12, 0), noon);
        Assert.True(TimePicker.TryParse("2:30", use24Hour: false, out var prefixed, preferPm: true));
        Assert.Equal(new TimeOnly(14, 30), prefixed);
        Assert.False(TimePicker.TryParse("14:30", use24Hour: false, out _));
        Assert.False(TimePicker.TryParse("nope", use24Hour: true, out _));
    }

    [Fact]
    public void TimePicker_TypedTextCommitsOnEnter()
    {
        var values = new List<TimeOnly?>();
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.ValueChanged, (TimeOnly? value) => values.Add(value)));

        Input(cut).Input(new ChangeEventArgs { Value = "9:30" });
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new TimeOnly(9, 30), cut.Instance.Value);
        Assert.Equal(new TimeOnly(9, 30), Assert.Single(values));
        Assert.Equal("09:30", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void TimePicker_TypedTextCommitsOnBlur()
    {
        var values = new List<TimeOnly?>();
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.ShowSeconds, true)
            .Add(picker => picker.ValueChanged, (TimeOnly? value) => values.Add(value)));

        Input(cut).Input(new ChangeEventArgs { Value = "14:45:10" });
        Input(cut).Blur(new FocusEventArgs());

        Assert.Equal(new TimeOnly(14, 45, 10), cut.Instance.Value);
        Assert.Equal(new TimeOnly(14, 45, 10), Assert.Single(values));
    }

    [Fact]
    public void TimePicker_EscapeRevertsTheTextAndLeavesTheValue()
    {
        var values = new List<TimeOnly?>();
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(8, 0))
            .Add(picker => picker.ValueChanged, (TimeOnly? value) => values.Add(value)));

        Input(cut).Input(new ChangeEventArgs { Value = "11:11" });
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.Equal(new TimeOnly(8, 0), cut.Instance.Value);
        Assert.Equal("08:00", Input(cut).GetAttribute("value"));
        Assert.Empty(values);
    }

    [Fact]
    public void TimePicker_InvalidTextOnBlurRevertsWithoutNotifying()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(8, 0)));

        Input(cut).Input(new ChangeEventArgs { Value = "not a time" });
        Input(cut).Blur(new FocusEventArgs());

        Assert.Equal(new TimeOnly(8, 0), cut.Instance.Value);
        Assert.Equal("08:00", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void TimePicker_OpensThePopoverAndRendersTheColumns()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30)));

        Open(cut);

        Assert.NotNull(cut.Find("[data-slot='time-picker-content']"));
        var columns = cut.FindAll("[data-slot='time-picker-column']");
        Assert.Equal(2, columns.Count);
        Assert.Equal("hour", columns[0].GetAttribute("data-type"));
        Assert.Equal("minute", columns[1].GetAttribute("data-type"));
        Assert.Equal(24, cut.FindAll("[data-slot='time-picker-column'][data-type='hour'] [data-slot='time-picker-option']").Count);
        Assert.Equal(60, cut.FindAll("[data-slot='time-picker-column'][data-type='minute'] [data-slot='time-picker-option']").Count);
    }

    [Fact]
    public void TimePicker_SelectingAColumnOptionCommitsTheTime()
    {
        var values = new List<TimeOnly?>();
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.ValueChanged, (TimeOnly? value) => values.Add(value)));

        Open(cut);
        cut.Find("[data-slot='time-picker-column'][data-type='hour'] [data-slot='time-picker-option'][data-value='14']").Click();

        Assert.Equal(new TimeOnly(14, 30), cut.Instance.Value);
        Assert.Equal(new TimeOnly(14, 30), Assert.Single(values));
        Assert.Equal("14:30", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void TimePicker_MinuteStepLimitsTheColumnAndTheCommit()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.MinuteStep, 15));

        Open(cut);
        var options = cut.FindAll("[data-slot='time-picker-column'][data-type='minute'] [data-slot='time-picker-option']");
        Assert.Equal(new[] { 0, 15, 30, 45 }, options.Select(option => int.Parse(option.GetAttribute("data-value")!)).ToArray());

        cut.Find("[data-slot='time-picker-column'][data-type='minute'] [data-slot='time-picker-option'][data-value='45']").Click();
        Assert.Equal(new TimeOnly(10, 45), cut.Instance.Value);
    }

    [Fact]
    public void TimePicker_SecondsAndTwelveHourModeRenderExtraColumns()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(22, 30, 45))
            .Add(picker => picker.ShowSeconds, true)
            .Add(picker => picker.Use24Hour, false));

        Assert.Equal("10:30:45 PM", Input(cut).GetAttribute("value"));

        Open(cut);
        Assert.Equal(4, cut.FindAll("[data-slot='time-picker-column']").Count);
        var second = cut.Find("[data-slot='time-picker-column'][data-type='second'] [data-slot='time-picker-option'][data-value='45']");
        Assert.Equal("true", second.GetAttribute("aria-selected"));

        cut.Find("[data-slot='time-picker-column'][data-type='period'] [data-slot='time-picker-option'][data-value='0']").Click();
        Assert.Equal(new TimeOnly(10, 30, 45), cut.Instance.Value);
        Assert.Equal("10:30:45 AM", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void TimePicker_ClampsTypedValuesToMinAndMax()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 0))
            .Add(picker => picker.Min, new TimeOnly(9, 0))
            .Add(picker => picker.Max, new TimeOnly(17, 0)));

        Input(cut).Input(new ChangeEventArgs { Value = "07:15" });
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(new TimeOnly(9, 0), cut.Instance.Value);

        Input(cut).Input(new ChangeEventArgs { Value = "18:45" });
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(new TimeOnly(17, 0), cut.Instance.Value);
    }

    [Fact]
    public void TimePicker_ClearButtonEmitsNull()
    {
        var values = new List<TimeOnly?>();
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.ValueChanged, (TimeOnly? value) => values.Add(value)));

        Open(cut);
        cut.Find("[data-slot='time-picker-clear']").Click();

        Assert.Null(cut.Instance.Value);
        Assert.Null(Assert.Single(values));
        Assert.Equal(string.Empty, Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void TimePicker_DisabledBlocksTypingAndOpening()
    {
        var values = new List<TimeOnly?>();
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.ValueChanged, (TimeOnly? value) => values.Add(value))
            .Add(picker => picker.Disabled, true));

        Assert.NotNull(Input(cut).GetAttribute("disabled"));
        Input(cut).Input(new ChangeEventArgs { Value = "11:00" });
        Assert.Equal(new TimeOnly(10, 30), cut.Instance.Value);
        Assert.Empty(values);

        Open(cut);
        Assert.Empty(cut.FindAll("[data-slot='time-picker-content']"));
    }

    [Fact]
    public void TimePicker_ReadOnlyBlocksTypingAndColumnPicks()
    {
        var values = new List<TimeOnly?>();
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 30))
            .Add(picker => picker.ValueChanged, (TimeOnly? value) => values.Add(value))
            .Add(picker => picker.ReadOnly, true));

        Assert.NotNull(Input(cut).GetAttribute("readonly"));
        Input(cut).Input(new ChangeEventArgs { Value = "11:00" });
        Assert.Equal(new TimeOnly(10, 30), cut.Instance.Value);

        Open(cut);
        cut.Find("[data-slot='time-picker-column'][data-type='hour'] [data-slot='time-picker-option'][data-value='14']").Click();
        Assert.Equal(new TimeOnly(10, 30), cut.Instance.Value);
        Assert.Empty(values);
    }

    [Fact]
    public void TimePicker_NotifiesTheEditFormField()
    {
        var model = new TimeFormModel { Time = new TimeOnly(10, 30) };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<TimePicker>(0);
                builder.AddAttribute(1, "Value", model.Time);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<TimeOnly?>(this, value => model.Time = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<TimeOnly?>>)(() => model.Time));
                builder.CloseComponent();
            })));

        var input = cut.Find("input[data-slot='time-picker-input']");
        input.Input(new ChangeEventArgs { Value = "11:20" });
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new TimeOnly(11, 20), model.Time);
        Assert.NotNull(changed);
        Assert.Equal("Time", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void TimePicker_AnInvalidAttributeMarksTheInput()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .AddUnmatched("aria-invalid", "true"));

        var input = Input(cut);
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("true", input.GetAttribute("data-invalid"));
    }

    [Fact]
    public void TimePicker_ArrowKeysPageKeysAndHomeEndMoveTheValue()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeOnly(10, 0))
            .Add(picker => picker.MinuteStep, 5));

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        Assert.Equal(new TimeOnly(10, 5), cut.Instance.Value);

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "PageUp" });
        Assert.Equal(new TimeOnly(10, 30), cut.Instance.Value);

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Home" });
        Assert.Equal(new TimeOnly(0, 0), cut.Instance.Value);

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "End" });
        Assert.Equal(new TimeOnly(23, 59), cut.Instance.Value);
    }

    [Fact]
    public void TimePicker_OpenIsTwoWayBindable()
    {
        var states = new List<bool>();
        var cut = Render<TimePicker>(parameters => parameters
            .Add(picker => picker.OpenChanged, (bool open) => states.Add(open)));

        Open(cut);
        Assert.True(cut.Instance.Open);
        Assert.True(Assert.Single(states));

        cut.Find("[data-slot='time-picker-done']").Click();
        Assert.False(cut.Instance.Open);
        Assert.Equal(new[] { true, false }, states);
    }

    private sealed class TimeFormModel
    {
        public TimeOnly? Time { get; set; }
    }
}
