namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The C# port of <c>alertVariants</c> from the <c>nova</c> style's <c>alert.tsx</c>.</summary>
public static class AlertVariants
{
    /// <summary>The variant-independent class list.</summary>
    public const string Base = "cn-alert group/alert relative w-full";

    /// <summary>The utility layer of <c>banner</c>: full width, square corners, no side borders.</summary>
    private const string BannerClasses = "cn-alert-variant-banner w-full rounded-none border-x-0";

    /// <summary>Classes for <paramref name="variant"/>.</summary>
    /// <remarks>
    /// <c>banner</c> (diceui) has no preset of its own: it keeps the <c>cn-alert</c> structure and
    /// buys the edge-to-edge strip from utilities, so the stylesheet needs no banner rule.
    /// </remarks>
    public static string Variant(AlertVariant variant) => variant switch
    {
        AlertVariant.Destructive => "cn-alert-variant-destructive",
        AlertVariant.Banner => BannerClasses,
        _ => "cn-alert-variant-default",
    };

    /// <summary><c>alertVariants({ variant })</c>.</summary>
    /// <remarks>The class lists are precomputed; the property is read on every render.</remarks>
    public static string Get(AlertVariant variant = AlertVariant.Default)
    {
        var table = Classes;
        return table[VariantTable.Index((int)variant, table.Length)];
    }

    private static readonly string[] Classes = VariantTable.Create<AlertVariant>(
        static variant => Cn.Join(Base, Variant(variant))!);
}
