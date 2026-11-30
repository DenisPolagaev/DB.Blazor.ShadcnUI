using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// F1 form integration: the reusable validators, the <see cref="FieldError"/> <c>For</c> binding and
/// the <c>EditForm</c> notification/aria-invalid contract of every retrofitted field.
/// </summary>
public class EditFormValidationTests : BunitContext
{
    public EditFormValidationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void EditContextBridge_IsNullSafeAndResolvesFieldIdentifiers()
    {
        EditContextBridge.NotifyFieldChanged(null, null);
        Assert.Null(EditContextBridge.Identifier(null));
        Assert.False(EditContextBridge.IsInvalid(null, null));
        Assert.Null(EditContextBridge.AriaInvalid(null, null));
        Assert.Null(EditContextBridge.Identifier(Field(() => "not a member")));

        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Name);

        var identifier = EditContextBridge.Identifier(field);
        Assert.NotNull(identifier);
        Assert.Equal(nameof(Model.Name), identifier!.Value.FieldName);
        Assert.Same(model, identifier.Value.Model);
        Assert.False(EditContextBridge.IsInvalid(context, field));
        Assert.Null(EditContextBridge.AriaInvalid(context, field));

        EditContextBridge.NotifyFieldChanged(context, field);
        EditContextBridge.NotifyFieldChanged(context, null);
    }

    [Fact]
    public void RequiredValidator_ShowsAndClearsTheMessage()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Name);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field);
            Error(builder, 10, field);
        });

        Assert.Empty(cut.FindAll("[role='alert']"));

        Submit(cut);

        Assert.Equal("Required", cut.Find("[role='alert']").TextContent.Trim());
        Assert.Single(context.GetValidationMessages(Identifier(field)));

        model.Name = "Ada";
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void LengthValidator_ChecksBothBounds()
    {
        var model = new Model { Name = "ab" };
        var context = new EditContext(model);
        var field = Field(() => model.Name);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnLengthValidator>(builder, 0, field, ("Min", 3), ("Max", 5));
            Error(builder, 10, field);
        });

        Submit(cut);
        Assert.Single(cut.FindAll("[role='alert']"));

        model.Name = "abcd";
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));

        model.Name = "abcdef";
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void RangeValidator_UsesIComparableBounds()
    {
        var model = new Model { Age = 17 };
        var context = new EditContext(model);
        var field = Field(() => model.Age);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRangeValidator>(builder, 0, field, ("Min", 18), ("Max", 65));
            Error(builder, 10, field);
        });

        Submit(cut);
        Assert.Single(cut.FindAll("[role='alert']"));

        model.Age = 30;
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));

        model.Age = 66;
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void RegexValidator_MatchesThePattern()
    {
        var model = new Model { Name = "abc" };
        var context = new EditContext(model);
        var field = Field(() => model.Name);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRegexValidator>(builder, 0, field, ("Pattern", "^[A-Z]{3}$"));
            Error(builder, 10, field);
        });

        Submit(cut);
        Assert.Single(cut.FindAll("[role='alert']"));

        model.Name = "ABC";
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void CompareValidator_ComparesAgainstAnotherExpression()
    {
        var model = new Model { Password = "secret", Confirm = "nope" };
        var context = new EditContext(model);
        var field = Field(() => model.Confirm);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnCompareValidator>(
                builder,
                0,
                field,
                ("CompareTo", Field(() => model.Password)),
                ("Operator", ComparisonOperator.Equal));
            Error(builder, 10, field);
        });

        Submit(cut);
        Assert.Single(cut.FindAll("[role='alert']"));

        model.Confirm = "secret";
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void CustomValidator_BooleanPredicateUsesTheMessage()
    {
        var model = new Model { Name = "ab" };
        var context = new EditContext(model);
        var field = Field(() => model.Name);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnCustomValidator>(
                builder,
                0,
                field,
                ("IsValid", (Func<object?, bool>)(value => value is string text && text.Length >= 3)),
                ("Message", "Too short"));
            Error(builder, 10, field);
        });

        Submit(cut);
        Assert.Equal("Too short", cut.Find("[role='alert']").TextContent.Trim());

        model.Name = "abc";
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void CustomValidator_MessageCallbackOverridesMessage()
    {
        var model = new Model { Name = "bad" };
        var context = new EditContext(model);
        var field = Field(() => model.Name);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnCustomValidator>(
                builder,
                0,
                field,
                ("Message", "ignored"),
                ("Validate", (Func<object?, string?>)(value => value is "bad" ? "Callback says no" : null)));
            Error(builder, 10, field);
        });

        Submit(cut);
        Assert.Equal("Callback says no", cut.Find("[role='alert']").TextContent.Trim());

        model.Name = "good";
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void DataAnnotationsValidator_ValidatesModelAttributes()
    {
        var model = new AnnotatedModel();
        var context = new EditContext(model);
        var field = Field(() => model.RequiredName);
        var cut = RenderForm(context, builder =>
        {
            builder.OpenComponent<ShadcnDataAnnotationsValidator>(0);
            builder.CloseComponent();
            Error(builder, 10, field);
        });

        Submit(cut);
        Assert.Single(cut.FindAll("[role='alert']"));

        model.RequiredName = "Ada";
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void Validator_CanSkipFieldChangedAndValidateOnSubmissionOnly()
    {
        var model = new Model { Name = "Ada" };
        var context = new EditContext(model);
        var field = Field(() => model.Name);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field, ("ValidateOnFieldChanged", false));
            Error(builder, 10, field);
        });

        model.Name = null;
        context.NotifyFieldChanged(Identifier(field));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));

        Submit(cut);
        Assert.Single(cut.FindAll("[role='alert']"));
    }

    [Fact]
    public void FieldError_ForRendersTheContextMessagesForThatField()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Name);
        var other = Field(() => model.Email);
        var store = new ValidationMessageStore(context);
        store.Add(Identifier(field), "First message");
        store.Add(Identifier(field), "Second message");
        store.Add(Identifier(other), "Wrong field");
        context.NotifyValidationStateChanged();

        var cut = RenderForm(context, builder =>
        {
            Error(builder, 0, field);
        });

        var alert = cut.Find("[role='alert']");
        Assert.Contains("First message", alert.TextContent);
        Assert.Contains("Second message", alert.TextContent);
        Assert.DoesNotContain("Wrong field", alert.TextContent);

        store.Clear();
        context.NotifyValidationStateChanged();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role='alert']")));
    }

    [Fact]
    public void Select_NotifiesTheFieldAndRendersAriaInvalid()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Choice);
        var changed = Watch(context, () => model.Choice == "banana");
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field);
            builder.OpenComponent<Select<string>>(10);
            builder.AddAttribute(11, "Value", model.Choice);
            builder.AddAttribute(12, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Choice = value));
            builder.AddAttribute(13, "ValueExpression", (Expression<Func<string?>>)(() => model.Choice));
            builder.AddAttribute(14, "Items", new[] { "apple", "banana" });
            builder.CloseComponent();
        });

        Submit(cut);
        AssertFieldInvalid(cut, "[data-slot='select-trigger']");

        cut.Find("[data-slot='select-trigger']").Click();
        cut.FindAll("[data-slot='select-item']")[1].Click();

        Assert.Equal("banana", model.Choice);
        AssertFieldChanged(changed, model, nameof(Model.Choice));
        cut.WaitForAssertion(() => AssertFieldValid(cut, "[data-slot='select-trigger']"));
    }

    [Fact]
    public void Combobox_NotifiesTheFieldAndRendersAriaInvalid()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Choice);
        var changed = Watch(context, () => model.Choice == "banana");
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field);
            builder.OpenComponent<Combobox<string>>(10);
            builder.AddAttribute(11, "Value", model.Choice);
            builder.AddAttribute(12, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Choice = value));
            builder.AddAttribute(13, "ValueExpression", (Expression<Func<string?>>)(() => model.Choice));
            builder.AddAttribute(14, "Items", new[] { "apple", "banana" });
            builder.AddAttribute(15, "Open", true);
            builder.AddAttribute(16, "OpenChanged", EventCallback.Factory.Create<bool>(this, _ => { }));
            builder.CloseComponent();
        });

        Submit(cut);
        AssertFieldInvalid(cut, "input[role='combobox']");

        cut.FindAll("[data-slot='combobox-item']")[1].Click();

        Assert.Equal("banana", model.Choice);
        AssertFieldChanged(changed, model, nameof(Model.Choice));
        cut.WaitForAssertion(() => AssertFieldValid(cut, "input[role='combobox']"));
    }

    [Fact]
    public void RadioGroup_NotifiesTheFieldAndRendersAriaInvalid()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Choice);
        var changed = Watch(context, () => model.Choice == "apple");
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field);
            builder.OpenComponent<RadioGroup<string>>(10);
            builder.AddAttribute(11, "Value", model.Choice);
            builder.AddAttribute(12, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Choice = value));
            builder.AddAttribute(13, "ValueExpression", (Expression<Func<string?>>)(() => model.Choice));
            builder.AddAttribute(14, "Items", new[] { "apple", "banana" });
            builder.CloseComponent();
        });

        Submit(cut);
        AssertFieldInvalid(cut, "[data-slot='radio-group']");

        cut.FindAll("[data-slot='radio-group-item']")[0].Click();

        Assert.Equal("apple", model.Choice);
        AssertFieldChanged(changed, model, nameof(Model.Choice));
        cut.WaitForAssertion(() => AssertFieldValid(cut, "[data-slot='radio-group']"));
    }

    [Fact]
    public void ToggleGroup_NotifiesTheFieldAndRendersAriaInvalid()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Choice);
        var changed = Watch(context, () => model.Choice == "apple");
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field);
            builder.OpenComponent<ToggleGroup<string>>(10);
            builder.AddAttribute(11, "Value", model.Choice);
            builder.AddAttribute(12, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Choice = value));
            builder.AddAttribute(13, "ValueExpression", (Expression<Func<string?>>)(() => model.Choice));
            builder.AddAttribute(14, "Items", new[] { "apple", "banana" });
            builder.CloseComponent();
        });

        Submit(cut);
        AssertFieldInvalid(cut, "[data-slot='toggle-group']");

        cut.FindAll("[data-slot='toggle-group-item']")[0].Click();

        Assert.Equal("apple", model.Choice);
        AssertFieldChanged(changed, model, nameof(Model.Choice));
        cut.WaitForAssertion(() => AssertFieldValid(cut, "[data-slot='toggle-group']"));
    }

    [Fact]
    public void Slider_NotifiesTheFieldAndRendersAriaInvalid()
    {
        var model = new Model { Volume = 0 };
        var context = new EditContext(model);
        var field = Field(() => model.Volume);
        var changed = Watch(context, () => model.Volume == 50);
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRangeValidator>(builder, 0, field, ("Min", 10), ("Max", 100));
            builder.OpenComponent<Slider>(10);
            builder.AddAttribute(11, "Value", model.Volume);
            builder.AddAttribute(12, "ValueChanged", EventCallback.Factory.Create<double>(this, value => model.Volume = value));
            builder.AddAttribute(13, "ValueExpression", (Expression<Func<double>>)(() => model.Volume));
            builder.AddAttribute(14, "Min", 10d);
            builder.AddAttribute(15, "Max", 100d);
            builder.CloseComponent();
        });

        Submit(cut);
        AssertFieldInvalid(cut, "[data-slot='slider']");

        cut.Find("input[type='range']").Input(new ChangeEventArgs { Value = "50" });

        Assert.Equal(50d, model.Volume);
        AssertFieldChanged(changed, model, nameof(Model.Volume));
        cut.WaitForAssertion(() => AssertFieldValid(cut, "[data-slot='slider']"));
    }

    [Fact]
    public async Task Slider_MultiThumbNotifiesTheValuesExpression()
    {
        var model = new Model { Values = new[] { 10d, 20d } };
        var context = new EditContext(model);
        var changed = Watch(context, () => model.Values.Contains(30d));
        var field = Field(() => model.Values);
        var cut = RenderForm(context, builder =>
        {
            builder.OpenComponent<Slider>(0);
            builder.AddAttribute(1, "Values", model.Values);
            builder.AddAttribute(2, "ValuesChanged", EventCallback.Factory.Create<IReadOnlyList<double>>(
                this,
                values => model.Values = values));
            builder.AddAttribute(3, "ValuesExpression", (Expression<Func<IReadOnlyList<double>>>)(() => model.Values));
            builder.CloseComponent();
        });

        await cut.InvokeAsync(() => cut.FindComponent<Slider>().Instance.SetThumbValueAsync(0, 30d));

        Assert.Contains(30d, model.Values);
        AssertFieldChanged(changed, model, nameof(Model.Values));
    }

    [Fact]
    public void Calendar_NotifiesTheFieldAndRendersAriaInvalid()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Date);
        var changed = Watch(context, () => model.Date == new DateOnly(2025, 1, 10));
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field);
            builder.OpenComponent<DB.Blazor.ShadcnUI.Components.Calendar>(10);
            builder.AddAttribute(11, "Month", new DateOnly(2025, 1, 1));
            builder.AddAttribute(12, "Selected", model.Date);
            builder.AddAttribute(13, "SelectedChanged", EventCallback.Factory.Create<DateOnly?>(this, value => model.Date = value));
            builder.AddAttribute(14, "ValueExpression", (Expression<Func<DateOnly?>>)(() => model.Date));
            builder.AddAttribute(15, "Culture", new CultureInfo("en-US"));
            builder.CloseComponent();
        });

        Submit(cut);
        AssertFieldInvalid(cut, "[data-slot='calendar']");

        cut.Find("button[data-day='1/10/2025']").Click();

        Assert.Equal(new DateOnly(2025, 1, 10), model.Date);
        AssertFieldChanged(changed, model, nameof(Model.Date));
        cut.WaitForAssertion(() => AssertFieldValid(cut, "[data-slot='calendar']"));
    }

    [Fact]
    public void InputOtp_NotifiesTheFieldAndRendersAriaInvalid()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Code);
        var changed = Watch(context, () => model.Code == "123456");
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field);
            builder.OpenComponent<InputOTP>(10);
            builder.AddAttribute(11, "Value", model.Code);
            builder.AddAttribute(12, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Code = value));
            builder.AddAttribute(13, "ValueExpression", (Expression<Func<string?>>)(() => model.Code));
            builder.CloseComponent();
        });

        Submit(cut);
        AssertFieldInvalid(cut, "input[data-pattern], input[type='text']");

        cut.Find("input[type='text']").Input(new ChangeEventArgs { Value = "123456" });

        Assert.Equal("123456", model.Code);
        AssertFieldChanged(changed, model, nameof(Model.Code));
        cut.WaitForAssertion(() => AssertFieldValid(cut, "input[type='text']"));
    }

    [Fact]
    public void NativeSelect_NotifiesTheFieldAndRendersAriaInvalid()
    {
        var model = new Model();
        var context = new EditContext(model);
        var field = Field(() => model.Country);
        var changed = Watch(context, () => model.Country == "apple");
        var cut = RenderForm(context, builder =>
        {
            Validator<ShadcnRequiredValidator>(builder, 0, field);
            builder.OpenComponent<NativeSelect>(10);
            builder.AddAttribute(11, "Value", model.Country);
            builder.AddAttribute(12, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Country = value));
            builder.AddAttribute(13, "ValueExpression", (Expression<Func<string?>>)(() => model.Country));
            builder.AddAttribute(14, "ChildContent", (RenderFragment)(select =>
            {
                select.OpenComponent<NativeSelectOption>(0);
                select.AddAttribute(1, "Value", "apple");
                select.AddAttribute(2, "ChildContent", (RenderFragment)(option => option.AddContent(0, "Apple")));
                select.CloseComponent();
                select.OpenComponent<NativeSelectOption>(5);
                select.AddAttribute(6, "Value", "banana");
                select.AddAttribute(7, "ChildContent", (RenderFragment)(option => option.AddContent(0, "Banana")));
                select.CloseComponent();
            }));
            builder.CloseComponent();
        });

        Submit(cut);
        AssertFieldInvalid(cut, "[data-slot='native-select']");

        cut.Find("[data-slot='native-select']").Change("apple");

        Assert.Equal("apple", model.Country);
        AssertFieldChanged(changed, model, nameof(Model.Country));
        cut.WaitForAssertion(() => AssertFieldValid(cut, "[data-slot='native-select']"));
    }

    private IRenderedComponent<EditForm> RenderForm(EditContext context, Action<RenderTreeBuilder> build) =>
        Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder => build(builder))));

    private static void Submit(IRenderedComponent<EditForm> cut) =>
        cut.Find("form").Submit();

    private static void AssertFieldInvalid(IRenderedComponent<EditForm> cut, string selector)
    {
        var element = cut.Find(selector);
        Assert.Equal("true", element.GetAttribute("aria-invalid"));
        Assert.Equal("true", element.GetAttribute("data-invalid"));
    }

    private static void AssertFieldValid(IRenderedComponent<EditForm> cut, string selector)
    {
        var element = cut.Find(selector);
        Assert.Null(element.GetAttribute("aria-invalid"));
        Assert.Null(element.GetAttribute("data-invalid"));
    }

    private static Expression<Func<object?>> Field<T>(Expression<Func<T>> expression)
    {
        var body = Expression.Convert(expression.Body, typeof(object));
        return Expression.Lambda<Func<object?>>(body, expression.Parameters);
    }

    private static FieldIdentifier Identifier(Expression<Func<object?>> field) =>
        EditContextBridge.Identifier(field) ?? throw new InvalidOperationException("The expression does not describe a field.");

    private static void Validator<T>(
        RenderTreeBuilder builder,
        int sequence,
        Expression<Func<object?>> field,
        params (string Name, object? Value)[] attributes)
        where T : IComponent
    {
        builder.OpenComponent<T>(sequence);
        builder.AddAttribute(sequence + 1, nameof(ShadcnValidatorBase.For), field);
        var index = sequence + 2;
        foreach (var (name, value) in attributes)
        {
            builder.AddAttribute(index++, name, value);
        }

        builder.CloseComponent();
    }

    private static void Error(RenderTreeBuilder builder, int sequence, Expression<Func<object?>> field)
    {
        builder.OpenComponent<FieldError>(sequence);
        builder.AddAttribute(sequence + 1, nameof(DB.Blazor.ShadcnUI.Components.FieldError.For), field);
        builder.CloseComponent();
    }

    private static (Func<FieldIdentifier?> Changed, Func<bool> Updated) Watch(EditContext context, Func<bool> modelUpdated)
    {
        FieldIdentifier? changed = null;
        var updated = false;
        context.OnFieldChanged += (_, args) =>
        {
            changed = args.FieldIdentifier;
            updated = modelUpdated();
        };

        return (() => changed, () => updated);
    }

    private static void AssertFieldChanged(
        (Func<FieldIdentifier?> Changed, Func<bool> Updated) watch,
        Model model,
        string fieldName)
    {
        var changed = watch.Changed();
        Assert.NotNull(changed);
        Assert.Equal(fieldName, changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
        Assert.True(watch.Updated(), "the bound model must be updated before the field notification");
    }

    private sealed class Model
    {
        public string? Name { get; set; }

        public string? Email { get; set; }

        public string? Password { get; set; }

        public string? Confirm { get; set; }

        public int Age { get; set; }

        public double Volume { get; set; }

        public IReadOnlyList<double> Values { get; set; } = [];

        public string? Choice { get; set; }

        public string? Country { get; set; }

        public string? Code { get; set; }

        public DateOnly? Date { get; set; }
    }

    private sealed class AnnotatedModel
    {
        [Required]
        public string? RequiredName { get; set; }
    }
}
