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
/// Pins the currency surface of <see cref="InputGroupInput"/>: the same contract as
/// <see cref="Input"/> — <c>Value</c> stays the raw string, the unfocused field shows the culture's
/// currency format, focusing shows the editable number, typing commits the parsed amount while the
/// draft stays untouched, blur/Enter reformat, a currency wins over a mask, and the enclosing
/// <c>EditForm</c> is notified with the raw value.
/// </summary>
public class InputGroupCurrencyTests : BunitContext
{
    private static readonly CultureInfo EnUs = new("en-US");

    public InputGroupCurrencyTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Currency_FormatsTheUnfocusedValueAndKeepsTheRawString()
    {
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "1234.5",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
        });

        var input = cut.Find("input[data-slot='input-group-control']");
        Assert.Equal("$1,234.50", input.GetAttribute("value"));
        Assert.Equal("decimal", input.GetAttribute("inputmode"));
        Assert.Equal("1234.5", cut.FindComponent<InputGroupInput>().Instance.Value);
    }

    [Fact]
    public void Currency_FocusShowsTheRawNumberAndBlurReformatsIt()
    {
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "1234.5",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
        });

        cut.Find("input").Focus();
        Assert.Equal("1234.5", cut.Find("input").GetAttribute("value"));

        cut.Find("input").Blur(new FocusEventArgs());
        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_TypingCommitsTheParsedAmountWithoutReformattingTheDraft()
    {
        var values = new List<string?>();
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "1234.5",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
            ["ValueChanged"] = EventCallback.Factory.Create<string?>(this, (string? value) => values.Add(value)),
        });

        cut.Find("input").Focus();
        cut.Find("input").Input(new ChangeEventArgs { Value = "1,299.99" });

        // The draft is shown as typed — formatting mid-edit would move the caret — and the model is
        // the parsed, invariant number.
        Assert.Equal("1,299.99", cut.Find("input").GetAttribute("value"));
        Assert.Equal("1299.99", Assert.Single(values));

        cut.Find("input").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("$1,299.99", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_AnAlreadyFormattedValueIsParsedOnFocusAndNormalizedOnBlur()
    {
        var values = new List<string?>();
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "$1,234.50",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
            ["ValueChanged"] = EventCallback.Factory.Create<string?>(this, (string? value) => values.Add(value)),
        });

        // The consumer's formatted value is displayed normally and the model is not rewritten.
        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
        Assert.Equal("$1,234.50", cut.FindComponent<InputGroupInput>().Instance.Value);

        cut.Find("input").Focus();
        Assert.Equal("1234.50", cut.Find("input").GetAttribute("value"));

        cut.Find("input").Blur(new FocusEventArgs());
        Assert.Equal("1234.50", Assert.Single(values));
        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_AnEmptyDraftClearsTheRawValue()
    {
        var values = new List<string?>();
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "1234.5",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
            ["ValueChanged"] = EventCallback.Factory.Create<string?>(this, (string? value) => values.Add(value)),
        });

        cut.Find("input").Focus();
        cut.Find("input").Input(new ChangeEventArgs { Value = string.Empty });

        // While editing the empty draft is rendered as typed; the model is cleared either way.
        Assert.Null(Assert.Single(values));
        Assert.Equal(string.Empty, cut.Find("input").GetAttribute("value"));

        cut.Find("input").Blur(new FocusEventArgs());
        Assert.Null(cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Currency_ExplicitDecimalsWinOverTheCultureDigits()
    {
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "1234.567",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
            ["CurrencyDecimals"] = 0,
        });

        Assert.Equal("$1,235", cut.Find("input").GetAttribute("value"));
        Assert.Equal("1234.567", cut.FindComponent<InputGroupInput>().Instance.Value);
    }

    [Fact]
    public void Currency_WinsOverAMask()
    {
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "1234.5",
            ["Mask"] = "00/00",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
        });

        var input = cut.Find("input[data-slot='input-group-control']");
        Assert.Equal("$1,234.50", input.GetAttribute("value"));
        Assert.Equal("decimal", input.GetAttribute("inputmode"));
        Assert.Null(input.GetAttribute("pattern"));
        Assert.Null(input.GetAttribute("maxlength"));
        Assert.Null(input.GetAttribute("placeholder"));
        Assert.Null(cut.FindComponent<InputGroupInput>().Instance.UnmaskedValue);
    }

    [Fact]
    public void Currency_ReadOnlyKeepsTheDisplayAndIgnoresProgrammaticInput()
    {
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "1234.5",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
            ["ReadOnly"] = true,
        });

        Assert.Equal("$1,234.50", cut.Find("input").GetAttribute("value"));

        cut.Find("input").Input(new ChangeEventArgs { Value = "$1,299.99" });

        Assert.Equal("1234.5", cut.FindComponent<InputGroupInput>().Instance.Value);
    }

    [Fact]
    public void Currency_StillRunsTheConsumerFocusAndKeyDownCallbacks()
    {
        var focuses = 0;
        var keys = new List<string>();
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "1234.5",
            ["Currency"] = "USD",
            ["CurrencyCulture"] = EnUs,
            ["OnFocus"] = EventCallback.Factory.Create<FocusEventArgs>(this, (_) => focuses++),
            ["OnKeyDown"] = EventCallback.Factory.Create<KeyboardEventArgs>(
                this,
                (KeyboardEventArgs args) => keys.Add(args.Key)),
        });

        cut.Find("input").Focus();
        Assert.Equal(1, focuses);

        cut.Find("input").KeyDown(new KeyboardEventArgs { Key = "Tab" });
        Assert.Equal(new[] { "Tab" }, keys);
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
                builder.OpenComponent<InputGroup>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(group =>
                {
                    group.OpenComponent<InputGroupInput>(0);
                    group.AddAttribute(1, "Value", model.Amount);
                    group.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Amount = value));
                    group.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Amount));
                    group.AddAttribute(4, "Currency", "USD");
                    group.AddAttribute(5, "CurrencyCulture", EnUs);
                    group.CloseComponent();
                }));
                builder.CloseComponent();
            })));

        cut.Find("input").Input(new ChangeEventArgs { Value = "1,299.99" });

        Assert.Equal("1299.99", model.Amount);
        Assert.NotNull(changed);
        Assert.Equal("Amount", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void WithoutCurrency_TheGroupInputKeepsItsPreviousHandlers()
    {
        var cut = RenderGroup(new Dictionary<string, object?>
        {
            ["Value"] = "plain",
        });

        var input = cut.Find("input[data-slot='input-group-control']");
        var handlers = input.Attributes
            .Select(attribute => attribute.Name)
            .Where(name => name.StartsWith("blazor:on", StringComparison.Ordinal))
            .ToArray();

        // The new parameters default to a no-op: the DOM and the event set are the previous ones.
        Assert.Equal(
            new[] { "data-slot", "type", "value", "class" },
            input.Attributes
                .Select(attribute => attribute.Name)
                .Where(name => !name.StartsWith("blazor:", StringComparison.Ordinal))
                .ToArray());
        Assert.Equal("plain", input.GetAttribute("value"));
        Assert.Null(input.GetAttribute("inputmode"));
        Assert.DoesNotContain("blazor:onfocus", handlers);
        Assert.DoesNotContain("blazor:onblur", handlers);
        Assert.DoesNotContain("blazor:onkeydown", handlers);
    }

    private IRenderedComponent<InputGroup> RenderGroup(Dictionary<string, object?> parameters) =>
        Render<InputGroup>(group => group.AddChildContent(builder =>
        {
            builder.OpenComponent<InputGroupInput>(0);
            var sequence = 1;
            foreach (var parameter in parameters)
            {
                builder.AddAttribute(sequence++, parameter.Key, parameter.Value);
            }

            builder.CloseComponent();
        }));

    private sealed class CurrencyModel
    {
        public string? Amount { get; set; }
    }
}
