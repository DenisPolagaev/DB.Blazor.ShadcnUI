using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="CompareSlider"/> contract: the slider role and ARIA values, the before/after
/// clip-path geometry in both orientations, labels, source images, the handle, pointer dragging,
/// the keyboard contract, animation and class merging.
/// </summary>
public class CompareSliderTests : BunitContext
{
    private IRenderedComponent<CompareSlider> RenderSlider(
        Action<ComponentParameterCollectionBuilder<CompareSlider>>? configure = null)
    {
        return Render<CompareSlider>(parameters =>
        {
            parameters.Add(slider => slider.Before, builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "data-testid", "before-content");
                builder.AddContent(2, "Before content");
                builder.CloseElement();
            });
            parameters.Add(slider => slider.After, builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "data-testid", "after-content");
                builder.AddContent(2, "After content");
                builder.CloseElement();
            });
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void CompareSlider_RendersTheSliderRoleAndDefaultValue()
    {
        var cut = RenderSlider();

        var root = cut.Find("[data-slot='compare-slider']");
        Assert.Equal("slider", root.GetAttribute("role"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("0", root.GetAttribute("aria-valuemin"));
        Assert.Equal("100", root.GetAttribute("aria-valuemax"));
        Assert.Equal("50", root.GetAttribute("aria-valuenow"));
        Assert.Equal("50", root.GetAttribute("data-value"));
        Assert.Equal("Image comparison", root.GetAttribute("aria-label"));
        Assert.Equal("0", root.GetAttribute("tabindex"));
    }

    [Fact]
    public void CompareSlider_ClampsTheControlledValue()
    {
        var high = RenderSlider(parameters => parameters.Add(slider => slider.Value, 150d));
        Assert.Equal("100", high.Find("[data-slot='compare-slider']").GetAttribute("aria-valuenow"));

        var low = RenderSlider(parameters => parameters.Add(slider => slider.Value, -25d));
        Assert.Equal("0", low.Find("[data-slot='compare-slider']").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void CompareSlider_RendersBeforeAndAfterFragments()
    {
        var cut = RenderSlider();

        var before = cut.Find("[data-slot='compare-slider-before']");
        var after = cut.Find("[data-slot='compare-slider-after']");
        Assert.Contains("Before content", before.TextContent);
        Assert.Contains("After content", after.TextContent);
        Assert.Equal("true", before.GetAttribute("aria-hidden"));
        Assert.Equal("true", after.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void CompareSlider_RendersSourceImagesWithAltText()
    {
        var cut = Render<CompareSlider>(parameters => parameters
            .Add(slider => slider.SrcBefore, "/before.png")
            .Add(slider => slider.SrcAfter, "/after.png")
            .Add(slider => slider.BeforeAlt, "Original")
            .Add(slider => slider.AfterAlt, "Edited"));

        var beforeImage = cut.Find("[data-slot='compare-slider-before'] img");
        var afterImage = cut.Find("[data-slot='compare-slider-after'] img");
        Assert.Equal("/before.png", beforeImage.GetAttribute("src"));
        Assert.Equal("Original", beforeImage.GetAttribute("alt"));
        Assert.Equal("/after.png", afterImage.GetAttribute("src"));
        Assert.Equal("Edited", afterImage.GetAttribute("alt"));
    }

    [Fact]
    public void CompareSlider_HorizontalClipPathSplitsBothLayers()
    {
        var cut = RenderSlider(parameters => parameters.Add(slider => slider.Value, 50d));

        Assert.Contains(
            "clip-path: inset(0 0 0 50%)",
            cut.Find("[data-slot='compare-slider-before']").GetAttribute("style"));
        Assert.Contains(
            "clip-path: inset(0 50% 0 0)",
            cut.Find("[data-slot='compare-slider-after']").GetAttribute("style"));
    }

    [Fact]
    public void CompareSlider_VerticalClipPathSplitsBothLayers()
    {
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.Value, 30d)
            .Add(slider => slider.Orientation, ShadcnOrientation.Vertical));

        var root = cut.Find("[data-slot='compare-slider']");
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.Equal("vertical", root.GetAttribute("aria-orientation"));
        Assert.Contains(
            "clip-path: inset(30% 0 0 0)",
            cut.Find("[data-slot='compare-slider-before']").GetAttribute("style"));
        Assert.Contains(
            "clip-path: inset(0 0 70% 0)",
            cut.Find("[data-slot='compare-slider-after']").GetAttribute("style"));
    }

    [Fact]
    public void CompareSlider_HandleIsOptionalAndSitsOnTheSplit()
    {
        var cut = RenderSlider(parameters => parameters.Add(slider => slider.Value, 40d));

        var handle = cut.Find("[data-slot='compare-slider-handle']");
        Assert.Contains("left: 40%", handle.GetAttribute("style"));
        Assert.NotNull(handle.QuerySelector("[data-slot='compare-slider-handle-grip']"));

        var hidden = RenderSlider(parameters => parameters.Add(slider => slider.ShowHandle, false));
        Assert.Empty(hidden.FindAll("[data-slot='compare-slider-handle']"));
    }

    [Fact]
    public void CompareSlider_LabelsArePinnedToTheirSides()
    {
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.BeforeLabel, "Original")
            .Add(slider => slider.AfterLabel, "Edited"));

        var before = cut.Find("[data-slot='compare-slider-label'][data-side='before']");
        var after = cut.Find("[data-slot='compare-slider-label'][data-side='after']");
        Assert.Equal("Original", before.TextContent.Trim());
        Assert.Equal("Edited", after.TextContent.Trim());
        Assert.Contains("left:", before.GetAttribute("style"));
        Assert.Contains("right:", after.GetAttribute("style"));
    }

    [Fact]
    public async Task CompareSlider_ArrowKeysMoveByTheStep()
    {
        double? changed = null;
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.ValueChanged, value => changed = value));

        await cut.Find("[data-slot='compare-slider']").TriggerEventAsync(
            "onkeydown",
            new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.Equal(51d, changed);
        await cut.Find("[data-slot='compare-slider']").TriggerEventAsync(
            "onkeydown",
            new KeyboardEventArgs { Key = "ArrowLeft" });

        Assert.Equal(50d, changed);
    }

    [Fact]
    public async Task CompareSlider_PageAndShiftKeysUseATenStep()
    {
        var values = new List<double>();
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.Value, 50d)
            .Add(slider => slider.Step, 5d)
            .Add(slider => slider.ValueChanged, value => values.Add(value)));

        await cut.Find("[data-slot='compare-slider']").TriggerEventAsync(
            "onkeydown",
            new KeyboardEventArgs { Key = "PageUp" });
        await cut.Find("[data-slot='compare-slider']").TriggerEventAsync(
            "onkeydown",
            new KeyboardEventArgs { Key = "ArrowRight", ShiftKey = true });

        Assert.Equal([0d, 50d], values);
    }

    [Fact]
    public async Task CompareSlider_HomeAndEndJumpToTheBounds()
    {
        var values = new List<double>();
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.Value, 35d)
            .Add(slider => slider.ValueChanged, value => values.Add(value)));

        var root = cut.Find("[data-slot='compare-slider']");
        await root.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Home" });
        await root.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "End" });

        Assert.Equal([0d, 100d], values);
    }

    [Fact]
    public async Task CompareSlider_KeyboardCanBeDisabled()
    {
        double? changed = null;
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.Keyboard, false)
            .Add(slider => slider.ValueChanged, value => changed = value));

        var root = cut.Find("[data-slot='compare-slider']");
        Assert.Null(root.GetAttribute("tabindex"));

        await root.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Null(changed);
        Assert.Equal("50", root.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public async Task CompareSlider_InputDrivesTheValueAndRaisesTheCallback()
    {
        double? changed = null;
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.ValueChanged, value => changed = value));

        await cut.Find("input[type='range']").TriggerEventAsync(
            "oninput",
            new ChangeEventArgs { Value = "75" });

        Assert.Equal(75d, changed);
        Assert.Equal("75", cut.Find("[data-slot='compare-slider']").GetAttribute("aria-valuenow"));
        Assert.Contains(
            "clip-path: inset(0 0 0 75%)",
            cut.Find("[data-slot='compare-slider-before']").GetAttribute("style"));
    }

    [Fact]
    public async Task CompareSlider_VerticalInputIsInvertedFromTopToBottom()
    {
        double? changed = null;
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.Orientation, ShadcnOrientation.Vertical)
            .Add(slider => slider.ValueChanged, value => changed = value));

        var input = cut.Find("input[type='range']");
        Assert.Equal("50", input.GetAttribute("value"));
        Assert.Contains("writing-mode: vertical-lr", input.GetAttribute("style"));

        await input.TriggerEventAsync("oninput", new ChangeEventArgs { Value = "25" });

        Assert.Equal(75d, changed);
        Assert.Equal("75", cut.Find("[data-slot='compare-slider']").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void CompareSlider_AnimatedControlsTheTransition()
    {
        var animated = RenderSlider();
        Assert.Contains(
            "clip-path 240ms",
            animated.Find("[data-slot='compare-slider-before']").GetAttribute("style"));

        var still = RenderSlider(parameters => parameters.Add(slider => slider.Animated, false));
        Assert.Contains(
            "transition: none",
            still.Find("[data-slot='compare-slider-before']").GetAttribute("style"));
    }

    [Fact]
    public void CompareSlider_PointerDownMarksTheDragState()
    {
        var cut = RenderSlider();
        var input = cut.Find("input[type='range']");

        input.TriggerEvent("onpointerdown", new PointerEventArgs { PointerId = 1 });
        Assert.Equal("true", cut.Find("[data-slot='compare-slider']").GetAttribute("data-dragging"));

        cut.Find("input[type='range']").TriggerEvent("onpointerup", new PointerEventArgs { PointerId = 1 });
        Assert.Null(cut.Find("[data-slot='compare-slider']").GetAttribute("data-dragging"));
    }

    [Fact]
    public async Task CompareSlider_SetValueClampsAndSkipsUnchangedValues()
    {
        var values = new List<double>();
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.Value, 50d)
            .Add(slider => slider.ValueChanged, value => values.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.SetValueAsync(50d));
        await cut.InvokeAsync(() => cut.Instance.SetValueAsync(120d));
        await cut.InvokeAsync(() => cut.Instance.SetValueAsync(-5d));

        Assert.Equal([100d, 0d], values);
    }

    [Fact]
    public void CompareSlider_MergesTheClassStyleAndAdditionalAttributes()
    {
        var cut = RenderSlider(parameters => parameters
            .Add(slider => slider.Class, "custom-slider")
            .Add(slider => slider.Style, "height: 20rem")
            .AddUnmatched("data-testid", "comparison"));

        var root = cut.Find("[data-slot='compare-slider']");
        Assert.Contains("custom-slider", root.GetAttribute("class"));
        Assert.Contains("height: 20rem", root.GetAttribute("style"));
        Assert.Equal("comparison", root.GetAttribute("data-testid"));
    }

    [Fact]
    public void CompareSlider_StepIsExposedOnTheRangeInput()
    {
        var cut = RenderSlider(parameters => parameters.Add(slider => slider.Step, 5d));

        Assert.Equal("5", cut.Find("input[type='range']").GetAttribute("step"));
    }
}
