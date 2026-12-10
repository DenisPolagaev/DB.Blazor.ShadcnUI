using Bunit;
using DB.Blazor.ShadcnUI.Blocks;
using DB.Blazor.ShadcnUI.Builder;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The studio wiring: a field edit reaches the canvas, undo steps it back, the palette adds into a
/// container, and Preview runs the document in the device frame.
/// </summary>
public class BuilderStudioTests : BunitContext
{
    private IRenderedComponent<PageBuilder> RenderStudio(string? previewUrl = null) =>
        Render<PageBuilder>(parameters =>
        {
            parameters.Add(builder => builder.PersistToLocalStorage, false);

            if (previewUrl is not null)
            {
                parameters.Add(builder => builder.PreviewUrl, previewUrl);
            }
        });

    [Fact]
    public void Studio_EditsAField_AndUndoRestoresIt()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio();

        var headline = cut.Find("[data-slot=builder-field][data-field='Title'] input");
        headline.Input("Edited in the studio");
        headline.Change();

        Assert.Equal("Edited in the studio", cut.Find("[data-slot=builder-node-body] h1").TextContent);

        cut.FindAll("[data-slot=builder-actions] button")
            .First(button => button.GetAttribute("aria-label") == "Undo")
            .Click();

        Assert.Equal(HeroContent.Default.Title, cut.Find("[data-slot=builder-node-body] h1").TextContent);
    }

    [Fact]
    public void Studio_AddsIntoAnEmptyContainer_AndNextToAFilledOne()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio();
        var paletteItem = () => cut.FindAll("[data-slot=builder-palette-item]")
            .First(block => block.TextContent.Contains("Badge", StringComparison.Ordinal));

        // An empty container (the card's content) receives the node.
        cut.FindAll("[data-slot=builder-node]")
            .First(node => node.GetAttribute("data-node-title") == "Card Content")
            .Click();
        paletteItem().Click();

        var content = cut.FindAll("[data-slot=builder-node]")
            .First(node => node.GetAttribute("data-node-title") == "Card Content");
        Assert.Contains("Badge", content.InnerHtml, StringComparison.Ordinal);

        // A filled container does not: the node lands next to it, so a preset never nests into
        // another preset by a single click.
        var card = () => cut.FindAll("[data-slot=builder-node]")
            .First(node => node.GetAttribute("data-node-title") == "Card");
        var badgesInCard = card().QuerySelectorAll("[data-node-title=Badge]").Length;
        var badgesOnPage = cut.FindAll("[data-node-title=Badge]").Count;

        card().Click();
        paletteItem().Click();

        Assert.Equal(badgesInCard, card().QuerySelectorAll("[data-node-title=Badge]").Length);
        Assert.Equal(badgesOnPage + 1, cut.FindAll("[data-node-title=Badge]").Count);
    }

    [Fact]
    public void Studio_DeleteRemovesTheNode()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio();
        var before = cut.FindAll("[data-slot=builder-node]").Count;

        cut.FindAll("[data-slot=builder-node]")
            .First(node => node.GetAttribute("data-node-title") == "Metrics strip")
            .Click();

        cut.Find("[data-slot=builder-node-actions] button[aria-label=\"Delete node\"]").Click();

        Assert.True(cut.FindAll("[data-slot=builder-node]").Count < before);
    }

    [Fact]
    public void Studio_DeviceModes_RunTheFrameInTheStage()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio("/builder/preview");

        cut.FindAll("[data-slot=builder-devices] button")
            .First(button => button.GetAttribute("data-mode") == "mobile")
            .Click();

        var device = cut.Find("[data-slot=builder-device]");
        Assert.Equal("mobile", device.GetAttribute("data-device"));
        Assert.Equal("/builder/preview", cut.Find("iframe[data-slot=builder-frame]").GetAttribute("src"));
        Assert.Empty(cut.FindAll("[data-slot=builder-canvas]"));

        cut.FindAll("[data-slot=builder-modes] button")
            .First(button => button.GetAttribute("data-mode") == "edit")
            .Click();

        Assert.Empty(cut.FindAll("[data-slot=builder-device]"));
        Assert.NotEmpty(cut.FindAll("[data-slot=builder-canvas]"));
    }

    [Fact]
    public void Studio_PreviewOpensFullScreenAndCloses()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio("/builder/preview");

        cut.FindAll("[data-slot=builder-actions] button")
            .First(button => button.GetAttribute("title") == "Preview (full screen)")
            .Click();

        var overlay = cut.Find("[data-slot=builder-preview]");
        Assert.NotNull(overlay.QuerySelector("iframe[data-slot=builder-frame]"));

        cut.FindAll("[data-slot=builder-preview-bar] button")
            .First(button => button.GetAttribute("title") == "Close preview")
            .Click();

        Assert.Empty(cut.FindAll("[data-slot=builder-preview]"));
    }

    [Fact]
    public void Studio_PaletteItems_CarryTheirSlugForDragAndDrop()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio();
        var hero = cut.Find("[data-slot=builder-palette-item][data-palette-slug='hero-01']");

        Assert.Equal("Hero, centered", hero.GetAttribute("data-block-title"));
    }

    [Fact]
    public void Studio_JsonPanel_ShowsTheDocument()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio();

        cut.FindAll("[data-slot=builder-actions] button")
            .First(button => button.GetAttribute("title") == "Page JSON")
            .Click();

        var json = cut.Find("[data-slot=builder-json]").GetAttribute("value");

        Assert.NotNull(json);
        Assert.Contains("\"version\": \"1\"", json, StringComparison.Ordinal);
        Assert.Contains("\"block\": \"hero-01\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Studio_ContainerDropTargets_CarryTheNodeId()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio();
        var card = cut.FindAll("[data-slot=builder-node]")
            .First(node => node.GetAttribute("data-node-title") == "Card");
        var id = card.GetAttribute("data-node-id");

        var list = card.QuerySelector("[data-slot=builder-nodelist]");

        Assert.NotNull(list);
        Assert.Equal(id, list!.GetAttribute("data-drop-parent"));
    }

    [Fact]
    public void Studio_PaletteOffersLayoutComponentsAndBlocks()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderStudio();

        Assert.NotNull(cut.Find("[data-slot=builder-palette-section][data-section='Layout']"));
        Assert.NotNull(cut.Find("[data-slot=builder-palette-section][data-section='Blocks']"));
        Assert.NotNull(cut.Find("[data-slot=builder-palette-section][data-section='Components']"));
    }
}
