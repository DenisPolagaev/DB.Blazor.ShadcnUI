using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>NumberField</c> contract: the InputGroup DOM (root slot, steppers, decimal input),
/// culture-aware formatting and parsing, rounding, clamping on blur, keyboard/stepper stepping,
/// disabled/read-only behaviour and the <c>EditForm</c> notification.
/// </summary>
public class NumberFieldTests : BunitContext
{
    private static readonly CultureInfo EnUs = new("en-US");
    private static readonly CultureInfo RuRu = new("ru-RU");
    private static readonly CultureInfo DeDe = new("de-DE");

    public NumberFieldTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private IRenderedComponent<NumberField> RenderField(
        Action<ComponentParameterCollectionBuilder<NumberField>>? configure = null) =>
        Render<NumberField>(parameters => configure?.Invoke(parameters));

    private static void Type(IRenderedComponent<NumberField> cut, string? text) =>
        cut.Find("input").TriggerEvent("oninput", new ChangeEventArgs { Value = text });

    private static void Blur(IRenderedComponent<NumberField> cut) =>
        cut.Find("input").TriggerEvent("onblur", new FocusEventArgs());

    private static void Key(IRenderedComponent<NumberField> cut, string key, bool shift = false) =>
        cut.Find("input").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = key, ShiftKey = shift });

    [Fact]
    public void NumberField_RendersTheRootGroupAndDecimalInput()
    {
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, 12m)
            .Add(p => p.AriaLabel, "Quantity")
            .Add(p => p.Placeholder, "0"));

        var root = cut.Find("div[data-slot='number-field']");
        Assert.Contains("cn-number-field", root.ClassName);

        var group = cut.Find("[data-slot='input-group']");
        Assert.Contains("cn-number-field-group", group.ClassName);

        var input = cut.Find("input");
        Assert.Equal("12", input.GetAttribute("value"));
        Assert.Equal("decimal", input.GetAttribute("inputmode"));
        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("spinbutton", input.GetAttribute("role"));
        Assert.Equal("Quantity", input.GetAttribute("aria-label"));

        // The steppers are real shadcn buttons with localized accessible names.
        Assert.Equal("Decrease", cut.Find("[data-slot='number-field-decrement']").GetAttribute("aria-label"));
        Assert.Equal("Increase", cut.Find("[data-slot='number-field-increment']").GetAttribute("aria-label"));
    }

    [Fact]
    public void NumberField_HidesTheSteppersWhenShowSteppersIsFalse()
    {
        var cut = RenderField(parameters => parameters.Add(p => p.ShowSteppers, false).Add(p => p.Value, 3m));

        Assert.Empty(cut.FindAll("[data-slot='number-field-decrement']"));
        Assert.Empty(cut.FindAll("[data-slot='number-field-increment']"));
        Assert.Single(cut.FindAll("input"));
    }

    [Fact]
    public void NumberField_FormatsWithTheCultureAndFormatString()
    {
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, 1234.56m)
            .Add(p => p.Culture, RuRu)
            .Add(p => p.Format, "N2"));

        Assert.Equal(1234.56m.ToString("N2", RuRu), cut.Find("input").GetAttribute("value"));

        var invariant = RenderField(parameters => parameters
            .Add(p => p.Value, 1234.5m)
            .Add(p => p.Culture, EnUs));

        // The default format follows the value scale, so 1234.5 is not rounded to 1235.
        Assert.Equal("1,234.5", invariant.Find("input").GetAttribute("value"));
    }

    [Theory]
    [InlineData("1 234,56", "en-US", "1234.56")]
    [InlineData("1 234,56", "ru-RU", "1234.56")]
    [InlineData("1\u00A0234,56", "ru-RU", "1234.56")]
    [InlineData("1.234,56", "ru-RU", "1234.56")]
    [InlineData("1,234.56", "en-US", "1234.56")]
    [InlineData("1,234", "en-US", "1234")]
    [InlineData("1,234", "ru-RU", "1.234")]
    [InlineData("1,234,567", "en-US", "1234567")]
    [InlineData("1.234.567", "en-US", "1234567")]
    [InlineData("1.234", "ru-RU", "1234")]
    [InlineData("-12,5", "de-DE", "-12.5")]
    [InlineData("+7", "en-US", "7")]
    [InlineData("12.", "en-US", "12")]
    public void NumberField_ParsesTolerantlyAcrossSeparators(string text, string culture, string expected)
    {
        var parsed = NumberField.TryParse(text, new CultureInfo(culture), out var value);

        Assert.True(parsed);
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1 2 3 a")]
    [InlineData("1-2")]
    public void NumberField_RejectsNonNumericText(string text)
    {
        Assert.False(NumberField.TryParse(text, EnUs, out _));
    }

    [Fact]
    public void NumberField_TypingUpdatesTheValueWithoutClampingUntilBlur()
    {
        decimal? value = 1m;
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Min, 0m)
            .Add(p => p.Max, 10m)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Type(cut, "42");

        Assert.Equal(42m, value);
        Assert.Equal("42", cut.Find("input").GetAttribute("value"));

        Blur(cut);

        Assert.Equal(10m, value);
        Assert.Equal("10", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void NumberField_ClampOnBlurCanBeDisabled()
    {
        decimal? value = 1m;
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Min, 0m)
            .Add(p => p.Max, 10m)
            .Add(p => p.ClampOnBlur, false)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Type(cut, "42");
        Blur(cut);

        Assert.Equal(42m, value);
        Assert.Equal("42", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void NumberField_InvalidDraftRevertsToTheCommittedValueOnBlur()
    {
        decimal? value = 5m;
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Type(cut, "not a number");
        Assert.Equal(5m, value);

        Blur(cut);

        Assert.Equal(5m, value);
        Assert.Equal("5", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void NumberField_EmptyDraftCommitsNull()
    {
        decimal? value = 5m;
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Type(cut, string.Empty);

        Assert.Null(value);
        Assert.Equal(string.Empty, cut.Find("input").GetAttribute("value"));

        Blur(cut);
        Assert.Null(value);
    }

    [Fact]
    public void NumberField_RoundsToTheConfiguredDecimals()
    {
        decimal? value = 0m;
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Decimals, 2)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Type(cut, "1.239");

        Assert.Equal(1.24m, value);

        Type(cut, "2.5");
        Assert.Equal(2.50m, value);

        Blur(cut);
        Assert.Equal(2.50m.ToString("N2", EnUs), cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void NumberField_SteppersStepAndDisableAtTheBounds()
    {
        var changes = new List<decimal?>();
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, 5m)
            .Add(p => p.Min, 4m)
            .Add(p => p.Max, 6m)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => changes.Add(next))));

        cut.Find("[data-slot='number-field-increment']").Click();
        Assert.Equal(6m, changes[^1]);
        Assert.True(cut.Find("[data-slot='number-field-increment']").HasAttribute("disabled"));

        cut.Find("[data-slot='number-field-decrement']").Click();
        cut.Find("[data-slot='number-field-decrement']").Click();
        Assert.Equal(4m, changes[^1]);
        Assert.True(cut.Find("[data-slot='number-field-decrement']").HasAttribute("disabled"));

        // A DOM event on the disabled button (which a browser would not dispatch) is still ignored.
        var count = changes.Count;
        cut.Find("[data-slot='number-field-decrement']").Click();
        Assert.Equal(count, changes.Count);
    }

    [Fact]
    public void NumberField_ArrowShiftAndPageKeysUseTenTimesTheStep()
    {
        decimal? value = 10m;
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Step, 1m)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Key(cut, "ArrowUp", shift: true);
        Assert.Equal(20m, value);

        Key(cut, "PageDown");
        Assert.Equal(10m, value);

        Key(cut, "ArrowDown");
        Assert.Equal(9m, value);
    }

    [Fact]
    public void NumberField_HomeAndEndGoToTheBounds()
    {
        decimal? value = 15m;
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Min, 10m)
            .Add(p => p.Max, 20m)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Key(cut, "Home");
        Assert.Equal(10m, value);

        Key(cut, "End");
        Assert.Equal(20m, value);
    }

    [Fact]
    public void NumberField_EnterCommitsAndReformatsTheDraft()
    {
        decimal? value = null;
        var cut = RenderField(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Culture, RuRu)
            .Add(p => p.Decimals, 2)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Type(cut, "1 234,56");
        Key(cut, "Enter");

        Assert.Equal(1234.56m, value);
        Assert.Equal(1234.56m.ToString("N2", RuRu), cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void NumberField_DisabledAndReadOnlyBlockEdits()
    {
        var cut = RenderField(parameters => parameters.Add(p => p.Value, 5m).Add(p => p.Disabled, true));

        Assert.True(cut.Find("input").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-slot='number-field-increment']").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-slot='number-field-decrement']").HasAttribute("disabled"));
        Assert.Equal("true", cut.Find("[data-slot='number-field']").GetAttribute("data-disabled"));

        var readOnly = RenderField(parameters => parameters.Add(p => p.Value, 5m).Add(p => p.ReadOnly, true));

        Assert.True(readOnly.Find("input").HasAttribute("readonly"));
        Assert.True(readOnly.Find("[data-slot='number-field-increment']").HasAttribute("disabled"));
        Assert.False(readOnly.Find("input").HasAttribute("disabled"));
    }

    [Fact]
    public void NumberField_NotifiesTheEditFormFieldAfterTheModelChanged()
    {
        var model = new NumberFieldModel { Amount = 1m };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        var updatedWhenNotified = false;
        context.OnFieldChanged += (_, args) =>
        {
            changed = args.FieldIdentifier;
            updatedWhenNotified = model.Amount == 12m;
        };

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<NumberField>(0);
                builder.AddAttribute(1, "Value", model.Amount);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<decimal?>(this, next => model.Amount = next));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<decimal?>>)(() => model.Amount));
                builder.CloseComponent();
            })));

        cut.Find("input").Input(new ChangeEventArgs { Value = "12" });

        Assert.Equal(12m, model.Amount);
        Assert.NotNull(changed);
        Assert.Equal(nameof(NumberFieldModel.Amount), changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
        Assert.True(updatedWhenNotified, "the model must be updated before the field notification");
    }

    [Fact]
    public void NumberField_FlagsInvalidFieldsForTheSkin()
    {
        var model = new NumberFieldModel { Amount = 4m };
        var context = new EditContext(model);
        var messages = new ValidationMessageStore(context);
        var field = FieldIdentifier.Create(() => model.Amount);
        messages.Add(field, "Too small");
        context.NotifyValidationStateChanged();

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<NumberField>(0);
                builder.AddAttribute(1, "Value", model.Amount);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<decimal?>(this, next => model.Amount = next));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<decimal?>>)(() => model.Amount));
                builder.CloseComponent();
            })));

        Assert.Equal("true", cut.Find("[data-slot='number-field']").GetAttribute("data-invalid"));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void NumberField_MergesConsumerClassesStylesAndAttributes()
    {
        var cut = RenderField(parameters => parameters
            .Add(p => p.Class, "w-64")
            .Add(p => p.Style, "margin-top: 2px")
            .AddUnmatched("data-testid", "field"));

        var root = cut.Find("[data-slot='number-field']");
        Assert.Contains("cn-number-field", root.ClassName);
        Assert.Contains("w-64", root.ClassName);
        Assert.Equal("margin-top: 2px", root.GetAttribute("style"));
        Assert.Equal("field", root.GetAttribute("data-testid"));
    }

    private sealed class NumberFieldModel
    {
        public decimal? Amount { get; set; }
    }
}
