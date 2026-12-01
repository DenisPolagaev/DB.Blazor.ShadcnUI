using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="VoiceInput"/> contract: the button/transcript/error slots, the microphone
/// selector, the final/interim transcript callbacks, the listening state, the unsupported state and
/// the bind/unbind lifecycle.
/// </summary>
public class VoiceInputTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-voice.js";

    public VoiceInputTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule(
        VoiceSupport? support = null,
        VoiceInputDevice[]? devices = null,
        bool start = true)
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindVoiceInput");
        module.Setup<VoiceSupport>("getVoiceSupport").SetResult(support ?? new VoiceSupport(true, true, true));
        module.Setup<VoiceInputDevice[]>("listMicrophones").SetResult(devices ?? []);
        module.Setup<bool>(invocation => invocation.Identifier == "startVoiceInput").SetResult(start);
        module.SetupVoid("stopVoiceInput");
        module.SetupVoid("setVoiceInputDevice");
        module.SetupVoid("unbindVoiceInput");
        return module;
    }

    private IRenderedComponent<VoiceInput> RenderVoiceInput(
        Action<ComponentParameterCollectionBuilder<VoiceInput>>? configure = null)
    {
        return Render<VoiceInput>(parameters => configure?.Invoke(parameters));
    }

    [Fact]
    public void VoiceInput_RendersTheButtonTranscriptAndSelector()
    {
        SetupModule();
        var cut = RenderVoiceInput(parameters => parameters.Add(input => input.AriaLabel, "Dictation"));

        var root = cut.Find("[data-slot='voice-input']");
        Assert.Null(root.GetAttribute("data-listening"));

        var button = cut.Find("[data-slot='voice-input-button']");
        Assert.Equal("false", button.GetAttribute("aria-pressed"));
        // The documented AriaLabel names the control; only the listening state overrides it.
        Assert.Equal("Dictation", button.GetAttribute("aria-label"));

        Assert.NotNull(cut.Find("[data-slot='voice-input-transcript']"));
        Assert.NotNull(cut.Find("[data-slot='voice-input-mic']"));
    }

    [Fact]
    public void VoiceInput_ShowMicSelectorFalseHidesTheSelector()
    {
        SetupModule();
        var cut = RenderVoiceInput(parameters => parameters.Add(input => input.ShowMicSelector, false));

        Assert.Empty(cut.FindAll("[data-slot='voice-input-mic']"));
    }

    [Fact]
    public void VoiceInput_EmptyTranscriptShowsThePlaceholder()
    {
        SetupModule();
        var cut = RenderVoiceInput();

        var transcript = cut.Find("[data-slot='voice-input-transcript']");
        Assert.Equal("true", transcript.GetAttribute("data-empty"));
        Assert.Contains("Tap the microphone", transcript.TextContent);
    }

    [Fact]
    public void VoiceInput_ClickingTheButtonStartsRecognition()
    {
        var module = SetupModule();
        var states = new List<bool>();
        var cut = RenderVoiceInput(parameters => parameters
            .Add(input => input.ListeningChanged, (bool value) => states.Add(value)));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindVoiceInput"]));

        cut.Find("[data-slot='voice-input-button']").Click();

        cut.WaitForAssertion(() => Assert.True(cut.Instance.IsListening));
        Assert.Single(module.Invocations["startVoiceInput"]);
        Assert.Equal("true", cut.Find("[data-slot='voice-input']").GetAttribute("data-listening"));
        Assert.Equal(new[] { true }, states);
        Assert.Equal("Stop listening",
            cut.Find("[data-slot='voice-input-button']").GetAttribute("aria-label"));
    }

    [Fact]
    public void VoiceInput_SecondClickStopsRecognition()
    {
        var module = SetupModule();
        var cut = RenderVoiceInput();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindVoiceInput"]));

        cut.Find("[data-slot='voice-input-button']").Click();
        cut.WaitForAssertion(() => Assert.True(cut.Instance.IsListening));
        cut.Find("[data-slot='voice-input-button']").Click();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["stopVoiceInput"]));
        Assert.False(cut.Instance.IsListening);
    }

    [Fact]
    public async Task VoiceInput_UnsupportedStartLeavesTheComponentIdle()
    {
        var module = SetupModule(start: false);
        var cut = RenderVoiceInput();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindVoiceInput"]));

        await cut.InvokeAsync(() => cut.Instance.StartAsync());

        Assert.Single(module.Invocations["startVoiceInput"]);
        Assert.False(cut.Instance.IsListening);
        Assert.NotNull(cut.Instance.ErrorMessage);
    }

    [Fact]
    public async Task VoiceInput_FinalTranscriptAppendsToTheValue()
    {
        string? value = null;
        string? transcript = null;
        var cut = RenderVoiceInput(parameters => parameters
            .Add(input => input.ValueChanged, (string? text) => value = text)
            .Add(input => input.TranscriptChanged, (string? text) => transcript = text));

        await cut.InvokeAsync(() => cut.Instance.OnTranscript("hello", true));
        await cut.InvokeAsync(() => cut.Instance.OnTranscript("world", true));

        Assert.Equal("hello world", cut.Instance.Value);
        Assert.Equal("hello world", value);
        Assert.Equal("hello world", transcript);
        Assert.Contains("hello world", cut.Find("[data-slot='voice-input-transcript']").TextContent);
    }

    [Fact]
    public async Task VoiceInput_InterimTranscriptDoesNotChangeTheValue()
    {
        string? transcript = null;
        var cut = RenderVoiceInput(parameters => parameters
            .Add(input => input.TranscriptChanged, (string? text) => transcript = text));

        await cut.InvokeAsync(() => cut.Instance.OnTranscript("hel", false));

        Assert.Null(cut.Instance.Value);
        Assert.Equal("hel", cut.Instance.InterimTranscript);
        Assert.Equal("hel", transcript);
        Assert.Null(cut.Find("[data-slot='voice-input-transcript']").GetAttribute("data-empty"));
    }

    [Fact]
    public async Task VoiceInput_ListeningReportUpdatesTheState()
    {
        var states = new List<bool>();
        var cut = RenderVoiceInput(parameters => parameters
            .Add(input => input.ListeningChanged, (bool value) => states.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.OnListening(true));

        Assert.True(cut.Instance.IsListening);
        Assert.Equal("true", cut.Find("[data-slot='voice-input']").GetAttribute("data-listening"));
        Assert.Equal(new[] { true }, states);
    }

    [Fact]
    public async Task VoiceInput_ErrorReportRaisesTheExceptionAndShowsTheAlert()
    {
        Exception? reported = null;
        var cut = RenderVoiceInput(parameters => parameters
            .Add(input => input.Error, (Exception exception) => reported = exception));

        await cut.InvokeAsync(() => cut.Instance.OnError("Microphone permission was denied"));

        Assert.NotNull(reported);
        Assert.IsType<InvalidOperationException>(reported);
        Assert.Contains("permission", cut.Find("[data-slot='voice-input-error']").TextContent);
    }

    [Fact]
    public async Task VoiceInput_DeviceReportPopulatesTheSelector()
    {
        SetupModule(devices: [new VoiceInputDevice("mic-1", "Desk microphone")]);
        var cut = RenderVoiceInput();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='voice-input-mic'] option").Count));

        await cut.InvokeAsync(() => cut.Instance.OnDevices(
        [
            new VoiceInputDevice("mic-2", "Headset"),
            new VoiceInputDevice("mic-3", ""),
        ]));

        var options = cut.FindAll("[data-slot='voice-input-mic'] option");
        Assert.Equal(3, options.Count);
        Assert.Equal("Headset", options[1].TextContent);
        Assert.Equal("Microphone", options[2].TextContent);
    }

    [Fact]
    public void VoiceInput_SelectingADeviceInvokesTheModule()
    {
        var module = SetupModule(devices: [new VoiceInputDevice("mic-1", "Desk microphone")]);
        var cut = RenderVoiceInput();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindVoiceInput"]));

        cut.Find("[data-slot='voice-input-mic']").Change("mic-1");

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["setVoiceInputDevice"]));
        Assert.Equal("mic-1", module.Invocations["setVoiceInputDevice"][0].Arguments[1]);
        Assert.Equal("mic-1", cut.Instance.SelectedDevice);
    }

    [Fact]
    public void VoiceInput_BindSnapshotCarriesTheRecognitionOptions()
    {
        var module = SetupModule();
        var cut = RenderVoiceInput(parameters => parameters
            .Add(input => input.Language, "en-GB")
            .Add(input => input.Continuous, true)
            .Add(input => input.InterimResults, true));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindVoiceInput"]));

        var options = module.Invocations["bindVoiceInput"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("en-GB", type.GetProperty("language")!.GetValue(options));
        Assert.Equal(true, type.GetProperty("continuous")!.GetValue(options));
        Assert.Equal(true, type.GetProperty("interimResults")!.GetValue(options));
    }

    [Fact]
    public async Task VoiceInput_UnbindsOnDispose()
    {
        var module = SetupModule();
        var cut = RenderVoiceInput();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindVoiceInput"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["stopVoiceInput"]);
        Assert.Single(module.Invocations["unbindVoiceInput"]);
    }

    [Fact]
    public void VoiceInput_DocsPageCompilesAndRenders()
    {
        SetupModule();
        var cut = Render<P1VoiceInputDocs>(parameters => parameters.Add(docs => docs.Slug, "voice-input"));

        Assert.Equal("Voice Input", cut.Find("h1").TextContent.Trim());
        Assert.True(cut.FindAll("[data-slot='voice-input']").Count >= 3);
    }
}
