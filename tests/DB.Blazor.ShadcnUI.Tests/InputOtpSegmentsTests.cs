using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Segment masks on <see cref="InputOTP"/>: a pattern of <c>#</c> (digit), <c>A</c> (letter) and
/// <c>*</c> (letter or digit) defines the slots, every other character is a literal separator.
/// A pattern without markers keeps the historical regular-expression behaviour.
/// </summary>
public class InputOtpSegmentsTests : BunitContext
{
    public InputOtpSegmentsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void Pattern_RendersSlotsAndSeparatorInOrder()
    {
        var cut = RenderPattern("##-##");

        var parts = cut.FindAll("[data-slot='input-otp-slot'], [data-slot='input-otp-separator']");
        Assert.Equal(5, parts.Count);
        Assert.Equal("input-otp-slot", parts[0].GetAttribute("data-slot"));
        Assert.Equal("input-otp-slot", parts[1].GetAttribute("data-slot"));
        Assert.Equal("input-otp-separator", parts[2].GetAttribute("data-slot"));
        Assert.Equal("input-otp-slot", parts[3].GetAttribute("data-slot"));
        Assert.Equal("input-otp-slot", parts[4].GetAttribute("data-slot"));
        Assert.Equal("-", parts[2].TextContent.Trim());
        Assert.Single(cut.FindAll("[data-slot='input-otp-separator']"));
        Assert.Equal(4, cut.FindAll("[data-slot='input-otp-slot']").Count);
    }

    [Fact]
    public void Pattern_ReusesSharedSlotGroupAndSeparatorClasses()
    {
        var cut = RenderPattern("##-##");

        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.All(slots, slot => Assert.Contains("cn-input-otp-slot", slot.ClassName));

        var groups = cut.FindAll("[data-slot='input-otp-group']");
        Assert.Equal(2, groups.Count);
        Assert.All(groups, group => Assert.Contains("cn-input-otp-group", group.ClassName));

        var separator = cut.Find("[data-slot='input-otp-separator']");
        Assert.Contains("cn-input-otp-separator", separator.ClassName);
    }

    [Fact]
    public void NumericPattern_DropsLetters()
    {
        var cut = RenderPattern("##");
        var input = cut.Find("input");

        input.Input("1a2");

        Assert.Equal("12", input.GetAttribute("value"));
        Assert.Equal("12", string.Concat(cut.FindAll("[data-slot='input-otp-slot']").Select(slot => slot.TextContent.Trim())));
    }

    [Fact]
    public void StarMarker_AcceptsLettersAndDigits()
    {
        var cut = RenderPattern("**");
        var input = cut.Find("input");

        input.Input("a1");

        Assert.Equal("a1", input.GetAttribute("value"));
        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("a", slots[0].TextContent.Trim());
        Assert.Equal("1", slots[1].TextContent.Trim());
    }

    [Fact]
    public void Paste_FillsEverySlotLikeTyping()
    {
        var cut = RenderPattern("##-##");
        var input = cut.Find("input");

        input.Focus();
        input.Input("1234");

        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("1234", string.Concat(slots.Select(slot => slot.TextContent.Trim())));
        Assert.Equal("1234", input.GetAttribute("value"));
    }

    [Fact]
    public void Pattern_SkipsSeparatorLiteralsInPastedValue()
    {
        var cut = RenderPattern("##-##");
        var input = cut.Find("input");

        input.Input("12-34");

        Assert.Equal("1234", input.GetAttribute("value"));
        Assert.Equal("1234", string.Concat(cut.FindAll("[data-slot='input-otp-slot']").Select(slot => slot.TextContent.Trim())));
    }

    [Fact]
    public void ShortValue_PaintsFakeCaretOnTheFirstEmptySlot()
    {
        var cut = Render<InputOTP>(parameters => parameters
            .Add(component => component.Pattern, "##-##")
            .Add(component => component.Value, "12"));
        cut.Find("input").Focus();

        Assert.Equal(2, cut.Instance.SelectionStart);
        Assert.Equal(2, cut.Instance.SelectionEnd);
        Assert.True(cut.Instance.IsActive(2));
        Assert.True(cut.Instance.HasFakeCaret(2));
        Assert.False(cut.Instance.HasFakeCaret(0));

        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("true", slots[2].GetAttribute("data-active"));
        Assert.NotEmpty(slots[2].QuerySelectorAll(".cn-input-otp-caret"));
        Assert.Empty(slots[0].QuerySelectorAll(".cn-input-otp-caret"));
    }

    [Fact]
    public void SetSelection_UsesLogicalPositionsAndClampsToTheSlotCount()
    {
        var cut = RenderPattern("###-###");
        var input = cut.Find("input");
        input.Focus();

        cut.Instance.SetSelection(1, 3);

        Assert.Equal(1, cut.Instance.SelectionStart);
        Assert.Equal(3, cut.Instance.SelectionEnd);
        Assert.True(cut.Instance.IsActive(1));
        Assert.True(cut.Instance.IsActive(2));
        Assert.False(cut.Instance.IsActive(3));

        cut.Instance.SetSelection(10, 20);

        Assert.Equal(6, cut.Instance.SelectionStart);
        Assert.Equal(6, cut.Instance.SelectionEnd);
        Assert.Equal(6, cut.Instance.SlotCount);
    }

    [Fact]
    public void Pattern_SetsAriaLabelsAndOneTimeCodeOnlyForNumericMasks()
    {
        var numeric = RenderPattern("###-###");
        var numericInput = numeric.Find("input");
        var numericSlots = numeric.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("one-time-code", numericInput.GetAttribute("autocomplete"));
        Assert.Equal("###-###", numericInput.GetAttribute("data-pattern"));
        Assert.Equal("6", numericInput.GetAttribute("maxlength"));
        Assert.Equal("Character 1 of 6", numericSlots[0].GetAttribute("aria-label"));
        Assert.Equal("Character 6 of 6", numericSlots[5].GetAttribute("aria-label"));

        var mixed = RenderPattern("##-AA");
        var mixedInput = mixed.Find("input");
        var mixedSlots = mixed.FindAll("[data-slot='input-otp-slot']");
        Assert.False(mixedInput.HasAttribute("autocomplete"));
        Assert.Equal("4", mixedInput.GetAttribute("maxlength"));
        Assert.Equal("Character 4 of 4", mixedSlots[3].GetAttribute("aria-label"));
    }

    [Fact]
    public void Pattern_SplitsMultipleGroups()
    {
        var cut = RenderPattern("##-##-##");

        Assert.Equal(3, cut.FindAll("[data-slot='input-otp-group']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='input-otp-separator']").Count);
        Assert.Equal(6, cut.FindAll("[data-slot='input-otp-slot']").Count);
        Assert.All(
            cut.FindAll("[data-slot='input-otp-separator']"),
            separator => Assert.Equal("-", separator.TextContent.Trim()));
    }

    [Fact]
    public void SlotCount_ComesFromThePatternAndOverridesLength()
    {
        var cut = Render<InputOTP>(parameters => parameters
            .Add(component => component.Pattern, "##-##")
            .Add(component => component.Length, 99));

        Assert.Equal(4, cut.Instance.SlotCount);
        Assert.Equal("4", cut.Find("input").GetAttribute("maxlength"));
        Assert.Equal(4, cut.FindAll("[data-slot='input-otp-slot']").Count);
    }

    [Fact]
    public void AllowedChars_FollowsThePattern()
    {
        Assert.Equal("[0-9]", RenderPattern("##").Instance.AllowedChars);
        Assert.Equal("[0-9A-Za-z]", RenderPattern("##-AA").Instance.AllowedChars);
        Assert.Equal("[0-9A-Za-z]", RenderPattern("**").Instance.AllowedChars);
        Assert.Equal("^[0-9]$", RenderPattern("^[0-9]$", length: 4, childSlots: 4).Instance.AllowedChars);
    }

    [Fact]
    public void LegacyRegexPattern_StillFiltersCharacters()
    {
        var cut = RenderPattern("^[0-9]$", length: 4, childSlots: 4);
        var input = cut.Find("input");

        input.Input("1a2b34");

        Assert.Equal("1234", input.GetAttribute("value"));
        Assert.Equal("1234", string.Concat(cut.FindAll("[data-slot='input-otp-slot']").Select(slot => slot.TextContent.Trim())));
    }

    [Fact]
    public void NoPattern_KeepsTheLegacyFixedLengthLayout()
    {
        var cut = RenderPattern(pattern: null, length: 6, childSlots: 6);
        var input = cut.Find("input");

        Assert.Equal(6, cut.FindAll("[data-slot='input-otp-slot']").Count);
        Assert.Empty(cut.FindAll("[data-slot='input-otp-separator']"));
        Assert.Equal("6", input.GetAttribute("maxlength"));
        Assert.Equal("one-time-code", input.GetAttribute("autocomplete"));
        Assert.False(input.HasAttribute("data-pattern"));
        Assert.False(input.HasAttribute("data-index-map"));
        Assert.Equal("Character 1 of 6", cut.FindAll("[data-slot='input-otp-slot']")[0].GetAttribute("aria-label"));

        input.Focus();
        input.Input("123456");

        var slots = cut.FindAll("[data-slot='input-otp-slot']");
        Assert.Equal("123456", string.Concat(slots.Select(slot => slot.TextContent.Trim())));
        Assert.Equal("true", slots[5].GetAttribute("data-active"));
    }

    private IRenderedComponent<InputOTP> RenderPattern(string? pattern, int length = 6, int childSlots = 0)
    {
        return Render<InputOTP>(parameters =>
        {
            parameters
                .Add(component => component.Pattern, pattern)
                .Add(component => component.Length, length);

            if (childSlots > 0)
            {
                parameters.AddChildContent(builder =>
                {
                    builder.OpenComponent<InputOTPGroup>(0);
                    builder.AddAttribute(1, "ChildContent", (RenderFragment)(group =>
                    {
                        for (var index = 0; index < childSlots; index++)
                        {
                            group.OpenComponent<InputOTPSlot>(index * 2);
                            group.AddAttribute((index * 2) + 1, "Index", index);
                            group.CloseComponent();
                        }
                    }));
                    builder.CloseComponent();
                });
            }
        });
    }
}
