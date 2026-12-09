using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Plan 1 core-form parity: the additive <c>Required</c>/<c>Id</c>/<c>AriaLabel</c>/native-attribute
/// parameters, the <c>Id</c> and <c>aria-*</c> pass-through contract, explicit-parameter precedence
/// over splatted attributes, and the guarded Min/Max/Step behaviour of the assigned controls.
/// </summary>
public class Plan1CoreFormsTests : BunitContext
{
    public Plan1CoreFormsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void Input_NewParametersRenderOnTheNativeInput()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Id, "email-field")
            .Add(p => p.Required, true)
            .Add(p => p.AriaLabel, "Email")
            .Add(p => p.AutoComplete, "email")
            .Add(p => p.MaxLength, 120)
            .Add(p => p.MinLength, 3)
            .Add(p => p.Pattern, "[^@]+@[^@]+")
            .Add(p => p.SpellCheck, false)
            .Add(p => p.AutoFocus, true));

        var input = cut.Find("input[data-slot='input']");
        Assert.Equal("email-field", input.GetAttribute("id"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("Email", input.GetAttribute("aria-label"));
        Assert.Equal("email", input.GetAttribute("autocomplete"));
        Assert.Equal("120", input.GetAttribute("maxlength"));
        Assert.Equal("3", input.GetAttribute("minlength"));
        Assert.Equal("[^@]+@[^@]+", input.GetAttribute("pattern"));
        Assert.Equal("false", input.GetAttribute("spellcheck"));
        Assert.True(input.HasAttribute("autofocus"));
    }

    [Fact]
    public void Input_TypedParametersWinOverSplattedSiblings()
    {
        IReadOnlyDictionary<string, object> splat = new Dictionary<string, object>
        {
            ["id"] = "splat-id",
            ["aria-label"] = "splat-label",
            ["data-testid"] = "still-here",
        };

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Id, "typed-id")
            .Add(p => p.AriaLabel, "typed-label")
            .Add(p => p.AdditionalAttributes, splat));

        var input = cut.Find("input");
        Assert.Equal("typed-id", input.GetAttribute("id"));
        Assert.Equal("typed-label", input.GetAttribute("aria-label"));
        Assert.Equal("still-here", input.GetAttribute("data-testid"));
    }

    [Fact]
    public void Input_SplattedIdStillWorksWhenTheTypedIdIsNull()
    {
        IReadOnlyDictionary<string, object> splat = new Dictionary<string, object>
        {
            ["id"] = "splat-id",
            ["aria-label"] = "splat-label",
            ["aria-describedby"] = "hint",
        };

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.AdditionalAttributes, splat));

        var input = cut.Find("input");
        Assert.Equal("splat-id", input.GetAttribute("id"));
        Assert.Equal("splat-label", input.GetAttribute("aria-label"));
        Assert.Equal("hint", input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Input_ClassParameterWinsOverSplattedClass()
    {
        IReadOnlyDictionary<string, object> splat = new Dictionary<string, object>
        {
            ["class"] = "p-9 extra-splat",
        };

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Class, "p-2")
            .Add(p => p.AdditionalAttributes, splat));

        var classes = cut.Find("input").ClassName;
        Assert.Contains("cn-input", classes);
        Assert.Contains("p-2", classes);
        Assert.Contains("extra-splat", classes);
        Assert.DoesNotContain("p-9", classes);
    }

    [Fact]
    public void Textarea_NewParametersRenderOnTheNativeTextarea()
    {
        var cut = Render<Textarea>(parameters => parameters
            .Add(p => p.Id, "bio")
            .Add(p => p.Rows, 6)
            .Add(p => p.MaxLength, 400)
            .Add(p => p.MinLength, 10)
            .Add(p => p.Required, true)
            .Add(p => p.AriaLabel, "Biography")
            .Add(p => p.AutoComplete, "off")
            .Add(p => p.InputMode, "text")
            .Add(p => p.Wrap, "hard"));

        var textarea = cut.Find("textarea");
        Assert.Equal("bio", textarea.GetAttribute("id"));
        Assert.Equal("6", textarea.GetAttribute("rows"));
        Assert.Equal("400", textarea.GetAttribute("maxlength"));
        Assert.Equal("10", textarea.GetAttribute("minlength"));
        Assert.True(textarea.HasAttribute("required"));
        Assert.Equal("Biography", textarea.GetAttribute("aria-label"));
        Assert.Equal("off", textarea.GetAttribute("autocomplete"));
        Assert.Equal("text", textarea.GetAttribute("inputmode"));
        Assert.Equal("hard", textarea.GetAttribute("wrap"));
    }

    [Fact]
    public void NumberField_NewParametersRenderOnTheNumericInput()
    {
        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Id, "quantity")
            .Add(p => p.Required, true)
            .Add(p => p.AutoComplete, "off")
            .Add(p => p.InputMode, "numeric")
            .Add(p => p.Value, 2m));

        var input = cut.Find("input");
        Assert.Equal("quantity", input.GetAttribute("id"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("off", input.GetAttribute("autocomplete"));
        Assert.Equal("numeric", input.GetAttribute("inputmode"));
    }

    [Fact]
    public void NumberField_InvertedBoundsAreSwappedWithoutThrowing()
    {
        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 20m)
            .Add(p => p.Min, 10m)
            .Add(p => p.Max, 5m));

        var input = cut.Find("input");
        Assert.Equal("5", input.GetAttribute("aria-valuemin"));
        Assert.Equal("10", input.GetAttribute("aria-valuemax"));

        cut.Find("input").TriggerEvent("onblur", new FocusEventArgs());
        Assert.Equal(10m, cut.Instance.Value);
    }

    [Fact]
    public void NumberField_NonPositiveStepFallsBackToOne()
    {
        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 0m)
            .Add(p => p.Step, 0m));

        cut.Find("[data-slot='number-field-increment']").Click();

        Assert.Equal(1m, cut.Instance.Value);
    }

    [Fact]
    public void NumberField_EmptyDraftCommitsNullWithoutThrowing()
    {
        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 5m)
            .Add(p => p.Min, 0m)
            .Add(p => p.Max, 10m));

        cut.Find("input").Input(new ChangeEventArgs { Value = string.Empty });
        cut.Find("input").TriggerEvent("onblur", new FocusEventArgs());

        Assert.Null(cut.Instance.Value);
    }

    [Fact]
    public void DatePicker_RequiredAndIdRenderOnTheTextField()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(p => p.Id, "delivery-date")
            .Add(p => p.Required, true));

        var input = cut.Find("input[data-slot='date-picker-input']");
        Assert.Equal("delivery-date", input.GetAttribute("id"));
        Assert.True(input.HasAttribute("required"));
    }

    [Fact]
    public void DatePicker_InvertedBoundsAreSwappedWithoutThrowing()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(p => p.Value, new DateTime(2026, 11, 15))
            .Add(p => p.Open, true)
            .Add(p => p.Min, new DateTime(2026, 11, 20))
            .Add(p => p.Max, new DateTime(2026, 11, 10)));

        Assert.NotNull(cut.Find("button[data-day='11/5/2026']").GetAttribute("disabled"));
        Assert.NotNull(cut.Find("button[data-day='11/25/2026']").GetAttribute("disabled"));
        Assert.Null(cut.Find("button[data-day='11/15/2026']").GetAttribute("disabled"));
    }

    [Fact]
    public void DatePicker_SecondsStepReachesTheTimeRow()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .Add(p => p.Value, new DateTime(2026, 11, 15, 9, 30, 0))
            .Add(p => p.Open, true)
            .Add(p => p.ShowTime, true)
            .Add(p => p.ShowSeconds, true)
            .Add(p => p.SecondsStep, 5));

        Assert.Equal(5, cut.FindComponent<TimePicker>().Instance.SecondStep);
    }

    [Fact]
    public void DatePicker_FooterTemplateRenders()
    {
        RenderFragment footer = builder => builder.AddContent(0, "Pick a weekday");

        var cut = Render<DatePicker>(parameters => parameters
            .Add(p => p.Open, true)
            .Add(p => p.FooterTemplate, footer));

        Assert.Equal("Pick a weekday", cut.Find("[data-slot='date-picker-footer']").TextContent.Trim());
    }

    [Fact]
    public void TimePicker_RequiredAndIdRenderOnTheTextField()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(p => p.Id, "alarm")
            .Add(p => p.Required, true));

        var input = cut.Find("input[data-slot='time-picker-input']");
        Assert.Equal("alarm", input.GetAttribute("id"));
        Assert.True(input.HasAttribute("required"));
    }

    [Fact]
    public void TimePicker_ClearableFalseHidesTheClearButton()
    {
        var withClear = Render<TimePicker>(parameters => parameters
            .Add(p => p.Value, new TimeOnly(10, 30)));
        withClear.Find("[data-slot='popover-trigger']").Click();

        Assert.NotEmpty(withClear.FindAll("[data-slot='time-picker-clear']"));

        var withoutClear = Render<TimePicker>(parameters => parameters
            .Add(p => p.Value, new TimeOnly(10, 30))
            .Add(p => p.Clearable, false));
        withoutClear.Find("[data-slot='popover-trigger']").Click();

        Assert.Empty(withoutClear.FindAll("[data-slot='time-picker-clear']"));
    }

    [Fact]
    public void TimePicker_InvertedBoundsAreSwappedWithoutThrowing()
    {
        var cut = Render<TimePicker>(parameters => parameters
            .Add(p => p.Value, new TimeOnly(10, 0))
            .Add(p => p.Min, new TimeOnly(17, 0))
            .Add(p => p.Max, new TimeOnly(9, 0)));

        cut.Find("input[data-slot='time-picker-input']").Input(new ChangeEventArgs { Value = "07:15" });
        cut.Find("input[data-slot='time-picker-input']").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(new TimeOnly(9, 0), cut.Instance.Value);

        cut.Find("input[data-slot='time-picker-input']").Input(new ChangeEventArgs { Value = "18:45" });
        cut.Find("input[data-slot='time-picker-input']").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(new TimeOnly(17, 0), cut.Instance.Value);
    }

    [Fact]
    public void DurationPicker_RequiredAndIdRenderOnTheTextField()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(p => p.Id, "lead-time")
            .Add(p => p.Required, true)
            .Add(p => p.Value, TimeSpan.FromMinutes(30)));

        var input = cut.Find("input[data-slot='duration-picker-input']");
        Assert.Equal("lead-time", input.GetAttribute("id"));
        Assert.True(input.HasAttribute("required"));
    }

    [Fact]
    public void NativeSelect_NewParametersRenderOnTheSelect()
    {
        var cut = Render<NativeSelect>(parameters => parameters
            .Add(p => p.Id, "fruit")
            .Add(p => p.Required, true)
            .Add(p => p.AriaLabel, "Fruit")
            .Add(p => p.Multiple, true));

        var select = cut.Find("select");
        Assert.Equal("fruit", select.GetAttribute("id"));
        Assert.True(select.HasAttribute("required"));
        Assert.Equal("Fruit", select.GetAttribute("aria-label"));
        Assert.True(select.HasAttribute("multiple"));
    }

    [Fact]
    public void Checkbox_RequiredAriaLabelAndIdRender()
    {
        var cut = Render<Checkbox>(parameters => parameters
            .Add(p => p.Id, "terms")
            .Add(p => p.Required, true)
            .Add(p => p.AriaLabel, "Accept terms"));

        var button = cut.Find("button[data-slot='checkbox']");
        Assert.Equal("terms", button.GetAttribute("id"));
        Assert.Equal("true", button.GetAttribute("aria-required"));
        Assert.Equal("Accept terms", button.GetAttribute("aria-label"));
    }

    [Fact]
    public void Switch_RequiredAriaLabelAndIdRender()
    {
        var cut = Render<Switch>(parameters => parameters
            .Add(p => p.Id, "notifications")
            .Add(p => p.Required, true)
            .Add(p => p.AriaLabel, "Notifications"));

        var button = cut.Find("button[data-slot='switch']");
        Assert.Equal("notifications", button.GetAttribute("id"));
        Assert.Equal("true", button.GetAttribute("aria-required"));
        Assert.Equal("Notifications", button.GetAttribute("aria-label"));
    }

    [Fact]
    public void RadioGroup_RequiredBecomesAriaRequiredOnTheGroup()
    {
        var cut = Render<RadioGroup<string>>(parameters => parameters
            .Add(p => p.Id, "plan")
            .Add(p => p.Required, true)
            .Add(p => p.AriaLabel, "Plan"));

        var group = cut.Find("[data-slot='radio-group']");
        Assert.Equal("plan", group.GetAttribute("id"));
        Assert.Equal("true", group.GetAttribute("aria-required"));
        Assert.Equal("Plan", group.GetAttribute("aria-label"));
    }

    [Fact]
    public void Slider_NameRequiredAndIdRenderOnTheRangeInput()
    {
        var cut = Render<Slider>(parameters => parameters
            .Add(p => p.Id, "volume")
            .Add(p => p.Name, "volume")
            .Add(p => p.Required, true)
            .Add(p => p.Value, 30d));

        var input = cut.Find("input[type='range']");
        Assert.Equal("volume", input.GetAttribute("id"));
        Assert.Equal("volume", input.GetAttribute("name"));
        Assert.True(input.HasAttribute("required"));
    }

    [Fact]
    public void Slider_InvertedBoundsAndZeroStepAreGuarded()
    {
        var cut = Render<Slider>(parameters => parameters
            .Add(p => p.Min, 90d)
            .Add(p => p.Max, 10d)
            .Add(p => p.Step, 0d)
            .Add(p => p.Value, 50d));

        var input = cut.Find("input[type='range']");
        Assert.Equal("10", input.GetAttribute("min"));
        Assert.Equal("90", input.GetAttribute("max"));
        Assert.Equal("1", input.GetAttribute("step"));
        Assert.Equal("50%", cut.Find("[data-slot='slider-range']").GetAttribute("style")!.Replace("width: ", string.Empty));
    }

    [Fact]
    public void Rating_NonPositiveMaxFallsBackToFiveStars()
    {
        var cut = Render<Rating>(parameters => parameters.Add(p => p.Max, 0d));

        Assert.Equal(5, cut.FindAll("button[data-slot='rating-item']").Count);
    }

    [Fact]
    public void Rating_NameRequiredAndIdRender()
    {
        var cut = Render<Rating>(parameters => parameters
            .Add(p => p.Id, "score")
            .Add(p => p.Name, "score")
            .Add(p => p.Required, true)
            .Add(p => p.Value, 3d));

        var group = cut.Find("[data-slot='rating']");
        Assert.Equal("score", group.GetAttribute("id"));
        Assert.Equal("true", group.GetAttribute("aria-required"));

        var hidden = cut.Find("input[type='hidden']");
        Assert.Equal("score", hidden.GetAttribute("name"));
        Assert.Equal("3", hidden.GetAttribute("value"));
    }

    [Fact]
    public void AdditionalAttributes_AriaPassThroughStillWorks()
    {
        var cut = Render<DatePicker>(parameters => parameters
            .AddUnmatched("aria-invalid", "true")
            .AddUnmatched("aria-describedby", "date-hint"));

        var root = cut.Find("[data-slot='date-picker']");
        Assert.Equal("true", root.GetAttribute("aria-invalid"));
        Assert.Equal("date-hint", root.GetAttribute("aria-describedby"));
    }
}
