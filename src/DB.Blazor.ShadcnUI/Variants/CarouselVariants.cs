namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The embla-carousel <c>align</c> option, reduced to the three values the shadcn/ui examples use:
/// which edge of a slide meets the corresponding edge of the viewport when the carousel rests.
/// </summary>
public enum CarouselAlign
{
    /// <summary><c>start</c> (the shadcn default): the slide's inline-start edge meets the viewport's.</summary>
    Start,

    /// <summary><c>center</c>: the slide is centred in the viewport.</summary>
    Center,

    /// <summary><c>end</c>: the slide's inline-end edge meets the viewport's.</summary>
    End,
}

/// <summary>
/// The embla-carousel <c>containScroll</c> option: what happens to snap points that a partial
/// viewport cannot align at the first/last slide.
/// </summary>
public enum CarouselContainScroll
{
    /// <summary>
    /// <c>trimSnaps</c> (the embla default): snap points that clamp to the same scroll offset are
    /// trimmed, so <see cref="Carousel.ScrollSnaps"/> reports one snap per reachable stop.
    /// </summary>
    TrimSnaps,

    /// <summary><c>keepSnaps</c>: every slide keeps its snap point, even when two share an offset.</summary>
    KeepSnaps,
}

/// <summary>
/// The class tokens of the Carousel family for the <c>nova</c> style. The strings are copied
/// verbatim from <c>registry/bases/radix/ui/carousel.tsx</c>; the only addition is the scroll-snap
/// alignment on the item, which replaces embla's transform.
/// </summary>
/// <remarks>
/// embla positions the track with a transform, so the item's <c>align</c> option never appears in
/// the markup. The port scrolls the viewport natively, so the same choice is expressed with the
/// Tailwind snap utilities (<c>snap-start</c>/<c>snap-center</c>/<c>snap-end</c>). They are the
/// no-embla equivalent of the <c>align</c> option and the alignment half of CSS scroll snapping:
/// the module already aligns every programmatic scroll exactly, and the utilities make the browser
/// agree whenever the viewport itself has a <c>scroll-snap-type</c> rule. With <c>dragFree</c> the
/// alignment is dropped, because embla's drag-free mode never snaps either.
/// </remarks>
public static class CarouselVariants
{
    /// <summary>The root list: shadcn/ui renders just <c>relative</c> (the arrows are positioned against it).</summary>
    public const string Root = "relative";

    /// <summary>The scroll container; the JS module scrolls this element.</summary>
    public const string Viewport = "overflow-hidden";

    /// <summary>The variant-independent item classes.</summary>
    public const string ItemBase = "min-w-0 shrink-0 grow-0 basis-full";

    /// <summary>The inner flex track for <paramref name="orientation"/>.</summary>
    public static string Content(ShadcnOrientation orientation) =>
        orientation == ShadcnOrientation.Vertical ? "flex -mt-4 flex-col" : "flex -ml-4";

    /// <summary>The full item class list for the orientation and snap alignment.</summary>
    public static string Item(ShadcnOrientation orientation, CarouselAlign align, bool snap = true) => Cn.Join(
        ItemBase,
        orientation == ShadcnOrientation.Vertical ? "pt-4" : "pl-4",
        snap ? Snap(align) : null)!;

    /// <summary>The Tailwind snap utility matching <paramref name="align"/>.</summary>
    public static string Snap(CarouselAlign align) => align switch
    {
        CarouselAlign.Center => "snap-center",
        CarouselAlign.End => "snap-end",
        _ => "snap-start",
    };

    /// <summary><c>CarouselContainScroll</c> → the embla <c>containScroll</c> value the module expects.</summary>
    public static string ToDataValue(this CarouselContainScroll value) =>
        value == CarouselContainScroll.KeepSnaps ? "keepSnaps" : "trimSnaps";

    /// <summary>The previous-button class list for <paramref name="orientation"/>.</summary>
    public static string Previous(ShadcnOrientation orientation) => Cn.Join(
        "cn-carousel-previous absolute touch-manipulation",
        orientation == ShadcnOrientation.Vertical
            ? "-top-12 left-1/2 -translate-x-1/2 rotate-90"
            : "inset-y-0 -left-12 my-auto")!;

    /// <summary>The next-button class list for <paramref name="orientation"/>.</summary>
    public static string Next(ShadcnOrientation orientation) => Cn.Join(
        "cn-carousel-next absolute touch-manipulation",
        orientation == ShadcnOrientation.Vertical
            ? "-bottom-12 left-1/2 -translate-x-1/2 rotate-90"
            : "inset-y-0 -right-12 my-auto")!;

    /// <summary><c>CarouselAlign</c> → the embla <c>align</c> value the JS module expects.</summary>
    public static string ToDataValue(this CarouselAlign value) => value switch
    {
        CarouselAlign.Center => "center",
        CarouselAlign.End => "end",
        _ => "start",
    };
}
