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
/// Pins the optional currency display of <see cref="Input"/>: <c>Value</c> stays the raw string, the
/// unfocused field shows the culture's currency format, the focused field shows the editable number,
/// typed and already formatted values parse to the same raw value, the clear button and the counter
/// keep their contract, and a field without <c>Currency</c> renders exactly the previous markup.
/// </summary>
public class InputCurrencyTests : BunitContext
{
    private static readonly CultureInfo EnUs = new("en-US");

    public InputCurrencyTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Currency_FormatsTheUnfocusedValueAndKeepsTheRawString()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs));

        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
        Assert.Equal("1234.5", cut.Instance.Value);
    }

    [Fact]
    public void Currency_FocusShowsTheRawNumberAndBlurReformatsIt()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs));

        cut.Find("input").Focus();
        Assert.Equal("1234.5", cut.Find("input").GetAttribute("value"));

        cut.Find("input").Blur(new FocusEventArgs());
        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_TypingDoesNotReformatTheDraftButEnterDoes()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs));

        cut.Find("input").Focus();
        cut.Find("input").Input(new ChangeEventArgs { Value = "1299.99" });

        // The draft is shown as typed: formatting mid-edit would move the caret.
        Assert.Equal("1299.99", cut.Find("input").GetAttribute("value"));
        Assert.Equal("1299.99", cut.Instance.Value);

        cut.Find("input").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("$1,299.99", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_ATypedFormattedValueCommitsTheRawNumber()
    {
        var values = new List<string?>();
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.ValueChanged, (string? value) => values.Add(value)));

        cut.Find("input").Focus();
        cut.Find("input").Input(new ChangeEventArgs { Value = "$1,299.99" });

        Assert.Equal("1299.99", Assert.Single(values));
        Assert.Equal("1299.99", cut.Instance.Value);

        cut.Find("input").Blur(new FocusEventArgs());
        Assert.Equal("$1,299.99", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_AnAlreadyFormattedValueIsParsedOnFocusAndNormalizedOnBlur()
    {
        var values = new List<string?>();
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "$1,234.50")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.ValueChanged, (string? value) => values.Add(value)));

        // The consumer's formatted value is displayed normally and the model is not rewritten.
        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
        Assert.Equal("$1,234.50", cut.Instance.Value);

        cut.Find("input").Focus();
        Assert.Equal("1234.50", cut.Find("input").GetAttribute("value"));

        cut.Find("input").Blur(new FocusEventArgs());
        Assert.Equal("1234.50", Assert.Single(values));
        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_ParsesTheCulturesParenthesizedNegativeAmount()
    {
        var values = new List<string?>();
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.ValueChanged, (string? value) => values.Add(value)));

        cut.Find("input").Focus();
        cut.Find("input").Input(new ChangeEventArgs { Value = "($1,299.99)" });

        // en-US renders a negative amount as "($1,299.99)"; the model keeps the signed raw text.
        Assert.Equal("-1299.99", Assert.Single(values));
    }

    [Fact]
    public void Currency_ANullOrEmptyValueStaysEmpty()
    {
        var nullValue = Render<Input>(parameters => parameters
            .Add(p => p.Value, (string?)null)
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs));

        Assert.Null(nullValue.Find("input").GetAttribute("value"));

        var emptyValue = Render<Input>(parameters => parameters
            .Add(p => p.Value, string.Empty)
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs));

        Assert.Equal(string.Empty, emptyValue.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_AnUnparsableDraftLeavesTheModelAlone()
    {
        var values = new List<string?>();
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.ValueChanged, (string? value) => values.Add(value)));

        cut.Find("input").Focus();
        cut.Find("input").Input(new ChangeEventArgs { Value = "not a number" });
        cut.Find("input").Blur(new FocusEventArgs());

        Assert.Empty(values);
        Assert.Equal("1234.5", cut.Instance.Value);
        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_ExplicitDecimalsWinOverTheCultureDigits()
    {
        var whole = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.567")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.CurrencyDecimals, 0));

        Assert.Equal("$1,235", whole.Find("input").GetAttribute("value"));
        Assert.Equal("1234.567", whole.Instance.Value);

        var padded = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.CurrencyDecimals, 4));

        Assert.Equal("$1,234.5000", padded.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_RendersTheRequestedCodeWithItsOwnSymbol()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "EUR")
            .Add(p => p.CurrencyCulture, EnUs));

        // The requested ISO code is rendered with its own symbol, placed by the display culture.
        Assert.Equal("€1,234.50", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_ClearResetsTheRawValueAndTheDisplay()
    {
        string? value = "1234.5";
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.Clearable, true)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, next => value = next)));

        // The button is clicked while the field is focused, i.e. while it shows the draft.
        cut.Find("input").Focus();
        Assert.Equal("1234.5", cut.Find("input").GetAttribute("value"));

        cut.Find("[data-slot='input-clear']").Click();

        Assert.Null(value);
        Assert.Null(cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-slot='input-clear']"));
    }

    [Fact]
    public void Currency_TheCounterCountsTheRawValueNotTheAmount()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.ShowCharacterCount, true)
            .Add(p => p.MaxLength, 10));

        // The display is "$1,234.50" (nine characters); the raw value is "1234.5".
        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
        Assert.Equal("6 / 10", cut.Find("[data-slot='input-count']").TextContent.Trim());
    }

    [Fact]
    public void Currency_WinsOverAMask()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Mask, "00/00")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs));

        var input = cut.Find("input");
        Assert.Equal("$1,234.50", input.GetAttribute("value"));
        Assert.Equal("decimal", input.GetAttribute("inputmode"));
        Assert.Null(input.GetAttribute("pattern"));
        Assert.Null(input.GetAttribute("maxlength"));
        Assert.Null(input.GetAttribute("placeholder"));
        Assert.Null(cut.Instance.UnmaskedValue);
    }

    [Fact]
    public void Currency_ReadOnlyKeepsTheDisplayAndIgnoresProgrammaticInput()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "USD")
            .Add(p => p.CurrencyCulture, EnUs)
            .Add(p => p.ReadOnly, true));

        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));

        cut.Find("input").Input(new ChangeEventArgs { Value = "$1,299.99" });

        Assert.Equal("1234.5", cut.Instance.Value);
    }

    [Fact]
    public void Currency_NotifiesTheEditFormFieldWithTheRawValue()
    {
        var model = new CurrencyModel { Amount = "1234.5" };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Input>(0);
                builder.AddAttribute(1, "Value", model.Amount);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Amount = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Amount));
                builder.AddAttribute(4, "Currency", "USD");
                builder.AddAttribute(5, "CurrencyCulture", EnUs);
                builder.CloseComponent();
            })));

        cut.Find("input").Input(new ChangeEventArgs { Value = "1,299.99" });

        Assert.Equal("1299.99", model.Amount);
        Assert.NotNull(changed);
        Assert.Equal("Amount", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void WithoutCurrency_TheMarkupIsThePreviousMarkup()
    {
        var plain = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Name, "nick")
            .Add(p => p.Class, "extra"));

        // The new parameters default to a no-op: an unset currency renders the same attributes.
        var explicitNull = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Name, "nick")
            .Add(p => p.Class, "extra")
            .Add(p => p.Currency, (string?)null)
            .Add(p => p.CurrencyDecimals, (int?)null)
            .Add(p => p.CurrencyCulture, (CultureInfo?)null));

        var input = plain.Find("input[data-slot='input']");
        var withNullParameters = explicitNull.Find("input[data-slot='input']");

        Assert.Equal(DomAttributes(input), DomAttributes(withNullParameters));
        Assert.Equal("1234.5", input.GetAttribute("value"));
        Assert.Null(input.GetAttribute("inputmode"));
        Assert.DoesNotContain("$", plain.Markup, StringComparison.Ordinal);

        // The pre-currency DOM and the pre-currency event set: no focus/blur/key-down handler was added.
        Assert.Equal(
            new[] { "data-slot", "type", "value", "name", "class" },
            DomAttributes(input).Select(attribute => attribute.Name).ToArray());
        Assert.Equal(
            new[] { "blazor:oninput" },
            input.Attributes
                .Select(attribute => attribute.Name)
                .Where(name => name.StartsWith("blazor:on", StringComparison.Ordinal))
                .ToArray());

        static IEnumerable<(string Name, string Value)> DomAttributes(AngleSharp.Dom.IElement element) =>
            element.Attributes
                .Where(attribute => !attribute.Name.StartsWith("blazor:", StringComparison.Ordinal))
                .Select(attribute => (attribute.Name, attribute.Value));
    }

    private sealed class CurrencyModel
    {
        public string? Amount { get; set; }
    }
}

/// <summary>
/// The culture fallback of <see cref="Input.Currency"/>: with no explicit
/// <c>CurrencyCulture</c> the field formats and parses with
/// <see cref="ShadcnLocalizer.CurrentCulture"/>. It joins the serialized localization collection
/// because it assigns the ambient culture.
/// </summary>
[Collection("Localization")]
public class InputCurrencyCultureTests : BunitContext
{
    public InputCurrencyCultureTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    protected override void Dispose(bool disposing)
    {
        ShadcnLocalizer.UseEnglish();
        base.Dispose(disposing);
    }

    [Fact]
    public void Currency_FollowsTheAmbientCultureAndParsesItsOwnDisplay()
    {
        var culture = new CultureInfo("ru-RU");
        ShadcnLocalizer.Culture = culture;

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234.5")
            .Add(p => p.Currency, "RUB"));

        // The framework's own C2 rendering keeps the assertion independent of the ICU version.
        Assert.Equal(1234.5m.ToString("C2", culture), cut.Find("input").GetAttribute("value"));

        // The display round-trips: focusing shows the raw number, typing the formatted string commits it.
        cut.Find("input").Focus();
        Assert.Equal("1234.5", cut.Find("input").GetAttribute("value"));

        cut.Find("input").Blur(new FocusEventArgs());
        cut.Find("input").Input(new ChangeEventArgs
        {
            Value = 1299.99m.ToString("C2", culture),
        });

        Assert.Equal("1299.99", cut.Instance.Value);
    }
}
