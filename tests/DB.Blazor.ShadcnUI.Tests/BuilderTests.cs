using Bunit;
using DB.Blazor.ShadcnUI.Blocks;
using DB.Blazor.ShadcnUI.Builder;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The page builder contract: the catalog describes real parameters, a document round-trips through
/// JSON, components nest, partial docs fall back to the defaults, and every shipped node renders.
/// </summary>
public class BuilderTests : BunitContext
{
    [Fact]
    public void Catalog_DescribesOnlyRealParameters()
    {
        var problems = BlockCatalog.Default.Validate();

        Assert.Empty(problems);
    }

    [Fact]
    public void Catalog_ShipsBlocksComponentsAndLayout()
    {
        var catalog = BlockCatalog.Default;

        Assert.Equal(catalog.Blocks.Count, catalog.Blocks.Select(block => block.Slug).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(catalog.Blocks, block => block.Kind == BlockKind.Block);
        Assert.Contains(catalog.Blocks, block => block.Kind == BlockKind.Component);
        Assert.Contains(catalog.Blocks, block => block.Kind == BlockKind.Layout);
        Assert.All(
            catalog.Blocks.Where(block => block.Kind == BlockKind.Layout),
            block => Assert.True(block.AcceptsChildren, block.Slug));
        Assert.All(catalog.Blocks.Where(block => block.Kind == BlockKind.Component), block => Assert.Equal(BlockKind.Component, block.Kind));
    }

    [Fact]
    public void Catalog_KnowsWhichComponentsAreContainers()
    {
        var catalog = BlockCatalog.Default;

        Assert.True(catalog.Get("component:card").AcceptsChildren);
        Assert.True(catalog.Get("component:card-content").AcceptsChildren);
        Assert.False(catalog.Get("component:button").AcceptsChildren);
        Assert.False(catalog.Get("component:badge").AcceptsChildren);
        Assert.True(catalog.Get("component:button").AcceptsText);
    }

    [Fact]
    public void EveryPaletteEntry_RendersFromItsDefaults()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        // Parts are rendered inside their presets, not on their own: a TabsTrigger without a Tabs is
        // not a supported use, so the palette is what has to render.
        foreach (var descriptor in BlockCatalog.Default.Blocks.Where(block => !block.IsPart))
        {
            var section = descriptor.CreateSection(BlockCatalog.Default);

            var cut = Render<PageSectionView>(parameters => parameters
                .Add(view => view.Section, section));

            Assert.NotEmpty(cut.Markup);
            Assert.True(
                !cut.Markup.Contains("data-slot=\"builder-placeholder\"", StringComparison.Ordinal),
                $"'{descriptor.Slug}' rendered the failure placeholder.");
        }
    }

    [Fact]
    public void Document_RoundTripsThroughJson()
    {
        var document = PageDocumentTemplate.Create();

        var json = PageDocumentJson.Serialize(document);
        var parsed = PageDocumentJson.Deserialize(json);

        Assert.Equal(PageDocument.FormatVersion, parsed.Version);
        Assert.Equal(document.Title, parsed.Title);
        Assert.Equal(document.Sections.Count, parsed.Sections.Count);

        for (var index = 0; index < document.Sections.Count; index++)
        {
            Assert.Equal(document.Sections[index].Block, parsed.Sections[index].Block);
            Assert.Equal(document.Sections[index].Id, parsed.Sections[index].Id);
            Assert.Equal(document.Sections[index].Children.Count, parsed.Sections[index].Children.Count);
            Assert.Equal(
                document.Sections[index].Props.ToJsonString(),
                parsed.Sections[index].Props.ToJsonString());
        }
    }

    [Fact]
    public void PartialProps_FallBackToTheBlockDefaults()
    {
        var descriptor = BlockCatalog.Default.Get("hero-01");
        var section = descriptor.CreateSection();
        section.Props["Content"]!.AsObject().Remove("Title");
        section.Props["Content"]!.AsObject().Remove("PrimaryLabel");

        var parameters = BlockParameterFactory.Build(descriptor, section);
        var content = Assert.IsType<HeroContent>(parameters["Content"]);

        Assert.Equal(HeroContent.Default.Title, content.Title);
        Assert.Equal(HeroContent.Default.PrimaryLabel, content.PrimaryLabel);
    }

    [Fact]
    public void EditedProps_ReachTheComponent()
    {
        var descriptor = BlockCatalog.Default.Get("hero-01");
        var section = descriptor.CreateSection();
        section.Props["Content"]!["Title"] = "Composed in the builder";
        section.Props["Content"]!["SecondaryHref"] = "/pricing";

        var parameters = BlockParameterFactory.Build(descriptor, section);
        var content = Assert.IsType<HeroContent>(parameters["Content"]);

        Assert.Equal("Composed in the builder", content.Title);
        Assert.Equal("/pricing", content.SecondaryHref);
        Assert.Equal(HeroContent.Default.Description, content.Description);
    }

    [Fact]
    public void RenderedNode_ShowsTheEditedText()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var section = BlockCatalog.Default.CreateSection("hero-01");
        section.Props["Content"]!["Title"] = "Hello from JSON";

        var cut = Render<PageSectionView>(parameters => parameters
            .Add(view => view.Section, section));

        Assert.Contains("Hello from JSON", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_FillsChildContent()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var descriptor = BlockCatalog.Default.Get("component:button");
        Assert.True(descriptor.AcceptsText);

        var button = descriptor.CreateSection();
        button.Props["Text"] = "Save changes";

        var cut = Render<PageSectionView>(parameters => parameters
            .Add(view => view.Section, button));

        Assert.Contains("Save changes", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("data-slot=\"button\"", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void NestedNodes_RenderInsideTheirContainer()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var catalog = BlockCatalog.Default;
        var card = catalog.CreateSection("component:card");
        var title = Flatten(card).FirstOrDefault(node => node.Block == "component:card-title");

        Assert.NotNull(title);
        title!.Props["Text"] = "Team members";

        var cut = Render<PageSectionView>(parameters => parameters
            .Add(view => view.Section, card));

        Assert.Contains("Team members", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("data-slot=\"card-title\"", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Catalog_ShipsCompositePresetsWithTheirParts()
    {
        var catalog = BlockCatalog.Default;

        // Card arrives complete: header with a title and a description, content, footer with a button.
        var card = catalog.CreateSection("component:card");
        Assert.Equal("component:card", card.Block);
        Assert.Equal(3, card.Children.Count);
        Assert.Equal("component:card-header", card.Children[0].Block);
        Assert.Equal("component:card-title", card.Children[0].Children[0].Block);
        Assert.Equal("component:card-footer", card.Children[2].Block);
        Assert.Equal("component:button", card.Children[2].Children[0].Block);

        // Alert, Item and Avatar arrive complete too.
        Assert.Equal(2, catalog.CreateSection("component:alert").Children.Count);
        Assert.NotEmpty(catalog.CreateSection("component:item").Children);
        Assert.Single(catalog.CreateSection("component:avatar").Children);

        // The parts themselves are marked so the palette keeps them out of the main list.
        Assert.True(catalog.Get("component:card-header").IsPart);
        Assert.True(catalog.Get("component:card-title").IsPart);
        Assert.False(catalog.Get("component:card").IsPart);

        // A leaf arrives with a label instead of an invisible click target.
        Assert.Equal("Button", catalog.CreateSection("component:button").Props["Text"]!.GetValue<string>());
    }

    [Fact]
    public void Palette_HidesPartsFromTheMainList()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = Render<BlockPalette>(parameters => parameters.Add(palette => palette.Catalog, BlockCatalog.Default));

        var titles = cut.FindAll("[data-slot=builder-palette-item]:not([data-part])")
            .Select(item => item.GetAttribute("data-block-title"))
            .ToArray();

        Assert.Contains("Card", titles);
        Assert.DoesNotContain("Card Header", titles);
        Assert.DoesNotContain("Card Title", titles);

        // ... but they are one click away under the collapsed list.
        var parts = cut.Find("[data-slot=builder-parts]");
        Assert.NotNull(parts);
        Assert.Contains(
            parts.QuerySelectorAll("[data-part=true]"),
            item => item.GetAttribute("data-block-title") == "Card Header");
    }

    [Fact]
    public void UnknownBlock_RendersAPlaceholder()
    {
        var cut = Render<PageSectionView>(parameters => parameters
            .Add(view => view.Section, new PageSection { Block = "does-not-exist" }));

        Assert.Contains("data-slot=\"builder-placeholder\"", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("does-not-exist", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Renderer_DrawsEverySection()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var document = PageDocumentTemplate.Create();

        var cut = Render<PageRenderer>(parameters => parameters
            .Add(view => view.Document, document));

        foreach (var section in document.Sections)
        {
            Assert.Contains($"data-block=\"{section.Block}\"", cut.Markup, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void State_AddsAndUndoesANode()
    {
        var state = new PageBuilderState(PageDocumentTemplate.Empty());

        var section = state.Add("hero-01");

        Assert.NotNull(section);
        Assert.Single(state.Document.Sections);
        Assert.Equal(section!.Id, state.SelectedId);
        Assert.True(state.CanUndo);

        Assert.True(state.Undo());
        Assert.Empty(state.Document.Sections);

        Assert.True(state.Redo());
        Assert.Single(state.Document.Sections);
    }

    [Fact]
    public void State_AddsIntoTheSelectedContainer()
    {
        var state = new PageBuilderState(PageDocumentTemplate.Empty());
        var card = state.Add("component:card")!;
        var before = card.Children.Count;
        var badge = state.Add("component:badge", card.Id)!;

        Assert.Single(state.Document.Sections);
        Assert.Equal(before + 1, card.Children.Count);
        Assert.Equal(badge.Id, card.Children[^1].Id);
    }

    [Fact]
    public void State_DuplicateKeepsTheSubtree()
    {
        var state = new PageBuilderState(PageDocumentTemplate.Empty());
        var card = state.Add("component:card")!;
        var title = Flatten(card).First(node => node.Block == "component:card-title");
        title.Props["Text"] = "Duplicated";

        var copy = state.Duplicate(card.Id);

        Assert.NotNull(copy);
        Assert.NotEqual(card.Id, copy!.Id);

        var copiedTitle = Flatten(copy).First(node => node.Block == "component:card-title");
        Assert.Equal("Duplicated", copiedTitle.Props["Text"]!.GetValue<string>());
        Assert.NotEqual(title.Id, copiedTitle.Id);
        Assert.Equal(card.Children.Count, copy.Children.Count);
        Assert.Equal(2, state.Document.Sections.Count);
    }

    [Fact]
    public void State_MovesANodeIntoAContainer()
    {
        var state = new PageBuilderState(PageDocumentTemplate.Empty());
        var card = state.Add("component:card")!;
        var button = state.Add("component:button")!;

        Assert.True(state.Move(button.Id, card.Id, 0));

        Assert.Single(state.Document.Sections);
        Assert.Equal(button.Id, card.Children[0].Id);
        Assert.Equal(button.Id, state.SelectedId);
    }

    [Fact]
    public void State_MovesANodeToTheEndOfItsOwnList()
    {
        var state = new PageBuilderState(PageDocumentTemplate.Empty());
        var first = state.Add("hero-01")!;
        var second = state.Add("cta-01")!;
        var third = state.Add("footer-01")!;

        // Dropping after the last sibling is an insertion point of Count in the pre-removal list.
        Assert.True(state.Move(first.Id, null, 3));

        Assert.Equal([second.Id, third.Id, first.Id], state.Document.Sections.Select(node => node.Id));
    }

    [Fact]
    public void State_RefusesToMoveANodeIntoItsOwnSubtree()
    {
        var state = new PageBuilderState(PageDocumentTemplate.Empty());
        var columns = state.Add("layout:columns")!;
        var stack = state.Add("layout:stack")!;

        Assert.True(state.Move(stack.Id, columns.Id, 0));
        Assert.False(state.Move(columns.Id, stack.Id, 0));

        Assert.Single(state.Document.Sections);
        Assert.Equal(columns.Id, state.Document.Sections[0].Id);
    }

    [Fact]
    public void State_RemovesTheSubtree()
    {
        var state = new PageBuilderState(PageDocumentTemplate.Empty());
        var card = state.Add("component:card")!;
        state.Add("component:card-title", card.Id);

        state.Remove(card.Id);

        Assert.Empty(state.Document.Sections);
        Assert.Null(state.SelectedSection);
    }

    [Fact]
    public void Position_ReportsTheSiblingIndex()
    {
        var state = new PageBuilderState(PageDocumentTemplate.Empty());
        state.Add("hero-01");
        var second = state.Add("cta-01")!;
        state.Add("footer-01");

        Assert.Equal((1, 3), state.Position(second.Id));
    }

    [Fact]
    public async Task Store_SavesAndLoadsThePage()    {
        var store = new InMemoryPageStore();
        var document = PageDocumentTemplate.Create();
        var cancellationToken = Xunit.TestContext.Current.CancellationToken;

        await store.SaveAsync(document, cancellationToken);
        var loaded = await store.LoadAsync(cancellationToken);

        Assert.Equal(1, store.SaveCount);
        Assert.NotNull(loaded);
        Assert.Equal(document.Sections.Count, loaded!.Sections.Count);
    }

    private static IEnumerable<PageSection> Flatten(PageSection node)
    {
        yield return node;

        foreach (var child in node.Children)
        {
            foreach (var descendant in Flatten(child))
            {
                yield return descendant;
            }
        }
    }
}
