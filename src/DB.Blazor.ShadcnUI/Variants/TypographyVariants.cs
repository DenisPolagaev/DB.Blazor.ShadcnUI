namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The shadcn/ui <c>Typography</c> page as class strings.
/// </summary>
/// <remarks>
/// <para>
/// Upstream ships <em>no</em> typography styles and no components: "We do not ship any typography
/// styles by default. This page is an example of how you can use utility classes to style your
/// text." The class lists below are copied verbatim from the <c>radix-nova</c> examples
/// (<c>typography-h1.tsx</c> … <c>typography-muted.tsx</c>), so a page composes them with plain
/// markup instead of re-typing Tailwind lists:
/// <code>&lt;h1 class="@TypographyVariants.H1"&gt;Taxing Laughter&lt;/h1&gt;</code>
/// </para>
/// <para>
/// There are deliberately no Razor components here — upstream has none either, so the elements stay
/// native (<c>&lt;h1&gt;</c>, <c>&lt;p&gt;</c>, <c>&lt;blockquote&gt;</c>, <c>&lt;table&gt;</c>,
/// <c>&lt;ul&gt;</c>, <c>&lt;code&gt;</c>, <c>&lt;small&gt;</c>) and only the class list is shared.
/// </para>
/// <para>
/// RTL needs no extra classes: set <c>dir="rtl"</c> on the container, exactly like upstream's
/// <c>typography-rtl</c> preview. The only directional utility in these lists is <c>text-left</c>
/// on the table cells; it is kept verbatim (upstream also swaps it nowhere), and a host that wants
/// the other edge merges it away through <c>Cn.Merge(TypographyVariants.TableCell, "text-right")</c>.
/// </para>
/// <para>
/// These are plain Tailwind utilities, not <c>cn-*</c> design tokens: upstream has no typography
/// <c>cn</c> tokens, and the absence of a prefix <em>is</em> the contract.
/// </para>
/// </remarks>
public static class TypographyVariants
{
    /// <summary><c>h1</c> — the standalone <c>typography-h1</c> example, centered in its preview.</summary>
    public const string H1 = "scroll-m-20 text-center text-4xl font-extrabold tracking-tight text-balance";

    /// <summary><c>h2</c> — section heading with a bottom rule.</summary>
    public const string H2 = "scroll-m-20 border-b pb-2 text-3xl font-semibold tracking-tight first:mt-0";

    /// <summary><c>h3</c> — subsection heading.</summary>
    public const string H3 = "scroll-m-20 text-2xl font-semibold tracking-tight";

    /// <summary><c>h4</c> — minor heading.</summary>
    public const string H4 = "scroll-m-20 text-xl font-semibold tracking-tight";

    /// <summary><c>p</c> — body copy, spaced from its preceding sibling.</summary>
    public const string P = "leading-7 [&:not(:first-child)]:mt-6";

    /// <summary><c>blockquote</c> — quoted passage with a left rule.</summary>
    public const string Blockquote = "mt-6 border-l-2 pl-6 italic";

    /// <summary>The scrolling <c>div</c> that wraps the table.</summary>
    public const string TableWrapper = "my-6 w-full overflow-y-auto";

    /// <summary>The <c>table</c> element. Upstream gives <c>tbody</c> no class, so it has no constant.</summary>
    public const string Table = "w-full";

    /// <summary><c>tr</c> inside <c>thead</c>.</summary>
    public const string TableHeadRow = "m-0 border-t p-0 even:bg-muted";

    /// <summary><c>th</c>; keeps <c>font-bold</c> on top of the shared cell classes.</summary>
    public const string TableHead =
        "border px-4 py-2 text-left font-bold [&[align=center]]:text-center [&[align=right]]:text-right";

    /// <summary><c>tr</c> inside <c>tbody</c> — the same list as <see cref="TableHeadRow"/>.</summary>
    public const string TableRow = "m-0 border-t p-0 even:bg-muted";

    /// <summary><c>td</c>; follows the cell's <c>align</c> attribute.</summary>
    public const string TableCell =
        "border px-4 py-2 text-left [&[align=center]]:text-center [&[align=right]]:text-right";

    /// <summary><c>ul</c> — disc bullets with spacing between the items.</summary>
    public const string List = "my-6 ml-6 list-disc [&>li]:mt-2";

    /// <summary><c>code</c> used inline in prose.</summary>
    public const string InlineCode =
        "relative rounded bg-muted px-[0.3rem] py-[0.2rem] font-mono text-sm font-semibold";

    /// <summary>Lead paragraph — the larger intro copy above a section.</summary>
    public const string Lead = "text-xl text-muted-foreground";

    /// <summary>Large emphasis text, used on a <c>div</c> or <c>span</c> rather than a paragraph.</summary>
    public const string Large = "text-lg font-semibold";

    /// <summary><c>small</c> — inline auxiliary text.</summary>
    public const string Small = "text-sm leading-none font-medium";

    /// <summary>Muted paragraph — help text and secondary copy.</summary>
    public const string Muted = "text-sm text-muted-foreground";
}
