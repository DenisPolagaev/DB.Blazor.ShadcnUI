namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The C# port of <c>buttonGroupVariants</c> from the <c>nova</c> style's <c>button-group.tsx</c>.</summary>
public static class ButtonGroupVariants
{
    /// <summary>The orientation-independent class list.</summary>
    public const string Base =
        "cn-button-group group/button-group flex w-fit items-stretch *:focus-visible:relative " +
        "*:focus-visible:z-10 [&>[data-slot=select-trigger]:not([class*='w-'])]:w-fit [&>input]:flex-1";

    /// <summary>Classes for <paramref name="orientation"/>.</summary>
    /// <remarks>
    /// A renderless trigger in the port wraps its control in a <c>contents</c> box (upstream's
    /// <c>asChild</c> merges the props into the child). The extra <c>[&amp;&gt;.contents…]</c>
    /// selectors apply the same adjacency rules to the control inside that box.
    /// </remarks>
    /// <remarks>
    /// The right/bottom edge rule only looks at a following real segment: closed floating content
    /// renders its stable portal host as a trailing sibling (of every menu/popover/select content)
    /// and that empty host must not make the last trigger look like a middle segment.
    /// </remarks>
    public static string Orientation(ShadcnOrientation orientation) =>
        orientation == ShadcnOrientation.Vertical
            ? "cn-button-group-orientation-vertical flex-col [&>*:not(:first-child)]:rounded-t-none " +
              "[&>*:not(:first-child)]:border-t-0 [&>*:not(:last-child)]:rounded-b-none " +
              "[&>.contents:not(:first-child)>*]:rounded-t-none [&>.contents:not(:first-child)>*]:border-t-0 " +
              "[&>.contents:has(~[data-slot]:not([data-slot$='portal-host']))>*]:rounded-b-none"
            : "cn-button-group-orientation-horizontal [&>*:not(:first-child)]:rounded-l-none " +
              "[&>*:not(:first-child)]:border-l-0 [&>*:not(:last-child)]:rounded-r-none " +
              "[&>.contents:not(:first-child)>*]:rounded-l-none [&>.contents:not(:first-child)>*]:border-l-0 " +
              "[&>.contents:has(~[data-slot]:not([data-slot$='portal-host']))>*]:rounded-r-none";

    /// <summary><c>buttonGroupVariants({ orientation })</c>.</summary>
    /// <remarks>The class lists are precomputed; the property is read on every render.</remarks>
    public static string Get(ShadcnOrientation orientation = ShadcnOrientation.Horizontal)
    {
        var table = Classes;
        return table[VariantTable.Index((int)orientation, table.Length)];
    }

    private static readonly string[] Classes = VariantTable.Create<ShadcnOrientation>(
        static orientation => Cn.Join(Base, Orientation(orientation))!);
}
