using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Magic UI <c>Marquee</c>: an infinitely scrolling row or column of repeated content, with reverse,
/// pause-on-hover, fade masks and RTL support.
/// </summary>
/// <remarks>
/// <para>
/// The component has no JavaScript. The upstream CSS (the <c>marquee</c> and
/// <c>marquee-vertical</c> keyframes that translate a track by <c>-100% - var(--gap)</c>) is emitted
/// in an inline style block, and the duration, gap and mask are set as CSS custom properties, so a
/// consumer can still override everything from their own stylesheet.
/// </para>
/// <para>
/// The content is rendered <see cref="Repeat"/> times; the copies after the first are marked
/// <c>inert</c> and <c>aria-hidden</c>, so keyboard users and screen readers meet each card once.
/// <c>prefers-reduced-motion: reduce</c> stops the animation and leaves the first track static.
/// </para>
/// </remarks>
public partial class Marquee : ShadcnComponent
{
    private const int MaximumRepeat = 50;

    /// <summary>The content of one track, repeated <see cref="Repeat"/> times.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// One fragment per item. When set it takes precedence over <see cref="ChildContent"/>; each
    /// fragment is rendered inside every track, in order, so items can be keyed by the caller.
    /// </summary>
    [Parameter]
    public IReadOnlyList<RenderFragment>? Items { get; set; }

    /// <summary>Animates the tracks in the opposite direction (<c>[animation-direction:reverse]</c>).</summary>
    [Parameter]
    public bool Reverse { get; set; }

    /// <summary>Pauses the animation while the pointer is over the marquee.</summary>
    [Parameter]
    public bool PauseOnHover { get; set; }

    /// <summary>Stacks the tracks vertically and uses the <c>marquee-vertical</c> keyframes.</summary>
    [Parameter]
    public bool Vertical { get; set; }

    /// <summary>How many copies of the content are rendered; upstream defaults to 4, clamped to 1..50.</summary>
    [Parameter]
    public int Repeat { get; set; } = 4;

    /// <summary>One animation cycle; upstream defaults to 40 seconds through <c>--duration</c>.</summary>
    [Parameter]
    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(40);

    /// <summary>The CSS gap between cards and between tracks; upstream defaults to <c>1rem</c>.</summary>
    [Parameter]
    public string Gap { get; set; } = "1rem";

    /// <summary>Fades both ends of the scrolling axis with a mask-image gradient.</summary>
    [Parameter]
    public bool Fade { get; set; }

    /// <summary>How much of each end the <see cref="Fade"/> mask covers; <c>10%</c> by default.</summary>
    [Parameter]
    public string FadeSize { get; set; } = "10%";

    /// <summary>An accessible name; when set the marquee becomes a labelled <c>region</c>.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Forces right-to-left layout and the RTL keyframes. A cascading
    /// <see cref="DirectionProvider"/> with <see cref="ShadcnDirection.Rtl"/> does the same.
    /// </summary>
    [Parameter]
    public bool RightToLeft { get; set; }

    /// <summary>The direction inherited from a surrounding <see cref="DirectionProvider"/>, if any.</summary>
    [CascadingParameter]
    private ShadcnDirection? Direction { get; set; }

    /// <summary>The number of rendered tracks, clamped to a sane range.</summary>
    public int EffectiveRepeat => Math.Clamp(Repeat, 1, MaximumRepeat);

    /// <summary>The cycle length, falling back to the upstream 40 seconds for non-positive values.</summary>
    public TimeSpan EffectiveDuration =>
        Duration > TimeSpan.Zero ? Duration : TimeSpan.FromSeconds(40);

    /// <summary>True when the marquee lays out right-to-left.</summary>
    public bool IsRightToLeft => RightToLeft || Direction == ShadcnDirection.Rtl;

    /// <summary>The mask-image declarations for <see cref="Fade"/>, or <c>null</c>.</summary>
    public string? FadeMask
    {
        get
        {
            if (!Fade)
            {
                return null;
            }

            var size = string.IsNullOrWhiteSpace(FadeSize) ? "10%" : FadeSize.Trim();
            var direction = Vertical ? "to bottom" : "to right";
            var mask =
                $"linear-gradient({direction}, transparent 0, #000 {size}, #000 calc(100% - {size}), transparent 100%)";
            return $"-webkit-mask-image: {mask}; mask-image: {mask}";
        }
    }


    private string OrientationValue => Vertical ? "vertical" : "horizontal";

    private string ReverseValue => Reverse ? "true" : "false";

    private string PauseOnHoverValue => PauseOnHover ? "true" : "false";

    private string? DirValue => IsRightToLeft ? "rtl" : null;

    private string? TrackClasses =>
        Cx("cn-marquee-track flex shrink-0 justify-around", Vertical ? "flex-col" : "flex-row");

    private string? Classes =>
        MergeClass(Cx("cn-marquee group flex overflow-hidden p-2", Vertical ? "flex-col" : "flex-row"));

    private string? RootStyle => StyleWith(
        $"--dp-marquee-gap: {Gap}",
        $"--dp-marquee-duration: {EffectiveDuration.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)}s",
        FadeMask);

}
