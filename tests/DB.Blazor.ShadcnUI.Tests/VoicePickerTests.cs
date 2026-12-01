using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="VoicePicker"/> contract: the trigger/list/item/preview slots, selection,
/// external values, browser voice loading, preview forwarding and the unbind lifecycle.
/// </summary>
public class VoicePickerTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-voice.js";

    private static readonly VoiceOption[] Voices =
    [
        new("alloy", "Alloy", "en-US", LocalService: false, Default: true),
        new("aria", "Aria", "en-GB", LocalService: true),
    ];

    public VoicePickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule(VoiceOption[]? voices = null, bool preview = true)
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindVoicePicker");
        module.Setup<VoiceOption[]>("listSpeechVoices").SetResult(voices ?? []);
        module.Setup<bool>(invocation => invocation.Identifier == "speakVoicePreview").SetResult(preview);
        module.SetupVoid("unbindVoicePicker");
        return module;
    }

    private IRenderedComponent<VoicePicker> RenderPicker(
        Action<ComponentParameterCollectionBuilder<VoicePicker>>? configure = null)
    {
        return Render<VoicePicker>(parameters => configure?.Invoke(parameters));
    }

    [Fact]
    public void VoicePicker_RendersTheTriggerWithoutTheList()
    {
        SetupModule();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Voices, Voices)
            .Add(picker => picker.AriaLabel, "Voice"));

        var trigger = cut.Find("[data-slot='voice-picker-trigger']");
        Assert.Equal("combobox", trigger.GetAttribute("role"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("Voice", trigger.GetAttribute("aria-label"));
        Assert.Contains("Select a voice", trigger.TextContent);
        Assert.Empty(cut.FindAll("[data-slot='voice-picker-list']"));
        Assert.Empty(cut.FindAll("[data-slot='voice-picker-item']"));
    }

    [Fact]
    public void VoicePicker_TriggerOpensTheListWithEveryVoice()
    {
        SetupModule();
        var cut = RenderPicker(parameters => parameters.Add(picker => picker.Voices, Voices));

        cut.Find("[data-slot='voice-picker-trigger']").Click();

        Assert.Equal("true", cut.Find("[data-slot='voice-picker-trigger']").GetAttribute("aria-expanded"));
        Assert.NotNull(cut.Find("[data-slot='voice-picker-list']"));
        Assert.Equal(2, cut.FindAll("[data-slot='voice-picker-item']").Count);
        Assert.Contains("Alloy", cut.Find("[data-slot='voice-picker-item']").TextContent);
    }

    [Fact]
    public void VoicePicker_ItemsShowLanguageAndServiceMetadata()
    {
        SetupModule();
        var cut = RenderPicker(parameters => parameters.Add(picker => picker.Voices, Voices));

        cut.Find("[data-slot='voice-picker-trigger']").Click();

        var items = cut.FindAll("[data-slot='voice-picker-item']");
        Assert.Contains("en-US", items[0].TextContent);
        Assert.Contains("Network", items[0].TextContent);
        Assert.Contains("en-GB", items[1].TextContent);
        Assert.Contains("Local", items[1].TextContent);
    }

    [Fact]
    public void VoicePicker_SelectingAVoiceRaisesTheValueAndClosesTheList()
    {
        string? value = null;
        SetupModule();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Voices, Voices)
            .Add(picker => picker.ValueChanged, (string? selected) => value = selected));

        cut.Find("[data-slot='voice-picker-trigger']").Click();
        cut.FindAll("[data-slot='voice-picker-item']")[1].Click();

        Assert.Equal("aria", value);
        Assert.Equal("aria", cut.Instance.Value);
        Assert.Empty(cut.FindAll("[data-slot='voice-picker-list']"));
        Assert.Contains("Aria", cut.Find("[data-slot='voice-picker-trigger']").TextContent);
    }

    [Fact]
    public void VoicePicker_ExternalValueSelectsTheMatchingVoice()
    {
        SetupModule();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Voices, Voices)
            .Add(picker => picker.Value, "aria"));

        Assert.Equal("aria", cut.Instance.SelectedVoice!.Id);
        Assert.Contains("Aria", cut.Find("[data-slot='voice-picker-trigger']").TextContent);

        cut.Find("[data-slot='voice-picker-trigger']").Click();

        Assert.Equal("true", cut.FindAll("[data-slot='voice-picker-item']")[1].GetAttribute("aria-selected"));
    }

    [Fact]
    public void VoicePicker_PreviewButtonSpeaksWithoutSelecting()
    {
        var module = SetupModule();
        string? value = null;
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Voices, Voices)
            .Add(picker => picker.ValueChanged, (string? selected) => value = selected));

        cut.Find("[data-slot='voice-picker-trigger']").Click();
        cut.FindAll("[data-slot='voice-picker-preview']")[0].Click();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["speakVoicePreview"]));
        Assert.Equal("Alloy", module.Invocations["speakVoicePreview"][0].Arguments[0]);
        Assert.Null(value);
        Assert.Equal("true", cut.Find("[data-slot='voice-picker']").GetAttribute("data-open"));
    }

    [Fact]
    public void VoicePicker_ShowPreviewFalseHidesThePreviewButtons()
    {
        SetupModule();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Voices, Voices)
            .Add(picker => picker.ShowPreview, false));

        cut.Find("[data-slot='voice-picker-trigger']").Click();

        Assert.Empty(cut.FindAll("[data-slot='voice-picker-preview']"));
    }

    [Fact]
    public void VoicePicker_PreviewTextIsForwardedToTheModule()
    {
        var module = SetupModule();
        var cut = RenderPicker(parameters => parameters
            .Add(picker => picker.Voices, Voices)
            .Add(picker => picker.PreviewText, "A custom sample"));

        cut.Find("[data-slot='voice-picker-trigger']").Click();
        cut.FindAll("[data-slot='voice-picker-preview']")[0].Click();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["speakVoicePreview"]));
        Assert.Equal("A custom sample", module.Invocations["speakVoicePreview"][0].Arguments[1]);
    }

    [Fact]
    public void VoicePicker_LoadsTheBrowserVoicesWhenNoneAreSupplied()
    {
        var module = SetupModule(Voices);
        var cut = RenderPicker();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["listSpeechVoices"]));

        cut.Find("[data-slot='voice-picker-trigger']").Click();

        Assert.Equal(2, cut.FindAll("[data-slot='voice-picker-item']").Count);
        Assert.Equal(2, cut.Instance.EffectiveVoices.Count);
    }

    [Fact]
    public async Task VoicePicker_VoicesChangedRefreshesTheBrowserList()
    {
        var module = SetupModule([Voices[0]]);
        var cut = RenderPicker();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["listSpeechVoices"]));

        await cut.InvokeAsync(() => cut.Instance.OnVoicesChanged());

        Assert.Equal(2, module.Invocations["listSpeechVoices"].Count);
    }

    [Fact]
    public async Task VoicePicker_PreviewAsyncForwardsTheNameAndLanguage()
    {
        var module = SetupModule();
        var cut = RenderPicker(parameters => parameters.Add(picker => picker.Voices, Voices));

        await cut.InvokeAsync(() => cut.Instance.PreviewAsync(Voices[1]));

        Assert.Single(module.Invocations["speakVoicePreview"]);
        Assert.Equal("Aria", module.Invocations["speakVoicePreview"][0].Arguments[0]);
        Assert.Equal("en-GB", module.Invocations["speakVoicePreview"][0].Arguments[2]);
        Assert.Null(cut.Instance.PreviewStatus);
    }

    [Fact]
    public void VoicePicker_EscapeClosesTheList()
    {
        SetupModule();
        var cut = RenderPicker(parameters => parameters.Add(picker => picker.Voices, Voices));
        cut.Find("[data-slot='voice-picker-trigger']").Click();
        Assert.Single(cut.FindAll("[data-slot='voice-picker-list']"));

        cut.Find("[data-slot='voice-picker-trigger']")
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Escape" });

        Assert.Empty(cut.FindAll("[data-slot='voice-picker-list']"));
    }

    [Fact]
    public async Task VoicePicker_UnbindsOnDispose()
    {
        var module = SetupModule();
        var cut = RenderPicker(parameters => parameters.Add(picker => picker.Voices, Voices));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindVoicePicker"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindVoicePicker"]);
    }

    [Fact]
    public void VoicePicker_DocsPageCompilesAndRenders()
    {
        SetupModule();
        var cut = Render<P1VoicePickerDocs>(parameters => parameters.Add(docs => docs.Slug, "voice-picker"));

        Assert.Equal("Voice Picker", cut.Find("h1").TextContent.Trim());
        Assert.True(cut.FindAll("[data-slot='voice-picker']").Count >= 3);
    }
}
