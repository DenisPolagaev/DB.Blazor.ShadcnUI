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
/// Pins the <c>PhoneInput</c> contract: the default US catalog, progressive national formatting,
/// E.164 emission, paste/dial-code country detection, country switching, custom catalogs, length
/// validation, clear, disabled/read-only and <c>EditForm</c> notification.
/// </summary>
public class PhoneInputTests : BunitContext
{
    public PhoneInputTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IElement Input(IRenderedComponent<PhoneInput> cut) =>
        cut.Find("input[data-slot='phone-input-control']");

    private static IElement CountryItem(IRenderedComponent<PhoneInput> cut, string name) =>
        cut.FindAll("[data-slot='select-item']")
            .First(item => item.TextContent.Contains(name, StringComparison.Ordinal));

    [Fact]
    public void PhoneInput_RendersTheDefaultCountryAndFormatsTheInitialValue()
    {
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+14155552671"));

        var root = cut.Find("div[data-slot='phone-input']");
        Assert.Contains("cn-phone-input", root.ClassName);
        Assert.Equal("(415) 555-2671", Input(cut).GetAttribute("value"));

        var trigger = cut.Find("[data-slot='select-trigger']");
        Assert.Contains("+1", trigger.TextContent);
        Assert.Contains("United States", CountryItem(cut, "United States").TextContent);
    }

    [Fact]
    public void PhoneInput_TypingFormatsProgressivelyAndEmitsE164()
    {
        var values = new List<string?>();
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.ValueChanged, (string? value) => values.Add(value)));

        Input(cut).Input(new ChangeEventArgs { Value = "415" });
        Assert.Equal("(415", Input(cut).GetAttribute("value"));
        Assert.Equal("+1415", cut.Instance.Value);

        Input(cut).Input(new ChangeEventArgs { Value = "4155552671" });
        Assert.Equal("(415) 555-2671", Input(cut).GetAttribute("value"));
        Assert.Equal("+14155552671", cut.Instance.Value);
        Assert.Equal(new string?[] { "+1415", "+14155552671" }, values);
    }

    [Fact]
    public void PhoneInput_PasteStripsFormatting()
    {
        var cut = Render<PhoneInput>();

        Input(cut).Input(new ChangeEventArgs { Value = "(415) 555-2671" });

        Assert.Equal("(415) 555-2671", Input(cut).GetAttribute("value"));
        Assert.Equal("+14155552671", cut.Instance.Value);
    }

    [Fact]
    public void PhoneInput_PasteWithPlusSwitchesTheCountry()
    {
        var countries = new List<string?>();
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.CountryChanged, (string? value) => countries.Add(value)));

        Input(cut).Input(new ChangeEventArgs { Value = "+44 20 7946 0958" });
        Input(cut).Blur(new FocusEventArgs());

        Assert.Equal("+442079460958", cut.Instance.Value);
        Assert.Equal("GB", cut.Instance.Country);
        Assert.Equal("GB", Assert.Single(countries));
        Assert.Equal("2079 460958", Input(cut).GetAttribute("value"));
        Assert.Contains("+44", cut.Find("[data-slot='select-trigger']").TextContent);
    }

    [Fact]
    public void PhoneInput_ZeroZeroPasteAlsoDetectsTheDialCode()
    {
        var cut = Render<PhoneInput>();

        Input(cut).Input(new ChangeEventArgs { Value = "00442079460958" });
        Input(cut).Blur(new FocusEventArgs());

        Assert.Equal("+442079460958", cut.Instance.Value);
        Assert.Equal("GB", cut.Instance.Country);
        Assert.Equal("2079 460958", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void PhoneInput_CountrySelectionReformatsTheNationalNumber()
    {
        var countries = new List<string?>();
        var values = new List<string?>();
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+14155552671")
            .Add(input => input.CountryChanged, (string? value) => countries.Add(value))
            .Add(input => input.ValueChanged, (string? value) => values.Add(value)));

        CountryItem(cut, "United Kingdom").Click();

        Assert.Equal("GB", cut.Instance.Country);
        Assert.Equal("GB", Assert.Single(countries));
        Assert.Equal("+444155552671", cut.Instance.Value);
        Assert.Equal("+444155552671", Assert.Single(values));
        Assert.Equal("4155 552671", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void PhoneInput_CountrySelectionClearsWhenTheDigitsDoNotFit()
    {
        var values = new List<string?>();
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+14155552671")
            .Add(input => input.ValueChanged, (string? value) => values.Add(value)));

        CountryItem(cut, "Singapore").Click();

        Assert.Equal("SG", cut.Instance.Country);
        Assert.Null(cut.Instance.Value);
        Assert.Null(Assert.Single(values));
        Assert.Equal(string.Empty, Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void PhoneInput_CustomCatalogReplacesTheBuiltInList()
    {
        PhoneCountry[] catalog =
        [
            new()
            {
                Iso2 = "ZZ",
                Name = "Testland",
                DialCode = "+999",
                NationalPattern = "000 000",
                MinNationalDigits = 6,
                MaxNationalDigits = 6,
            },
            new()
            {
                Iso2 = "YY",
                Name = "Otherland",
                DialCode = "+998",
                NationalPattern = "0000 0000",
                MinNationalDigits = 8,
                MaxNationalDigits = 8,
            },
        ];

        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Countries, catalog));

        Assert.Equal(2, cut.FindAll("[data-slot='select-item']").Count);
        Assert.Contains("+999", cut.Find("[data-slot='select-trigger']").TextContent);

        Input(cut).Input(new ChangeEventArgs { Value = "123456" });

        Assert.Equal("+999123456", cut.Instance.Value);
        Assert.True(cut.Instance.IsValid);
        Assert.Empty(cut.Instance.Validate());
    }

    [Fact]
    public void PhoneInput_ValidationReportsLengthRules()
    {
        var shortNumber = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+1415"));
        Assert.False(shortNumber.Instance.IsValid);
        Assert.Contains(shortNumber.Instance.Validate(), message => message.Contains("too short", StringComparison.Ordinal));

        var longNumber = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+141555526719"));
        Assert.False(longNumber.Instance.IsValid);
        Assert.Contains(longNumber.Instance.Validate(), message => message.Contains("too long", StringComparison.Ordinal));

        var valid = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+14155552671"));
        Assert.True(valid.Instance.IsValid);
        Assert.Empty(valid.Instance.Validate());
    }

    [Fact]
    public void PhoneInput_EmptyValueIsValidAndClearingEmitsNull()
    {
        var values = new List<string?>();
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+14155552671")
            .Add(input => input.ValueChanged, (string? value) => values.Add(value)));

        Assert.True(cut.Instance.IsValid);

        Input(cut).Input(new ChangeEventArgs { Value = string.Empty });

        Assert.Null(cut.Instance.Value);
        Assert.Null(Assert.Single(values));
        Assert.Equal(string.Empty, Input(cut).GetAttribute("value"));
        Assert.True(cut.Instance.IsValid);
        Assert.Empty(cut.Instance.Validate());
    }

    [Fact]
    public void PhoneInput_DisabledDoesNotEditOrChangeTheCountry()
    {
        var values = new List<string?>();
        var countries = new List<string?>();
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+14155552671")
            .Add(input => input.ValueChanged, (string? value) => values.Add(value))
            .Add(input => input.CountryChanged, (string? value) => countries.Add(value))
            .Add(input => input.Disabled, true));

        Assert.NotNull(Input(cut).GetAttribute("disabled"));
        Assert.NotNull(cut.Find("[data-slot='select-trigger']").GetAttribute("disabled"));

        Input(cut).Input(new ChangeEventArgs { Value = "+442079460958" });

        Assert.Equal("+14155552671", cut.Instance.Value);
        Assert.Empty(values);
        Assert.Empty(countries);
    }

    [Fact]
    public void PhoneInput_ReadOnlyDoesNotEdit()
    {
        var values = new List<string?>();
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+14155552671")
            .Add(input => input.ValueChanged, (string? value) => values.Add(value))
            .Add(input => input.ReadOnly, true));

        Assert.NotNull(Input(cut).GetAttribute("readonly"));
        Input(cut).Input(new ChangeEventArgs { Value = "4150000000" });

        Assert.Equal("+14155552671", cut.Instance.Value);
        Assert.Empty(values);
    }

    [Fact]
    public void PhoneInput_NotifiesTheEditFormField()
    {
        var model = new PhoneFormModel { Phone = "+14155552671" };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<PhoneInput>(0);
                builder.AddAttribute(1, "Value", model.Phone);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Phone = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Phone));
                builder.CloseComponent();
            })));

        cut.Find("input[data-slot='phone-input-control']")
            .Input(new ChangeEventArgs { Value = "4159998888" });

        Assert.Equal("+14159998888", model.Phone);
        Assert.NotNull(changed);
        Assert.Equal("Phone", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void PhoneInput_AnInvalidAttributeMarksTheControl()
    {
        var cut = Render<PhoneInput>(parameters => parameters
            .AddUnmatched("aria-invalid", "true"));

        Assert.Equal("true", Input(cut).GetAttribute("aria-invalid"));
        Assert.Equal("true", Input(cut).GetAttribute("data-invalid"));
    }

    [Fact]
    public void PhoneInput_ShowCountrySelectFalseHidesTheSelector()
    {
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.ShowCountrySelect, false));

        Assert.Empty(cut.FindAll("[data-slot='select-trigger']"));
        Assert.NotNull(Input(cut));
    }

    [Fact]
    public void PhoneInput_ForwardsNameAriaLabelAndPlaceholder()
    {
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Name, "phone")
            .Add(input => input.AriaLabel, "Mobile")
            .Add(input => input.Placeholder, "Phone"));

        var input = Input(cut);
        Assert.Equal("phone", input.GetAttribute("name"));
        Assert.Equal("Mobile", input.GetAttribute("aria-label"));
        Assert.Equal("Phone", input.GetAttribute("placeholder"));
        Assert.Equal("tel", input.GetAttribute("inputmode"));
    }

    [Fact]
    public void PhoneInput_InitialValueWithAForeignDialCodeSelectsThatCountry()
    {
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(input => input.Value, "+442079460958"));

        Assert.Contains("+44", cut.Find("[data-slot='select-trigger']").TextContent);
        Assert.Equal("2079 460958", Input(cut).GetAttribute("value"));
    }

    private sealed class PhoneFormModel
    {
        public string? Phone { get; set; }
    }
}
