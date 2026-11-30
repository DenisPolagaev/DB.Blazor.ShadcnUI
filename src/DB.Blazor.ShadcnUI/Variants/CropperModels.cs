namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The shape of the crop area drawn by a <see cref="Cropper"/>.</summary>
public enum CropperShape
{
    /// <summary>A rectangle (the default).</summary>
    Rect,

    /// <summary>A circle; the crop is square even when <see cref="Cropper.AspectRatio"/> says otherwise.</summary>
    Circle,
}

/// <summary>Maps <see cref="CropperShape"/> onto the <c>data-shape</c> strings.</summary>
public static class CropperNames
{
    /// <summary><see cref="CropperShape"/> → <c>rect</c>/<c>circle</c>.</summary>
    public static string ToDataValue(this CropperShape shape) =>
        shape == CropperShape.Circle ? "circle" : "rect";
}

/// <summary>
/// The crop the module committed after a pointer drag, wheel zoom or a public rotate/zoom call.
/// </summary>
/// <remarks>
/// <para>
/// The coordinates are in source-image pixels, not CSS pixels: <see cref="X"/>/<see cref="Y"/> and
/// <see cref="Width"/>/<see cref="Height"/> describe the region of the original image that the
/// crop area covers. <see cref="SourceWidth"/> and <see cref="SourceHeight"/> are the image's
/// natural dimensions, so a host can map the crop back onto the file it uploaded.
/// </para>
/// <para>
/// <see cref="DataUrl"/> is a <c>canvas.toDataURL()</c> export of exactly the visible crop at the
/// moment the interaction ended. It is <c>null</c> when the browser refuses the export (a
/// cross-origin image without CORS taints the canvas).
/// </para>
/// </remarks>
/// <param name="DataUrl">The cropped image as a data URL, or <c>null</c> when the export failed.</param>
/// <param name="X">Left edge of the crop in source-image pixels.</param>
/// <param name="Y">Top edge of the crop in source-image pixels.</param>
/// <param name="Width">Crop width in source-image pixels.</param>
/// <param name="Height">Crop height in source-image pixels.</param>
/// <param name="SourceWidth">Natural width of the source image.</param>
/// <param name="SourceHeight">Natural height of the source image.</param>
public sealed record CropperResult(
    string? DataUrl,
    double X,
    double Y,
    double Width,
    double Height,
    double SourceWidth,
    double SourceHeight);
