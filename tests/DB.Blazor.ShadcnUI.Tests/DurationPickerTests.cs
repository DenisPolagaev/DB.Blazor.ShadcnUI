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
/// Pins the <c>DurationPicker</c> contract: the format/parse grammar, typed commits, steps, bounds,
/// keyboard movement, the popup and inline panels, the negative mode, unit visibility, clear,
/// disabled/read-only behaviour and <c>EditForm</c> notification.
/// </summary>
public class DurationPickerTests : BunitContext
{
    public DurationPickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IElement Input(IRenderedComponent<DurationPicker> cut) =>
        cut.Find("input[data-slot='duration-picker-input']");

    private static void Open(IRenderedComponent<DurationPicker> cut) =>
        cut.Find("[data-slot='popover-trigger']").Click();

    [Fact]
    public void DurationPicker_RendersTheRootInputAndTrigger()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeSpan(1, 2, 30, 45))
            .Add(picker => picker.AriaLabel, "Lead time"));

        var root = cut.Find("[data-slot='duration-picker']");
        Assert.Contains("cn-duration-picker", root.ClassName);

        var input = Input(cut);
        Assert.Equal("1.02:30:45", input.GetAttribute("value"));
        Assert.Equal("d.hh:mm:ss", input.GetAttribute("placeholder"));
        Assert.Equal("Lead time", input.GetAttribute("aria-label"));
        Assert.NotNull(cut.Find("[data-slot='duration-picker-trigger']"));
        Assert.Null(cut.Find("[data-slot='duration-picker-clear']").GetAttribute("hidden"));
    }

    [Fact]
    public void DurationPicker_FormatsAndParsesRoundTrip()
    {
        Assert.Equal("1.02:30:45", DurationPicker.Format(new TimeSpan(1, 2, 30, 45)));
        Assert.Equal("26:30:00", DurationPicker.Format(new TimeSpan(26, 30, 0), showDays: false));
        Assert.Equal("0.02:30", DurationPicker.Format(new TimeSpan(0, 2, 30, 0), showSeconds: false));
        Assert.Equal("-0.01:00:00", DurationPicker.Format(TimeSpan.FromHours(-1)));
        Assert.Equal(string.Empty, DurationPicker.Format(null));

        Assert.True(DurationPicker.TryParse("1.02:30:45", out var full));
        Assert.Equal(new TimeSpan(1, 2, 30, 45), full);

        Assert.True(DurationPicker.TryParse("02:30", out var hm));
        Assert.Equal(new TimeSpan(0, 2, 30, 0), hm);

        Assert.True(DurationPicker.TryParse("2:30:15", out var hms));
        Assert.Equal(new TimeSpan(0, 2, 30, 15), hms);

        Assert.True(DurationPicker.TryParse("1:02:30:45", out var colonDays));
        Assert.Equal(new TimeSpan(1, 2, 30, 45), colonDays);

        Assert.True(DurationPicker.TryParse("36:30:00", out var folded));
        Assert.Equal(new TimeSpan(36, 30, 0), folded);

        Assert.True(DurationPicker.TryParse("-1.02:30", out var negative));
        Assert.Equal(new TimeSpan(-1, -2, -30, 0), negative);
        Assert.False(DurationPicker.TryParse("-1.02:30", out _, allowNegative: false));

        Assert.False(DurationPicker.TryParse("nope", out _));
        Assert.False(DurationPicker.TryParse("00:99:00", out _));
        Assert.False(DurationPicker.TryParse("1.99:00:00", out _));
        Assert.False(DurationPicker.TryParse(string.Empty, out _));
    }

    [Fact]
    public void DurationPicker_TypedTextCommitsOnEnter()
    {
        var values = new List<TimeSpan?>();
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.ValueChanged, (TimeSpan? value) => values.Add(value)));

        Input(cut).Input("1.02:30:45");
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new TimeSpan(1, 2, 30, 45), cut.Instance.Value);
        Assert.Equal(new TimeSpan(1, 2, 30, 45), Assert.Single(values));
        Assert.Equal("1.02:30:45", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DurationPicker_TypedTextCommitsOnBlur()
    {
        var values = new List<TimeSpan?>();
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.ValueChanged, (TimeSpan? value) => values.Add(value)));

        Input(cut).Input("02:45");
        Input(cut).Blur(new FocusEventArgs());

        Assert.Equal(new TimeSpan(0, 2, 45, 0), cut.Instance.Value);
        Assert.Equal(new TimeSpan(0, 2, 45, 0), Assert.Single(values));
    }

    [Fact]
    public void DurationPicker_InvalidTextOnBlurRevertsWithoutNotifying()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(2)));

        Input(cut).Input("not a duration");
        Input(cut).Blur(new FocusEventArgs());

        Assert.Equal(TimeSpan.FromHours(2), cut.Instance.Value);
        Assert.Equal("0.02:00:00", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DurationPicker_EscapeRevertsTheText()
    {
        var values = new List<TimeSpan?>();
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(2))
            .Add(picker => picker.ValueChanged, (TimeSpan? value) => values.Add(value)));

        Input(cut).Input("00:15");
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.Equal(TimeSpan.FromHours(2), cut.Instance.Value);
        Assert.Equal("0.02:00:00", Input(cut).GetAttribute("value"));
        Assert.Empty(values);
    }

    [Fact]
    public void DurationPicker_ArrowKeysPageKeysAndHomeEndMoveTheValue()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(10))
            .Add(picker => picker.Step, TimeSpan.FromMinutes(5))
            .Add(picker => picker.Min, TimeSpan.FromHours(9))
            .Add(picker => picker.Max, TimeSpan.FromHours(17)));

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        Assert.Equal(TimeSpan.FromHours(10) + TimeSpan.FromMinutes(5), cut.Instance.Value);

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "PageUp" });
        Assert.Equal(TimeSpan.FromHours(10) + TimeSpan.FromMinutes(30), cut.Instance.Value);

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Home" });
        Assert.Equal(TimeSpan.FromHours(9), cut.Instance.Value);

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "End" });
        Assert.Equal(TimeSpan.FromHours(17), cut.Instance.Value);
    }

    [Fact]
    public void DurationPicker_OpensThePanelWithTheVisibleUnitFields()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeSpan(1, 2, 30, 45)));

        Open(cut);

        Assert.NotNull(cut.Find("[data-slot='duration-picker-panel']"));
        var fields = cut.FindAll("[data-slot='duration-picker-field']");
        Assert.Equal(4, fields.Count);
        Assert.Equal("days", fields[0].GetAttribute("data-unit"));
        Assert.Equal("hours", fields[1].GetAttribute("data-unit"));
        Assert.Equal("minutes", fields[2].GetAttribute("data-unit"));
        Assert.Equal("seconds", fields[3].GetAttribute("data-unit"));
        Assert.Equal("01", cut.Find("[data-slot='duration-picker-field-input'][data-unit='days']").GetAttribute("value"));
        Assert.Equal("45", cut.Find("[data-slot='duration-picker-field-input'][data-unit='seconds']").GetAttribute("value"));
    }

    [Fact]
    public void DurationPicker_SpinButtonIncrementsTheUnit()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeSpan(1, 30, 0)));

        Open(cut);
        cut.Find("[data-slot='duration-picker-spin'][data-unit='hours'][data-direction='up']").Click();

        Assert.Equal(new TimeSpan(2, 30, 0), cut.Instance.Value);
    }

    [Fact]
    public void DurationPicker_FieldInputCommitsTheUnit()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeSpan(1, 30, 0)));

        Open(cut);
        cut.Find("[data-slot='duration-picker-field-input'][data-unit='minutes']").Change("45");

        Assert.Equal(new TimeSpan(1, 45, 0), cut.Instance.Value);
    }

    [Fact]
    public void DurationPicker_RoundsToTheStepGrid()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.Zero)
            .Add(picker => picker.Step, TimeSpan.FromMinutes(5)));

        Input(cut).Input("00:08");
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(TimeSpan.FromMinutes(10), cut.Instance.Value);
        Assert.Equal("0.00:10:00", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DurationPicker_ClampsTypedValuesToMinAndMax()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(10))
            .Add(picker => picker.Min, TimeSpan.FromHours(9))
            .Add(picker => picker.Max, TimeSpan.FromHours(17)));

        Input(cut).Input("07:00");
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(TimeSpan.FromHours(9), cut.Instance.Value);

        Input(cut).Input("18:00");
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(TimeSpan.FromHours(17), cut.Instance.Value);
    }

    [Fact]
    public void DurationPicker_NegativeModeTogglesTheSign()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(1))
            .Add(picker => picker.AllowNegative, true));

        Open(cut);
        cut.Find("[data-slot='duration-picker-sign']").Click();

        Assert.Equal(TimeSpan.FromHours(-1), cut.Instance.Value);
        Assert.Equal("-0.01:00:00", Input(cut).GetAttribute("value"));
        Assert.Equal("true", cut.Find("[data-slot='duration-picker-sign']").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void DurationPicker_RejectsNegativeTextWhenNegativeIsOff()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(1)));

        Input(cut).Input("-1.00:00:00");
        Input(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(TimeSpan.FromHours(1), cut.Instance.Value);
        Assert.Equal("0.01:00:00", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DurationPicker_UnitVisibilityControlsTheFormatAndPanel()
    {
        var noDays = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeSpan(1, 2, 0, 0))
            .Add(picker => picker.ShowDays, false));

        Assert.Equal("26:00:00", Input(noDays).GetAttribute("value"));
        Assert.Equal("hh:mm:ss", Input(noDays).GetAttribute("placeholder"));
        Open(noDays);
        Assert.Empty(noDays.FindAll("[data-slot='duration-picker-field'][data-unit='days']"));

        var noSeconds = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeSpan(0, 2, 30, 45))
            .Add(picker => picker.ShowSeconds, false));

        Assert.Equal("0.02:30", Input(noSeconds).GetAttribute("value"));
        Open(noSeconds);
        Assert.Empty(noSeconds.FindAll("[data-slot='duration-picker-field'][data-unit='seconds']"));
    }

    [Fact]
    public void DurationPicker_ClearEmitsNull()
    {
        var values = new List<TimeSpan?>();
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(1))
            .Add(picker => picker.ValueChanged, (TimeSpan? value) => values.Add(value)));

        cut.Find("[data-slot='duration-picker-clear']").Click();

        Assert.Null(cut.Instance.Value);
        Assert.Null(Assert.Single(values));
        Assert.Equal(string.Empty, Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void DurationPicker_DisabledBlocksTypingAndOpening()
    {
        var values = new List<TimeSpan?>();
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(1))
            .Add(picker => picker.ValueChanged, (TimeSpan? value) => values.Add(value))
            .Add(picker => picker.Disabled, true));

        Assert.True(Input(cut).HasAttribute("disabled"));
        Input(cut).Input("00:30");
        Assert.Equal(TimeSpan.FromHours(1), cut.Instance.Value);
        Assert.Empty(values);
        Assert.Empty(cut.FindAll("[data-slot='popover-trigger']"));
        Assert.Equal("true", cut.Find("[data-slot='duration-picker']").GetAttribute("data-disabled"));
    }

    [Fact]
    public void DurationPicker_ReadOnlyBlocksTypingAndFieldEdits()
    {
        var values = new List<TimeSpan?>();
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(1))
            .Add(picker => picker.ValueChanged, (TimeSpan? value) => values.Add(value))
            .Add(picker => picker.ReadOnly, true));

        Assert.True(Input(cut).HasAttribute("readonly"));
        Input(cut).Input("00:30");
        Assert.Equal(TimeSpan.FromHours(1), cut.Instance.Value);

        Open(cut);
        var field = cut.Find("[data-slot='duration-picker-field-input'][data-unit='hours']");
        Assert.True(field.HasAttribute("readonly"));
        field.Change("2");
        Assert.Equal(TimeSpan.FromHours(1), cut.Instance.Value);
        Assert.Empty(values);
    }

    [Fact]
    public void DurationPicker_InlineRendersThePanelWithoutTheField()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, new TimeSpan(0, 1, 30, 0))
            .Add(picker => picker.Inline, true));

        Assert.Empty(cut.FindAll("[data-slot='duration-picker-input']"));
        Assert.NotNull(cut.Find("[data-slot='duration-picker-panel']"));
        Assert.Empty(cut.FindAll("[data-slot='duration-picker-done']"));
        Assert.Equal("true", cut.Find("[data-slot='duration-picker']").GetAttribute("data-inline"));

        cut.Find("[data-slot='duration-picker-spin'][data-unit='minutes'][data-direction='up']").Click();
        Assert.Equal(new TimeSpan(0, 1, 31, 0), cut.Instance.Value);
    }

    [Fact]
    public void DurationPicker_SeedsTheFirstEditFromTheComponentParameters()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Hours, 2)
            .Add(picker => picker.Minutes, 30));

        Open(cut);
        Assert.Equal("02", cut.Find("[data-slot='duration-picker-field-input'][data-unit='hours']").GetAttribute("value"));
        Assert.Equal("30", cut.Find("[data-slot='duration-picker-field-input'][data-unit='minutes']").GetAttribute("value"));

        Input(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        Assert.Equal(new TimeSpan(0, 2, 30, 1), cut.Instance.Value);
    }

    [Fact]
    public void DurationPicker_NotifiesTheEditFormField()
    {
        var model = new DurationModel { Duration = TimeSpan.FromHours(1) };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<DurationPicker>(0);
                builder.AddAttribute(1, "Value", model.Duration);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<TimeSpan?>(this, value => model.Duration = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<TimeSpan?>>)(() => model.Duration));
                builder.CloseComponent();
            })));

        var input = cut.Find("input[data-slot='duration-picker-input']");
        input.Input("02:15");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new TimeSpan(0, 2, 15, 0), model.Duration);
        Assert.NotNull(changed);
        Assert.Equal("Duration", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    private sealed class DurationModel
    {
        public TimeSpan? Duration { get; set; }
    }
}
