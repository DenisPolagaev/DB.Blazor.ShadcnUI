using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The <see cref="FieldContext"/> contract of the picker controls: <c>DatePicker</c>,
/// <c>DateRangePicker</c>, <c>TimePicker</c>, <c>DurationPicker</c> and <c>NativeSelect</c> take the
/// field's control id and <c>aria-describedby</c> when they are used inside a <c>Field</c>, mirror
/// its invalid state in <c>aria-invalid</c>/<c>data-invalid</c>, and an explicit <c>Id</c> still wins.
/// </summary>
public class PickerFieldContextTests : BunitContext
{
    public PickerFieldContextTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void DatePicker_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => Add<DatePicker>(builder, 5));

        AssertWired(cut, "date-picker-input");

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("[data-slot='date-picker-input']");
            Assert.Null(input.GetAttribute("aria-invalid"));
            Assert.Null(input.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void DateRangePicker_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => Add<DateRangePicker>(builder, 5));

        AssertWired(cut, "date-picker-input");
    }

    [Fact]
    public void TimePicker_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => Add<TimePicker>(builder, 5));

        AssertWired(cut, "time-picker-input");

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("[data-slot='time-picker-input']");
            Assert.Null(input.GetAttribute("aria-invalid"));
            Assert.Null(input.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void DurationPicker_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => Add<DurationPicker>(builder, 5));

        AssertWired(cut, "duration-picker-input");
    }

    [Fact]
    public void NativeSelect_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => Add<NativeSelect>(builder, 5));

        AssertWired(cut, "native-select");

        cut.WaitForAssertion(() =>
        {
            var select = cut.Find("[data-slot='native-select']");
            Assert.Null(select.GetAttribute("aria-invalid"));
            Assert.Null(select.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void DatePicker_InvalidFieldMarksTheInputAndTheRoot()
    {
        var cut = RenderInField(builder => Add<DatePicker>(builder, 5), invalid: true);

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("[data-slot='date-picker-input']");
            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("true", input.GetAttribute("data-invalid"));

            var root = cut.Find("[data-slot='date-picker']");
            Assert.Equal("true", root.GetAttribute("aria-invalid"));
            Assert.Equal("true", root.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void TimePicker_InvalidFieldMarksTheInput()
    {
        var cut = RenderInField(builder => Add<TimePicker>(builder, 5), invalid: true);

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("[data-slot='time-picker-input']");
            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("true", input.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void NativeSelect_InvalidFieldMarksTheSelect()
    {
        var cut = RenderInField(builder => Add<NativeSelect>(builder, 5), invalid: true);

        cut.WaitForAssertion(() =>
        {
            var select = cut.Find("[data-slot='native-select']");
            Assert.Equal("true", select.GetAttribute("aria-invalid"));
            Assert.Equal("true", select.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void DatePicker_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<DatePicker>(5);
            builder.AddAttribute(6, nameof(DatePicker.Id), "custom-date");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("[data-slot='date-picker-input']");
            Assert.Equal("custom-date", input.GetAttribute("id"));
            Assert.Single(cut.FindAll("[id='custom-date']"));
        });
    }

    [Fact]
    public void TimePicker_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<TimePicker>(5);
            builder.AddAttribute(6, nameof(TimePicker.Id), "custom-time");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() => Assert.Equal("custom-time", cut.Find("[data-slot='time-picker-input']").GetAttribute("id")));
    }

    [Fact]
    public void NativeSelect_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<NativeSelect>(5);
            builder.AddAttribute(6, nameof(NativeSelect.Id), "custom-country");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() => Assert.Equal("custom-country", cut.Find("[data-slot='native-select']").GetAttribute("id")));
    }

    [Fact]
    public void DatePicker_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<DatePicker>();

        var input = cut.Find("[data-slot='date-picker-input']");
        Assert.Null(input.GetAttribute("id"));
        Assert.Null(input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void TimePicker_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<TimePicker>();

        var input = cut.Find("[data-slot='time-picker-input']");
        Assert.Null(input.GetAttribute("id"));
        Assert.Null(input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void NativeSelect_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<NativeSelect>();

        var select = cut.Find("[data-slot='native-select']");
        Assert.Null(select.GetAttribute("id"));
        Assert.Null(select.GetAttribute("aria-describedby"));
    }

    /// <summary>
    /// Renders a label, one control and a description inside a <c>Field</c>, the composition the
    /// context wiring is meant to make hand-wiring-free.
    /// </summary>
    private IRenderedComponent<Field> RenderInField(Action<RenderTreeBuilder> control, bool invalid = false) =>
        Render<Field>(parameters => parameters
            .Add(field => field.Invalid, invalid)
            .AddChildContent(builder =>
            {
                AddPart<FieldLabel>(builder, 0, "Value");
                control(builder);
                AddPart<FieldDescription>(builder, 20, "Help text.");
            }));

    /// <summary>Asserts the control id, the label target and the description id of a wired control.</summary>
    private static void AssertWired(IRenderedComponent<Field> cut, string slot)
    {
        cut.WaitForAssertion(() =>
        {
            var control = cut.Find($"[data-slot='{slot}']");
            var controlId = control.GetAttribute("id");

            Assert.False(string.IsNullOrWhiteSpace(controlId));
            Assert.EndsWith("-control", controlId!, StringComparison.Ordinal);
            Assert.Equal(cut.Find("[data-slot='field-label']").GetAttribute("for"), controlId);
            Assert.Equal(
                cut.Find("[data-slot='field-description']").GetAttribute("id"),
                control.GetAttribute("aria-describedby"));

            // The field id belongs to the control only; the picker wrappers must not duplicate it.
            Assert.Single(cut.FindAll($"[id='{controlId}']"));
        });
    }

    private static void Add<TComponent>(RenderTreeBuilder builder, int sequence)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        builder.CloseComponent();
    }

    private static void AddPart<TComponent>(
        RenderTreeBuilder builder,
        int sequence,
        string content,
        params (string Name, object Value)[] attributes)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        var index = sequence + 1;
        foreach (var (name, value) in attributes)
        {
            builder.AddAttribute(index++, name, value);
        }

        builder.AddAttribute(index, "ChildContent", (RenderFragment)(child => child.AddContent(0, content)));
        builder.CloseComponent();
    }
}
