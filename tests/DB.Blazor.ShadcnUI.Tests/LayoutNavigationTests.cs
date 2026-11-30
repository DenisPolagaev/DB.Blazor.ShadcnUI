using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Layout and navigation families: Accordion, Collapsible, Tabs, Breadcrumb, Pagination, Table,
/// ScrollArea, ButtonGroup, Item and Empty. Includes the two-phase exit animations and the
/// roving-focus keyboard model.
/// </summary>
public class LayoutNavigationTests : BunitContext
{
    public LayoutNavigationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void Accordion_RendersTheRootAndItemAriaContract()
    {
        var cut = RenderAccordion(AccordionType.Single, defaultValue: "first");

        var root = cut.Find("[data-slot='accordion']");
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));

        var items = cut.FindAll("[data-slot='accordion-item']");
        Assert.Equal("open", items[0].GetAttribute("data-state"));
        Assert.Equal("closed", items[1].GetAttribute("data-state"));

        var triggers = cut.FindAll("[data-slot='accordion-trigger']");
        Assert.Equal("true", triggers[0].GetAttribute("aria-expanded"));
        Assert.Equal("false", triggers[1].GetAttribute("aria-expanded"));
        Assert.Equal(triggers[0].GetAttribute("aria-controls"), cut.FindAll("[data-slot='accordion-content']")[0].GetAttribute("id"));
        Assert.Equal(triggers[0].GetAttribute("id"), cut.FindAll("[data-slot='accordion-content']")[0].GetAttribute("aria-labelledby"));

        Assert.False(cut.FindAll("[data-slot='accordion-content']")[0].HasAttribute("inert"));
        Assert.True(cut.FindAll("[data-slot='accordion-content']")[1].HasAttribute("inert"));
    }

    [Fact]
    public void Accordion_SkipsTheEnterAnimationForTheInitiallyOpenPanel()
    {
        var cut = RenderAccordion(AccordionType.Single, defaultValue: "first");

        // No measured height exists on the first render, so an enter animation would jump to
        // `auto`; both panels hold it back until the open state actually changes.
        Assert.All(cut.FindAll("[data-slot='accordion-content']"), content => Assert.True(content.HasAttribute("data-no-animate")));

        cut.FindAll("[data-slot='accordion-trigger']")[1].Click();

        // The first toggle happens after the measurement, so its height target is real.
        Assert.All(cut.FindAll("[data-slot='accordion-content']"), content => Assert.False(content.HasAttribute("data-no-animate")));
    }

    [Fact]
    public void Accordion_SingleSwitchesTheOpenItemAndCollapsibleClearsIt()
    {
        var cut = RenderAccordion(AccordionType.Single, defaultValue: "first", collapsible: true);

        cut.FindAll("[data-slot='accordion-trigger']")[1].Click();
        var items = cut.FindAll("[data-slot='accordion-item']");
        Assert.Equal("closed", items[0].GetAttribute("data-state"));
        Assert.Equal("open", items[1].GetAttribute("data-state"));

        cut.FindAll("[data-slot='accordion-trigger']")[1].Click();
        Assert.All(cut.FindAll("[data-slot='accordion-item']"),
            item => Assert.Equal("closed", item.GetAttribute("data-state")));
    }

    [Fact]
    public void Accordion_SingleWithoutCollapsibleCannotCloseTheOpenItem()
    {
        var cut = RenderAccordion(AccordionType.Single, defaultValue: "first");

        cut.FindAll("[data-slot='accordion-trigger']")[0].Click();

        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[0].GetAttribute("data-state"));
    }

    [Fact]
    public void Accordion_MultipleOpensSeveralItemsFromDefaultValues()
    {
        var cut = RenderAccordion(AccordionType.Multiple, defaultValues: ["first", "second"]);

        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[0].GetAttribute("data-state"));
        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[1].GetAttribute("data-state"));

        cut.FindAll("[data-slot='accordion-trigger']")[0].Click();
        Assert.Equal("closed", cut.FindAll("[data-slot='accordion-item']")[0].GetAttribute("data-state"));
        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[1].GetAttribute("data-state"));
    }

    [Fact]
    public void Accordion_ControlledValueFollowsExternalUpdates()
    {
        var cut = Render<Accordion<string>>(parameters => parameters
            .Add(p => p.Value, "first")
            .Add(p => p.ValueChanged, _ => { })
            .AddChildContent(AccordionItems()));

        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[0].GetAttribute("data-state"));

        cut.Render(parameters => parameters
            .Add(p => p.Value, "second")
            .Add(p => p.ValueChanged, _ => { })
            .AddChildContent(AccordionItems()));

        Assert.Equal("closed", cut.FindAll("[data-slot='accordion-item']")[0].GetAttribute("data-state"));
        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[1].GetAttribute("data-state"));
    }

    [Fact]
    public void Accordion_DisabledItemDoesNotToggle()
    {
        var cut = Render<Accordion<string>>(parameters => parameters
            .Add(p => p.Type, AccordionType.Single)
            .Add(p => p.Collapsible, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<AccordionItem<string>>(0);
                builder.AddAttribute(1, "Value", "first");
                builder.AddAttribute(2, "Disabled", true);
                builder.AddAttribute(3, "ChildContent", AccordionItemBody("first"));
                builder.CloseComponent();

                builder.OpenComponent<AccordionItem<string>>(10);
                builder.AddAttribute(11, "Value", "second");
                builder.AddAttribute(12, "ChildContent", AccordionItemBody("second"));
                builder.CloseComponent();
            }));

        var trigger = cut.FindAll("[data-slot='accordion-trigger']")[0];
        Assert.True(trigger.HasAttribute("disabled"));
        trigger.Click();

        Assert.Equal("closed", cut.FindAll("[data-slot='accordion-item']")[0].GetAttribute("data-state"));
    }

    [Fact]
    public async Task Collapsible_MountsTheContentAndPlaysTheExitAnimation()
    {
        var cut = Render<Collapsible>(parameters => parameters
            .Add(p => p.DefaultOpen, false)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<CollapsibleTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Toggle")));
                builder.CloseComponent();

                builder.OpenComponent<CollapsibleContent>(5);
                builder.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        Assert.Empty(cut.FindAll("[data-slot='collapsible-content']"));
        var trigger = cut.Find("[data-slot='collapsible-trigger']");
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));

        trigger.Click();

        var content = cut.Find("[data-slot='collapsible-content']");
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("true", cut.Find("[data-slot='collapsible-trigger']").GetAttribute("aria-expanded"));
        Assert.Equal("Body", content.TextContent.Trim());

        cut.Find("[data-slot='collapsible-trigger']").Click();
        Assert.Equal("closed", cut.Find("[data-slot='collapsible-content']").GetAttribute("data-state"));

        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='collapsible-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Collapsible_SkipsTheEnterAnimationForTheInitiallyOpenContent()
    {
        var cut = Render<Collapsible>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<CollapsibleTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Toggle")));
                builder.CloseComponent();

                builder.OpenComponent<CollapsibleContent>(5);
                builder.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        Assert.True(cut.Find("[data-slot='collapsible-content']").HasAttribute("data-no-animate"));

        cut.Find("[data-slot='collapsible-trigger']").Click();

        // The close starts its exit animation: the state has changed, so the panel may animate.
        Assert.False(cut.Find("[data-slot='collapsible-content']").HasAttribute("data-no-animate"));
    }

    [Fact]
    public async Task Collapsible_ControlledOpenAndClose()
    {
        var changes = new List<bool>();
        var cut = Render<Collapsible>(parameters => parameters
            .Add(p => p.Open, false)
            .Add(p => p.OpenChanged, value => changes.Add(value))
            .AddChildContent(builder =>
            {
                builder.OpenComponent<CollapsibleContent>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        await cut.InvokeAsync(() => cut.Instance.ShowAsync());
        Assert.True(cut.Instance.IsOpen);
        Assert.True(cut.Instance.IsVisible);
        Assert.Equal(new[] { true }, changes);

        // Start the close without awaiting the animation delay so the two-phase state is visible.
        await cut.InvokeAsync(() =>
        {
            _ = cut.Instance.CloseAsync();
            return Task.CompletedTask;
        });
        Assert.False(cut.Instance.IsOpen);
        Assert.True(cut.Instance.IsVisible);
        Assert.Equal(new[] { true, false }, changes);

        await Task.Delay(300, Xunit.TestContext.Current.CancellationToken);
        cut.WaitForAssertion(() => Assert.False(cut.Instance.IsVisible));
    }

    [Fact]
    public void Tabs_SwitchesPanelsAndKeepsAriaLinks()
    {
        var cut = RenderTabs();

        var triggers = cut.FindAll("[data-slot='tabs-trigger']");
        Assert.Equal("active", triggers[0].GetAttribute("data-state"));
        Assert.Equal("true", triggers[0].GetAttribute("aria-selected"));
        Assert.Equal("0", triggers[0].GetAttribute("tabindex"));
        Assert.Equal("-1", triggers[1].GetAttribute("tabindex"));

        var panel = cut.Find("[data-slot='tabs-content'][data-state='active']");
        Assert.Equal("One", panel.TextContent.Trim());

        triggers[1].Click();
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[1].GetAttribute("data-state"));
        Assert.Equal("Two", cut.Find("[data-slot='tabs-content'][data-state='active']").TextContent.Trim());
    }

    [Fact]
    public void Tabs_ArrowKeysSelectAndSkipDisabledTabs()
    {
        var cut = RenderTabs(disabledSecond: true);

        var first = cut.FindAll("[data-slot='tabs-trigger']")[0];
        first.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        // The second tab is disabled, so the wrap-around lands on the third one.
        var triggers = cut.FindAll("[data-slot='tabs-trigger']");
        Assert.Equal("inactive", triggers[0].GetAttribute("data-state"));
        Assert.Equal("active", triggers[2].GetAttribute("data-state"));
        Assert.True(triggers[1].HasAttribute("disabled"));

        cut.FindAll("[data-slot='tabs-trigger']")[2].KeyDown(new KeyboardEventArgs { Key = "Home" });
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[0].GetAttribute("data-state"));

        cut.FindAll("[data-slot='tabs-trigger']")[0].KeyDown(new KeyboardEventArgs { Key = "End" });
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[2].GetAttribute("data-state"));
    }

    [Fact]
    public void Tabs_ControlledValueAndListVariant()
    {
        var cut = Render<Tabs<string>>(parameters => parameters
            .Add(p => p.Value, "two")
            .Add(p => p.ValueChanged, _ => { })
            .Add(p => p.Orientation, ShadcnOrientation.Vertical)
            .AddChildContent(builder =>
            {
                AddWith<TabsList<string>>(builder, 0, TabTriggers(), (list, sequence) =>
                    list.AddAttribute(sequence, "Variant", TabsListVariant.Line));
                TabPanels()(builder);
            }));

        Assert.Equal("vertical", cut.Find("[data-slot='tabs']").GetAttribute("data-orientation"));
        Assert.Equal("line", cut.Find("[data-slot='tabs-list']").GetAttribute("data-variant"));
        Assert.Equal("vertical", cut.Find("[data-slot='tabs-list']").GetAttribute("aria-orientation"));
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[1].GetAttribute("data-state"));
        Assert.Equal("Two", cut.Find("[data-slot='tabs-content'][data-state='active']").TextContent.Trim());
    }

    [Fact]
    public void Breadcrumb_RendersEverySlot()
    {
        var cut = Render<Breadcrumb>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<BreadcrumbList>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(list =>
            {
                Add<BreadcrumbItem>(list, 0, item =>
                    AddWith<BreadcrumbLink>(item, 0,
                        content => content.AddContent(0, "Home"),
                        (link, sequence) => link.AddAttribute(sequence, "Href", "/")));
                Add<BreadcrumbSeparator>(list, 10);
                Add<BreadcrumbItem>(list, 20, item =>
                    Add<BreadcrumbEllipsis>(item, 0));
                Add<BreadcrumbSeparator>(list, 30, separator => separator.AddContent(0, "/"));
                Add<BreadcrumbItem>(list, 40, item =>
                    Add<BreadcrumbPage>(item, 0, page => page.AddContent(0, "Button")));
            }));
            builder.CloseComponent();
        }));

        Assert.Equal("/", cut.Find("[data-slot='breadcrumb-link']").GetAttribute("href"));
        Assert.Equal("page", cut.Find("[data-slot='breadcrumb-page']").GetAttribute("aria-current"));
        Assert.NotNull(cut.Find("[data-slot='breadcrumb-ellipsis']"));
        var separators = cut.FindAll("[data-slot='breadcrumb-separator']");
        Assert.Equal(2, separators.Count);
        Assert.NotNull(separators[0].QuerySelector("svg"));
        Assert.Equal("/", separators[1].TextContent.Trim());
    }

    [Fact]
    public void Pagination_RendersLinksAndActiveState()
    {
        var clicks = 0;
        var cut = Render<Pagination>(parameters => parameters.AddChildContent(builder =>
        {
            Add<PaginationContent>(builder, 0, content =>
            {
                Add<PaginationItem>(content, 0, item =>
                    AddWith<PaginationPrevious>(item, 0, null,
                        (previous, sequence) => previous.AddAttribute(sequence, "Href", "/page/0")));
                Add<PaginationItem>(content, 10, item =>
                    AddWith<PaginationLink>(item, 0,
                        label => label.AddContent(0, "1"),
                        (link, sequence) =>
                        {
                            link.AddAttribute(sequence, "IsActive", true);
                            link.AddAttribute(sequence + 1, "Href", "/page/1");
                        }));
                Add<PaginationItem>(content, 20, item => Add<PaginationEllipsis>(item, 0));
                Add<PaginationItem>(content, 30, item =>
                    AddWith<PaginationLink>(item, 0,
                        label => label.AddContent(0, "3"),
                        (link, sequence) =>
                        {
                            link.AddAttribute(sequence, "Href", "/page/3");
                            link.AddAttribute(sequence + 1, "OnClick",
                                EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++));
                        }));
                Add<PaginationItem>(content, 40, item =>
                    AddWith<PaginationNext>(item, 0, null,
                        (next, sequence) => next.AddAttribute(sequence, "Href", "/page/2")));
            });
        }));

        Assert.NotNull(cut.Find("nav[data-slot='pagination']"));
        Assert.Equal("page", cut.FindAll("[data-slot='pagination-link']")[1].GetAttribute("aria-current"));
        Assert.Equal("true", cut.FindAll("[data-slot='pagination-link']")[1].GetAttribute("data-active"));
        Assert.NotNull(cut.Find("[data-slot='pagination-ellipsis']"));
        Assert.Equal("Go to previous page", cut.Find("[aria-label='Go to previous page']").GetAttribute("aria-label"));
        Assert.Equal("Go to next page", cut.Find("[aria-label='Go to next page']").GetAttribute("aria-label"));

        cut.FindAll("[data-slot='pagination-link']")[2].Click();
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void Table_RendersEverySlotAndPassesRowState()
    {
        var cut = Render<Table>(parameters => parameters.AddChildContent(builder =>
        {
            Add<TableCaption>(builder, 0, caption => caption.AddContent(0, "Invoices"));
            Add<TableHeader>(builder, 5, header =>
                Add<TableRow>(header, 0, row =>
                    Add<TableHead>(row, 0, head => head.AddContent(0, "Status"))));
            Add<TableBody>(builder, 10, body =>
                AddWith<TableRow>(body, 0,
                    cells => Add<TableCell>(cells, 0, cell => cell.AddContent(0, "Paid")),
                    (row, sequence) => row.AddAttribute(sequence, "data-state", "selected")));
            Add<TableFooter>(builder, 20, footer =>
                Add<TableRow>(footer, 0, row =>
                    Add<TableCell>(row, 0, cell => cell.AddContent(0, "Total"))));
        }));

        Assert.NotNull(cut.Find("[data-slot='table-container']"));
        Assert.Equal("Invoices", cut.Find("[data-slot='table-caption']").TextContent.Trim());
        Assert.NotNull(cut.Find("thead[data-slot='table-header']"));
        Assert.NotNull(cut.Find("tbody[data-slot='table-body']"));
        Assert.NotNull(cut.Find("tfoot[data-slot='table-footer']"));
        Assert.Equal("selected", cut.Find("[data-slot='table-body'] [data-slot='table-row']").GetAttribute("data-state"));
        Assert.Equal("Status", cut.Find("[data-slot='table-head']").TextContent.Trim());
        Assert.Equal("Paid", cut.Find("[data-slot='table-cell']").TextContent.Trim());
    }

    [Fact]
    public void ScrollArea_RendersTheViewportAndScrollbar()
    {
        var cut = Render<ScrollArea>(parameters => parameters
            .Add(p => p.Orientation, ShadcnOrientation.Horizontal)
            .AddChildContent("Content"));

        Assert.Equal("Content", cut.Find("[data-slot='scroll-area-viewport']").TextContent.Trim());
        Assert.Equal("horizontal", cut.Find("[data-slot='scroll-area-scrollbar']").GetAttribute("data-orientation"));

        var hidden = Render<ScrollArea>(parameters => parameters.Add(p => p.ShowScrollBar, false));
        Assert.Empty(hidden.FindAll("[data-slot='scroll-area-scrollbar']"));
    }

    [Fact]
    public void ButtonGroup_RendersOrientationSeparatorAndText()
    {
        var cut = Render<ButtonGroup>(parameters => parameters
            .Add(p => p.Orientation, ShadcnOrientation.Vertical)
            .AddChildContent(builder =>
            {
                Add<Button>(builder, 0, button => button.AddContent(0, "Save"));
                Add<ButtonGroupSeparator>(builder, 5);
                Add<ButtonGroupText>(builder, 10, text => text.AddContent(0, "or"));
            }));

        var group = cut.Find("[data-slot='button-group']");
        Assert.Equal("vertical", group.GetAttribute("data-orientation"));
        Assert.Equal("group", group.GetAttribute("role"));
        Assert.Single(cut.FindAll("[data-slot='button-group-separator']"));
        Assert.Equal("or", cut.Find("[data-slot='button-group-text']").TextContent.Trim());
    }

    [Theory]
    [InlineData(ItemVariant.Default, "default")]
    [InlineData(ItemVariant.Outline, "outline")]
    [InlineData(ItemVariant.Muted, "muted")]
    public void Item_RendersEveryVariant(ItemVariant variant, string value)
    {
        var cut = Render<Item>(parameters => parameters.Add(p => p.Variant, variant));
        Assert.Equal(value, cut.Find("[data-slot='item']").GetAttribute("data-variant"));
    }

    [Theory]
    [InlineData(ItemSize.Default, "default")]
    [InlineData(ItemSize.Sm, "sm")]
    [InlineData(ItemSize.Xs, "xs")]
    public void Item_RendersEverySize(ItemSize size, string value)
    {
        var cut = Render<Item>(parameters => parameters.Add(p => p.Size, size));
        Assert.Equal(value, cut.Find("[data-slot='item']").GetAttribute("data-size"));
        Assert.Contains($"cn-item-size-{value}", cut.Find("[data-slot='item']").ClassName);
    }

    [Fact]
    public void Item_RendersGroupMediaContentActionsAndSeparator()
    {
        var cut = Render<ItemGroup>(parameters => parameters.AddChildContent(builder =>
        {
            Add<Item>(builder, 0, item =>
            {
                Add<ItemMedia>(item, 0, media => media.AddContent(0, "M"));
                Add<ItemContent>(item, 5, content =>
                {
                    Add<ItemTitle>(content, 0, title => title.AddContent(0, "Title"));
                    Add<ItemDescription>(content, 5, description => description.AddContent(0, "Description"));
                });
                Add<ItemActions>(item, 10, actions => actions.AddContent(0, "Actions"));
                Add<ItemHeader>(item, 15, header => header.AddContent(0, "Header"));
                Add<ItemFooter>(item, 20, footer => footer.AddContent(0, "Footer"));
            });
            Add<ItemSeparator>(builder, 10);
        }));

        Assert.NotNull(cut.Find("[data-slot='item-group']"));
        Assert.NotNull(cut.Find("[data-slot='item-media']"));
        Assert.Equal("Title", cut.Find("[data-slot='item-title']").TextContent.Trim());
        Assert.Equal("Description", cut.Find("[data-slot='item-description']").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-slot='item-actions']"));
        Assert.NotNull(cut.Find("[data-slot='item-header']"));
        Assert.NotNull(cut.Find("[data-slot='item-footer']"));
        Assert.Single(cut.FindAll("[data-slot='item-separator']"));
    }

    [Fact]
    public void Empty_RendersEverySlotAndMediaVariant()
    {
        var cut = Render<Empty>(parameters => parameters.AddChildContent(builder =>
        {
            Add<EmptyHeader>(builder, 0, header =>
            {
                AddWith<EmptyMedia>(header, 0,
                    content => content.AddContent(0, "I"),
                    (media, sequence) => media.AddAttribute(sequence, "Variant", EmptyMediaVariant.Icon));
                Add<EmptyTitle>(header, 10, title => title.AddContent(0, "No results"));
                Add<EmptyDescription>(header, 20, description => description.AddContent(0, "Try again"));
            });
            Add<EmptyContent>(builder, 10, content => content.AddContent(0, "Action"));
        }));

        Assert.NotNull(cut.Find("[data-slot='empty']"));
        Assert.NotNull(cut.Find("[data-slot='empty-header']"));
        var media = cut.Find("[data-slot='empty-icon']");
        Assert.Equal("icon", media.GetAttribute("data-variant"));
        Assert.Equal("No results", cut.Find("[data-slot='empty-title']").TextContent.Trim());
        Assert.Equal("Try again", cut.Find("[data-slot='empty-description']").TextContent.Trim());
        Assert.Equal("Action", cut.Find("[data-slot='empty-content']").TextContent.Trim());
    }

    private IRenderedComponent<Accordion<string>> RenderAccordion(
        AccordionType type,
        string? defaultValue = null,
        IReadOnlyList<string>? defaultValues = null,
        bool collapsible = false)
    {
        return Render<Accordion<string>>(parameters => parameters
            .Add(p => p.Type, type)
            .Add(p => p.DefaultValue, defaultValue)
            .Add(p => p.DefaultValues, defaultValues)
            .Add(p => p.Collapsible, collapsible)
            .AddChildContent(AccordionItems()));
    }

    private static RenderFragment AccordionItems() => builder =>
    {
        builder.OpenComponent<AccordionItem<string>>(0);
        builder.AddAttribute(1, "Value", "first");
        builder.AddAttribute(2, "ChildContent", AccordionItemBody("first"));
        builder.CloseComponent();

        builder.OpenComponent<AccordionItem<string>>(10);
        builder.AddAttribute(11, "Value", "second");
        builder.AddAttribute(12, "ChildContent", AccordionItemBody("second"));
        builder.CloseComponent();
    };

    private static RenderFragment AccordionItemBody(string value) => item =>
    {
        item.OpenComponent<AccordionTrigger<string>>(0);
        item.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, $"Trigger {value}")));
        item.CloseComponent();

        item.OpenComponent<AccordionContent<string>>(5);
        item.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, $"Content {value}")));
        item.CloseComponent();
    };

    private IRenderedComponent<Tabs<string>> RenderTabs(bool disabledSecond = false)
    {
        return Render<Tabs<string>>(parameters => parameters
            .Add(p => p.DefaultValue, "one")
            .AddChildContent(builder =>
            {
                builder.OpenComponent<TabsList<string>>(0);
                builder.AddAttribute(1, "ChildContent", TabTriggers(disabledSecond));
                builder.CloseComponent();
                TabPanels()(builder);
            }));
    }

    private static RenderFragment TabTriggers(bool disabledSecond = false) => list =>
    {
        var index = 0;
        foreach (var (value, label) in new[] { ("one", "One"), ("two", "Two"), ("three", "Three") })
        {
            list.OpenComponent<TabsTrigger<string>>(index * 4);
            list.AddAttribute((index * 4) + 1, "Value", value);
            list.AddAttribute((index * 4) + 2, "Disabled", disabledSecond && value == "two");
            list.AddAttribute((index * 4) + 3, "ChildContent", (RenderFragment)(content => content.AddContent(0, label)));
            list.CloseComponent();
            index++;
        }
    };

    private static RenderFragment TabPanels() => builder =>
    {
        var index = 0;
        foreach (var (value, label) in new[] { ("one", "One"), ("two", "Two"), ("three", "Three") })
        {
            builder.OpenComponent<TabsContent<string>>(index * 4);
            builder.AddAttribute((index * 4) + 1, "Value", value);
            builder.AddAttribute((index * 4) + 2, "ChildContent", (RenderFragment)(content => content.AddContent(0, label)));
            builder.CloseComponent();
            index++;
        }
    };

    private static void Add<TComponent>(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        RenderFragment? content = null)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        if (content is not null)
        {
            builder.AddAttribute(sequence + 1, "ChildContent", content);
        }

        builder.CloseComponent();
    }

    private static void AddWith<TComponent>(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        RenderFragment? content,
        Action<Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder, int> setAttributes)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        setAttributes(builder, sequence + 1);
        if (content is not null)
        {
            builder.AddAttribute(sequence + 100, "ChildContent", content);
        }

        builder.CloseComponent();
    }
}
