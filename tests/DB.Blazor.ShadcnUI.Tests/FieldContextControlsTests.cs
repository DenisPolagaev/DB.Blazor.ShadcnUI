using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The <see cref="FieldContext"/> contract of the choice controls: <c>Checkbox</c>, <c>Switch</c>,
/// <c>RadioGroup</c>, <c>Slider</c> and <c>Rating</c> take the field's control id and
/// <c>aria-describedby</c> (description and error) when they are used inside a <c>Field</c>, mirror
/// its invalid state in <c>aria-invalid</c>/<c>data-invalid</c>, and an explicit <c>Id</c> still wins.
/// </summary>
public class FieldContextControlsTests : BunitContext
{
    public FieldContextControlsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void Checkbox_ConsumesTheEnclosingField() =>
        AssertWired(
            RenderInField(builder => Add<Checkbox>(builder, 5)),
            "button[data-slot='checkbox']");

    [Fact]
    public void Switch_ConsumesTheEnclosingField() =>
        AssertWired(
            RenderInField(builder => Add<Switch>(builder, 5)),
            "button[data-slot='switch']");

    [Fact]
    public void RadioGroup_ConsumesTheEnclosingField() =>
        AssertWired(
            RenderInField(builder => Add<RadioGroup<string>>(builder, 5)),
            "[data-slot='radio-group']");

    [Fact]
    public void Slider_ConsumesTheEnclosingField() =>
        AssertWired(
            RenderInField(builder => Add<Slider>(builder, 5)),
            "input[type='range']");

    [Fact]
    public void Rating_ConsumesTheEnclosingField() =>
        AssertWired(
            RenderInField(builder => Add<Rating>(builder, 5)),
            "[data-slot='rating']");

    [Fact]
    public void Checkbox_ValidFieldStaysWiredWithoutTheInvalidAttributes()
    {
        var cut = RenderInField(builder => Add<Checkbox>(builder, 5), invalid: false);

        cut.WaitForAssertion(() =>
        {
            var button = cut.Find("button[data-slot='checkbox']");
            Assert.NotNull(button.GetAttribute("id"));
            Assert.NotNull(button.GetAttribute("aria-describedby"));
            Assert.Null(button.GetAttribute("aria-invalid"));
            Assert.Null(button.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void Slider_ValidFieldStaysWiredWithoutTheInvalidAttributes()
    {
        var cut = RenderInField(builder => Add<Slider>(builder, 5), invalid: false);

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input[type='range']");
            Assert.NotNull(input.GetAttribute("id"));
            Assert.NotNull(input.GetAttribute("aria-describedby"));
            Assert.Null(input.GetAttribute("aria-invalid"));
            Assert.Null(input.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void Checkbox_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<Checkbox>(5);
            builder.AddAttribute(6, nameof(Checkbox.Id), "custom-checkbox");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() => Assert.Equal(
            "custom-checkbox",
            cut.Find("button[data-slot='checkbox']").GetAttribute("id")));
    }

    [Fact]
    public void Switch_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<Switch>(5);
            builder.AddAttribute(6, nameof(Switch.Id), "custom-switch");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() => Assert.Equal(
            "custom-switch",
            cut.Find("button[data-slot='switch']").GetAttribute("id")));
    }

    [Fact]
    public void RadioGroup_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<RadioGroup<string>>(5);
            builder.AddAttribute(6, nameof(RadioGroup<string>.Id), "custom-plan");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() => Assert.Equal(
            "custom-plan",
            cut.Find("[data-slot='radio-group']").GetAttribute("id")));
    }

    [Fact]
    public void Slider_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<Slider>(5);
            builder.AddAttribute(6, nameof(Slider.Id), "custom-volume");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("custom-volume", cut.Find("input[type='range']").GetAttribute("id"));
            Assert.Single(cut.FindAll("[id='custom-volume']"));
        });
    }

    [Fact]
    public void Rating_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<Rating>(5);
            builder.AddAttribute(6, nameof(Rating.Id), "custom-score");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() => Assert.Equal(
            "custom-score",
            cut.Find("[data-slot='rating']").GetAttribute("id")));
    }

    [Fact]
    public void Checkbox_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<Checkbox>(parameters => parameters.Add(p => p.Checked, true));

        var button = cut.Find("button[data-slot='checkbox']");
        Assert.Null(button.GetAttribute("id"));
        Assert.Null(button.GetAttribute("aria-describedby"));
        Assert.Null(button.GetAttribute("aria-invalid"));
        Assert.Null(button.GetAttribute("data-invalid"));
        Assert.Equal("true", button.GetAttribute("aria-checked"));
    }

    [Fact]
    public void Switch_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<Switch>(parameters => parameters.Add(p => p.Checked, true));

        var button = cut.Find("button[data-slot='switch']");
        Assert.Null(button.GetAttribute("id"));
        Assert.Null(button.GetAttribute("aria-describedby"));
        Assert.Null(button.GetAttribute("aria-invalid"));
        Assert.Null(button.GetAttribute("data-invalid"));
        Assert.Equal("checked", button.GetAttribute("data-state"));
    }

    [Fact]
    public void RadioGroup_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<RadioGroup<string>>();

        var group = cut.Find("[data-slot='radio-group']");
        Assert.Null(group.GetAttribute("id"));
        Assert.Null(group.GetAttribute("aria-describedby"));
        Assert.Null(group.GetAttribute("aria-invalid"));
        Assert.Null(group.GetAttribute("data-invalid"));
    }

    [Fact]
    public void Slider_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<Slider>();

        var input = cut.Find("input[type='range']");
        Assert.Null(input.GetAttribute("id"));
        Assert.Null(input.GetAttribute("aria-describedby"));
        Assert.Null(input.GetAttribute("aria-invalid"));
        Assert.Null(input.GetAttribute("data-invalid"));
    }

    [Fact]
    public void Rating_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<Rating>();

        var rating = cut.Find("[data-slot='rating']");
        Assert.Null(rating.GetAttribute("id"));
        Assert.Null(rating.GetAttribute("aria-describedby"));
        Assert.Null(rating.GetAttribute("aria-invalid"));
        Assert.Null(rating.GetAttribute("data-invalid"));
    }

    /// <summary>
    /// Renders a label, one control, a description and an error region inside a <c>Field</c>, the
    /// composition the context wiring is meant to make hand-wiring-free.
    /// </summary>
    private IRenderedComponent<Field> RenderInField(Action<RenderTreeBuilder> control, bool invalid = true) =>
        Render<Field>(parameters => parameters
            .Add(field => field.Invalid, invalid)
            .AddChildContent(builder =>
            {
                AddPart<FieldLabel>(builder, 0, "Value");
                control(builder);
                AddPart<FieldDescription>(builder, 20, "Help text.");
                AddPart<FieldError>(builder, 30, null, ("Errors", new[] { "Value is required." }));
            }));

    /// <summary>
    /// Asserts the control id, the label target and the description/error ids of a wired control,
    /// plus the invalid state the field mirrors on it.
    /// </summary>
    private static void AssertWired(IRenderedComponent<Field> cut, string selector)
    {
        cut.WaitForAssertion(() =>
        {
            var control = cut.Find(selector);
            var controlId = control.GetAttribute("id");

            Assert.False(string.IsNullOrWhiteSpace(controlId));
            Assert.EndsWith("-control", controlId!, StringComparison.Ordinal);
            Assert.Equal(cut.Find("[data-slot='field-label']").GetAttribute("for"), controlId);

            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
            var errorId = cut.Find("[data-slot='field-error']").GetAttribute("id");
            Assert.False(string.IsNullOrWhiteSpace(descriptionId));
            Assert.False(string.IsNullOrWhiteSpace(errorId));

            var describedBy = control.GetAttribute("aria-describedby");
            Assert.NotNull(describedBy);
            Assert.Contains(descriptionId!, describedBy);
            Assert.Contains(errorId!, describedBy);

            Assert.Equal("true", control.GetAttribute("aria-invalid"));
            Assert.Equal("true", control.GetAttribute("data-invalid"));

            // The field id belongs to the control only; the wrappers must not duplicate it.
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
        string? content,
        params (string Name, object Value)[] attributes)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        var index = sequence + 1;
        foreach (var (name, value) in attributes)
        {
            builder.AddAttribute(index++, name, value);
        }

        if (content is not null)
        {
            builder.AddAttribute(index, "ChildContent", (RenderFragment)(child => child.AddContent(0, content)));
        }

        builder.CloseComponent();
    }
}
