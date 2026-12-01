using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using System.Diagnostics.CodeAnalysis;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the icon-library contract: every internal icon resolves its glyph from the library the
/// nearest <see cref="IconLibraryProvider"/> selects, and falls back to Lucide outside a provider.
/// </summary>
public class IconLibraryTests : BunitContext
{
    [Fact]
    public void Icons_DefaultToLucide()
    {
        var cut = Render<ChevronDownIcon>();

        var svg = cut.Find("svg");
        Assert.Equal("0 0 24 24", svg.GetAttribute("viewBox"));
        Assert.Contains("m6 9 6 6 6-6", svg.InnerHtml);
    }

    [Fact]
    public void Icons_RenderTheUpstreamViewportAndClasses()
    {
        // lucide-react: width/height 24 and `lucide lucide-<name>` on every icon.
        var svg = Render<XIcon>().Find("svg");

        Assert.Equal("24", svg.GetAttribute("width"));
        Assert.Equal("24", svg.GetAttribute("height"));
        Assert.Equal("lucide lucide-x", svg.GetAttribute("class"));
    }

    [Fact]
    public void SizeAndClassMergeWithTheLibraryDefaults()
    {
        var cut = Render<XIcon>(parameters => parameters
            .Add(p => p.Class, "size-4")
            .Add(p => p.Size, "1em"));

        var svg = cut.Find("svg");
        Assert.Equal("1em", svg.GetAttribute("width"));
        Assert.Equal("1em", svg.GetAttribute("height"));
        Assert.Equal("lucide lucide-x size-4", svg.GetAttribute("class"));
    }

    [Fact]
    public void Provider_SwitchesTheDefaultSizeAndClassName()
    {
        var tabler = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Library, ShadcnIconLibrary.Tabler)
            .AddChildContent<ChevronDownIcon>()).Find("svg");
        Assert.Equal("24", tabler.GetAttribute("width"));
        Assert.Equal("tabler-icon tabler-icon-chevron-down", tabler.GetAttribute("class"));

        var phosphor = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Library, ShadcnIconLibrary.Phosphor)
            .AddChildContent<ChevronDownIcon>()).Find("svg");
        Assert.Equal("1em", phosphor.GetAttribute("width"));
        Assert.Null(phosphor.GetAttribute("class"));

        var remixicon = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Library, ShadcnIconLibrary.Remixicon)
            .AddChildContent<ChevronDownIcon>()).Find("svg");
        Assert.Equal("24", remixicon.GetAttribute("width"));
        Assert.Equal("remixicon", remixicon.GetAttribute("class"));
    }

    [Fact]
    public void Provider_SwitchesTheGlyphSet()
    {
        var cut = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Library, ShadcnIconLibrary.Phosphor)
            .AddChildContent<ChevronDownIcon>());

        var svg = cut.Find("svg");
        Assert.Equal("0 0 256 256", svg.GetAttribute("viewBox"));
        Assert.Equal("currentColor", svg.GetAttribute("fill"));
        Assert.Null(svg.GetAttribute("stroke"));
    }

    [Fact]
    public void Provider_InheritsTheParentLibrary()
    {
        var cut = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Library, ShadcnIconLibrary.Tabler)
            .AddChildContent(outer =>
            {
                outer.OpenComponent<IconLibraryProvider>(0);
                outer.AddAttribute(1, "ChildContent", (RenderFragment)(inner =>
                {
                    inner.OpenComponent<ChevronDownIcon>(0);
                    inner.CloseComponent();
                }));
                outer.CloseComponent();
            }));

        Assert.Contains("M6 9l6 6l6 -6", cut.Find("svg").InnerHtml);
    }

    [Fact]
    public void EveryLibraryRendersTheGlyph()
    {
        foreach (var library in Enum.GetValues<ShadcnIconLibrary>())
        {
            foreach (var glyph in Enum.GetValues<ShadcnGlyph>())
            {
                var data = ShadcnIconData.Get(library, glyph);
                Assert.False(string.IsNullOrWhiteSpace(data.Markup), $"{library}/{glyph}");
                Assert.False(string.IsNullOrWhiteSpace(data.ViewBox), $"{library}/{glyph}");
            }
        }
    }

    [Fact]
    public void EveryLibraryUsesTheUpstreamStrokeAndFillDefaults()
    {
        // shadcn/ui renders the stroke sets at stroke-width 2 (Hugeicons included: its usage
        // template is `<HugeiconsIcon icon={ICON} strokeWidth={2} />`), while Phosphor and
        // Remixicon are filled glyphs with no stroke.
        foreach (var library in new[]
        {
            ShadcnIconLibrary.Lucide,
            ShadcnIconLibrary.Tabler,
            ShadcnIconLibrary.Hugeicons,
        })
        {
            Assert.Equal("2", ShadcnIconData.Get(library, ShadcnGlyph.Check).StrokeWidth);
        }

        // HugeiconsIcon does not put the cap/join defaults on the <svg>; every glyph carries its
        // own linecap/linejoin attributes.
        var hugeicons = ShadcnIconData.Get(ShadcnIconLibrary.Hugeicons, ShadcnGlyph.Check);
        Assert.Null(hugeicons.StrokeLineCap);
        Assert.Null(hugeicons.StrokeLineJoin);

        foreach (var library in new[] { ShadcnIconLibrary.Phosphor, ShadcnIconLibrary.Remixicon })
        {
            Assert.Null(ShadcnIconData.Get(library, ShadcnGlyph.Check).StrokeWidth);
            Assert.Equal("currentColor", ShadcnIconData.Get(library, ShadcnGlyph.Check).Fill);
        }
    }

    [Fact]
    public void Icons_RenderAGlyphByName()
    {
        var svg = Render<ShadcnIcon>(parameters => parameters.Add(p => p.Name, "chevron-down")).Find("svg");

        Assert.Equal("0 0 24 24", svg.GetAttribute("viewBox"));
        Assert.Equal("lucide lucide-chevron-down", svg.GetAttribute("class"));
        Assert.Contains("m6 9 6 6 6-6", svg.InnerHtml);
    }

    [Fact]
    public void Icons_ResolveTheCSharpSlotNameToo()
    {
        var svg = Render<ShadcnIcon>(parameters => parameters.Add(p => p.Name, "ChevronDown")).Find("svg");

        Assert.Contains("m6 9 6 6 6-6", svg.InnerHtml);
    }

    [Fact]
    public void Icons_RenderAnEmptyGlyphForAnUnknownName()
    {
        var svg = Render<ShadcnIcon>(parameters => parameters.Add(p => p.Name, "not-a-glyph")).Find("svg");

        Assert.Equal(string.Empty, svg.InnerHtml);
        Assert.Equal("24", svg.GetAttribute("width"));
    }

    [Fact]
    public void Provider_RendersACustomIconSet()
    {
        var cut = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Set, TestIconSet.Instance)
            .AddChildContent<CheckIcon>());

        var svg = cut.Find("svg");
        Assert.Equal("0 0 16 16", svg.GetAttribute("viewBox"));
        Assert.Equal("currentColor", svg.GetAttribute("fill"));
        Assert.Equal("test-icon", svg.GetAttribute("class"));
        Assert.Equal("16", svg.GetAttribute("width"));
    }

    [Fact]
    public void Provider_RendersANamedGlyphFromACustomIconSet()
    {
        var cut = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Set, TestIconSet.Instance)
            .AddChildContent(child =>
            {
                child.OpenComponent<ShadcnIcon>(0);
                child.AddAttribute(1, "Name", "check");
                child.CloseComponent();
            }));

        var svg = cut.Find("svg");
        Assert.Equal("0 0 16 16", svg.GetAttribute("viewBox"));
    }

    [Fact]
    public void Provider_FallsBackToLucideForAGlyphTheCustomSetLacks()
    {
        var svg = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Set, TestIconSet.Instance)
            .AddChildContent<ChevronDownIcon>()).Find("svg");

        Assert.Equal("0 0 24 24", svg.GetAttribute("viewBox"));
        Assert.Equal("lucide lucide-chevron-down", svg.GetAttribute("class"));
        Assert.Contains("m6 9 6 6 6-6", svg.InnerHtml);
    }

    [Fact]
    public void Provider_PrefersTheSetOverTheLibrary()
    {
        var svg = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Set, TestIconSet.Instance)
            .Add(p => p.Library, ShadcnIconLibrary.Tabler)
            .AddChildContent<CheckIcon>()).Find("svg");

        Assert.Equal("0 0 16 16", svg.GetAttribute("viewBox"));
        Assert.Equal("test-icon", svg.GetAttribute("class"));
    }

    [Fact]
    public void Provider_InheritsTheParentSet()
    {
        var cut = Render<IconLibraryProvider>(parameters => parameters
            .Add(p => p.Set, TestIconSet.Instance)
            .AddChildContent(outer =>
            {
                outer.OpenComponent<IconLibraryProvider>(0);
                outer.AddAttribute(1, "ChildContent", (RenderFragment)(inner =>
                {
                    inner.OpenComponent<CheckIcon>(0);
                    inner.CloseComponent();
                }));
                outer.CloseComponent();
            }));

        Assert.Equal("0 0 16 16", cut.Find("svg").GetAttribute("viewBox"));
    }

    [Fact]
    public void BuiltInSets_ExposeTheLibraryNameAndData()
    {
        foreach (var library in Enum.GetValues<ShadcnIconLibrary>())
        {
            var set = ShadcnBuiltInIconSet.For(library);

            Assert.Equal(library, set.Library);
            Assert.Equal(library.ToString().ToLowerInvariant(), set.Name);
            Assert.Equal(ShadcnIconData.DefaultSize(library), set.DefaultSize);
            Assert.True(set.TryGet("chevron-down", out var data));
            Assert.Equal(ShadcnIconData.Get(library, ShadcnGlyph.ChevronDown), data);
        }

        Assert.False(ShadcnBuiltInIconSet.Lucide.TryGet("not-a-glyph", out _));
    }

    /// <summary>
    /// A consumer-style set: its own viewport, its own class name and a single slot. It pins the
    /// contract that a provider swaps the whole glyph source without touching the built-in libraries.
    /// </summary>
    private sealed class TestIconSet : IShadcnIconSet
    {
        public static readonly TestIconSet Instance = new();

        public string Name => "test";

        public string DefaultSize => "16";

        public string? GetClassName(string glyph) => glyph == "check" ? "test-icon" : null;

        public bool TryGet(string glyph, [NotNullWhen(true)] out ShadcnGlyphData? data)
        {
            data = glyph == "check"
                ? new ShadcnGlyphData("0 0 16 16", "currentColor", null, null, null, null, "<path d=\"M2 2h12v12H2z\" />")
                : null;
            return data is not null;
        }
    }
}
