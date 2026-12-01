using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="LiveWaveform"/> contract: the canvas/microphone slots, the bar options, the
/// start/stop interop, the support/error/permission states, the level callback and the unbind
/// lifecycle.
/// </summary>
public class LiveWaveformTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-live-waveform.js";

    public LiveWaveformTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindLiveWaveform");
        module.Setup<bool>(invocation => invocation.Identifier == "startLiveWaveform").SetResult(true);
        module.SetupVoid("stopLiveWaveform");
        module.SetupVoid("unbindLiveWaveform");
        return module;
    }

    private IRenderedComponent<LiveWaveform> RenderWaveform(
        Action<ComponentParameterCollectionBuilder<LiveWaveform>>? configure = null)
    {
        return Render<LiveWaveform>(parameters => configure?.Invoke(parameters));
    }

    [Fact]
    public void LiveWaveform_RendersTheCanvasAndMicrophoneButton()
    {
        var cut = RenderWaveform(parameters => parameters.Add(waveform => waveform.AriaLabel, "Microphone"));

        var root = cut.Find("[data-slot='live-waveform']");
        Assert.Equal("idle", root.GetAttribute("data-state"));
        Assert.Equal("Microphone", root.GetAttribute("aria-label"));

        var canvas = cut.Find("[data-slot='live-waveform-canvas']");
        Assert.Equal("img", canvas.GetAttribute("role"));
        Assert.Equal("Microphone", canvas.GetAttribute("aria-label"));
        Assert.NotNull(cut.Find("[data-slot='live-waveform-mic']"));
    }

    [Fact]
    public void LiveWaveform_ShowMicrophoneFalseHidesTheButton()
    {
        var cut = RenderWaveform(parameters => parameters.Add(waveform => waveform.ShowMicrophone, false));

        Assert.Empty(cut.FindAll("[data-slot='live-waveform-mic']"));
    }

    [Fact]
    public void LiveWaveform_BindsTheBarOptionsAndImportsTheModule()
    {
        var module = SetupModule();
        var cut = RenderWaveform(parameters => parameters
            .Add(waveform => waveform.Color, "#2563eb")
            .Add(waveform => waveform.BarWidth, 4)
            .Add(waveform => waveform.BarGap, 2)
            .Add(waveform => waveform.BarHeight, 6)
            .Add(waveform => waveform.BarCount, 32));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindLiveWaveform"]));
        Assert.Contains(
            JSInterop.Invocations["import"],
            invocation => invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var options = module.Invocations["bindLiveWaveform"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("#2563eb", type.GetProperty("color")!.GetValue(options));
        Assert.Equal(4d, type.GetProperty("barWidth")!.GetValue(options));
        Assert.Equal(2d, type.GetProperty("barGap")!.GetValue(options));
        Assert.Equal(6d, type.GetProperty("barHeight")!.GetValue(options));
        Assert.Equal(32, type.GetProperty("barCount")!.GetValue(options));
    }

    [Fact]
    public void LiveWaveform_ActiveStartsCaptureAfterTheFirstRender()
    {
        var module = SetupModule();
        var cut = RenderWaveform(parameters => parameters.Add(waveform => waveform.Active, true));

        cut.WaitForAssertion(() => Assert.True(cut.Instance.IsActive));
        Assert.Single(module.Invocations["startLiveWaveform"]);
        Assert.Equal("true", cut.Find("[data-slot='live-waveform']").GetAttribute("data-recording"));
    }

    [Fact]
    public async Task LiveWaveform_StartAndStopRaiseRecordingChanged()
    {
        var module = SetupModule();
        var states = new List<bool>();
        var cut = RenderWaveform(parameters => parameters
            .Add(waveform => waveform.RecordingChanged, (bool value) => states.Add(value)));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindLiveWaveform"]));

        await cut.InvokeAsync(() => cut.Instance.StartAsync());
        Assert.Single(module.Invocations["startLiveWaveform"]);
        Assert.True(cut.Instance.IsActive);

        await cut.InvokeAsync(() => cut.Instance.StopAsync());
        Assert.Single(module.Invocations["stopLiveWaveform"]);
        Assert.False(cut.Instance.IsActive);
        Assert.Equal(new[] { true, false }, states);
    }

    [Fact]
    public async Task LiveWaveform_RecordingReportUpdatesTheRootAttribute()
    {
        var cut = RenderWaveform();

        await cut.InvokeAsync(() => cut.Instance.OnRecording(true));

        Assert.True(cut.Instance.IsActive);
        Assert.Equal("recording", cut.Find("[data-slot='live-waveform']").GetAttribute("data-state"));
        Assert.Equal("true", cut.Find("[data-slot='live-waveform']").GetAttribute("data-recording"));
    }

    [Fact]
    public async Task LiveWaveform_LevelsAreRaisedAndStored()
    {
        double[]? reported = null;
        var cut = RenderWaveform(parameters => parameters
            .Add(waveform => waveform.LevelsChanged, (double[] levels) => reported = levels));

        await cut.InvokeAsync(() => cut.Instance.OnLevels([0.1, 0.5, 0.9]));

        Assert.NotNull(reported);
        Assert.Equal(3, reported!.Length);
        Assert.Equal(0.5d, reported[1]);
        Assert.Equal(3, cut.Instance.Levels.Count);
    }

    [Fact]
    public async Task LiveWaveform_ErrorReportShowsTheErrorState()
    {
        var cut = RenderWaveform();

        await cut.InvokeAsync(() => cut.Instance.OnError("Microphone permission was denied"));

        Assert.Equal("Microphone permission was denied", cut.Instance.ErrorMessage);
        Assert.Equal("error", cut.Find("[data-slot='live-waveform']").GetAttribute("data-state"));
        Assert.Contains("permission", cut.Find("[data-slot='live-waveform-error']").TextContent);
    }

    [Fact]
    public async Task LiveWaveform_UnsupportedReportMarksTheRoot()
    {
        var cut = RenderWaveform();

        await cut.InvokeAsync(() => cut.Instance.OnSupport(false));

        Assert.False(cut.Instance.IsSupported);
        var root = cut.Find("[data-slot='live-waveform']");
        Assert.Equal("false", root.GetAttribute("data-supported"));
        Assert.Equal("unsupported", root.GetAttribute("data-state"));
    }

    [Fact]
    public void LiveWaveform_MicrophoneButtonTogglesCapture()
    {
        var module = SetupModule();
        var cut = RenderWaveform();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindLiveWaveform"]));

        cut.Find("[data-slot='live-waveform-mic']").Click();
        cut.WaitForAssertion(() => Assert.True(cut.Instance.IsActive));
        Assert.Single(module.Invocations["startLiveWaveform"]);

        cut.Find("[data-slot='live-waveform-mic']").Click();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["stopLiveWaveform"]));
    }

    [Fact]
    public async Task LiveWaveform_UnbindsOnDispose()
    {
        var module = SetupModule();
        var cut = RenderWaveform();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindLiveWaveform"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["stopLiveWaveform"]);
        Assert.Single(module.Invocations["unbindLiveWaveform"]);
    }

    [Fact]
    public void LiveWaveform_DefaultAriaLabelIsLocalized()
    {
        var cut = RenderWaveform();

        Assert.Equal("Live audio waveform", cut.Find("[data-slot='live-waveform']").GetAttribute("aria-label"));
    }

    [Fact]
    public void LiveWaveform_DocsPageCompilesAndRenders()
    {
        var cut = Render<P1LiveWaveformDocs>(parameters => parameters.Add(docs => docs.Slug, "live-waveform"));

        Assert.Equal("Live Waveform", cut.Find("h1").TextContent.Trim());
        Assert.True(cut.FindAll("[data-slot='live-waveform']").Count >= 2);
    }
}
