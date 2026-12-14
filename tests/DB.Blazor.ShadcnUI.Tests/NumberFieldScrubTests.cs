using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the diceui/ReUI pointer and currency surface of <see cref="NumberField"/>: the inline scrub
/// grip and its <c>OnScrubAsync</c> step contract, wheel stepping behind its opt-in flag, the
/// <see cref="NumberField.Currency"/> formatter/parser and the <see cref="FieldContext"/> wiring of
/// the input's id, <c>aria-describedby</c> and invalid state.
/// </summary>
public class NumberFieldScrubTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-number-field.js";

    private static readonly CultureInfo EnUs = new("en-US");

    public NumberFieldScrubTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void NumberField_RendersTheScrubGripAtTheStartOfTheGroup()
    {
        var plain = Render<NumberField>(parameters => parameters.Add(p => p.Value, 2m));
        Assert.Empty(plain.FindAll("[data-slot='number-field-scrub']"));

        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 2m)
            .Add(p => p.Scrub, true));

        var grip = cut.Find("[data-slot='number-field-scrub']");
        Assert.Equal("Drag to change value", grip.GetAttribute("aria-label"));
        Assert.Equal("-1", grip.GetAttribute("tabindex"));
        Assert.Contains("cursor-ew-resize", grip.ClassName);

        // A sibling of the input inside the group, never an overlay around it.
        var group = grip.ParentElement;
        Assert.NotNull(group);
        Assert.Equal("input-group", group!.GetAttribute("data-slot"));
        Assert.Single(group!.QuerySelectorAll("input"));
    }

    [Fact]
    public void NumberField_BindsTheScrubModuleWithTheStepOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindNumberFieldScrub");

        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 2m)
            .Add(p => p.Scrub, true));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindNumberFieldScrub"]));

        var bind = Assert.Single(module.Invocations["bindNumberFieldScrub"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<NumberField>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal(2, type.GetProperty("stepPixels")!.GetValue(options));
        Assert.Equal(10, type.GetProperty("shiftMultiplier")!.GetValue(options));
        Assert.Equal(false, type.GetProperty("disabled")!.GetValue(options));
    }

    [Fact]
    public void NumberField_DoesNotImportTheScrubModuleWhenOffOrDisabled()
    {
        Render<NumberField>(parameters => parameters.Add(p => p.Value, 2m));
        Assert.Empty(JSInterop.Invocations["import"]);

        var disabled = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 2m)
            .Add(p => p.Scrub, true)
            .Add(p => p.Disabled, true));

        // The grip keeps the group geometry stable, but it is inert and never bound.
        Assert.Equal("true", disabled.Find("[data-slot='number-field-scrub']").GetAttribute("aria-disabled"));
        Assert.Empty(JSInterop.Invocations["import"]);
    }

    [Fact]
    public async Task NumberField_ScrubStepsTheValueThroughTheJsInvokable()
    {
        decimal? value = 5m;
        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Scrub, true)
            .Add(p => p.Max, 10m)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        await cut.InvokeAsync(() => cut.Instance.OnScrubAsync(3));
        Assert.Equal(8m, value);

        await cut.InvokeAsync(() => cut.Instance.OnScrubAsync(-2));
        Assert.Equal(6m, value);

        // The module reports whole steps; the shared StepAsync path clamps and reformats them.
        await cut.InvokeAsync(() => cut.Instance.OnScrubAsync(50));
        Assert.Equal(10m, value);
        Assert.Equal("10", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task NumberField_ScrubIsIgnoredWhileDisabled()
    {
        decimal? value = 5m;
        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Scrub, true)
            .Add(p => p.Disabled, true)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        await cut.InvokeAsync(() => cut.Instance.OnScrubAsync(2));

        Assert.Equal(5m, value);
    }

    [Fact]
    public void NumberField_WheelStepsOnlyWhenEnabled()
    {
        decimal? value = 5m;
        var callback = EventCallback.Factory.Create<decimal?>(this, next => value = next);

        var off = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueChanged, callback));

        off.Find("input").TriggerEvent("onwheel", new WheelEventArgs { DeltaY = -100d });
        Assert.Equal(5m, value);

        var on = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Wheel, true)
            .Add(p => p.ValueChanged, callback));

        // Scrolling up increments, scrolling down decrements, Shift multiplies by ten.
        on.Find("input").TriggerEvent("onwheel", new WheelEventArgs { DeltaY = -100d });
        Assert.Equal(6m, value);

        on.Find("input").TriggerEvent("onwheel", new WheelEventArgs { DeltaY = 120d });
        Assert.Equal(5m, value);

        on.Find("input").TriggerEvent("onwheel", new WheelEventArgs { DeltaY = -1d, ShiftKey = true });
        Assert.Equal(15m, value);

        // A zero delta is not a tick and must not move the value.
        on.Find("input").TriggerEvent("onwheel", new WheelEventArgs { DeltaY = 0d });
        Assert.Equal(15m, value);
    }

    [Fact]
    public void NumberField_CurrencyFormatsAndParsesTheFormattedString()
    {
        var formatted = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 1234.5m)
            .Add(p => p.Culture, EnUs)
            .Add(p => p.Currency, "USD"));

        Assert.Equal("$1,234.50", formatted.Find("input").GetAttribute("value"));

        // The symbol comes from the currency, not from the culture's own currency.
        var euro = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 1234.5m)
            .Add(p => p.Culture, EnUs)
            .Add(p => p.Currency, "EUR"));

        Assert.Contains("€", euro.Find("input").GetAttribute("value"));

        decimal? value = 0m;
        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Culture, EnUs)
            .Add(p => p.Currency, "USD")
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<decimal?>(this, next => value = next)));

        Type(cut, "$1,234.50");
        Assert.Equal(1234.5m, value);

        // A plain number is still accepted, and the raw model value never becomes the display string.
        Type(cut, "987.25");
        Assert.Equal(987.25m, value);

        Blur(cut);
        Assert.Equal("$987.25", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void NumberField_ExplicitFormatWinsOverTheCurrency()
    {
        var cut = Render<NumberField>(parameters => parameters
            .Add(p => p.Value, 1234.5m)
            .Add(p => p.Culture, EnUs)
            .Add(p => p.Currency, "USD")
            .Add(p => p.Format, "N2"));

        Assert.Equal("1,234.50", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void NumberField_ConsumesTheEnclosingField()
    {
        var cut = Render<Field>(parameters => parameters
            .Add(p => p.Invalid, true)
            .AddChildContent(builder =>
            {
                AddPart<FieldLabel>(builder, 0, "Price");
                builder.OpenComponent<NumberField>(5);
                builder.AddAttribute(6, "Value", 12m);
                builder.AddAttribute(7, "Currency", "USD");
                builder.CloseComponent();
                AddPart<FieldDescription>(builder, 10, "Including tax.");
                builder.OpenComponent<FieldError>(15);
                builder.AddAttribute(16, "Errors", new string?[] { "Price is required." });
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input");
            var controlId = input.GetAttribute("id");

            Assert.NotNull(controlId);
            Assert.EndsWith("-control", controlId!, StringComparison.Ordinal);
            Assert.Equal(controlId, cut.Find("[data-slot='field-label']").GetAttribute("for"));

            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
            var errorId = cut.Find("[data-slot='field-error']").GetAttribute("id");
            Assert.Equal(descriptionId + " " + errorId, input.GetAttribute("aria-describedby"));

            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("true", cut.Find("[data-slot='number-field']").GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void NumberField_ExplicitIdWinsOverTheField()
    {
        var cut = Render<Field>(parameters => parameters.AddChildContent(builder =>
        {
            AddPart<FieldLabel>(builder, 0, "Price");
            builder.OpenComponent<NumberField>(5);
            builder.AddAttribute(6, "Id", "custom-price");
            builder.AddAttribute(7, "Value", 1m);
            builder.CloseComponent();
        }));

        Assert.Equal("custom-price", cut.Find("input").GetAttribute("id"));
    }

    private static void Type(IRenderedComponent<NumberField> cut, string? text) =>
        cut.Find("input").TriggerEvent("oninput", new ChangeEventArgs { Value = text });

    private static void Blur(IRenderedComponent<NumberField> cut) =>
        cut.Find("input").TriggerEvent("onblur", new FocusEventArgs());

    private static void AddPart<TComponent>(
        RenderTreeBuilder builder,
        int sequence,
        string content)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        builder.AddAttribute(sequence + 1, "ChildContent", (RenderFragment)(child => child.AddContent(0, content)));
        builder.CloseComponent();
    }
}
