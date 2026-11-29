namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The C# port of <c>alertVariants</c> from the <c>nova</c> style's <c>alert.tsx</c>.</summary>
public static class AlertVariants
{
    /// <summary>The variant-independent class list.</summary>
    public const string Base = "cn-alert group/alert relative w-full";

    /// <summary>Classes for <paramref name="variant"/>.</summary>
    public static string Variant(AlertVariant variant) => variant == AlertVariant.Destructive
        ? "cn-alert-variant-destructive"
        : "cn-alert-variant-default";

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
