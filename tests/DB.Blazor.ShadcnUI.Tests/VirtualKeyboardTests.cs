using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>VirtualKeyboard</c> contract: the five layout presets, shift/caps and one-shot
/// modifiers, special keys, caret insertion, target binding, callbacks, inline/floating visibility,
/// disabled/read-only behaviour, keyboard navigation and the ARIA/data-slot markup.
/// </summary>
public class VirtualKeyboardTests : BunitContext
{
    public VirtualKeyboardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private IRenderedComponent<VirtualKeyboard> RenderKeyboard(
        Action<ComponentParameterCollectionBuilder<VirtualKeyboard>>? configure = null)
    {
        return Render<VirtualKeyboard>(parameters =>
        {
            parameters.Add(keyboard => keyboard.Inline, true);
            configure?.Invoke(parameters);
        });
    }

    private static IElement Key(IRenderedComponent<VirtualKeyboard> cut, string ariaLabel) =>
        cut.FindAll("[data-slot='virtual-keyboard-key']")
            .First(key => key.GetAttribute("aria-label") == ariaLabel);

    private static string[] KeyLabels(IRenderedComponent<VirtualKeyboard> cut) =>
        cut.FindAll("[data-slot='virtual-keyboard-key']")
            .Select(key => key.GetAttribute("aria-label") ?? string.Empty)
            .ToArray();

    [Fact]
    public void VirtualKeyboard_RendersTheQwertyGridAndDataSlots()
    {
        var cut = RenderKeyboard();

        var root = cut.Find("div[data-slot='virtual-keyboard']");
        Assert.Contains("cn-virtual-keyboard", root.ClassName);
        Assert.Equal("qwerty", root.GetAttribute("data-layout"));
        Assert.Equal("open", root.GetAttribute("data-state"));
        Assert.Equal("true", root.GetAttribute("data-inline"));

        var panel = cut.Find("div[data-slot='virtual-keyboard-panel']");
        Assert.Equal("group", panel.GetAttribute("role"));
        Assert.Equal("virtual keyboard", panel.GetAttribute("aria-roledescription"));

        Assert.Equal(6, cut.FindAll("div[data-slot='virtual-keyboard-row']").Count);
        Assert.Equal(52, cut.FindAll("button[data-slot='virtual-keyboard-key']").Count);
        Assert.Contains("q", KeyLabels(cut));
        Assert.Contains("Enter", KeyLabels(cut));
        Assert.Contains("Backspace", KeyLabels(cut));
        Assert.Contains("Arrow left", KeyLabels(cut));
    }

    [Fact]
    public void VirtualKeyboard_CharacterPressAppendsAndRaisesValueChanged()
    {
        var values = new List<string?>();
        var keys = new List<VirtualKeyboardKeyEventArgs>();
        var cut = RenderKeyboard(parameters => parameters
            .Add(keyboard => keyboard.ValueChanged, (string? value) => values.Add(value))
            .Add(keyboard => keyboard.OnKey, (VirtualKeyboardKeyEventArgs args) => keys.Add(args)));

        Key(cut, "q").Click();
        Key(cut, "w").Click();
        Key(cut, "e").Click();

        Assert.Equal("qwe", cut.Instance.Value);
        Assert.Equal(["q", "qw", "qwe"], values);
        Assert.Equal(3, keys.Count);
        Assert.Equal(VirtualKeyboardKeyKind.Character, keys[^1].Kind);
        Assert.Equal("e", keys[^1].Text);
        Assert.Equal("qwe", keys[^1].Value);
        Assert.Equal(3, keys[^1].Caret);
    }

    [Fact]
    public void VirtualKeyboard_ShiftIsStickyAndUppercasesLetters()
    {
        var cut = RenderKeyboard(parameters => parameters.Add(keyboard => keyboard.Value, "x"));

        var shift = Key(cut, "Shift");
        shift.Click();

        shift = Key(cut, "Shift");
        Assert.Equal("true", shift.GetAttribute("aria-pressed"));
        Assert.Equal("true", shift.GetAttribute("data-active"));
        Assert.Equal("Q", Key(cut, "q").TextContent.Trim());

        Key(cut, "q").Click();
        Key(cut, "w").Click();

        Assert.Equal("xQW", cut.Instance.Value);
        Assert.Equal("true", Key(cut, "Shift").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void VirtualKeyboard_ShiftPlusDigitInsertsTheShiftedSymbol()
    {
        var cut = RenderKeyboard();

        Key(cut, "Shift").Click();
        Key(cut, "1").Click();

        Assert.Equal("!", cut.Instance.Value);
    }

    [Fact]
    public void VirtualKeyboard_CapsLockUppercasesLettersButNotDigits()
    {
        var cut = RenderKeyboard();

        Key(cut, "Caps Lock").Click();

        Assert.Equal("true", Key(cut, "Caps Lock").GetAttribute("aria-pressed"));
        Assert.Equal("A", Key(cut, "a").TextContent.Trim());

        Key(cut, "a").Click();
        Key(cut, "1").Click();

        Assert.Equal("A1", cut.Instance.Value);
    }

    [Fact]
    public void VirtualKeyboard_CapsLockAndShiftCancelEachOther()
    {
        var cut = RenderKeyboard();

        Key(cut, "Caps Lock").Click();
        Key(cut, "Shift").Click();
        Key(cut, "a").Click();

        Assert.Equal("a", cut.Instance.Value);
    }

    [Fact]
    public void VirtualKeyboard_BackspaceAndClearEditTheValue()
    {
        var values = new List<string?>();
        var cut = RenderKeyboard(parameters => parameters
            .Add(keyboard => keyboard.Value, "abc")
            .Add(keyboard => keyboard.ValueChanged, (string? value) => values.Add(value)));

        Key(cut, "Backspace").Click();
        Assert.Equal("ab", cut.Instance.Value);

        Key(cut, "Clear").Click();
        Assert.Equal(string.Empty, cut.Instance.Value);
        Assert.Equal(["ab", string.Empty], values);
    }

    [Fact]
    public void VirtualKeyboard_SpaceTabAndEnterInsertWhitespace()
    {
        var cut = RenderKeyboard();

        Key(cut, "Space").Click();
        Key(cut, "Tab").Click();
        Key(cut, "Enter").Click();

        Assert.Equal(" \t\n", cut.Instance.Value);
    }

    [Fact]
    public void VirtualKeyboard_ArrowKeysMoveTheCaretAndInsertAtIt()
    {
        var cut = RenderKeyboard(parameters => parameters.Add(keyboard => keyboard.Value, "ac"));

        Key(cut, "Arrow left").Click();
        Key(cut, "b").Click();

        Assert.Equal("abc", cut.Instance.Value);
    }

    [Fact]
    public void VirtualKeyboard_ArrowUpAndDownJumpToTheEdges()
    {
        var cut = RenderKeyboard(parameters => parameters.Add(keyboard => keyboard.Value, "abc"));

        Key(cut, "Arrow up").Click();
        Key(cut, "x").Click();
        Assert.Equal("xabc", cut.Instance.Value);

        Key(cut, "Arrow down").Click();
        Key(cut, "y").Click();
        Assert.Equal("xabcy", cut.Instance.Value);
    }

    [Fact]
    public void VirtualKeyboard_CtrlAndAltAreOneShotModifiers()
    {
        var keys = new List<VirtualKeyboardKeyEventArgs>();
        var cut = RenderKeyboard(parameters => parameters
            .Add(keyboard => keyboard.OnKey, (VirtualKeyboardKeyEventArgs args) => keys.Add(args)));

        Key(cut, "Control").Click();
        Assert.True(keys[^1].Control);
        Assert.Equal("true", Key(cut, "Control").GetAttribute("aria-pressed"));

        Key(cut, "q").Click();
        Assert.Null(cut.Instance.Value);
        Assert.True(keys[^1].Control);

        Key(cut, "q").Click();
        Assert.Equal("q", cut.Instance.Value);
        Assert.False(keys[^1].Control);
    }

    [Fact]
    public void VirtualKeyboard_TargetIdUsesTheFallbackWhenTheModuleIsUnavailable()
    {
        var cut = RenderKeyboard(parameters => parameters
            .Add(keyboard => keyboard.TargetId, "name-target")
            .Add(keyboard => keyboard.Value, "Hi"));

        Key(cut, "Shift").Click();
        Key(cut, "1").Click();

        Assert.Equal("Hi!", cut.Instance.Value);
    }

    [Fact]
    public void VirtualKeyboard_TargetInsertionAdoptsTheBrowserValueAndCaret()
    {
        var module = JSInterop.SetupModule(VirtualKeyboard.ModulePath);
        module.Setup<VirtualKeyboardInsertionResult>("insertText", "name-target", "q")
            .SetResult(new VirtualKeyboardInsertionResult { Value = "aq", Caret = 1 });

        var cut = RenderKeyboard(parameters => parameters
            .Add(keyboard => keyboard.TargetId, "name-target"));

        Key(cut, "q").Click();

        Assert.Equal("aq", cut.Instance.Value);
        module.VerifyInvoke("insertText");
    }

    [Fact]
    public void VirtualKeyboard_EscapeClosesThePanelAndRaisesOpenChanged()
    {
        var openValues = new List<bool>();
        var cut = Render<VirtualKeyboard>(parameters => parameters
            .Add(keyboard => keyboard.Layout, VirtualKeyboardLayout.Qwerty)
            .Add(keyboard => keyboard.Open, true)
            .Add(keyboard => keyboard.OpenChanged, (bool value) => openValues.Add(value)));

        Key(cut, "Escape").Click();

        Assert.Equal([false], openValues);
        Assert.Empty(cut.FindAll("[data-slot='virtual-keyboard-panel']"));
        Assert.Equal("closed", cut.Find("div[data-slot='virtual-keyboard']").GetAttribute("data-state"));
    }

    [Fact]
    public void VirtualKeyboard_CloseButtonFollowsShowClose()
    {
        var openValues = new List<bool>();
        var cut = Render<VirtualKeyboard>(parameters => parameters
            .Add(keyboard => keyboard.Open, true)
            .Add(keyboard => keyboard.ShowClose, true)
            .Add(keyboard => keyboard.OpenChanged, (bool value) => openValues.Add(value)));

        var close = cut.Find("button[data-slot='virtual-keyboard-close']");
        close.Click();

        Assert.Equal([false], openValues);
        Assert.Empty(cut.FindAll("button[data-slot='virtual-keyboard-close']"));

        var withoutClose = Render<VirtualKeyboard>(parameters => parameters
            .Add(keyboard => keyboard.Open, true)
            .Add(keyboard => keyboard.ShowClose, false));

        Assert.Empty(withoutClose.FindAll("button[data-slot='virtual-keyboard-close']"));
    }

    [Fact]
    public void VirtualKeyboard_InlineIsVisibleWithoutOpenAndCanBeReopened()
    {
        var cut = RenderKeyboard(parameters => parameters.Add(keyboard => keyboard.Open, false));

        Assert.Single(cut.FindAll("[data-slot='virtual-keyboard-panel']"));

        cut.Find("button[data-slot='virtual-keyboard-close']").Click();
        Assert.Empty(cut.FindAll("[data-slot='virtual-keyboard-panel']"));

        cut.InvokeAsync(() => cut.Instance.OpenAsync());
        Assert.Single(cut.FindAll("[data-slot='virtual-keyboard-panel']"));
    }

    [Fact]
    public void VirtualKeyboard_FloatingPanelRendersOnlyWhileOpen()
    {
        var cut = Render<VirtualKeyboard>(parameters => parameters
            .Add(keyboard => keyboard.Open, false)
            .Add(keyboard => keyboard.ShowClose, true));

        var root = cut.Find("div[data-slot='virtual-keyboard']");
        Assert.Equal("closed", root.GetAttribute("data-state"));
        Assert.Contains("hidden", root.ClassName);
        Assert.Empty(cut.FindAll("[data-slot='virtual-keyboard-panel']"));

        cut.Render(parameters => parameters
            .Add(keyboard => keyboard.Open, true)
            .Add(keyboard => keyboard.ShowClose, true));

        Assert.Equal("open", cut.Find("div[data-slot='virtual-keyboard']").GetAttribute("data-state"));
        Assert.Single(cut.FindAll("[data-slot='virtual-keyboard-panel']"));
    }

    [Fact]
    public void VirtualKeyboard_DisabledBlocksKeysAndRaisesNoCallbacks()
    {
        var values = new List<string?>();
        var keys = new List<VirtualKeyboardKeyEventArgs>();
        var cut = RenderKeyboard(parameters => parameters
            .Add(keyboard => keyboard.Value, "a")
            .Add(keyboard => keyboard.Disabled, true)
            .Add(keyboard => keyboard.ValueChanged, (string? value) => values.Add(value))
            .Add(keyboard => keyboard.OnKey, (VirtualKeyboardKeyEventArgs args) => keys.Add(args)));

        var key = Key(cut, "q");
        Assert.True(key.HasAttribute("disabled"));
        key.Click();

        Assert.Equal("a", cut.Instance.Value);
        Assert.Empty(values);
        Assert.Empty(keys);
        Assert.Equal("true", cut.Find("div[data-slot='virtual-keyboard']").GetAttribute("data-disabled"));
    }

    [Fact]
    public void VirtualKeyboard_ReadOnlyBlocksTextChangesButKeepsModifiers()
    {
        var values = new List<string?>();
        var cut = RenderKeyboard(parameters => parameters
            .Add(keyboard => keyboard.Value, "a")
            .Add(keyboard => keyboard.ReadOnly, true)
            .Add(keyboard => keyboard.ValueChanged, (string? value) => values.Add(value)));

        Key(cut, "q").Click();
        Key(cut, "Backspace").Click();
        Assert.Equal("a", cut.Instance.Value);
        Assert.Empty(values);

        Key(cut, "Shift").Click();
        Assert.Equal("true", Key(cut, "Shift").GetAttribute("aria-pressed"));
        Assert.Equal("true", cut.Find("div[data-slot='virtual-keyboard']").GetAttribute("data-readonly"));
    }

    [Fact]
    public void VirtualKeyboard_ArrowKeysMoveTheRovingFocusAndEnterPressesTheKey()
    {
        var cut = RenderKeyboard();

        Key(cut, "q").Focus();
        Key(cut, "q").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        var w = Key(cut, "w");
        Assert.Equal("0", w.GetAttribute("tabindex"));
        Assert.Equal("-1", Key(cut, "q").GetAttribute("tabindex"));

        Key(cut, "w").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("w", cut.Instance.Value);
    }

    [Fact]
    public void VirtualKeyboard_AriaAndAnimationContract()
    {
        var cut = RenderKeyboard(parameters => parameters.Add(keyboard => keyboard.AriaLabel, "On-screen keyboard"));

        var panel = cut.Find("div[data-slot='virtual-keyboard-panel']");
        Assert.Equal("On-screen keyboard", panel.GetAttribute("aria-label"));
        Assert.NotNull(panel.GetAttribute("aria-describedby"));

        var shift = Key(cut, "Shift");
        Assert.Equal("false", shift.GetAttribute("aria-pressed"));
        Assert.Contains("active:translate-y-px", shift.ClassName);
        Assert.Contains("transition-all", shift.ClassName);

        var status = cut.Find("[data-slot='virtual-keyboard-status']");
        Assert.Equal("polite", status.GetAttribute("aria-live"));
        Assert.Equal("status", status.GetAttribute("role"));
    }

    [Theory]
    [InlineData(VirtualKeyboardLayout.Qwerty, "qwerty", "q")]
    [InlineData(VirtualKeyboardLayout.Azerty, "azerty", "é")]
    [InlineData(VirtualKeyboardLayout.Qwertz, "qwertz", "ü")]
    [InlineData(VirtualKeyboardLayout.Numeric, "numeric", ".")]
    [InlineData(VirtualKeyboardLayout.Phone, "phone", "*")]
    public void VirtualKeyboard_RendersEachLayoutPreset(
        VirtualKeyboardLayout layout,
        string dataLayout,
        string expectedCharacter)
    {
        var cut = RenderKeyboard(parameters => parameters.Add(keyboard => keyboard.Layout, layout));

        Assert.Equal(dataLayout, cut.Find("div[data-slot='virtual-keyboard']").GetAttribute("data-layout"));
        Assert.Contains(expectedCharacter, KeyLabels(cut));
    }

    [Fact]
    public void VirtualKeyboard_SwitchingLayoutRebuildsTheKeys()
    {
        var cut = RenderKeyboard(parameters => parameters.Add(keyboard => keyboard.Layout, VirtualKeyboardLayout.Qwerty));

        Assert.DoesNotContain("ü", KeyLabels(cut));

        cut.Render(parameters => parameters
            .Add(keyboard => keyboard.Inline, true)
            .Add(keyboard => keyboard.Layout, VirtualKeyboardLayout.Qwertz));

        Assert.Equal("qwertz", cut.Find("div[data-slot='virtual-keyboard']").GetAttribute("data-layout"));
        Assert.Contains("ü", KeyLabels(cut));
        Assert.Contains("Caps Lock", KeyLabels(cut));
    }
}
