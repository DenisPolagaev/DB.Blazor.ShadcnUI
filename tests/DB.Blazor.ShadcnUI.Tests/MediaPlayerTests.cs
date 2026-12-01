using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="MediaPlayer"/> contract: the audio/video element and data-slots, the
/// transport controls, playlist selection, the JS bind options, the module callbacks and the
/// unbind lifecycle.
/// </summary>
public class MediaPlayerTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-media.js";
    private const string AudioSrc = "https://example.test/tone.wav";

    public MediaPlayerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindMediaPlayer");
        module.SetupVoid("unbindMediaPlayer");
        module.SetupVoid("playMedia");
        module.SetupVoid("pauseMedia");
        module.SetupVoid("seekMedia");
        module.SetupVoid("setMediaVolume");
        module.SetupVoid("setMediaMuted");
        module.SetupVoid("setPlaybackRate");
        return module;
    }

    private IRenderedComponent<MediaPlayer> RenderPlayer(
        Action<ComponentParameterCollectionBuilder<MediaPlayer>>? configure = null)
    {
        return Render<MediaPlayer>(parameters =>
        {
            parameters.Add(player => player.Src, AudioSrc);
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void MediaPlayer_RendersTheAudioElementAndTransportControls()
    {
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.Title, "Signal")
            .Add(player => player.Artist, "Generator")
            .Add(player => player.AriaLabel, "Sample player"));

        var root = cut.Find("[data-slot='media-player']");
        Assert.Equal("audio", root.GetAttribute("data-kind"));
        Assert.Equal("idle", root.GetAttribute("data-state"));
        Assert.Equal("Sample player", root.GetAttribute("aria-label"));

        var audio = cut.Find("[data-slot='media-player-audio']");
        Assert.Equal(AudioSrc, audio.GetAttribute("src"));
        Assert.Equal("metadata", audio.GetAttribute("preload"));

        Assert.NotNull(cut.Find("[data-slot='media-player-controls']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-play']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-progress']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-volume']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-rate']"));
        Assert.Empty(cut.FindAll("[data-slot='media-player-fullscreen']"));
        Assert.Equal("Signal", cut.Find("[data-slot='media-player-title'] span").TextContent);
    }

    [Fact]
    public void MediaPlayer_VideoRendersThePosterAndFullscreenButton()
    {
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.Kind, MediaPlayerKind.Video)
            .Add(player => player.Poster, "https://example.test/poster.png"));

        Assert.Equal("video", cut.Find("[data-slot='media-player']").GetAttribute("data-kind"));
        Assert.Equal("https://example.test/poster.png",
            cut.Find("[data-slot='media-player-video']").GetAttribute("poster"));
        Assert.NotNull(cut.Find("[data-slot='media-player-fullscreen']"));
        Assert.Empty(cut.FindAll("[data-slot='media-player-audio']"));
    }

    [Fact]
    public void MediaPlayer_TitleAndArtistFallBackToTheSelectedTrack()
    {
        var tracks = new[] { new MediaTrack(AudioSrc, "Track title", "Track artist") };
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.Tracks, tracks)
            .Add(player => player.TrackIndex, 0));

        var title = cut.Find("[data-slot='media-player-title']");
        Assert.Contains("Track title", title.TextContent);
        Assert.Contains("Track artist", title.TextContent);
    }

    [Fact]
    public void MediaPlayer_ShowFlagsHideTheVolumeAndThePlaylist()
    {
        var tracks = new[] { new MediaTrack(AudioSrc, "One") };
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.Tracks, tracks)
            .Add(player => player.ShowVolume, false)
            .Add(player => player.ShowPlaylist, false));

        Assert.Empty(cut.FindAll("[data-slot='media-player-volume']"));
        Assert.Empty(cut.FindAll("[data-slot='media-player-mute']"));
        Assert.Empty(cut.FindAll("[data-slot='media-player-playlist']"));
    }

    [Fact]
    public void MediaPlayer_PlaylistRendersEveryTrackAndMarksTheActiveOne()
    {
        var tracks = new[]
        {
            new MediaTrack(AudioSrc, "One", "A"),
            new MediaTrack("https://example.test/two.wav", "Two", "B"),
        };
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.Tracks, tracks)
            .Add(player => player.ShowPlaylist, true)
            .Add(player => player.TrackIndex, 1));

        var items = cut.FindAll("[data-slot='media-player-playlist-item']");
        Assert.Equal(2, items.Count);
        Assert.Null(items[0].GetAttribute("data-active"));
        Assert.Equal("true", items[1].GetAttribute("data-active"));
        Assert.Contains("Two", items[1].TextContent);
    }

    [Fact]
    public void MediaPlayer_PlayButtonTogglesPlayback()
    {
        var module = SetupModule();
        module.Setup<bool>(invocation => invocation.Identifier == "toggleMedia").SetResult(true);
        var cut = RenderPlayer();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMediaPlayer"]));

        cut.Find("[data-slot='media-player-play']").Click();

        cut.WaitForAssertion(() => Assert.True(cut.Instance.IsPlaying));
        Assert.Single(module.Invocations["toggleMedia"]);
        Assert.Equal("playing", cut.Find("[data-slot='media-player']").GetAttribute("data-state"));
    }

    [Fact]
    public async Task MediaPlayer_PausePathUsesTheSameToggleAfterAPlaybackReport()
    {
        var module = SetupModule();
        module.Setup<bool>(invocation => invocation.Identifier == "toggleMedia").SetResult(false);
        var cut = RenderPlayer();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMediaPlayer"]));

        await cut.InvokeAsync(() => cut.Instance.OnPlayState(true));
        cut.Find("[data-slot='media-player-play']").Click();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["toggleMedia"]));
        Assert.False(cut.Instance.IsPlaying);
    }

    [Fact]
    public async Task MediaPlayer_SeekInputMapsTheSliderToTheDuration()
    {
        var module = SetupModule();
        var cut = RenderPlayer();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMediaPlayer"]));
        await cut.InvokeAsync(() => cut.Instance.OnProgress(0.25, 15, 60));

        cut.Find("[data-slot='media-player-progress']").Input("500");

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["seekMedia"]));
        Assert.Equal(30d, module.Invocations["seekMedia"][0].Arguments[1]);
        Assert.Equal(0.5d, cut.Instance.Progress, 3);
    }

    [Fact]
    public void MediaPlayer_VolumeInputInvokesTheModule()
    {
        var module = SetupModule();
        var cut = RenderPlayer();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMediaPlayer"]));

        cut.Find("[data-slot='media-player-volume']").Input("40");

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["setMediaVolume"]));
        Assert.Equal(0.4d, module.Invocations["setMediaVolume"][0].Arguments[1]);
    }

    [Fact]
    public void MediaPlayer_MuteButtonTogglesTheMutedState()
    {
        var module = SetupModule();
        var cut = RenderPlayer();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMediaPlayer"]));

        cut.Find("[data-slot='media-player-mute']").Click();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["setMediaMuted"]));
        Assert.Equal(true, module.Invocations["setMediaMuted"][0].Arguments[1]);
        Assert.True(cut.Instance.IsMuted);
    }

    [Fact]
    public void MediaPlayer_RateButtonCyclesThroughTheRates()
    {
        var module = SetupModule();
        var cut = RenderPlayer();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMediaPlayer"]));

        cut.Find("[data-slot='media-player-rate']").Click();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["setPlaybackRate"]));
        Assert.Equal(1.25d, module.Invocations["setPlaybackRate"][0].Arguments[1]);
    }

    [Fact]
    public void MediaPlayer_FullscreenButtonInvokesTheModuleForVideo()
    {
        var module = SetupModule();
        module.Setup<bool>(invocation => invocation.Identifier == "toggleMediaFullscreen").SetResult(true);
        var cut = RenderPlayer(parameters => parameters.Add(player => player.Kind, MediaPlayerKind.Video));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMediaPlayer"]));

        cut.Find("[data-slot='media-player-fullscreen']").Click();

        cut.WaitForAssertion(() => Assert.True(cut.Instance.IsFullscreen));
        Assert.Single(module.Invocations["toggleMediaFullscreen"]);
    }

    [Fact]
    public async Task MediaPlayer_SelectTrackRaisesTrackChangedAndSwitchesTheSource()
    {
        var tracks = new[]
        {
            new MediaTrack(AudioSrc, "One"),
            new MediaTrack("https://example.test/two.wav", "Two"),
        };
        var changed = -1;
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.Tracks, tracks)
            .Add(player => player.ShowPlaylist, true)
            .Add(player => player.TrackChanged, (MediaTrack track) => changed = Array.IndexOf(tracks, track)));

        await cut.InvokeAsync(() => cut.Instance.SelectTrackAsync(1));

        Assert.Equal(1, cut.Instance.CurrentTrackIndex);
        Assert.Equal(1, changed);
        Assert.Equal("https://example.test/two.wav", cut.Instance.EffectiveSrc);
    }

    [Fact]
    public async Task MediaPlayer_ProgressCallbackRaisesProgressChanged()
    {
        var reported = -1d;
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.ProgressChanged, (double value) => reported = value));

        await cut.InvokeAsync(() => cut.Instance.OnProgress(0.5, 30, 60));

        Assert.Equal(0.5d, reported);
        Assert.Equal("500", cut.Find("[data-slot='media-player']").GetAttribute("data-progress"));
    }

    [Fact]
    public async Task MediaPlayer_EndedRaisesCompleted()
    {
        var completed = false;
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.Completed, () => completed = true));

        await cut.InvokeAsync(() => cut.Instance.OnEnded());

        Assert.True(completed);
        Assert.False(cut.Instance.IsPlaying);
    }

    [Fact]
    public async Task MediaPlayer_ErrorReportRendersTheMessage()
    {
        var cut = RenderPlayer();

        await cut.InvokeAsync(() => cut.Instance.OnError("Cannot decode"));

        Assert.Equal("Cannot decode", cut.Instance.ErrorMessage);
        Assert.Equal("error", cut.Find("[data-slot='media-player']").GetAttribute("data-state"));
        Assert.Contains("Cannot decode", cut.Find("[data-slot='media-player-error']").TextContent);
    }

    [Fact]
    public async Task MediaPlayer_BindsTheOptionsAndUnbindsOnDispose()
    {
        var module = SetupModule();
        var cut = RenderPlayer(parameters => parameters
            .Add(player => player.AutoPlay, true)
            .Add(player => player.Loop, true)
            .Add(player => player.PlaybackRate, 1.5));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMediaPlayer"]));

        var options = module.Invocations["bindMediaPlayer"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.Equal(AudioSrc, type.GetProperty("src")!.GetValue(options));
        Assert.Equal("audio", type.GetProperty("kind")!.GetValue(options));
        Assert.Equal(true, type.GetProperty("autoPlay")!.GetValue(options));
        Assert.Equal(true, type.GetProperty("loop")!.GetValue(options));
        Assert.Equal(1.5d, type.GetProperty("playbackRate")!.GetValue(options));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindMediaPlayer"]);
    }

    [Fact]
    public void MediaPlayer_DocsPageCompilesAndRenders()
    {
        var cut = Render<P1MediaPlayerDocs>(parameters => parameters.Add(docs => docs.Slug, "media-player"));

        Assert.Equal("Media Player", cut.Find("h1").TextContent.Trim());
        Assert.True(cut.FindAll("[data-slot='media-player']").Count >= 3);
    }
}
