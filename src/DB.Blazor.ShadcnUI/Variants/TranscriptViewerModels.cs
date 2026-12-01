namespace DB.Blazor.ShadcnUI.Components;

/// <summary>One timed segment of a <see cref="TranscriptViewer"/>.</summary>
/// <remarks>
/// Times are seconds from the start of the audio. <see cref="Speaker"/> groups consecutive rows in
/// the UI; <see cref="Confidence"/> is the recognizer's score in <c>[0, 1]</c> and is shown as a
/// percentage when the viewer's <c>ShowConfidence</c> is on.
/// </remarks>
/// <param name="Start">Start of the segment in seconds.</param>
/// <param name="End">End of the segment in seconds; must not be before <paramref name="Start"/>.</param>
/// <param name="Text">The transcript text.</param>
/// <param name="Speaker">The speaker label, if known.</param>
/// <param name="Confidence">Recognition confidence in <c>[0, 1]</c>, if known.</param>
public sealed record TranscriptSegment(
    double Start,
    double End,
    string Text,
    string? Speaker = null,
    double? Confidence = null);
