using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="NumberTicker"/> contract: the accessible final value, culture-aware grouping
/// and fixed fraction digits, the prefix/suffix slots, direction/start value, the
/// animate-on-view/duration/easing options passed to <c>dp-number-ticker.js</c>, the instant
/// no-animation path, rebinding on a value change, and disposal.
/// </summary>
public class NumberTickerTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-number-ticker.js";

    public NumberTickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindNumberTicker");
        module.SetupVoid("unbindNumberTicker");
        return module;
    }

    private IRenderedComponent<NumberTicker> RenderTicker(
        Action<ComponentParameterCollectionBuilder<NumberTicker>>? configure = null) =>
        Render<NumberTicker>(parameters => configure?.Invoke(parameters));

    private static string ValueText(IRenderedComponent<NumberTicker> cut) =>
        cut.Find("[data-slot='number-ticker-value']").TextContent;

    [Fact]
    public void NumberTicker_RendersTheRootAndTheThreeSlots()
    {
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 42)
            .Add(ticker => ticker.Prefix, "$")
            .Add(ticker => ticker.Suffix, " USD"));

        var root = cut.Find("[data-slot='number-ticker']");
        Assert.Contains("cn-number-ticker", root.ClassName);
        Assert.Contains("tabular-nums", root.ClassName);
        Assert.Equal("42", root.GetAttribute("data-value"));
        Assert.Equal("idle", root.GetAttribute("data-state"));
        Assert.Equal("$", cut.Find("[data-slot='number-ticker-prefix']").TextContent);
        Assert.Equal(" USD", cut.Find("[data-slot='number-ticker-suffix']").TextContent);
    }

    [Fact]
    public void NumberTicker_AnnouncesTheFinalFormattedValueAndHidesTheAnimatedDigits()
    {
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 1234.567)
            .Add(ticker => ticker.DecimalPlaces, 2)
            .Add(ticker => ticker.Prefix, "$")
            .Add(ticker => ticker.Culture, CultureInfo.InvariantCulture));

        var root = cut.Find("[data-slot='number-ticker']");
        Assert.Equal("$1,234.57", root.GetAttribute("aria-label"));
        Assert.Equal("true", cut.Find("[data-slot='number-ticker-value']").GetAttribute("aria-hidden"));
        Assert.Equal("0.00", ValueText(cut));
    }

    [Fact]
    public void NumberTicker_FormatsGroupingAndFixedDigitsWithTheRequestedCulture()
    {
        var invariant = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 1234567.891)
            .Add(ticker => ticker.DecimalPlaces, 2)
            .Add(ticker => ticker.Culture, CultureInfo.InvariantCulture));
        Assert.Equal("1,234,567.89", invariant.Instance.Format(1234567.891));

        var german = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 1234567.891)
            .Add(ticker => ticker.DecimalPlaces, 2)
            .Add(ticker => ticker.Culture, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("1.234.567,89", german.Instance.Format(1234567.891));
        Assert.Equal("1.234.567,89", german.Find("[data-slot='number-ticker']").GetAttribute("aria-label"));
    }

    [Fact]
    public void NumberTicker_PlacesAliasOverridesDecimalPlacesAndIsClamped()
    {
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 1.23456)
            .Add(ticker => ticker.DecimalPlaces, 1)
            .Add(ticker => ticker.Places, 3)
            .Add(ticker => ticker.Culture, CultureInfo.InvariantCulture));

        Assert.Equal(3, cut.Instance.EffectiveDecimalPlaces);
        Assert.Equal("1.235", cut.Instance.Format(1.23456));

        var clamped = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 1)
            .Add(ticker => ticker.Places, 99));
        Assert.Equal(15, clamped.Instance.EffectiveDecimalPlaces);
    }

    [Fact]
    public void NumberTicker_DownDirectionStartsAtTheValueAndEndsAtTheStartValue()
    {
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 100)
            .Add(ticker => ticker.StartValue, 20)
            .Add(ticker => ticker.Direction, NumberTickerDirection.Down)
            .Add(ticker => ticker.AnimateOnView, false)
            .Add(ticker => ticker.Culture, CultureInfo.InvariantCulture));

        Assert.Equal(20d, cut.Instance.EffectiveTarget);
        Assert.Equal(100d, cut.Instance.EffectiveStart);
        Assert.Equal("20", cut.Find("[data-slot='number-ticker']").GetAttribute("data-value"));
        Assert.Equal("20", cut.Find("[data-slot='number-ticker']").GetAttribute("aria-label"));
        Assert.Equal("100", ValueText(cut));
        Assert.Equal("down", cut.Instance.Direction.ToDataValue());
    }

    [Fact]
    public void NumberTicker_AnimateFalseRendersTheFinalValueWithoutBinding()
    {
        var module = SetupModule();
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 75)
            .Add(ticker => ticker.Animate, false)
            .Add(ticker => ticker.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("75", ValueText(cut));
        Assert.Equal("done", cut.Find("[data-slot='number-ticker']").GetAttribute("data-state"));
        Assert.Empty(module.Invocations["bindNumberTicker"]);
    }

    [Fact]
    public void NumberTicker_BindsTheOptionsAndImportsTheModuleOnce()
    {
        var module = SetupModule();
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 250)
            .Add(ticker => ticker.StartValue, 10)
            .Add(ticker => ticker.DecimalPlaces, 1)
            .Add(ticker => ticker.Duration, TimeSpan.FromSeconds(2.5))
            .Add(ticker => ticker.Delay, TimeSpan.FromMilliseconds(300))
            .Add(ticker => ticker.Easing, NumberTickerEasing.EaseInOut)
            .Add(ticker => ticker.AnimateOnView, false)
            .Add(ticker => ticker.Culture, CultureInfo.GetCultureInfo("en-US")));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindNumberTicker"]));
        Assert.Contains(
            JSInterop.Invocations["import"],
            invocation => invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var options = module.Invocations["bindNumberTicker"][0].Arguments[1]!;
        var type = options.GetType();
        Assert.Equal(250d, type.GetProperty("target")!.GetValue(options));
        Assert.Equal(10d, type.GetProperty("start")!.GetValue(options));
        Assert.Equal(1, type.GetProperty("decimals")!.GetValue(options));
        Assert.Equal("en-US", type.GetProperty("locale")!.GetValue(options));
        Assert.Equal(2500, type.GetProperty("duration")!.GetValue(options));
        Assert.Equal(300, type.GetProperty("delay")!.GetValue(options));
        Assert.Equal("ease-in-out", type.GetProperty("easing")!.GetValue(options));
        Assert.Equal(false, type.GetProperty("animateOnView")!.GetValue(options));
    }

    [Fact]
    public void NumberTicker_DefaultOptionsMatchTheUpstreamContract()
    {
        var module = SetupModule();
        var cut = RenderTicker(parameters => parameters.Add(ticker => ticker.Value, 10));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindNumberTicker"]));
        var options = module.Invocations["bindNumberTicker"][0].Arguments[1]!;
        var type = options.GetType();
        Assert.Equal(1600, type.GetProperty("duration")!.GetValue(options));
        Assert.Equal("ease-out", type.GetProperty("easing")!.GetValue(options));
        Assert.Equal(true, type.GetProperty("animateOnView")!.GetValue(options));
    }

    [Fact]
    public void NumberTicker_RebindsWhenTheValueChanges()
    {
        var module = SetupModule();
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 10)
            .Add(ticker => ticker.AnimateOnView, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindNumberTicker"]));

        cut.Render(parameters => parameters
            .Add(ticker => ticker.Value, 90)
            .Add(ticker => ticker.AnimateOnView, false));

        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["bindNumberTicker"].Count));
        Assert.Equal(90d, cut.Instance.EffectiveTarget);
        // The visible span continues from the previous target, not from StartValue.
        Assert.Equal("10", ValueText(cut));
    }

    [Fact]
    public void NumberTicker_DoesNotRebindForAnEquivalentRender()
    {
        var module = SetupModule();
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 10)
            .Add(ticker => ticker.AnimateOnView, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindNumberTicker"]));

        cut.Render(parameters => parameters
            .Add(ticker => ticker.Value, 10)
            .Add(ticker => ticker.AnimateOnView, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindNumberTicker"]));
    }

    [Fact]
    public async Task NumberTicker_UnbindsWhenDisposed()
    {
        var module = SetupModule();
        var cut = RenderTicker(parameters => parameters.Add(ticker => ticker.Value, 5));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindNumberTicker"]));
        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindNumberTicker"]);
    }

    [Fact]
    public void NumberTicker_NormalizesNegativeZeroAndNonFiniteValues()
    {
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, -0.001)
            .Add(ticker => ticker.DecimalPlaces, 2)
            .Add(ticker => ticker.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("0.00", cut.Instance.Format(-0.001));

        var nonFinite = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, double.NaN)
            .Add(ticker => ticker.StartValue, double.PositiveInfinity));
        Assert.Equal(0d, nonFinite.Instance.EffectiveTarget);
        Assert.Equal(0d, nonFinite.Instance.EffectiveStart);
        Assert.Equal("0", nonFinite.Find("[data-slot='number-ticker']").GetAttribute("data-value"));
    }

    [Fact]
    public void NumberTicker_CustomAriaLabelWins()
    {
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 42)
            .Add(ticker => ticker.Prefix, "$")
            .Add(ticker => ticker.AriaLabel, "Monthly revenue"));

        Assert.Equal("Monthly revenue", cut.Find("[data-slot='number-ticker']").GetAttribute("aria-label"));
    }

    [Fact]
    public void NumberTicker_MergesClassAndForwardsAdditionalAttributes()
    {
        var cut = RenderTicker(parameters => parameters
            .Add(ticker => ticker.Value, 1)
            .Add(ticker => ticker.Class, "text-4xl font-bold")
            .AddUnmatched("data-testid", "revenue")
            .AddUnmatched("id", "revenue-ticker"));

        var root = cut.Find("[data-slot='number-ticker']");
        Assert.Contains("cn-number-ticker", root.ClassName);
        Assert.Contains("text-4xl", root.ClassName);
        Assert.Contains("font-bold", root.ClassName);
        Assert.Equal("revenue", root.GetAttribute("data-testid"));
        Assert.Equal("revenue-ticker", root.Id);
    }
}
