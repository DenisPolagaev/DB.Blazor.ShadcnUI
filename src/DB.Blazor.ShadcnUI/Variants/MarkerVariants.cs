namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>markerVariants.variant</c>.</summary>
public enum MarkerVariant
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>separator</c></summary>
    Separator,
    /// <summary><c>border</c></summary>
    Border,
}

/// <summary>The C# port of <c>markerVariants</c> from the <c>nova</c> style's <c>marker.tsx</c>.</summary>
public static class MarkerVariants
{
    /// <summary>The variant-independent class list.</summary>
    public const string Base = "cn-marker group/marker relative flex w-full items-center";

    /// <summary>Classes for <paramref name="variant"/>.</summary>
    public static string Variant(MarkerVariant variant) => variant switch
    {
        MarkerVariant.Separator => "cn-marker-variant-separator",
        MarkerVariant.Border => "cn-marker-variant-border",
        _ => "cn-marker-variant-default",
    };

    /// <summary><c>markerVariants({ variant })</c>.</summary>
    /// <remarks>The class lists are precomputed; the property is read on every render.</remarks>
    public static string Get(MarkerVariant variant = MarkerVariant.Default)
    {
        var table = Classes;
        return table[VariantTable.Index((int)variant, table.Length)];
    }

    private static readonly string[] Classes = VariantTable.Create<MarkerVariant>(
        static variant => Cn.Join(Base, Variant(variant))!);
}

/// <summary>Maps the Marker enums onto the exact strings shadcn/ui renders into <c>data-*</c> attributes.</summary>
public static class MarkerNames
{
    /// <summary><c>MarkerVariant</c> → <c>data-variant</c>.</summary>
    public static string ToDataValue(this MarkerVariant value) => value switch
    {
        MarkerVariant.Separator => "separator",
        MarkerVariant.Border => "border",
        _ => "default",
    };
}
