using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The five interaction gaps closed for the JS-parity pass: the tooltip hover bridge, menu
/// typeahead, grouped combobox filtering, multi-thumb sliders and the OTP slot selection.
/// </summary>
/// <remarks>
/// The menu typeahead and the tooltip grace area are geometry/keyboard engines implemented in
/// <c>dp-shadcn.js</c>; the unit tests pin the .NET state machine and the markup contract those
/// engines read, while <c>tests/e2e/gaps-js.spec.ts</c> drives them in a real browser.
/// </remarks>
public class GapInteractionTests : BunitContext
{
    public GapInteractionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void Tooltip_StaysOpenWhenThePointerMovesIntoTheContent()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("bindHoverTrigger");
        var cut = RenderTooltip();

        // The trigger binds the hover bridge together with the id of the panel it guards.
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindHoverTrigger"]));
        var options = module.Invocations["bindHoverTrigger"][0].Arguments[2]!;
        Assert.Equal(
            cut.Instance.ContentId,
            (string?)options.GetType().GetProperty("contentId")!.GetValue(options));

        var trigger = cut.FindComponent<TooltipTrigger>().Instance;
        trigger.RequestOpen();
        cut.WaitForAssertion(() => Assert.Equal(
            "open",
            cut.Find("[data-slot='tooltip-content']").GetAttribute("data-state")));

        // Radix keeps the tooltip open while the content is hovered: the pointer leaving the trigger
        // (RequestClose from the grace area) must not close it.
        trigger.SetContentHovered(true);
        trigger.RequestClose();
        Assert.True(cut.Instance.IsOpen);
        Assert.Equal("open", cut.Find("[data-slot='tooltip-content']").GetAttribute("data-state"));

        // Once the pointer left the content and the grace area, the usual close runs.
        trigger.SetContentHovered(false);
        trigger.RequestClose();
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='tooltip-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Tooltip_BlurAndClickCloseImmediately()
    {
        var cut = RenderTooltip();
        var trigger = cut.FindComponent<TooltipTrigger>().Instance;

        trigger.RequestOpen();
        cut.WaitForAssertion(() => Assert.True(cut.Instance.IsOpen));

        trigger.RequestDismiss();
        Assert.False(cut.Instance.IsOpen);
    }

    [Fact]
    public void Tooltip_TriggerRendersTheOpenState()
    {
        var cut = RenderTooltip();
        var trigger = cut.Find("[data-slot='tooltip-trigger']");
        Assert.Equal("closed", trigger.GetAttribute("data-state"));

        cut.FindComponent<TooltipTrigger>().Instance.RequestOpen();
        cut.WaitForAssertion(() => Assert.Equal(
            "open",
            cut.Find("[data-slot='tooltip-trigger']").GetAttribute("data-state")));
    }

    [Fact]
    public void MenuTypeahead_FindsTheContractTheKeyboardBridgeReads()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("openDismissable");
        var cut = RenderDropdownMenu();

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();

        // Typeahead lives in the JS keydown handler that `openDismissable` attaches to role=menu.
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["openDismissable"]));
        Assert.Equal("menu", cut.Find("[data-slot='dropdown-menu-content']").GetAttribute("role"));

        var items = cut.FindAll("[role='menuitem']");
        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.Equal("-1", item.GetAttribute("tabindex")));
        Assert.Contains(items, item => item.TextContent.Contains("Profile", StringComparison.Ordinal));

        // Disabled items are skipped by the typeahead search (Radix filters on `disabled`).
        var disabled = cut.FindAll("[data-slot='dropdown-menu-item']")
            .Single(item => item.GetAttribute("data-disabled") == "true");
        Assert.Equal("menuitem", disabled.GetAttribute("role"));
    }

    [Fact]
    public async Task Combobox_HidesAGroupWhenEveryItemInItIsFilteredOut()
    {
        var cut = RenderGroupedCombobox();

        await cut.InvokeAsync(() => cut.Instance.OpenFromInputAsync());
        var groups = cut.FindAll("[data-slot='combobox-group']");
        Assert.Equal(2, groups.Count);
        Assert.All(groups, group => Assert.False(group.HasAttribute("hidden")));

        await cut.InvokeAsync(() => cut.Instance.SetInputValueAsync("london"));

        groups = cut.FindAll("[data-slot='combobox-group']");
        Assert.Equal(2, groups.Count);
        // The group with the match stays visible, the other one is hidden with its label and separator.
        Assert.True(groups[0].HasAttribute("hidden"));
        Assert.False(groups[1].HasAttribute("hidden"));
        Assert.NotNull(groups[0].QuerySelector("[data-slot='combobox-label']"));
        Assert.NotNull(groups[0].QuerySelector("[data-slot='combobox-separator']"));

        var items = cut.FindAll("[data-slot='combobox-item']");
        Assert.Single(items);
        Assert.Equal("London", items[0].TextContent.Trim());

        // Clearing the filter brings the hidden group back.
        await cut.InvokeAsync(() => cut.Instance.SetInputValueAsync(null));
        Assert.All(
            cut.FindAll("[data-slot='combobox-group']"),
            group => Assert.False(group.HasAttribute("hidden")));
        Assert.Equal(4, cut.FindAll("[data-slot='combobox-item']").Count);
    }

    [Fact]
    public void Slider_RendersOneThumbPerValueAndTheSpanningRange()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("bindSlider");
        var cut = Render<Slider>(parameters => parameters
            .Add(p => p.Values, new[] { 10d, 20d, 70d })
            .Add(p => p.Min, 0d)
            .Add(p => p.Max, 100d)
            .Add(p => p.Step, 10d)
            .Add(p => p.AriaLabel, "Balance"));

        var thumbs = cut.FindAll("[data-slot='slider-thumb']");
        Assert.Equal(3, thumbs.Count);
        Assert.All(thumbs, thumb => Assert.Equal("slider", thumb.GetAttribute("role")));
        Assert.All(thumbs, thumb => Assert.Equal("0", thumb.GetAttribute("tabindex")));
        Assert.All(thumbs, thumb => Assert.Equal("Balance", thumb.GetAttribute("aria-label")));
        Assert.Equal(
            new[] { "10", "20", "70" },
            thumbs.Select(thumb => thumb.GetAttribute("aria-valuenow")));

        Assert.Equal(
            "left: 10%; right: 30%",
            cut.Find("[data-slot='slider-range']").GetAttribute("style"));
        Assert.Contains("left: calc(70% - 0.375rem)", thumbs[2].GetAttribute("style"));

        // A multi-thumb slider needs no native range input; every thumb is its own focus target.
        Assert.Empty(cut.FindAll("input[type='range']"));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSlider"]));
        var options = module.Invocations["bindSlider"][0].Arguments[2]!;
        var values = (double[])options.GetType().GetProperty("values")!.GetValue(options)!;
        Assert.Equal(new[] { 10d, 20d, 70d }, values);
    }

    [Fact]
    public async Task Slider_SetThumbValueKeepsTheValuesSortedLikeRadix()
    {
        IReadOnlyList<double>? reported = null;
        var cut = Render<Slider>(parameters => parameters
            .Add(p => p.Values, new[] { 10d, 20d, 70d })
            .Add(p => p.ValuesChanged, EventCallback.Factory.Create<IReadOnlyList<double>>(
                this,
                values => reported = values)));

        await cut.InvokeAsync(() => cut.Instance.SetThumbValueAsync(0, 75d));

        Assert.NotNull(reported);
        Assert.Equal(new[] { 20d, 70d, 75d }, reported);
        Assert.Equal(
            new[] { "20", "70", "75" },
            cut.FindAll("[data-slot='slider-thumb']").Select(thumb => thumb.GetAttribute("aria-valuenow")));
    }

    [Fact]
    public void Slider_ThumbKeyboardStepsAndHonoursHomeAndEnd()
    {
        IReadOnlyList<double>? reported = null;
        var cut = Render<Slider>(parameters => parameters
            .Add(p => p.Values, new[] { 20d, 50d })
            .Add(p => p.Min, 0d)
            .Add(p => p.Max, 100d)
            .Add(p => p.Step, 5d)
            .Add(p => p.ValuesChanged, EventCallback.Factory.Create<IReadOnlyList<double>>(
                this,
                values => reported = values)));

        var thumbs = cut.FindAll("[data-slot='slider-thumb']");
        thumbs[0].KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Equal(new[] { 25d, 50d }, reported);

        thumbs = cut.FindAll("[data-slot='slider-thumb']");
        thumbs[1].KeyDown(new KeyboardEventArgs { Key = "End" });
        Assert.Equal(new[] { 25d, 100d }, reported);

        thumbs = cut.FindAll("[data-slot='slider-thumb']");
        thumbs[0].KeyDown(new KeyboardEventArgs { Key = "Home" });
        Assert.Equal(new[] { 0d, 100d }, reported);
    }

    [Fact]
    public void Slider_SingleValueKeepsTheNativeRangeInput()
    {
        var cut = Render<Slider>(parameters => parameters
            .Add(p => p.Value, 30d)
            .Add(p => p.AriaLabel, "Volume"));

        Assert.Single(cut.FindAll("[data-slot='slider-thumb']"));
        var input = cut.Find("input[type='range']");
        Assert.Equal("30", input.GetAttribute("value"));
        Assert.Equal("Volume", input.GetAttribute("aria-label"));
        Assert.Equal("width: 30%", cut.Find("[data-slot='slider-range']").GetAttribute("style"));
    }

    [Fact]
    public void InputOTP_FocusSelectsTheNextEmptySlotOrTheLastCharacter()
    {
        var cut = RenderOtp(value: "1234", length: 6);

        cut.Find("input").Focus();

        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("true", slots[4].GetAttribute("data-active"));
        Assert.Single(cut.FindAll(".cn-input-otp-caret"));

        // A full value selects its last character: typing then replaces it instead of appending.
        var full = RenderOtp(value: "123456", length: 6);
        full.Find("input").Focus();
        Assert.Equal(5, full.Instance.SelectionStart);
        Assert.Equal(6, full.Instance.SelectionEnd);
        Assert.Single(full.FindAll("[data-slot='input-otp-slot'][data-active='true']"));
        Assert.Empty(full.FindAll(".cn-input-otp-caret"));
    }

    [Fact]
    public void InputOTP_SelectingASlotAndTypingReplacesThatCharacter()
    {
        var cut = RenderOtp(value: "123456", length: 6);
        cut.Find("input").Focus();

        // A click on the first slot selects exactly one character (input-otp's slot selection).
        cut.InvokeAsync(() => cut.Instance.SetSelection(0, 1));
        Assert.Equal("true", cut.FindAll("[data-slot='input-otp-slot']")[0].GetAttribute("data-active"));
        Assert.Empty(cut.FindAll(".cn-input-otp-caret"));

        // The browser edits the transparent input; the replaced value is what the control receives.
        cut.Find("input").Input("923456");
        Assert.Equal("923456", cut.Instance.Current);
        Assert.Equal(
            "923456",
            string.Concat(cut.FindAll("[data-slot='input-otp-slot']").Select(slot => slot.TextContent.Trim())));
    }

    [Fact]
    public void InputOTP_TheFakeCaretOnlyPaintsOnAnEmptyActiveSlot()
    {
        var cut = RenderOtp(value: "12", length: 6);
        cut.Find("input").Focus();
        cut.InvokeAsync(() => cut.Instance.SetSelection(2, 3));

        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("true", slots[2].GetAttribute("data-active"));
        Assert.Single(cut.FindAll(".cn-input-otp-caret"));
        Assert.NotNull(slots[2].QuerySelector(".cn-input-otp-caret"));
        Assert.True(cut.Instance.HasFakeCaret(2));
        Assert.False(cut.Instance.HasFakeCaret(0));
    }

    private IRenderedComponent<Tooltip> RenderTooltip()
    {
        return Render<Tooltip>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<TooltipTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Hover")));
            builder.CloseComponent();
            builder.OpenComponent<TooltipContent>(5);
            builder.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Tip")));
            builder.CloseComponent();
        }));
    }

    private IRenderedComponent<DropdownMenu> RenderDropdownMenu()
    {
        return Render<DropdownMenu>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<DropdownMenuTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
            builder.CloseComponent();

            builder.OpenComponent<DropdownMenuContent>(5);
            builder.AddAttribute(6, "ChildContent", (RenderFragment)(content =>
            {
                Add<DropdownMenuItem>(content, 0, item => item.AddContent(0, "Profile"));
                Add<DropdownMenuItem>(content, 5, item => item.AddContent(0, "Settings"));
                content.OpenComponent<DropdownMenuItem>(10);
                content.AddAttribute(11, "Disabled", true);
                content.AddAttribute(12, "ChildContent", (RenderFragment)(item => item.AddContent(0, "Billing")));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }));
    }

    private IRenderedComponent<Combobox<string>> RenderGroupedCombobox()
    {
        return Render<Combobox<string>>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<ComboboxInput<string>>(0);
            builder.CloseComponent();

            builder.OpenComponent<ComboboxContent<string>>(10);
            builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
            {
                AddComboboxGroup(content, 0, "America", "New York", "Toronto");
                AddComboboxGroup(content, 20, "Europe", "London", "Paris");
            }));
            builder.CloseComponent();
        }));
    }

    private IRenderedComponent<InputOTP> RenderOtp(string? value, int length)
    {
        return Render<InputOTP>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, _ => { }))
            .Add(p => p.Length, length)
            .AddChildContent(builder =>
            {
                Add<InputOTPGroup>(builder, 0, group =>
                {
                    for (var index = 0; index < length; index++)
                    {
                        group.OpenComponent<InputOTPSlot>(index * 4);
                        group.AddAttribute((index * 4) + 1, "Index", index);
                        group.CloseComponent();
                    }
                });
            }));
    }

    private static void AddComboboxGroup(
        RenderTreeBuilder builder,
        int sequence,
        string label,
        params string[] items)
    {
        builder.OpenComponent<ComboboxGroup<string>>(sequence);
        builder.AddAttribute(sequence + 1, "ChildContent", (RenderFragment)(group =>
        {
            group.OpenComponent<ComboboxLabel>(0);
            group.AddAttribute(1, "ChildContent", (RenderFragment)(text => text.AddContent(0, label)));
            group.CloseComponent();

            group.OpenComponent<ComboboxCollection>(5);
            group.AddAttribute(6, "ChildContent", (RenderFragment)(collection =>
            {
                for (var index = 0; index < items.Length; index++)
                {
                    // The child fragment runs at render time: capture the value, not the loop variable.
                    var value = items[index];
                    collection.OpenComponent<ComboboxItem<string>>(index * 10);
                    collection.AddAttribute((index * 10) + 1, "Value", value);
                    collection.AddAttribute((index * 10) + 2, "ChildContent", (RenderFragment)(text => text.AddContent(0, value)));
                    collection.CloseComponent();
                }
            }));
            group.CloseComponent();

            group.OpenComponent<ComboboxSeparator>(100);
            group.CloseComponent();
        }));
        builder.CloseComponent();
    }

    private static void Add<TComponent>(RenderTreeBuilder builder, int sequence, RenderFragment content)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        builder.AddAttribute(sequence + 1, "ChildContent", content);
        builder.CloseComponent();
    }
}
