using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>ColorPicker</c> contract and the public <c>ColorValue</c> math: parsing/formatting,
/// the sRGB ↔ HSL ↔ OKLCH conversions, the popover slots, the trigger swatch, commits, swatches,
/// alpha, the keyboard area, disabled/read-only behavior, EditForm notification and ARIA.
/// </summary>
public class ColorPickerTests : BunitContext
{
    public ColorPickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    private void SetupColorModule(bool eyeDropper = false)
    {
        var module = JSInterop.SetupModule(ColorPicker.ColorPickerModulePath);
        module.SetupVoid("bindColorPicker");
        module.SetupVoid("unbindColorPicker");
        module.Setup<bool>("isEyeDropperSupported").SetResult(eyeDropper);
    }

    private IRenderedComponent<ColorPicker> RenderPicker(
        Action<ComponentParameterCollectionBuilder<ColorPicker>>? configure = null)
    {
        return Render<ColorPicker>(parameters => configure?.Invoke(parameters));
    }

    private static void Open(IRenderedComponent<ColorPicker> cut)
    {
        cut.Find("[data-slot='color-picker-trigger']").Click();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='color-picker-content']")));
    }

    [Fact]
    public void ColorValue_ConvertsHexToRgb()
    {
        var color = ColorValue.HexToRgb("#ff8800");

        Assert.Equal(255, color.R);
        Assert.Equal(136, color.G);
        Assert.Equal(0, color.B);
        Assert.Equal(1, color.A);
        Assert.Equal("#ff8800", ColorValue.RgbToHex(color));
    }

    [Fact]
    public void ColorValue_ConvertsRgbToHslWithTheKnownPrimaries()
    {
        var red = ColorValue.RgbToHsl(new ColorRgb(255, 0, 0));
        var green = ColorValue.RgbToHsl(new ColorRgb(0, 255, 0));
        var blue = ColorValue.RgbToHsl(new ColorRgb(0, 0, 255));

        Assert.Equal(0, red.H, 3);
        Assert.Equal(100, red.S, 3);
        Assert.Equal(50, red.L, 3);
        Assert.Equal(120, green.H, 3);
        Assert.Equal(100, green.S, 3);
        Assert.Equal(50, green.L, 3);
        Assert.Equal(240, blue.H, 3);
        Assert.Equal(100, blue.S, 3);
        Assert.Equal(50, blue.L, 3);
    }

    [Fact]
    public void ColorValue_ConvertsHslToRgbAndRoundTrips()
    {
        var red = ColorValue.HslToRgb(new ColorHsl(0, 100, 50));
        Assert.Equal(255, red.R, 3);
        Assert.Equal(0, red.G, 3);
        Assert.Equal(0, red.B, 3);

        var back = ColorValue.RgbToHsl(red);
        Assert.Equal(0, back.H, 3);
        Assert.Equal(100, back.S, 3);
        Assert.Equal(50, back.L, 3);
    }

    [Fact]
    public void ColorValue_ConvertsRgbToOklchForRed()
    {
        var oklch = ColorValue.RgbToOklch(new ColorRgb(255, 0, 0));

        Assert.Equal(62.8, oklch.L, 1);
        Assert.Equal(0.258, oklch.C, 3);
        Assert.Equal(29.23, oklch.H, 1);
    }

    [Fact]
    public void ColorValue_ConvertsOklchBackToRgb()
    {
        var rgb = ColorValue.OklchToRgb(new ColorOklch(62.8, 0.2577, 29.23));

        Assert.Equal(255, rgb.R, 0);
        Assert.Equal(0, rgb.G, 0);
        Assert.Equal(0, rgb.B, 0);
    }

    [Fact]
    public void ColorValue_ParsesEveryHexForm()
    {
        Assert.True(ColorValue.TryParse("#f00", out var shortHex));
        Assert.Equal(new ColorRgb(255, 0, 0, 1), shortHex);

        Assert.True(ColorValue.TryParse("#ff0000", out var longHex));
        Assert.Equal(new ColorRgb(255, 0, 0, 1), longHex);

        Assert.True(ColorValue.TryParse("#ff000080", out var withAlpha));
        Assert.Equal(255, withAlpha.R);
        Assert.Equal(128 / 255d, withAlpha.A, 3);
    }

    [Fact]
    public void ColorValue_ParsesRgbHslAndOklchFunctions()
    {
        Assert.True(ColorValue.TryParse("rgb(0, 128, 255)", out var rgb));
        Assert.Equal(new ColorRgb(0, 128, 255, 1), rgb);

        Assert.True(ColorValue.TryParse("rgba(0 128 255 / 50%)", out var rgba));
        Assert.Equal(0.5, rgba.A, 3);

        Assert.True(ColorValue.TryParse("hsl(120, 100%, 50%)", out var hsl));
        Assert.Equal(0, hsl.R, 0);
        Assert.Equal(255, hsl.G, 0);
        Assert.Equal(0, hsl.B, 0);

        Assert.True(ColorValue.TryParse("oklch(62.8% 0.2577 29.23)", out var oklch));
        Assert.Equal(255, oklch.R, 0);
        Assert.Equal(0, oklch.G, 0);
        Assert.Equal(0, oklch.B, 0);
    }

    [Fact]
    public void ColorValue_RejectsUnknownStrings()
    {
        Assert.False(ColorValue.TryParse("not-a-color", out _));
        Assert.False(ColorValue.TryParse("", out _));
        Assert.False(ColorValue.TryParse("color(display-p3 1 0 0)", out _));
    }

    [Fact]
    public void ColorValue_ClampsChannelsAndWrapsHue()
    {
        Assert.True(ColorValue.TryParse("rgb(300, -20, 128)", out var rgb));
        Assert.Equal(255, rgb.R);
        Assert.Equal(0, rgb.G);
        Assert.Equal(128, rgb.B);

        var hsl = ColorValue.RgbToHsl(ColorValue.HslToRgb(new ColorHsl(480, 150, -10)));
        Assert.InRange(hsl.H, 0, 360);
        Assert.InRange(hsl.S, 0, 100);
        Assert.InRange(hsl.L, 0, 100);
    }

    [Fact]
    public void ColorValue_FormatsEverySupportedFormat()
    {
        var red = new ColorRgb(255, 0, 0, 1);
        Assert.Equal("#ff0000", ColorValue.Format(red, "hex"));
        Assert.Equal("rgb(255, 0, 0)", ColorValue.Format(red, "rgb"));
        Assert.Equal("hsl(0, 100%, 50%)", ColorValue.Format(red, "hsl"));
        Assert.StartsWith("oklch(62.", ColorValue.Format(red, "oklch"));

        var translucent = red with { A = 0.5 };
        Assert.Equal("#ff000080", ColorValue.Format(translucent, "hex"));
        Assert.Equal("rgba(255, 0, 0, 0.5)", ColorValue.Format(translucent, "rgb"));
    }

    [Fact]
    public void ColorPicker_RendersTheTriggerSwatchAndValue()
    {
        var cut = RenderPicker(parameters => parameters.Add(picker => picker.Value, "#ff0000"));

        var trigger = cut.Find("[data-slot='color-picker-trigger']");
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("#ff0000", cut.Find("[data-slot='color-picker-value']").TextContent.Trim());

        var style = cut.Find("[data-slot='color-picker-swatch']").GetAttribute("style");
        Assert.Contains("rgba(255, 0, 0", style);
    }

    [Fact]
    public void ColorPicker_OpensThePopoverWithEverySlot()
    {
        SetupColorModule();

        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.ShowAlpha, true));
        Open(cut);

        Assert.Equal("true", cut.Find("[data-slot='color-picker-trigger']").GetAttribute("aria-expanded"));
        Assert.NotNull(cut.Find("[data-slot='color-picker-area']"));
        Assert.NotNull(cut.Find("[data-slot='color-picker-area-thumb']"));
        Assert.NotNull(cut.Find("[data-slot='color-picker-hue']"));
        Assert.NotNull(cut.Find("[data-slot='color-picker-alpha']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='color-picker-input']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='color-picker-swatch'][data-value]"));

        var thumb = cut.Find("[data-slot='color-picker-area-thumb']").GetAttribute("style");
        Assert.Contains("left: 100", thumb);
        Assert.Contains("top: 0", thumb);
    }

    [Fact]
    public void ColorPicker_ClosesAgainFromTheTrigger()
    {
        SetupColorModule();

        var cut = RenderPicker();
        Open(cut);

        cut.Find("[data-slot='color-picker-trigger']").Click();

        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='color-picker-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void ColorPicker_HexInputCommitsTheValueAndKeepsTheFormat()
    {
        SetupColorModule();
        string? changed = null;
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.ValueChanged, value => changed = value));
        Open(cut);

        cut.FindAll("[data-slot='color-picker-input']")[0].Change("#00ff00");

        Assert.Equal("#00ff00", changed);
        Assert.Equal("#00ff00", cut.Instance.Value);
        Assert.Equal("#00ff00", cut.Find("[data-slot='color-picker-value']").TextContent.Trim());
    }

    [Fact]
    public void ColorPicker_HexInputCommitsOnEnter()
    {
        SetupColorModule();
        string? changed = null;
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.ValueChanged, value => changed = value));
        Open(cut);

        var hex = cut.FindAll("[data-slot='color-picker-input']")[0];
        hex.Input("#00ff00");
        hex.TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("#00ff00", changed);
    }

    [Fact]
    public void ColorPicker_RgbFieldsCommitOneChannel()
    {
        SetupColorModule();
        var changes = new List<string?>();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.ValueChanged, value => changes.Add(value)));
        Open(cut);

        var inputs = cut.FindAll("[data-slot='color-picker-input']");
        inputs[2].Change("128");

        Assert.Equal("#ff8000", changes[^1]);
    }

    [Fact]
    public void ColorPicker_SwatchSelectionChangesTheValue()
    {
        SetupColorModule();
        var changes = new List<string?>();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#000000")
            .Add(picker => picker.ValueChanged, value => changes.Add(value)));
        Open(cut);

        cut.Find("[data-slot='color-picker-swatch'][data-value='#3b82f6']").Click();

        Assert.Equal("#3b82f6", changes[^1]);
        Assert.Equal("#3b82f6", cut.Instance.Value);
    }

    [Fact]
    public void ColorPicker_DisabledTriggerDoesNotOpen()
    {
        SetupColorModule();

        var cut = RenderPicker(parameters => parameters.Add(picker => picker.Disabled, true));

        Assert.True(cut.Find("[data-slot='color-picker-trigger']").HasAttribute("disabled"));
        cut.Find("[data-slot='color-picker-trigger']").Click();

        Assert.Empty(cut.FindAll("[data-slot='color-picker-content']"));
    }

    [Fact]
    public void ColorPicker_ReadOnlyKeepsTheControlsClosedForEditing()
    {
        SetupColorModule();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.ReadOnly, true));
        Open(cut);

        Assert.All(cut.FindAll("[data-slot='color-picker-input']"), input => Assert.True(input.HasAttribute("readonly")));
        Assert.All(cut.FindAll("[data-slot='color-picker-hue'] input"), input => Assert.True(input.HasAttribute("disabled")));
        Assert.All(
            cut.FindAll("[data-slot='color-picker-swatch'][data-value]"),
            swatch => Assert.True(swatch.HasAttribute("disabled")));
    }

    [Fact]
    public void ColorPicker_AlphaSliderWritesTheFourthHexByte()
    {
        SetupColorModule();
        var changes = new List<string?>();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.ShowAlpha, true)
            .Add(picker => picker.ValueChanged, value => changes.Add(value)));
        Open(cut);

        cut.Find("[data-slot='color-picker-alpha'] input").Input(new ChangeEventArgs { Value = "50" });

        Assert.Equal("#ff000080", changes[^1]);
    }

    [Fact]
    public void ColorPicker_ShowAlphaFalseHidesTheAlphaControls()
    {
        SetupColorModule();
        var cut = RenderPicker();
        Open(cut);

        Assert.Empty(cut.FindAll("[data-slot='color-picker-alpha']"));
    }

    [Fact]
    public void ColorPicker_HueSliderRecalculatesTheColor()
    {
        SetupColorModule();
        var changes = new List<string?>();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.ValueChanged, value => changes.Add(value)));
        Open(cut);

        cut.Find("[data-slot='color-picker-hue'] input").Input(new ChangeEventArgs { Value = "120" });

        Assert.Equal("#00ff00", changes[^1]);
    }

    [Fact]
    public void ColorPicker_AreaArrowKeysMoveSaturation()
    {
        SetupColorModule();
        var changes = new List<string?>();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.ValueChanged, value => changes.Add(value)));
        Open(cut);

        cut.Find("[data-slot='color-picker-area']")
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowLeft" });

        Assert.Single(changes);
        Assert.NotEqual("#ff0000", changes[0]);
    }

    [Fact]
    public void ColorPicker_ShowInputFalseHidesTheFields()
    {
        SetupColorModule();
        var cut = RenderPicker(parameters => parameters.Add(picker => picker.ShowInput, false));
        Open(cut);

        Assert.Empty(cut.FindAll("[data-slot='color-picker-input']"));
    }

    [Fact]
    public void ColorPicker_FormatControlsTheValueAndTheTriggerText()
    {
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, "#ff0000")
            .Add(picker => picker.Format, "rgb"));

        Assert.Equal("rgb(255, 0, 0)", cut.Find("[data-slot='color-picker-value']").TextContent.Trim());
    }

    [Fact]
    public void ColorPicker_NullValueShowsThePlaceholderAndAnEmptySwatch()
    {
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Value, null)
            .Add(picker => picker.Placeholder, "Pick a color"));

        Assert.Equal("Pick a color", cut.Find("[data-slot='color-picker-value']").TextContent.Trim());
        Assert.Contains("linear-gradient", cut.Find("[data-slot='color-picker-swatch']").GetAttribute("style"));
    }

    [Fact]
    public void ColorPicker_EyeDropperIsHiddenWithoutSupport()
    {
        SetupColorModule(eyeDropper: false);
        var cut = RenderPicker();
        Open(cut);

        Assert.Empty(cut.FindAll("[data-slot='color-picker-eyedropper']"));
    }

    [Fact]
    public void ColorPicker_EyeDropperIsShownWhenTheBrowserSupportsIt()
    {
        SetupColorModule(eyeDropper: true);
        var cut = RenderPicker();
        Open(cut);

        cut.WaitForAssertion(
            () => Assert.NotEmpty(cut.FindAll("[data-slot='color-picker-eyedropper']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void ColorPicker_UsesTheAriaLabelAndMarksAnInvalidField()
    {
        var model = new ColorModel();
        var context = new EditContext(model);
        var store = new ValidationMessageStore(context);
        store.Add(FieldIdentifier.Create(() => model.Color), "Required");

        var cut = Render<CascadingValue<EditContext>>(parameters => parameters
            .Add(cascading => cascading.Value, context)
            .Add(cascading => cascading.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<ColorPicker>(0);
                builder.AddAttribute(1, nameof(ColorPicker.Value), "#ff0000");
                builder.AddAttribute(2, nameof(ColorPicker.AriaLabel), "Accent color");
                builder.AddAttribute(3, nameof(ColorPicker.ValueExpression), (Expression<Func<string?>>)(() => model.Color));
                builder.CloseComponent();
            })));

        Assert.Equal("Accent color", cut.Find("[data-slot='color-picker-trigger']").GetAttribute("aria-label"));
        Assert.Equal("true", cut.Find("[data-slot='color-picker']").GetAttribute("aria-invalid"));
        Assert.Equal("true", cut.Find("[data-slot='color-picker']").GetAttribute("data-invalid"));
    }

    [Fact]
    public void ColorPicker_EditFormIsNotifiedAfterTheModelChanged()
    {
        var model = new ColorModel { Color = "#ff0000" };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        var updatedWhenNotified = false;
        context.OnFieldChanged += (_, args) =>
        {
            changed = args.FieldIdentifier;
            updatedWhenNotified = model.Color == "#00ff00";
        };

        SetupColorModule();
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<ColorPicker>(0);
                builder.AddAttribute(1, nameof(ColorPicker.Value), model.Color);
                builder.AddAttribute(2, nameof(ColorPicker.ValueChanged), EventCallback.Factory.Create<string?>(this, value => model.Color = value));
                builder.AddAttribute(3, nameof(ColorPicker.ValueExpression), (Expression<Func<string?>>)(() => model.Color));
                builder.CloseComponent();
            })));

        cut.Find("[data-slot='color-picker-trigger']").Click();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='color-picker-input']")));
        cut.FindAll("[data-slot='color-picker-input']")[0].Change("#00ff00");

        Assert.Equal("#00ff00", model.Color);
        Assert.NotNull(changed);
        Assert.Equal(nameof(ColorModel.Color), changed!.Value.FieldName);
        Assert.True(updatedWhenNotified);
    }

    private sealed class ColorModel
    {
        public string? Color { get; set; } = "#000000";
    }
}
