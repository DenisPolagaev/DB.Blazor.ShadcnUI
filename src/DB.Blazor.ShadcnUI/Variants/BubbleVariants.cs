namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>bubbleVariants.variant</c>.</summary>
public enum BubbleVariant
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>secondary</c></summary>
    Secondary,
    /// <summary><c>muted</c></summary>
    Muted,
    /// <summary><c>tinted</c></summary>
    Tinted,
    /// <summary><c>outline</c></summary>
    Outline,
    /// <summary><c>ghost</c></summary>
    Ghost,
    /// <summary><c>destructive</c></summary>
    Destructive,
}

/// <summary>shadcn/ui <c>Bubble.align</c>.</summary>
public enum BubbleAlign
{
    /// <summary><c>start</c></summary>
    Start,
    /// <summary><c>end</c></summary>
    End,
}

/// <summary>shadcn/ui <c>bubbleReactionsVariants.side</c>.</summary>
public enum BubbleSide
{
    /// <summary><c>top</c></summary>
    Top,
    /// <summary><c>bottom</c></summary>
    Bottom,
}

/// <summary>The C# port of <c>bubbleVariants</c> from the <c>nova</c> style's <c>bubble.tsx</c>.</summary>
public static class BubbleVariants
{
    /// <summary>The variant-independent class list.</summary>
    public const string Base = "cn-bubble group/bubble relative flex w-fit min-w-0 flex-col";

    /// <summary>Classes for <paramref name="variant"/>.</summary>
    public static string Variant(BubbleVariant variant) => variant switch
    {
        BubbleVariant.Secondary => "cn-bubble-variant-secondary",
        BubbleVariant.Muted => "cn-bubble-variant-muted",
        BubbleVariant.Tinted => "cn-bubble-variant-tinted",
        BubbleVariant.Outline => "cn-bubble-variant-outline",
        BubbleVariant.Ghost => "cn-bubble-variant-ghost",
        BubbleVariant.Destructive => "cn-bubble-variant-destructive",
        _ => "cn-bubble-variant-default",
    };

    /// <summary><c>bubbleVariants({ variant })</c>.</summary>
    /// <remarks>The class lists are precomputed; the property is read on every render.</remarks>
    public static string Get(BubbleVariant variant = BubbleVariant.Default)
    {
        var table = Classes;
        return table[VariantTable.Index((int)variant, table.Length)];
    }

    private static readonly string[] Classes = VariantTable.Create<BubbleVariant>(
        static variant => Cn.Join(Base, Variant(variant))!);
}

/// <summary>The C# port of <c>bubbleReactionsVariants</c> from the <c>nova</c> style's <c>bubble.tsx</c>.</summary>
public static class BubbleReactionsVariants
{
    /// <summary>The side- and align-independent class list.</summary>
    public const string Base = "cn-bubble-reactions absolute z-10 flex w-fit items-center justify-center";

    /// <summary>Classes for <paramref name="side"/>.</summary>
    public static string Side(BubbleSide side) => side switch
    {
        BubbleSide.Top => "cn-bubble-reactions-side-top",
        _ => "cn-bubble-reactions-side-bottom",
    };

    /// <summary>Classes for <paramref name="align"/>.</summary>
    public static string Align(BubbleAlign align) => align switch
    {
        BubbleAlign.Start => "cn-bubble-reactions-align-start",
        _ => "cn-bubble-reactions-align-end",
    };

    /// <summary><c>bubbleReactionsVariants({ side, align })</c>.</summary>
    /// <remarks>The class lists are precomputed; the property is read on every render.</remarks>
    public static string Get(BubbleSide side = BubbleSide.Bottom, BubbleAlign align = BubbleAlign.End)
    {
        var table = Classes;
        return table[VariantTable.Index((int)side, table.GetLength(0)),
                     VariantTable.Index((int)align, table.GetLength(1))];
    }

    private static readonly string[,] Classes = VariantTable.Create<BubbleSide, BubbleAlign>(
        static (side, align) => Cn.Join(Base, Side(side), Align(align))!);
}

/// <summary>Maps the Bubble enums onto the exact strings shadcn/ui renders into <c>data-*</c> attributes.</summary>
public static class BubbleNames
{
    /// <summary><c>BubbleVariant</c> → <c>data-variant</c>.</summary>
    public static string ToDataValue(this BubbleVariant value) => value switch
    {
        BubbleVariant.Secondary => "secondary",
        BubbleVariant.Muted => "muted",
        BubbleVariant.Tinted => "tinted",
        BubbleVariant.Outline => "outline",
        BubbleVariant.Ghost => "ghost",
        BubbleVariant.Destructive => "destructive",
        _ => "default",
    };

    /// <summary><c>BubbleAlign</c> → <c>data-align</c>.</summary>
    public static string ToDataValue(this BubbleAlign value) => value == BubbleAlign.End ? "end" : "start";

    /// <summary><c>BubbleSide</c> → <c>data-side</c>.</summary>
    public static string ToDataValue(this BubbleSide value) => value == BubbleSide.Top ? "top" : "bottom";
}
