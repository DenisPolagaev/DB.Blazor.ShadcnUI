namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>Attachment</c> <c>state</c> prop.</summary>
public enum AttachmentState
{
    /// <summary><c>idle</c></summary>
    Idle,
    /// <summary><c>uploading</c></summary>
    Uploading,
    /// <summary><c>processing</c></summary>
    Processing,
    /// <summary><c>error</c></summary>
    Error,
    /// <summary><c>done</c></summary>
    Done,
}

/// <summary>shadcn/ui <c>attachmentVariants.size</c>.</summary>
public enum AttachmentSize
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>sm</c></summary>
    Sm,
    /// <summary><c>xs</c></summary>
    Xs,
}

/// <summary>shadcn/ui <c>attachmentMediaVariants.variant</c>.</summary>
public enum AttachmentMediaVariant
{
    /// <summary><c>icon</c></summary>
    Icon,
    /// <summary><c>image</c></summary>
    Image,
}

/// <summary>The C# port of <c>attachmentVariants</c> from the <c>nova</c> style's <c>attachment.tsx</c>.</summary>
public static class AttachmentVariants
{
    /// <summary>The variant-independent class list.</summary>
    public const string Base =
        "cn-attachment group/attachment relative flex max-w-full min-w-0 shrink-0 flex-wrap border bg-card " +
        "text-card-foreground transition-colors has-[>a,>button]:hover:bg-muted/50 " +
        "data-[state=error]:border-destructive/30 data-[state=idle]:border-dashed";

    /// <summary>Classes for <paramref name="size"/>.</summary>
    public static string Size(AttachmentSize size) => size switch
    {
        AttachmentSize.Sm => "cn-attachment-size-sm",
        AttachmentSize.Xs => "cn-attachment-size-xs",
        _ => "cn-attachment-size-default",
    };

    /// <summary>Classes for <paramref name="orientation"/>.</summary>
    public static string Orientation(ShadcnOrientation orientation) =>
        orientation == ShadcnOrientation.Vertical
            ? "cn-attachment-orientation-vertical flex-col"
            : "cn-attachment-orientation-horizontal items-center";

    /// <summary><c>attachmentVariants({ size, orientation })</c>.</summary>
    /// <remarks>The class lists are precomputed; the property is read on every render.</remarks>
    public static string Get(
        AttachmentSize size = AttachmentSize.Default,
        ShadcnOrientation orientation = ShadcnOrientation.Horizontal)
    {
        var table = Classes;
        return table[VariantTable.Index((int)size, table.GetLength(0)),
                     VariantTable.Index((int)orientation, table.GetLength(1))];
    }

    private static readonly string[,] Classes = VariantTable.Create<AttachmentSize, ShadcnOrientation>(
        static (size, orientation) => Cn.Join(Base, Size(size), Orientation(orientation))!);
}

/// <summary>The C# port of <c>attachmentMediaVariants</c> for the <c>nova</c> style.</summary>
public static class AttachmentMediaVariants
{
    /// <summary>The variant-independent class list.</summary>
    public const string Base =
        "cn-attachment-media relative flex aspect-square shrink-0 items-center justify-center overflow-hidden " +
        "group-data-[state=error]/attachment:bg-destructive/10 group-data-[state=error]/attachment:text-destructive " +
        "[&_svg]:pointer-events-none";

    /// <summary>Classes for <paramref name="variant"/>.</summary>
    public static string Variant(AttachmentMediaVariant variant) => variant switch
    {
        AttachmentMediaVariant.Image =>
            "cn-attachment-media-variant-image *:[img]:aspect-square *:[img]:w-full *:[img]:object-cover",
        _ => "cn-attachment-media-variant-icon",
    };

    /// <summary><c>attachmentMediaVariants({ variant })</c>.</summary>
    /// <remarks>The class lists are precomputed; the property is read on every render.</remarks>
    public static string Get(AttachmentMediaVariant variant = AttachmentMediaVariant.Icon)
    {
        var table = Classes;
        return table[VariantTable.Index((int)variant, table.Length)];
    }

    private static readonly string[] Classes = VariantTable.Create<AttachmentMediaVariant>(
        static variant => Cn.Join(Base, Variant(variant))!);
}
