using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Form controls: Input, Textarea, Checkbox, Switch, Slider, Toggle, ToggleGroup, NativeSelect,
/// RadioGroup, the Field family, InputGroup and InputOTP. Covers the controlled/uncontrolled
/// contract, keyboard behaviour, the three-state checkbox and the disabled guards.
/// </summary>
public class FormControlTests : BunitContext
{
    public FormControlTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void Input_BindsValueAndRendersNativeAttributes()
    {
        string? value = null;
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "first")
            .Add(p => p.ValueChanged, next => value = next)
            .Add(p => p.Type, "email")
            .Add(p => p.Name, "email")
            .Add(p => p.Placeholder, "you@example.com")
            .Add(p => p.ReadOnly, true));

        var input = cut.Find("input[data-slot='input']");
        Assert.Equal("first", input.GetAttribute("value"));
        Assert.Equal("email", input.GetAttribute("type"));
        Assert.Equal("email", input.GetAttribute("name"));
        Assert.True(input.HasAttribute("readonly"));

        input.Input(new ChangeEventArgs { Value = "second" });
        Assert.Equal("second", value);
    }

    [Fact]
    public void Input_CanRenameItsSlotAndDisables()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.DataSlot, "input-group-control")
            .Add(p => p.Disabled, true));

        Assert.Single(cut.FindAll("input[data-slot='input-group-control']"));
        Assert.True(cut.Find("input").HasAttribute("disabled"));
    }

    [Fact]
    public void Textarea_RendersValueAndBindsInput()
    {
        string? value = null;
        var cut = Render<Textarea>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.ValueChanged, next => value = next)
            .Add(p => p.Placeholder, "Message"));

        var textarea = cut.Find("textarea[data-slot='textarea']");
        Assert.Equal("hello", textarea.TextContent);
        Assert.Equal("Message", textarea.GetAttribute("placeholder"));

        textarea.Input(new ChangeEventArgs { Value = "world" });
        Assert.Equal("world", value);
    }

    [Fact]
    public void Checkbox_TogglesBetweenCheckedAndUnchecked()
    {
        var checkedState = false;
        var cut = Render<Checkbox>(parameters => parameters
            .Add(p => p.Checked, false)
            .Add(p => p.CheckedChanged, value => checkedState = value));

        var button = cut.Find("button[data-slot='checkbox']");
        Assert.Equal("unchecked", button.GetAttribute("data-state"));
        Assert.Equal("false", button.GetAttribute("aria-checked"));
        Assert.Empty(cut.FindAll("[data-slot='checkbox-indicator']"));

        cut.Find("button").Click();
        Assert.True(checkedState);
    }

    [Fact]
    public void Checkbox_IndeterminateRendersMixedAndClearsOnClick()
    {
        var indeterminate = true;
        var checkedState = false;
        var cut = Render<Checkbox>(parameters => parameters
            .Add(p => p.Indeterminate, true)
            .Add(p => p.IndeterminateChanged, value => indeterminate = value)
            .Add(p => p.Checked, false)
            .Add(p => p.CheckedChanged, value => checkedState = value));

        var button = cut.Find("button[data-slot='checkbox']");
        Assert.Equal("indeterminate", button.GetAttribute("data-state"));
        Assert.Equal("mixed", button.GetAttribute("aria-checked"));
        Assert.Single(cut.FindAll("[data-slot='checkbox-indicator']"));

        cut.Find("button").Click();
        Assert.False(indeterminate);
        Assert.True(checkedState);
    }

    [Fact]
    public void Checkbox_DisabledDoesNotToggle()
    {
        var changed = 0;
        var cut = Render<Checkbox>(parameters => parameters
            .Add(p => p.Disabled, true)
            .Add(p => p.Checked, false)
            .Add(p => p.CheckedChanged, _ => changed++));

        cut.Find("button").Click();
        Assert.Equal(0, changed);
        Assert.True(cut.Find("button").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(SwitchSize.Default, "default")]
    [InlineData(SwitchSize.Sm, "sm")]
    public void Switch_RendersSizeAndThumbState(SwitchSize size, string value)
    {
        var cut = Render<Switch>(parameters => parameters
            .Add(p => p.Size, size)
            .Add(p => p.Checked, true));

        var button = cut.Find("button[data-slot='switch']");
        Assert.Equal(value, button.GetAttribute("data-size"));
        Assert.Equal("checked", button.GetAttribute("data-state"));
        Assert.Equal("checked", button.QuerySelector("[data-slot='switch-thumb']")!.GetAttribute("data-state"));

        var thumb = button.QuerySelector("[data-slot='switch-thumb']")!;
        // The thumb class list is the shadcn/ui source list; the size and translation rules live in
        // the preset stylesheet (`.cn-switch-thumb`), exactly like upstream.
        Assert.Equal(
            ["cn-switch-thumb", "pointer-events-none", "block", "ring-0", "transition-transform"],
            thumb.ClassName!.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void Switch_TogglesAndIgnoresDisabled()
    {
        var value = false;
        var cut = Render<Switch>(parameters => parameters
            .Add(p => p.Checked, false)
            .Add(p => p.CheckedChanged, next => value = next));

        cut.Find("button").Click();
        Assert.True(value);

        var disabled = Render<Switch>(parameters => parameters
            .Add(p => p.Disabled, true)
            .Add(p => p.Checked, false)
            .Add(p => p.CheckedChanged, next => value = next));

        disabled.Find("button").Click();
        Assert.True(value);
    }

    [Fact]
    public void Slider_RendersRangeAndUpdatesOnInput()
    {
        var value = 25d;
        var cut = Render<Slider>(parameters => parameters
            .Add(p => p.Min, 10d)
            .Add(p => p.Max, 90d)
            .Add(p => p.Step, 5d)
            .Add(p => p.Value, 30d)
            .Add(p => p.ValueChanged, next => value = next)
            .Add(p => p.AriaLabel, "Volume"));

        var root = cut.Find("[data-slot='slider']");
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("width: 25%", root.QuerySelector("[data-slot='slider-range']")!.GetAttribute("style"));

        var input = cut.Find("input[type='range']");
        Assert.Equal("10", input.GetAttribute("min"));
        Assert.Equal("90", input.GetAttribute("max"));
        Assert.Equal("5", input.GetAttribute("step"));
        Assert.Equal("Volume", input.GetAttribute("aria-label"));

        input.Input(new ChangeEventArgs { Value = "45" });
        Assert.Equal(45d, value);
    }

    [Fact]
    public void Slider_VerticalOrientationUsesTheHeightAndDisabledState()
    {
        var cut = Render<Slider>(parameters => parameters
            .Add(p => p.Orientation, ShadcnOrientation.Vertical)
            .Add(p => p.Value, 40d)
            .Add(p => p.Disabled, true));

        var root = cut.Find("[data-slot='slider']");
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.Equal("true", root.GetAttribute("data-disabled"));
        Assert.Contains("height: 40%", root.QuerySelector("[data-slot='slider-range']")!.GetAttribute("style"));
        Assert.True(cut.Find("input").HasAttribute("disabled"));
    }

    [Fact]
    public void Toggle_TogglesAndRendersVariantAndSize()
    {
        var pressed = false;
        var cut = Render<Toggle>(parameters => parameters
            .Add(p => p.Variant, ToggleVariant.Outline)
            .Add(p => p.Size, ToggleSize.Sm)
            .Add(p => p.Pressed, false)
            .Add(p => p.PressedChanged, next => pressed = next)
            .AddChildContent("Bold"));

        var button = cut.Find("button[data-slot='toggle']");
        Assert.Equal("off", button.GetAttribute("data-state"));
        Assert.Contains("cn-toggle-variant-outline", button.ClassName);
        Assert.Contains("cn-toggle-size-sm", button.ClassName);

        button.Click();
        Assert.True(pressed);
    }

    [Fact]
    public void ToggleGroup_SingleSelectionIsExclusive()
    {
        var cut = RenderToggleGroup(ToggleGroupType.Single, defaultValue: "center");

        var before = cut.FindAll("[data-slot='toggle-group-item']");
        Assert.Equal("on", before[1].GetAttribute("data-state"));

        before[0].Click();
        var after = cut.FindAll("[data-slot='toggle-group-item']");
        Assert.Equal("on", after[0].GetAttribute("data-state"));
        Assert.Equal("off", after[1].GetAttribute("data-state"));

        after[0].Click();
        Assert.All(cut.FindAll("[data-slot='toggle-group-item']"),
            item => Assert.Equal("off", item.GetAttribute("data-state")));
    }

    [Fact]
    public void ToggleGroup_MultipleKeepsSeveralValues()
    {
        var values = new[] { "a" };
        var cut = Render<ToggleGroup<string>>(parameters => parameters
            .Add(p => p.Type, ToggleGroupType.Multiple)
            .Add(p => p.DefaultValues, values)
            .AddChildContent(builder =>
            {
                AddToggleGroupItem(builder, 0, "a", "A");
                AddToggleGroupItem(builder, 10, "b", "B");
            }));

        var items = cut.FindAll("[data-slot='toggle-group-item']");
        Assert.Equal("on", items[0].GetAttribute("data-state"));
        Assert.Equal("off", items[1].GetAttribute("data-state"));

        items[1].Click();
        items = cut.FindAll("[data-slot='toggle-group-item']");
        Assert.Equal("on", items[0].GetAttribute("data-state"));
        Assert.Equal("on", items[1].GetAttribute("data-state"));

        items[0].Click();
        items = cut.FindAll("[data-slot='toggle-group-item']");
        Assert.Equal("off", items[0].GetAttribute("data-state"));
        Assert.Equal("on", items[1].GetAttribute("data-state"));
    }

    [Fact]
    public void ToggleGroup_DisabledItemAndGroupIgnoreClicks()
    {
        var cut = Render<ToggleGroup<string>>(parameters => parameters
            .Add(p => p.Type, ToggleGroupType.Single)
            .Add(p => p.Disabled, true)
            .AddChildContent(builder => AddToggleGroupItem(builder, 0, "a", "A")));

        var item = cut.Find("[data-slot='toggle-group-item']");
        Assert.True(item.HasAttribute("disabled"));
        item.Click();
        Assert.Equal("off", cut.Find("[data-slot='toggle-group-item']").GetAttribute("data-state"));
    }

    [Fact]
    public void ToggleGroup_RendersOrientationSpacingVariantAndSize()
    {
        var cut = Render<ToggleGroup<string>>(parameters => parameters
            .Add(p => p.Orientation, ShadcnOrientation.Vertical)
            .Add(p => p.Spacing, 2)
            .Add(p => p.Variant, ToggleVariant.Outline)
            .Add(p => p.Size, ToggleSize.Lg)
            .AddChildContent(builder => AddToggleGroupItem(builder, 0, "a", "A")));

        var root = cut.Find("[data-slot='toggle-group']");
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.Equal("2", root.GetAttribute("data-spacing"));
        Assert.Equal("outline", root.GetAttribute("data-variant"));
        Assert.Equal("lg", root.GetAttribute("data-size"));

        var item = cut.Find("[data-slot='toggle-group-item']");
        Assert.Equal("2", item.GetAttribute("data-spacing"));
        Assert.Equal("outline", item.GetAttribute("data-variant"));
        Assert.Equal("lg", item.GetAttribute("data-size"));
    }

    [Fact]
    public void ToggleGroup_DefaultsToTheUpstreamSpacingOfTwo()
    {
        var cut = Render<ToggleGroup<string>>(parameters => parameters
            .AddChildContent(builder => AddToggleGroupItem(builder, 0, "a", "A")));

        var root = cut.Find("[data-slot='toggle-group']");
        Assert.Equal("2", root.GetAttribute("data-spacing"));
        Assert.Contains("--gap: 2", root.GetAttribute("style"));

        var item = cut.Find("[data-slot='toggle-group-item']");
        Assert.Equal("2", item.GetAttribute("data-spacing"));
    }

    [Fact]
    public void ToggleGroup_ExplicitZeroSpacingStillRendersConnectedItems()
    {
        var cut = Render<ToggleGroup<string>>(parameters => parameters
            .Add(p => p.Spacing, 0)
            .AddChildContent(builder => AddToggleGroupItem(builder, 0, "a", "A")));

        Assert.Equal("0", cut.Find("[data-slot='toggle-group']").GetAttribute("data-spacing"));
        Assert.Equal("0", cut.Find("[data-slot='toggle-group-item']").GetAttribute("data-spacing"));
    }

    [Fact]
    public void NativeSelect_RendersTheSelectedOptionAndBindsChange()
    {
        string? value = null;
        var cut = Render<NativeSelect>(parameters => parameters
            .Add(p => p.Value, "banana")
            .Add(p => p.ValueChanged, next => value = next)
            .Add(p => p.Size, NativeSelectSize.Sm)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<NativeSelectOption>(0);
                builder.AddAttribute(1, "Value", "apple");
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(option => option.AddContent(0, "Apple")));
                builder.CloseComponent();

                builder.OpenComponent<NativeSelectOptGroup>(5);
                builder.AddAttribute(6, "Label", "Fruit");
                builder.AddAttribute(7, "ChildContent", (RenderFragment)(group =>
                {
                    group.OpenComponent<NativeSelectOption>(0);
                    group.AddAttribute(1, "Value", "banana");
                    group.AddAttribute(2, "ChildContent", (RenderFragment)(option => option.AddContent(0, "Banana")));
                    group.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        var wrapper = cut.Find("[data-slot='native-select-wrapper']");
        Assert.Equal("sm", wrapper.GetAttribute("data-size"));
        Assert.NotNull(cut.Find("optgroup[data-slot='native-select-optgroup']"));
        Assert.True(cut.FindAll("option[data-slot='native-select-option']")[1].HasAttribute("selected"));

        cut.Find("select").Change("apple");
        Assert.Equal("apple", value);
        Assert.True(cut.FindAll("option[data-slot='native-select-option']")[0].HasAttribute("selected"));
    }

    [Fact]
    public void RadioGroup_SelectionIsExclusive()
    {
        var cut = RenderRadioGroup();

        var before = cut.FindAll("[data-slot='radio-group-item']");
        Assert.Equal("checked", before[0].GetAttribute("data-state"));
        Assert.Equal("unchecked", before[1].GetAttribute("data-state"));

        before[1].Click();
        var after = cut.FindAll("[data-slot='radio-group-item']");
        Assert.Equal("unchecked", after[0].GetAttribute("data-state"));
        Assert.Equal("checked", after[1].GetAttribute("data-state"));
        Assert.Single(after[1].QuerySelectorAll("[data-slot='radio-group-indicator']"));
    }

    [Fact]
    public void RadioGroup_ArrowKeysMoveSelectionAndSkipDisabledItems()
    {
        var cut = Render<RadioGroup<string>>(parameters => parameters
            .Add(p => p.DefaultValue, "a")
            .AddChildContent(builder =>
            {
                AddRadioItem(builder, 0, "a");
                AddRadioItem(builder, 10, "b", disabled: true);
                AddRadioItem(builder, 20, "c");
            }));

        var items = cut.FindAll("[data-slot='radio-group-item']");
        Assert.Equal("0", items[0].GetAttribute("tabindex"));
        Assert.Equal("-1", items[1].GetAttribute("tabindex"));
        Assert.True(items[1].HasAttribute("disabled"));

        items[0].KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        items = cut.FindAll("[data-slot='radio-group-item']");
        Assert.Equal("unchecked", items[0].GetAttribute("data-state"));
        Assert.Equal("checked", items[2].GetAttribute("data-state"));

        items[2].KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        items = cut.FindAll("[data-slot='radio-group-item']");
        Assert.Equal("checked", items[0].GetAttribute("data-state"));

        items[0].KeyDown(new KeyboardEventArgs { Key = "End" });
        Assert.Equal("checked", cut.FindAll("[data-slot='radio-group-item']")[2].GetAttribute("data-state"));

        cut.FindAll("[data-slot='radio-group-item']")[2]
            .KeyDown(new KeyboardEventArgs { Key = "Home" });
        Assert.Equal("checked", cut.FindAll("[data-slot='radio-group-item']")[0].GetAttribute("data-state"));
    }

    [Fact]
    public void RadioGroup_ControlledValueFollowsTheParent()
    {
        var cut = Render<RadioGroup<string>>(parameters => parameters
            .Add(p => p.Value, "a")
            .Add(p => p.ValueChanged, _ => { })
            .AddChildContent(builder =>
            {
                AddRadioItem(builder, 0, "a");
                AddRadioItem(builder, 10, "b");
            }));

        Assert.Equal("checked", cut.FindAll("[data-slot='radio-group-item']")[0].GetAttribute("data-state"));

        cut.Render(parameters => parameters
            .Add(p => p.Value, "b")
            .Add(p => p.ValueChanged, _ => { })
            .AddChildContent(builder =>
            {
                AddRadioItem(builder, 0, "a");
                AddRadioItem(builder, 10, "b");
            }));

        Assert.Equal("unchecked", cut.FindAll("[data-slot='radio-group-item']")[0].GetAttribute("data-state"));
        Assert.Equal("checked", cut.FindAll("[data-slot='radio-group-item']")[1].GetAttribute("data-state"));
    }

    [Fact]
    public void Field_RendersEverySlot()
    {
        var cut = Render<Field>(parameters => parameters
            .Add(p => p.Orientation, FieldOrientation.Horizontal)
            .AddChildContent(builder =>
            {
                Add<FieldSet>(builder, 0, set =>
                {
                    Add<FieldLegend>(set, 0, legend => legend.AddContent(0, "Profile"));
                    Add<FieldGroup>(set, 5, group =>
                    {
                        Add<Field>(group, 0, field =>
                        {
                            Add<FieldLabel>(field, 0, label => label.AddContent(0, "Name"));
                            Add<FieldContent>(field, 5, content =>
                            {
                                Add<FieldDescription>(content, 0, description => description.AddContent(0, "Help"));
                                Add<FieldError>(content, 5, error => error.AddContent(0, "Required"));
                            });
                        });
                        Add<FieldSeparator>(group, 20, separator => separator.AddContent(0, "or"));
                    });
                    Add<FieldTitle>(set, 100, title => title.AddContent(0, "Title"));
                });
            }));

        Assert.Equal("horizontal", cut.Find("[data-slot='field']").GetAttribute("data-orientation"));
        Assert.Equal("Profile", cut.Find("[data-slot='field-legend']").TextContent.Trim());
        Assert.Equal("Name", cut.Find("[data-slot='field-label']").TextContent.Trim());
        Assert.Equal("Help", cut.Find("[data-slot='field-description']").TextContent.Trim());
        Assert.Equal("Required", cut.Find("[data-slot='field-error']").TextContent.Trim());
        Assert.Equal("or", cut.Find("[data-slot='field-separator-content']").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-slot='field-separator']").GetAttribute("data-content"));
        Assert.NotNull(cut.Find("[data-slot='field-content']"));
        var title = cut.FindAll("[data-slot='field-label']")
            .Single(element => element.ClassName?.Contains("cn-field-title") == true);
        Assert.Equal("Title", title.TextContent.Trim());
    }

    [Fact]
    public void FieldError_DeduplicatesAndListsMessages()
    {
        var cut = Render<FieldError>(parameters => parameters
            .Add(p => p.Errors, new[] { "Required", "Required", "Too short", " " }));

        var items = cut.FindAll("[data-slot='field-error'] li");
        Assert.Equal(2, items.Count);
        Assert.Equal("Required", items[0].TextContent.Trim());
        Assert.Equal("Too short", items[1].TextContent.Trim());
    }

    [Fact]
    public void InputGroup_RendersAddonAlignmentButtonAndText()
    {
        var clicks = 0;
        var cut = Render<InputGroup>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<InputGroupAddon>(0);
            builder.AddAttribute(1, "Align", InputGroupAlign.InlineEnd);
            builder.AddAttribute(2, "ChildContent", (RenderFragment)(addon =>
            {
                addon.OpenComponent<InputGroupButton>(0);
                addon.AddAttribute(1, "Size", InputGroupButtonSize.IconXs);
                addon.AddAttribute(2, "OnClick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++));
                addon.AddAttribute(3, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Go")));
                addon.CloseComponent();
                addon.OpenComponent<InputGroupText>(5);
                addon.AddAttribute(6, "ChildContent", (RenderFragment)(text => text.AddContent(0, "USD")));
                addon.CloseComponent();
            }));
            builder.CloseComponent();

            builder.OpenComponent<InputGroupInput>(10);
            builder.AddAttribute(11, "Placeholder", "Amount");
            builder.CloseComponent();
        }));

        var addon = cut.Find("[data-slot='input-group-addon']");
        Assert.Equal("inline-end", addon.GetAttribute("data-align"));
        Assert.NotNull(cut.Find("[data-slot='input-group-text']"));
        var button = cut.Find("[data-slot='button']");
        Assert.Equal("icon-xs", button.GetAttribute("data-size"));
        Assert.Equal("ghost", button.GetAttribute("data-variant"));
        button.Click();
        Assert.Equal(1, clicks);
        Assert.NotNull(cut.Find("input[data-slot='input-group-control']"));
    }

    [Fact]
    public void InputGroup_BindsTheAddonClickToFocusTheControl()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("bindInputGroupAddon");

        var cut = Render<InputGroup>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<InputGroupAddon>(0);
            builder.CloseComponent();
            builder.OpenComponent<InputGroupInput>(5);
            builder.CloseComponent();
        }));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindInputGroupAddon"]));
    }

    [Fact]
    public void InputGroupTextarea_RendersTheTextareaContract()
    {
        var cut = Render<InputGroup>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<InputGroupTextarea>(0);
            builder.AddAttribute(1, "Placeholder", "Message");
            builder.CloseComponent();
        }));

        var textarea = cut.Find("textarea[data-slot='input-group-control']");
        Assert.Contains("cn-textarea", textarea.ClassName);
        Assert.Contains("cn-input-group-textarea", textarea.ClassName);
        Assert.Contains("min-h-16", textarea.ClassName);
    }

    [Fact]
    public void InputOTP_TypingFillsSlotsAndMarksTheActiveOne()
    {
        var cut = RenderOtp(length: 4);

        cut.Find("input").Focus();
        cut.Find("input").Input("1234");

        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("1234", string.Concat(slots.Select(slot => slot.TextContent.Trim())));
        Assert.Equal("true", slots[3].GetAttribute("data-active"));
    }

    [Fact]
    public void InputOTP_DropsCharactersOutsideThePatternAndTooLongValues()
    {
        var cut = RenderOtp(length: 4, pattern: "^[0-9]$");

        cut.Find("input").Input("1a2b34");

        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("1234", string.Concat(slots.Select(slot => slot.TextContent.Trim())));
        Assert.Equal("1234", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void InputOTP_RendersSeparatorsAndDisabledState()
    {
        var cut = Render<InputOTP>(parameters => parameters
            .Add(p => p.Length, 4)
            .Add(p => p.Disabled, true)
            .AddChildContent(builder =>
            {
                Add<InputOTPGroup>(builder, 0, group =>
                {
                    AddSlot(group, 0, 0);
                    AddSlot(group, 4, 1);
                });
                Add<InputOTPSeparator>(builder, 20);
                Add<InputOTPGroup>(builder, 30, group => AddSlot(group, 0, 2));
            }));

        Assert.NotNull(cut.Find("[data-slot='input-otp-separator']"));
        Assert.True(cut.Find("input").HasAttribute("disabled"));
        Assert.Equal(3, cut.FindAll("[data-slot='input-otp-slot']").Count);
    }

    [Fact]
    public void Checkbox_WithName_RendersAHiddenFormInput()
    {
        var cut = Render<Checkbox>(parameters => parameters
            .Add(p => p.Name, "terms")
            .Add(p => p.Value, "accepted")
            .Add(p => p.Checked, false));

        var input = cut.Find("input[data-slot='checkbox-input']");
        Assert.Equal("terms", input.GetAttribute("name"));
        Assert.Equal("accepted", input.GetAttribute("value"));
        Assert.False(input.HasAttribute("checked"));

        cut.Find("button").Click();

        Assert.True(cut.Find("input[data-slot='checkbox-input']").HasAttribute("checked"));
    }

    [Fact]
    public void Checkbox_WithoutName_RendersNoHiddenInput()
    {
        var cut = Render<Checkbox>(parameters => parameters.Add(p => p.Checked, true));

        Assert.Empty(cut.FindAll("input[data-slot='checkbox-input']"));
    }

    [Fact]
    public void Switch_WithName_RendersAHiddenFormInput()
    {
        var cut = Render<Switch>(parameters => parameters
            .Add(p => p.Name, "notifications")
            .Add(p => p.Checked, false));

        var input = cut.Find("input[data-slot='switch-input']");
        Assert.Equal("notifications", input.GetAttribute("name"));
        Assert.Equal("on", input.GetAttribute("value"));
        Assert.False(input.HasAttribute("checked"));

        cut.Find("button").Click();

        Assert.True(cut.Find("input[data-slot='switch-input']").HasAttribute("checked"));
    }

    [Fact]
    public void RadioGroup_WithName_PostsTheSelectedValue()
    {
        var cut = Render<RadioGroup<string>>(parameters => parameters
            .Add(p => p.Name, "plan")
            .Add(p => p.DefaultValue, "a")
            .AddChildContent(builder =>
            {
                AddRadioItem(builder, 0, "a");
                AddRadioItem(builder, 10, "b");
            }));

        var input = cut.Find("input[data-slot='radio-group-input']");
        Assert.Equal("plan", input.GetAttribute("name"));
        Assert.Equal("a", input.GetAttribute("value"));

        cut.FindAll("button")[1].Click();

        Assert.Equal("b", cut.Find("input[data-slot='radio-group-input']").GetAttribute("value"));
    }

    [Fact]
    public void RadioGroup_WithoutName_RendersNoHiddenInput()
    {
        var cut = RenderRadioGroup();

        Assert.Empty(cut.FindAll("input[data-slot='radio-group-input']"));
    }

    private IRenderedComponent<RadioGroup<string>> RenderRadioGroup()
    {
        return Render<RadioGroup<string>>(parameters => parameters
            .Add(p => p.DefaultValue, "a")
            .AddChildContent(builder =>
            {
                AddRadioItem(builder, 0, "a");
                AddRadioItem(builder, 10, "b");
            }));
    }

    private static void AddRadioItem(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        string value,
        bool disabled = false)
    {
        builder.OpenComponent<RadioGroupItem<string>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "Disabled", disabled);
        builder.CloseComponent();
    }

    private static void AddToggleGroupItem(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        string value,
        string text)
    {
        builder.OpenComponent<ToggleGroupItem<string>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(item => item.AddContent(0, text)));
        builder.CloseComponent();
    }

    private IRenderedComponent<ToggleGroup<string>> RenderToggleGroup(
        ToggleGroupType type,
        string? defaultValue = null)
    {
        return Render<ToggleGroup<string>>(parameters => parameters
            .Add(p => p.Type, type)
            .Add(p => p.DefaultValue, defaultValue)
            .AddChildContent(builder =>
            {
                AddToggleGroupItem(builder, 0, "left", "Left");
                AddToggleGroupItem(builder, 10, "center", "Center");
            }));
    }

    private IRenderedComponent<InputOTP> RenderOtp(int length, string? pattern = null)
    {
        return Render<InputOTP>(parameters => parameters
            .Add(p => p.Length, length)
            .Add(p => p.Pattern, pattern)
            .AddChildContent(builder =>
            {
                Add<InputOTPGroup>(builder, 0, group =>
                {
                    for (var index = 0; index < length; index++)
                    {
                        AddSlot(group, index * 4, index);
                    }
                });
            }));
    }

    private static void AddSlot(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        int index)
    {
        builder.OpenComponent<InputOTPSlot>(sequence);
        builder.AddAttribute(sequence + 1, "Index", index);
        builder.CloseComponent();
    }

    private static void Add<TComponent>(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        RenderFragment? content = null)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        if (content is not null)
        {
            builder.AddAttribute(sequence + 1, "ChildContent", content);
        }

        builder.CloseComponent();
    }
}
