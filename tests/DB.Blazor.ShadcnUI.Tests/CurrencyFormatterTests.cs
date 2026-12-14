using System.Globalization;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the engine shared by <c>Input</c>, <c>InputGroupInput</c> and <c>NumberField</c>: the
/// requested ISO code is rendered with its own symbol at the culture's position, the explicit
/// decimals win, the value's own scale survives, and a formatted (including parenthesized negative)
/// amount parses back to the same number.
/// </summary>
public class CurrencyFormatterTests
{
    private static readonly CultureInfo EnUs = new("en-US");

    [Theory]
    [InlineData("USD", "$1,234.50")]
    [InlineData("EUR", "€1,234.50")]
    public void Format_RendersTheRequestedCurrencyWithItsOwnSymbol(string currency, string expected)
    {
        Assert.Equal(expected, CurrencyFormatter.Format(1234.5m, currency, null, EnUs));
    }

    [Fact]
    public void Format_ExplicitDecimalsWinAndRoundOnlyTheDisplay()
    {
        Assert.Equal("$1,235", CurrencyFormatter.Format(1234.567m, "USD", 0, EnUs));
        Assert.Equal("$1,234.5000", CurrencyFormatter.Format(1234.5m, "USD", 4, EnUs));
    }

    [Fact]
    public void Format_KeepsTheAmountsOwnScaleWhenNoDecimalsAreConfigured()
    {
        // The culture's two currency digits are a floor, never a ceiling: third digits are kept.
        Assert.Equal("$1,234.567", CurrencyFormatter.Format(1234.567m, "USD", null, EnUs));
        Assert.Equal("$1,234.50", CurrencyFormatter.Format(1234.5m, "USD", null, EnUs));
    }

    [Fact]
    public void Format_UsesTheCulturesNegativePattern()
    {
        // en-US uses its configured negative pattern; the engine must not invent a different one.
        Assert.Equal("-$1,299.99", CurrencyFormatter.Format(-1299.99m, "USD", null, EnUs));
    }

    [Theory]
    [InlineData("$1,234.50", "1234.50")]
    [InlineData("1234.5", "1234.5")]
    [InlineData("1,234", "1234")]
    [InlineData("1 234.50", "1234.5")]
    public void TryParse_AcceptsFormattedAndRawAmounts(string text, string expected)
    {
        Assert.True(CurrencyFormatter.TryParse(text, "USD", EnUs, out var amount));
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), amount);
    }

    [Fact]
    public void TryParse_AcceptsAForeignCurrencysSymbolAndCode()
    {
        Assert.True(CurrencyFormatter.TryParse("€1,234.50", "EUR", EnUs, out var symbolAmount));
        Assert.Equal(1234.50m, symbolAmount);

        Assert.True(CurrencyFormatter.TryParse("1,234.50 EUR", "EUR", EnUs, out var codeAmount));
        Assert.Equal(1234.50m, codeAmount);
    }

    [Fact]
    public void TryParse_AcceptsTheCulturesParenthesizedNegativeAmount()
    {
        Assert.True(CurrencyFormatter.TryParse("($1,299.99)", "USD", EnUs, out var amount));
        Assert.Equal(-1299.99m, amount);
    }

    [Fact]
    public void TryParse_RoundTripsTheFormatOfANegativeAmount()
    {
        var formatted = CurrencyFormatter.Format(-1299.99m, "USD", null, EnUs);

        Assert.True(CurrencyFormatter.TryParse(formatted, "USD", EnUs, out var amount));
        Assert.Equal(-1299.99m, amount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a number")]
    [InlineData("1 2 3 a")]
    public void TryParse_RejectsTextThatIsNotANumber(string? text)
    {
        Assert.False(CurrencyFormatter.TryParse(text, "USD", EnUs, out _));
    }

    [Fact]
    public void Raw_KeepsTheInvariantTextAndTheScale()
    {
        Assert.Equal("1234.50", CurrencyFormatter.Raw(1234.50m));
        Assert.Equal("-0.5", CurrencyFormatter.Raw(-0.5m));
        Assert.Equal("0", CurrencyFormatter.Raw(0m));
    }

    [Fact]
    public void DisplayCulture_KeepsTheCulturesOwnCurrencyAndClonesAForeignOne()
    {
        // Without a currency the caller's culture is returned untouched.
        Assert.Same(EnUs, CurrencyFormatter.DisplayCulture(EnUs, null));

        // The culture's own currency keeps its symbol and name (the instance may be cached).
        var own = CurrencyFormatter.DisplayCulture(EnUs, "USD");
        Assert.Equal("en-US", own.Name);
        Assert.Equal("$", own.NumberFormat.CurrencySymbol);

        var euro = CurrencyFormatter.DisplayCulture(EnUs, "EUR");
        Assert.NotSame(EnUs, euro);
        Assert.Equal("€", euro.NumberFormat.CurrencySymbol);
        Assert.Equal("$", EnUs.NumberFormat.CurrencySymbol);

        // The clone keeps the culture's placement, grouping and digits.
        Assert.Equal(EnUs.NumberFormat.CurrencyPositivePattern, euro.NumberFormat.CurrencyPositivePattern);
        Assert.Equal(EnUs.NumberFormat.CurrencyDecimalDigits, euro.NumberFormat.CurrencyDecimalDigits);

        // An unknown code renders as the code itself instead of falling back to the culture symbol.
        Assert.Equal("ZZZ", CurrencyFormatter.DisplayCulture(EnUs, "ZZZ").NumberFormat.CurrencySymbol);
    }

    [Theory]
    [InlineData("USD", true)]
    [InlineData(" usd ", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void HasCurrency_OnlyAcceptsACode(string? currency, bool expected)
    {
        Assert.Equal(expected, CurrencyFormatter.HasCurrency(currency));
    }
}
