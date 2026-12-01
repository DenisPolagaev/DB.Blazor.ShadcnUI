namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Which native media element a <see cref="MediaPlayer"/> renders.</summary>
public enum MediaPlayerKind
{
    /// <summary>An <c>&lt;audio&gt;</c> element with the transport controls (the default).</summary>
    Audio,

    /// <summary>A <c>&lt;video&gt;</c> element with the transport controls and fullscreen.</summary>
    Video,
}

/// <summary>Maps <see cref="MediaPlayerKind"/> onto the <c>data-kind</c> strings.</summary>
public static class MediaPlayerKindNames
{
    /// <summary><see cref="MediaPlayerKind"/> → <c>audio</c>/<c>video</c>.</summary>
    public static string ToDataValue(this MediaPlayerKind kind) =>
        kind == MediaPlayerKind.Video ? "video" : "audio";
}

/// <summary>One entry of a <see cref="MediaPlayer"/> playlist.</summary>
/// <remarks>
/// The track is a plain value: the player never mutates it. <see cref="Title"/> and
/// <see cref="Artist"/> fall back to the matching player parameters when they are omitted, and
/// <see cref="Poster"/> is used only by a video player.
/// </remarks>
/// <param name="Src">The media URL (or data URL) played when this track is selected.</param>
/// <param name="Title">The track title shown by the player and the playlist, if any.</param>
/// <param name="Artist">The track artist shown under the title, if any.</param>
/// <param name="Poster">An optional poster image for a video track.</param>
public sealed record MediaTrack(
    string Src,
    string? Title = null,
    string? Artist = null,
    string? Poster = null);

/// <summary>One microphone reported by <see cref="VoiceInput"/> device enumeration.</summary>
/// <param name="DeviceId">The browser <c>MediaDeviceInfo.deviceId</c>.</param>
/// <param name="Label">The human-readable label (empty until microphone permission is granted).</param>
public sealed record VoiceInputDevice(string DeviceId, string Label);

/// <summary>One speech-synthesis voice offered by a <see cref="VoicePicker"/>.</summary>
/// <param name="Id">The stable voice identifier (<c>voiceURI</c>, falling back to the name).</param>
/// <param name="Name">The display name of the voice.</param>
/// <param name="Lang">The BCP-47 language tag, for example <c>en-US</c>.</param>
/// <param name="LocalService">Whether the voice is installed locally rather than synthesized remotely.</param>
/// <param name="Default">Whether the browser marks this voice as the default.</param>
public sealed record VoiceOption(
    string Id,
    string Name,
    string? Lang = null,
    bool LocalService = false,
    bool Default = false);

/// <summary>The browser capabilities <c>dp-voice.js</c> probes for the voice components.</summary>
/// <param name="SpeechRecognition">Whether the Web Speech recognition API (with the <c>webkit</c> prefix) exists.</param>
/// <param name="SpeechSynthesis">Whether the Speech Synthesis API exists.</param>
/// <param name="MediaDevices">Whether <c>navigator.mediaDevices.enumerateDevices</c> exists.</param>
public sealed record VoiceSupport(
    bool SpeechRecognition,
    bool SpeechSynthesis,
    bool MediaDevices);
