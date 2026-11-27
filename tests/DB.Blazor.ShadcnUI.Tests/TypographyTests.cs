using DB.Blazor.ShadcnUI;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The executable record of the Typography contract. shadcn/ui ships no typography components —
/// the <c>typography-*</c> examples only demonstrate utility classes — so the literal class list of
/// every example is pinned here. A mismatch means the port no longer renders what the
/// <c>radix-nova</c> docs page shows.
/// </summary>
public class TypographyTests
{
    [Theory]
    [InlineData("scroll-m-20 text-center text-4xl font-extrabold tracking-tight text-balance", TypographyVariants.H1)]
    [InlineData("scroll-m-20 border-b pb-2 text-3xl font-semibold tracking-tight first:mt-0", TypographyVariants.H2)]
    [InlineData("scroll-m-20 text-2xl font-semibold tracking-tight", TypographyVariants.H3)]
    [InlineData("scroll-m-20 text-xl font-semibold tracking-tight", TypographyVariants.H4)]
    [InlineData("leading-7 [&:not(:first-child)]:mt-6", TypographyVariants.P)]
    [InlineData("mt-6 border-l-2 pl-6 italic", TypographyVariants.Blockquote)]
    [InlineData("my-6 w-full overflow-y-auto", TypographyVariants.TableWrapper)]
    [InlineData("w-full", TypographyVariants.Table)]
    [InlineData("m-0 border-t p-0 even:bg-muted", TypographyVariants.TableHeadRow)]
    [InlineData(
        "border px-4 py-2 text-left font-bold [&[align=center]]:text-center [&[align=right]]:text-right",
        TypographyVariants.TableHead)]
    [InlineData(
        "border px-4 py-2 text-left [&[align=center]]:text-center [&[align=right]]:text-right",
        TypographyVariants.TableCell)]
    [InlineData("my-6 ml-6 list-disc [&>li]:mt-2", TypographyVariants.List)]
    [InlineData(
        "relative rounded bg-muted px-[0.3rem] py-[0.2rem] font-mono text-sm font-semibold",
        TypographyVariants.InlineCode)]
    [InlineData("text-xl text-muted-foreground", TypographyVariants.Lead)]
    [InlineData("text-lg font-semibold", TypographyVariants.Large)]
    [InlineData("text-sm leading-none font-medium", TypographyVariants.Small)]
    [InlineData("text-sm text-muted-foreground", TypographyVariants.Muted)]
    public void Constant_EqualsTheUpstreamExampleLiteral(string expected, string actual) =>
        Assert.Equal(expected, actual);

    [Fact]
    public void TableRow_EqualsTheUpstreamExampleLiteral() =>
        // TableRow and TableHeadRow are the same literal; a duplicate InlineData row is an error
        // (xUnit1025), so the body row is pinned by its own fact.
        Assert.Equal("m-0 border-t p-0 even:bg-muted", TypographyVariants.TableRow);

    [Fact]
    public void Constants_ContainTheirCoreUtilities()
    {
        AssertContains(TypographyVariants.H1, "scroll-m-20", "text-4xl", "font-extrabold", "tracking-tight", "text-balance");
        AssertContains(TypographyVariants.H2, "scroll-m-20", "border-b", "pb-2", "text-3xl", "font-semibold", "first:mt-0");
        AssertContains(TypographyVariants.H3, "scroll-m-20", "text-2xl", "font-semibold", "tracking-tight");
        AssertContains(TypographyVariants.H4, "scroll-m-20", "text-xl", "font-semibold", "tracking-tight");
        AssertContains(TypographyVariants.P, "leading-7", "[&:not(:first-child)]:mt-6");
        AssertContains(TypographyVariants.Lead, "text-xl", "text-muted-foreground");
        AssertContains(TypographyVariants.Large, "text-lg", "font-semibold");
        AssertContains(TypographyVariants.Small, "text-sm", "leading-none", "font-medium");
        AssertContains(TypographyVariants.Muted, "text-sm", "text-muted-foreground");
        AssertContains(TypographyVariants.TableWrapper, "my-6", "w-full", "overflow-y-auto");
        AssertContains(TypographyVariants.TableHeadRow, "m-0", "border-t", "p-0", "even:bg-muted");
        AssertContains(TypographyVariants.TableRow, "m-0", "border-t", "p-0", "even:bg-muted");
    }

    [Fact]
    public void H1_KeepsTheCenteredStandalonePreview()
    {
        // typography-h1.tsx centers the heading in its preview frame; the composed demo does not.
        // Keeping the class verbatim is the contract, and text-center is overridable through Cn.Merge.
        Assert.Contains("text-center", Tokens(TypographyVariants.H1));
        Assert.Equal(
            "scroll-m-20 text-4xl font-extrabold tracking-tight text-balance text-left",
            Cn.Merge(TypographyVariants.H1, "text-left"));
    }

    [Fact]
    public void Blockquote_IsTheBorderedItalicQuote() =>
        Assert.Equal("mt-6 border-l-2 pl-6 italic", TypographyVariants.Blockquote);

    [Fact]
    public void List_IsDiscWithSpacedItems() =>
        Assert.Equal("my-6 ml-6 list-disc [&>li]:mt-2", TypographyVariants.List);

    [Fact]
    public void InlineCode_KeepsTheRelativeRoundedMutedChain()
    {
        var tokens = Tokens(TypographyVariants.InlineCode);
        Assert.Equal(8, tokens.Length);
        Assert.Equal("relative", tokens[0]);
        Assert.Equal("rounded", tokens[1]);
        Assert.Equal("bg-muted", tokens[2]);
        Assert.Equal("px-[0.3rem]", tokens[3]);
        Assert.Equal("py-[0.2rem]", tokens[4]);
        Assert.Equal("font-mono", tokens[5]);
        Assert.Equal("text-sm", tokens[6]);
        Assert.Equal("font-semibold", tokens[7]);
    }

    [Fact]
    public void TableCell_FollowsTheAlignAttribute()
    {
        // [&[align=center]]:text-center / [&[align=right]]:text-right are what make <td align="…"> work.
        Assert.Contains("[&[align=center]]:text-center", Tokens(TypographyVariants.TableCell));
        Assert.Contains("[&[align=right]]:text-right", Tokens(TypographyVariants.TableCell));
        Assert.DoesNotContain("font-bold", Tokens(TypographyVariants.TableCell));
        Assert.Contains("font-bold", Tokens(TypographyVariants.TableHead));
    }

    [Fact]
    public void TableCell_CanBeFlippedForRtlThroughCnMerge()
    {
        // RTL itself is the platform's dir attribute; the only directional utility is text-left.
        var rtlCell = Cn.Merge(TypographyVariants.TableCell, "text-right");
        Assert.NotNull(rtlCell);
        Assert.DoesNotContain("text-left", Tokens(rtlCell!));
        Assert.Contains("text-right", Tokens(rtlCell!));
    }

    [Fact]
    public void NoTypographyClassListUsesACnToken()
    {
        // Upstream ships no typography cn tokens; a cn-* prefix would silently drop the utility.
        string[] all =
        [
            TypographyVariants.H1, TypographyVariants.H2, TypographyVariants.H3, TypographyVariants.H4,
            TypographyVariants.P, TypographyVariants.Blockquote, TypographyVariants.TableWrapper,
            TypographyVariants.Table, TypographyVariants.TableHeadRow, TypographyVariants.TableHead,
            TypographyVariants.TableRow, TypographyVariants.TableCell, TypographyVariants.List,
            TypographyVariants.InlineCode, TypographyVariants.Lead, TypographyVariants.Large,
            TypographyVariants.Small, TypographyVariants.Muted,
        ];

        Assert.All(all, classes =>
        {
            Assert.False(string.IsNullOrWhiteSpace(classes));
            Assert.Equal(classes, classes.Trim());
            Assert.DoesNotContain("  ", classes);
            Assert.All(Tokens(classes), token =>
                Assert.False(token.StartsWith("cn-", StringComparison.Ordinal), $"cn token: {token}"));
        });
    }

    private static void AssertContains(string classes, params string[] utilities) =>
        Assert.All(utilities, utility => Assert.Contains(utility, Tokens(classes)));

    private static string[] Tokens(string classes) =>
        classes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
