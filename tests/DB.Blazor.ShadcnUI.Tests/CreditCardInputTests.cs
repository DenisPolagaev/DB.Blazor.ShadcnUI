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
/// Pins the <c>CreditCardInput</c> contract: brand detection, Luhn, number/expiry grouping, CVC
/// lengths, validation, individual and model binding, the preview flip, disabled/read-only,
/// EditForm notification and the public static helpers.
/// </summary>
public class CreditCardInputTests : BunitContext
{
    public CreditCardInputTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IElement Input(IRenderedComponent<CreditCardInput> cut, string slot) =>
        cut.Find($"[data-slot='{slot}']");

    [Theory]
    [InlineData("4242424242424242", CreditCardBrand.Visa)]
    [InlineData("5555555555554444", CreditCardBrand.Mastercard)]
    [InlineData("2221000000000009", CreditCardBrand.Mastercard)]
    [InlineData("378282246310005", CreditCardBrand.AmericanExpress)]
    [InlineData("6011111111111117", CreditCardBrand.Discover)]
    [InlineData("3530111333300000", CreditCardBrand.Jcb)]
    [InlineData("30569309025904", CreditCardBrand.DinersClub)]
    [InlineData("6200000000000005", CreditCardBrand.UnionPay)]
    [InlineData("6759649826438453", CreditCardBrand.Maestro)]
    public void DetectBrand_RecognisesEveryNetwork(string number, CreditCardBrand expected)
    {
        Assert.Equal(expected, CreditCardInput.DetectBrand(number));
    }

    [Fact]
    public void DetectBrand_UnknownForAnEmptyOrUnrecognisedNumber()
    {
        Assert.Equal(CreditCardBrand.Unknown, CreditCardInput.DetectBrand(null));
        Assert.Equal(CreditCardBrand.Unknown, CreditCardInput.DetectBrand("999999"));
    }

    [Fact]
    public void PassesLuhn_AcceptsKnownTestNumbersAndRejectsAChecksumError()
    {
        Assert.True(CreditCardInput.PassesLuhn("4242424242424242"));
        Assert.True(CreditCardInput.PassesLuhn("378282246310005"));
        Assert.False(CreditCardInput.PassesLuhn("4242424242424241"));
        Assert.False(CreditCardInput.PassesLuhn(string.Empty));
    }

    [Theory]
    [InlineData("4242424242424242", "4242 4242 4242 4242")]
    [InlineData("378282246310005", "3782 822463 10005")]
    [InlineData("30569309025904", "3056 930902 5904")]
    [InlineData("4242-4242-4242-4242", "4242 4242 4242 4242")]
    public void FormatNumber_GroupsByNetwork(string number, string expected)
    {
        Assert.Equal(expected, CreditCardInput.FormatNumber(number));
    }

    [Theory]
    [InlineData("1", "1")]
    [InlineData("12", "12")]
    [InlineData("122", "12/2")]
    [InlineData("1225", "12/25")]
    [InlineData("12/25", "12/25")]
    [InlineData("122599", "12/25")]
    public void FormatExpiry_NormalisesToMonthYear(string raw, string expected)
    {
        Assert.Equal(expected, CreditCardInput.FormatExpiry(raw));
    }

    [Fact]
    public void TryParseExpiry_AndIsExpiredWorkOnTheNormalisedForm()
    {
        Assert.True(CreditCardInput.TryParseExpiry("12/29", out var month, out var year));
        Assert.Equal(12, month);
        Assert.Equal(2029, year);

        Assert.False(CreditCardInput.TryParseExpiry("13/29", out _, out _));
        Assert.False(CreditCardInput.TryParseExpiry("1/29", out _, out _));

        Assert.True(CreditCardInput.IsExpired("01/24", new DateOnly(2026, 12, 1)));
        Assert.False(CreditCardInput.IsExpired("12/26", new DateOnly(2026, 12, 1)));
        Assert.False(CreditCardInput.IsExpired("01/27", new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void CreditCardInput_RendersThePreviewAndEveryField()
    {
        var cut = Render<CreditCardInput>();

        Assert.NotNull(cut.Find("[data-slot='credit-card-preview']"));
        Assert.NotNull(cut.Find("[data-slot='credit-card-front']"));
        Assert.NotNull(cut.Find("[data-slot='credit-card-back']"));
        Assert.NotNull(Input(cut, "credit-card-number"));
        Assert.NotNull(Input(cut, "credit-card-expiry"));
        Assert.NotNull(Input(cut, "credit-card-cvc"));
        Assert.NotNull(Input(cut, "credit-card-name"));
        Assert.Equal("unknown", cut.Find("[data-slot='credit-card-input']").GetAttribute("data-brand"));
    }

    [Fact]
    public void CreditCardInput_TypingANumberFormatsItAndRaisesBothCallbacks()
    {
        var numbers = new List<string?>();
        var values = new List<CreditCardValue>();
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.NumberChanged, (string? value) => numbers.Add(value))
            .Add(component => component.ValueChanged, (CreditCardValue value) => values.Add(value)));

        Input(cut, "credit-card-number").Input(new ChangeEventArgs { Value = "4242424242424242" });

        Assert.Equal("4242 4242 4242 4242", cut.Instance.Number);
        Assert.Equal("4242 4242 4242 4242", Input(cut, "credit-card-number").GetAttribute("value"));
        Assert.Equal(CreditCardBrand.Visa, cut.Instance.EffectiveBrand);
        Assert.Equal("visa", cut.Find("[data-slot='credit-card-input']").GetAttribute("data-brand"));
        Assert.Equal("4242 4242 4242 4242", Assert.Single(numbers));
        Assert.Equal(CreditCardBrand.Visa, Assert.Single(values).Brand);
    }

    [Fact]
    public void CreditCardInput_UsesTheAmericanExpressGroupingAndCvcLength()
    {
        var cut = Render<CreditCardInput>();

        Input(cut, "credit-card-number").Input(new ChangeEventArgs { Value = "378282246310005" });

        Assert.Equal("3782 822463 10005", Input(cut, "credit-card-number").GetAttribute("value"));
        Assert.Equal(CreditCardBrand.AmericanExpress, cut.Instance.EffectiveBrand);

        Input(cut, "credit-card-cvc").Input(new ChangeEventArgs { Value = "12345" });

        Assert.Equal("1234", cut.Instance.Cvc);
        Assert.Equal("1234", Input(cut, "credit-card-cvc").GetAttribute("value"));
        Assert.Equal("1234", Input(cut, "credit-card-cvc").GetAttribute("placeholder"));
    }

    [Fact]
    public void CreditCardInput_TypingAnExpiryAddsTheSlash()
    {
        var expiries = new List<string?>();
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.ExpiryChanged, (string? value) => expiries.Add(value)));

        Input(cut, "credit-card-expiry").Input(new ChangeEventArgs { Value = "1225" });

        Assert.Equal("12/25", cut.Instance.Expiry);
        Assert.Equal("12/25", Input(cut, "credit-card-expiry").GetAttribute("value"));
        Assert.Equal("12/25", Assert.Single(expiries));
    }

    [Fact]
    public void CreditCardInput_CvcIsCappedAtThreeForNonAmexCards()
    {
        var cut = Render<CreditCardInput>();
        Input(cut, "credit-card-number").Input(new ChangeEventArgs { Value = "4242424242424242" });

        Input(cut, "credit-card-cvc").Input(new ChangeEventArgs { Value = "1234" });

        Assert.Equal("123", cut.Instance.Cvc);
    }

    [Fact]
    public void CreditCardInput_ValidatesACompleteValidCard()
    {
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Value, new CreditCardValue
            {
                Number = "4242 4242 4242 4242",
                Expiry = "12/29",
                Cvc = "123",
                Name = "Jane Appleseed",
            }));

        Assert.True(cut.Instance.IsValid);
        Assert.Empty(cut.Instance.Validate());
        Assert.True(cut.Instance.Value!.IsValid);
        Assert.Equal("4242", cut.Instance.Value.Last4);
    }

    [Fact]
    public void CreditCardInput_ReportsAChecksumError()
    {
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Value, new CreditCardValue { Number = "4242 4242 4242 4241" }));

        Assert.False(cut.Instance.IsValid);
        Assert.Contains(cut.Instance.Validate(), message => message.Contains("invalid", StringComparison.Ordinal));
    }

    [Fact]
    public void CreditCardInput_ReportsExpiryAndCvcErrorsByBrand()
    {
        var badMonth = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Value, new CreditCardValue { Expiry = "13/29" }));
        Assert.Contains(badMonth.Instance.Validate(), message => message.Contains("month", StringComparison.Ordinal));

        var shortExpiry = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Value, new CreditCardValue { Expiry = "12/2" }));
        Assert.Contains(shortExpiry.Instance.Validate(), message => message.Contains("MM/YY", StringComparison.Ordinal));

        var amex = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Value, new CreditCardValue
            {
                Number = "3782 822463 10005",
                Cvc = "123",
            }));
        Assert.Contains(amex.Instance.Validate(), message => message.Contains("4 digits", StringComparison.Ordinal));

        var visa = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Value, new CreditCardValue
            {
                Number = "4242 4242 4242 4242",
                Cvc = "123",
            }));
        Assert.Empty(visa.Instance.Validate());
    }

    [Fact]
    public void CreditCardInput_AnEmptyCardIsValid()
    {
        var cut = Render<CreditCardInput>();

        Assert.True(cut.Instance.IsValid);
        Assert.Empty(cut.Instance.Validate());
        Assert.Empty(CreditCardInput.ValidateValue(null));
    }

    [Fact]
    public void CreditCardInput_ShowFlagsHideTheOptionalFieldsAndPreview()
    {
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.ShowCvc, false)
            .Add(component => component.ShowName, false)
            .Add(component => component.ShowPreview, false));

        Assert.Empty(cut.FindAll("[data-slot='credit-card-cvc']"));
        Assert.Empty(cut.FindAll("[data-slot='credit-card-name']"));
        Assert.Empty(cut.FindAll("[data-slot='credit-card-preview']"));
        Assert.NotNull(Input(cut, "credit-card-number"));
        Assert.NotNull(Input(cut, "credit-card-expiry"));
    }

    [Fact]
    public void CreditCardInput_DisabledDoesNotEdit()
    {
        var values = new List<CreditCardValue>();
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Disabled, true)
            .Add(component => component.ValueChanged, (CreditCardValue value) => values.Add(value)));

        Assert.NotNull(Input(cut, "credit-card-number").GetAttribute("disabled"));
        Assert.NotNull(Input(cut, "credit-card-expiry").GetAttribute("disabled"));
        Assert.NotNull(Input(cut, "credit-card-cvc").GetAttribute("disabled"));

        Input(cut, "credit-card-number").Input(new ChangeEventArgs { Value = "4242424242424242" });

        Assert.Empty(values);
        Assert.Empty(cut.Instance.Number ?? string.Empty);
    }

    [Fact]
    public void CreditCardInput_ReadOnlyDoesNotEdit()
    {
        var values = new List<CreditCardValue>();
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.ReadOnly, true)
            .Add(component => component.ValueChanged, (CreditCardValue value) => values.Add(value)));

        Assert.NotNull(Input(cut, "credit-card-number").GetAttribute("readonly"));
        Input(cut, "credit-card-number").Input(new ChangeEventArgs { Value = "4242424242424242" });

        Assert.Empty(values);
    }

    [Fact]
    public void CreditCardInput_AdoptsAnInitialValueAndExplicitBrand()
    {
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Value, new CreditCardValue
            {
                Number = "4242 4242 4242 4242",
                Expiry = "12/29",
                Cvc = "123",
                Name = "Jane Appleseed",
                Brand = CreditCardBrand.Visa,
            }));

        Assert.Equal("4242 4242 4242 4242", Input(cut, "credit-card-number").GetAttribute("value"));
        Assert.Equal("12/29", Input(cut, "credit-card-expiry").GetAttribute("value"));
        Assert.Equal("123", Input(cut, "credit-card-cvc").GetAttribute("value"));
        Assert.Equal("Jane Appleseed", Input(cut, "credit-card-name").GetAttribute("value"));
        Assert.Equal(CreditCardBrand.Visa, cut.Instance.EffectiveBrand);
    }

    [Fact]
    public void CreditCardInput_ClearingTheBoundValueClearsTheFields()
    {
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.Value, new CreditCardValue
            {
                Number = "4242 4242 4242 4242",
                Expiry = "12/29",
                Cvc = "123",
                Name = "Jane Appleseed",
            }));

        cut.Render(parameters => parameters
            .Add(component => component.Value, (CreditCardValue?)null));

        Assert.Equal(string.Empty, Input(cut, "credit-card-number").GetAttribute("value"));
        Assert.Equal(string.Empty, Input(cut, "credit-card-expiry").GetAttribute("value"));
        Assert.Equal(string.Empty, Input(cut, "credit-card-cvc").GetAttribute("value"));
        Assert.Equal(string.Empty, Input(cut, "credit-card-name").GetAttribute("value"));
    }

    [Fact]
    public void CreditCardInput_FocusingTheCvcFlipsTheCard()
    {
        var cut = Render<CreditCardInput>();
        var face = cut.Find("[data-slot='credit-card-face']");
        Assert.Null(face.GetAttribute("data-flipped"));

        Input(cut, "credit-card-cvc").TriggerEvent("onfocus", new FocusEventArgs());

        Assert.Equal("true", cut.Find("[data-slot='credit-card-face']").GetAttribute("data-flipped"));

        Input(cut, "credit-card-cvc").TriggerEvent("onblur", new FocusEventArgs());

        Assert.Null(cut.Find("[data-slot='credit-card-face']").GetAttribute("data-flipped"));
    }

    [Fact]
    public void CreditCardInput_NotifiesTheEditFormField()
    {
        var model = new CreditCardFormModel();
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<CreditCardInput>(0);
                builder.AddAttribute(1, "Value", model.Card);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<CreditCardValue>(this, value => model.Card = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<CreditCardValue?>>)(() => model.Card));
                builder.CloseComponent();
            })));

        Input(cut.FindComponent<CreditCardInput>(), "credit-card-number")
            .Input(new ChangeEventArgs { Value = "4242424242424242" });

        Assert.NotNull(model.Card);
        Assert.Equal("4242 4242 4242 4242", model.Card!.Number);
        Assert.NotNull(changed);
        Assert.Equal("Card", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void CreditCardInput_ForwardsTheAriaLabelAndAccessibleInputNames()
    {
        var cut = Render<CreditCardInput>(parameters => parameters
            .Add(component => component.AriaLabel, "Payment card"));

        Assert.Equal("Payment card", cut.Find("[data-slot='credit-card-input']").GetAttribute("aria-label"));
        Assert.Equal("Card number", Input(cut, "credit-card-number").GetAttribute("aria-label"));
        Assert.Equal("Expiry", Input(cut, "credit-card-expiry").GetAttribute("aria-label"));
        Assert.Equal("CVC", Input(cut, "credit-card-cvc").GetAttribute("aria-label"));
        Assert.Equal("Name on card", Input(cut, "credit-card-name").GetAttribute("aria-label"));
    }

    [Fact]
    public void GetCvcLength_AndFixedNumberLengthFollowTheNetwork()
    {
        Assert.Equal(4, CreditCardInput.GetCvcLength(CreditCardBrand.AmericanExpress));
        Assert.Equal(3, CreditCardInput.GetCvcLength(CreditCardBrand.Visa));
        Assert.Equal(15, CreditCardInput.GetFixedNumberLength(CreditCardBrand.AmericanExpress));
        Assert.Equal(14, CreditCardInput.GetFixedNumberLength(CreditCardBrand.DinersClub));
        Assert.Equal(0, CreditCardInput.GetFixedNumberLength(CreditCardBrand.Visa));
    }

    private sealed class CreditCardFormModel
    {
        public CreditCardValue? Card { get; set; }
    }
}
