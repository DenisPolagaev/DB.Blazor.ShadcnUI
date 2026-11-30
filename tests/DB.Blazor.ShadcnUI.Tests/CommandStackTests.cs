using System.Reflection;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The command page stack: the active page is the only visible one, a nested stack renders a
/// breadcrumb and back button, <see cref="CommandItem.ToPage"/> pushes a page, and the JS back
/// callback pops it. The gesture itself (Escape/Backspace/Alt+ArrowLeft) lives in
/// <c>dp-command-stack.js</c> and is exercised by the Playwright suite.
/// </summary>
public class CommandStackTests : BunitContext
{
    private const string StackModulePath = "./_content/DB.Blazor.ShadcnUI/dp-command-stack.js";

    public CommandStackTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        JSInterop.SetupModule(StackModulePath);
    }

    [Fact]
    public void CommandStack_RendersOnlyTheRootPage()
    {
        var cut = RenderStack();

        var pages = cut.FindAll("[data-slot='command-page']");
        Assert.Equal(2, pages.Count);
        Assert.False(pages[0].HasAttribute("hidden"));
        Assert.True(pages[1].HasAttribute("hidden"));
        Assert.Equal("root", pages[0].GetAttribute("data-page"));
        Assert.Equal("apps", pages[1].GetAttribute("data-page"));
    }

    [Fact]
    public void CommandStack_RootCarriesTheActivePage()
    {
        var cut = RenderStack();

        var root = cut.Find("[data-slot='command-stack']");
        Assert.Equal("root", root.GetAttribute("data-page"));
        Assert.Equal("1", root.GetAttribute("data-depth"));
    }

    [Fact]
    public void CommandStack_NestedPageRendersBreadcrumbAndBack()
    {
        var cut = RenderStack();
        Assert.Empty(cut.FindAll("[data-slot='command-page-back']"));
        Assert.Empty(cut.FindAll("[data-slot='command-stack-breadcrumb']"));

        cut.Find("[data-slot='command-item'][data-value='apps']").Click();

        Assert.Equal("apps", cut.Find("[data-slot='command-stack']").GetAttribute("data-page"));
        Assert.Single(cut.FindAll("[data-slot='command-page-back']"));
        Assert.Equal("Back", cut.Find("[data-slot='command-page-back']").GetAttribute("aria-label"));

        var breadcrumb = cut.Find("[data-slot='command-stack-breadcrumb']");
        Assert.Equal("Breadcrumb", breadcrumb.GetAttribute("aria-label"));
        Assert.Equal(2, cut.FindAll("[data-slot='command-stack-breadcrumb-item']").Count);
    }

    [Fact]
    public void CommandStack_BackReturnsToThePreviousPage()
    {
        var changes = new List<string?>();
        var cut = RenderStack(pageChanged: changes.Add);

        cut.Find("[data-slot='command-item'][data-value='apps']").Click();
        Assert.Equal(new[] { "apps" }, changes);

        cut.Find("[data-slot='command-page-back']").Click();

        Assert.Equal(new[] { "apps", "root" }, changes);
        Assert.Equal("root", cut.Find("[data-slot='command-stack']").GetAttribute("data-page"));
        Assert.Empty(cut.FindAll("[data-slot='command-page-back']"));
        Assert.Empty(cut.FindAll("[data-slot='command-stack-breadcrumb']"));
    }

    [Fact]
    public void CommandStack_ToPageSwitchesTheVisiblePage()
    {
        var cut = RenderStack();

        cut.Find("[data-slot='command-item'][data-value='apps']").Click();

        var pages = cut.FindAll("[data-slot='command-page']");
        Assert.True(pages[0].HasAttribute("hidden"));
        Assert.Equal("false", pages[0].GetAttribute("data-active"));
        Assert.False(pages[1].HasAttribute("hidden"));
        Assert.Equal("true", pages[1].GetAttribute("data-active"));
    }

    [Fact]
    public void CommandStack_InactivePageIsAriaHidden()
    {
        var cut = RenderStack();

        var pages = cut.FindAll("[data-slot='command-page']");
        Assert.Null(pages[0].GetAttribute("aria-hidden"));
        Assert.Equal("true", pages[1].GetAttribute("aria-hidden"));
        Assert.All(
            cut.FindAll("[data-slot='command-page'][data-page='apps'] [data-slot='command-item']"),
            item => Assert.Equal("true", item.GetAttribute("aria-hidden")));

        cut.Find("[data-slot='command-item'][data-value='apps']").Click();

        pages = cut.FindAll("[data-slot='command-page']");
        Assert.Equal("true", pages[0].GetAttribute("aria-hidden"));
        Assert.Null(pages[1].GetAttribute("aria-hidden"));
        Assert.All(
            cut.FindAll("[data-slot='command-page'][data-page='root'] [data-slot='command-item']"),
            item => Assert.Equal("true", item.GetAttribute("aria-hidden")));
    }

    [Fact]
    public async Task CommandStack_OnBackRequestedPopsThePage()
    {
        var cut = RenderStack();
        cut.Find("[data-slot='command-item'][data-value='apps']").Click();

        var method = typeof(CommandStack).GetMethod(nameof(CommandStack.OnBackRequested));
        Assert.NotNull(method);
        Assert.NotNull(method!.GetCustomAttribute<JSInvokableAttribute>());

        await cut.InvokeAsync(() => cut.Instance.OnBackRequested());

        Assert.Equal("root", cut.Find("[data-slot='command-stack']").GetAttribute("data-page"));
        Assert.Empty(cut.FindAll("[data-slot='command-page-back']"));
    }

    [Fact]
    public async Task CommandStack_OnBackRequestedIsANoOpAtTheRoot()
    {
        var cut = RenderStack();

        await cut.InvokeAsync(() => cut.Instance.OnBackRequested());

        Assert.Equal("root", cut.Find("[data-slot='command-stack']").GetAttribute("data-page"));
        Assert.Equal(1, cut.Instance.Depth);
    }

    [Fact]
    public void CommandStack_FilterDoesNotSeeInactivePages()
    {
        var cut = RenderStack();

        cut.Find("[data-slot='command-input']").Input(new ChangeEventArgs { Value = "calendar-app" });

        // Every item that belongs to the hidden page stays inside it: only the two root-page
        // items are candidates for a result.
        var visible = cut.FindAll("[data-slot='command-page']:not([hidden]) [data-slot='command-item']");
        Assert.Equal(2, visible.Count);
        Assert.DoesNotContain(visible, item => item.GetAttribute("data-value") == "calendar-app");

        var hiddenPage = cut.Find("[data-slot='command-page'][data-page='apps']");
        Assert.True(hiddenPage.HasAttribute("hidden"));
        Assert.Equal("true", hiddenPage.GetAttribute("aria-hidden"));
        Assert.Single(hiddenPage.QuerySelectorAll("[data-slot='command-item'][data-value='calendar-app']"));
    }

    [Fact]
    public void CommandStack_DefaultPageStartsTheStackThere()
    {
        var cut = RenderStack(defaultPage: "apps");

        Assert.Equal("apps", cut.Find("[data-slot='command-stack']").GetAttribute("data-page"));
        Assert.Equal(1, cut.Instance.Depth);
        Assert.False(cut.Find("[data-slot='command-page'][data-page='apps']").HasAttribute("hidden"));
        Assert.True(cut.Find("[data-slot='command-page'][data-page='root']").HasAttribute("hidden"));
        Assert.Empty(cut.FindAll("[data-slot='command-page-back']"));
    }

    [Fact]
    public void CommandStack_ControlledPageWins()
    {
        var cut = RenderStack(page: "apps");

        Assert.Equal("apps", cut.Find("[data-slot='command-stack']").GetAttribute("data-page"));
        Assert.False(cut.Find("[data-slot='command-page'][data-page='apps']").HasAttribute("hidden"));
        Assert.True(cut.Find("[data-slot='command-page'][data-page='root']").HasAttribute("hidden"));
    }

    [Fact]
    public void Command_WithoutStackStillBehavesAsBefore()
    {
        var selected = 0;
        var cut = Render<Command>(parameters => parameters
            .Add(p => p.Label, "Commands")
            .AddChildContent(PlainCommandTree(() => selected++)));

        Assert.NotNull(cut.Find("[data-slot='command']"));
        Assert.Empty(cut.FindAll("[data-slot='command-stack']"));
        Assert.Empty(cut.FindAll("[data-slot='command-page']"));

        var items = cut.FindAll("[data-slot='command-item']");
        Assert.Equal(2, items.Count);
        items[0].Click();
        Assert.Equal(1, selected);
    }

    private IRenderedComponent<CommandStack> RenderStack(
        string? page = null,
        Action<string?>? pageChanged = null,
        string? defaultPage = null)
    {
        return Render<CommandStack>(parameters =>
        {
            if (page is not null)
            {
                parameters.Add(p => p.Page, page);
            }

            if (defaultPage is not null)
            {
                parameters.Add(p => p.DefaultPage, defaultPage);
            }

            if (pageChanged is not null)
            {
                parameters.Add(p => p.PageChanged, pageChanged);
            }

            parameters.AddChildContent(StackTree());
        });
    }

    private static RenderFragment StackTree() => builder =>
    {
        builder.OpenComponent<CommandInput>(0);
        builder.AddAttribute(1, nameof(CommandInput.Placeholder), "Search");
        builder.CloseComponent();

        builder.OpenComponent<CommandList>(10);
        builder.AddAttribute(11, nameof(CommandList.ChildContent), (RenderFragment)(list =>
        {
            list.OpenComponent<CommandEmpty>(0);
            list.AddAttribute(1, nameof(CommandEmpty.ChildContent), (RenderFragment)(empty => empty.AddContent(0, "No results")));
            list.CloseComponent();

            AddPage(
                list,
                10,
                "root",
                "Commands",
                ("calendar", "Calendar", null),
                ("apps", "Applications", "apps"));
            AddPage(
                list,
                100,
                "apps",
                "Applications",
                ("calendar-app", "Calendar App", null),
                ("root-back", "Back to commands", "root"));
        }));
        builder.CloseComponent();
    };

    private RenderFragment PlainCommandTree(Action onSelect) => builder =>
    {
        var callback = EventCallback.Factory.Create(this, onSelect);
        builder.OpenComponent<CommandInput>(0);
        builder.AddAttribute(1, nameof(CommandInput.Placeholder), "Search");
        builder.CloseComponent();

        builder.OpenComponent<CommandList>(10);
        builder.AddAttribute(11, nameof(CommandList.ChildContent), (RenderFragment)(list =>
        {
            list.OpenComponent<CommandGroup>(0);
            list.AddAttribute(1, nameof(CommandGroup.Heading), "Commands");
            list.AddAttribute(2, nameof(CommandGroup.ChildContent), (RenderFragment)(group =>
            {
                AddItem(group, 0, "calendar", "Calendar", null, callback);
                AddItem(group, 10, "settings", "Settings", null, callback);
            }));
            list.CloseComponent();
        }));
        builder.CloseComponent();
    };

    private static void AddPage(
        RenderTreeBuilder builder,
        int sequence,
        string value,
        string title,
        params (string Value, string Text, string? ToPage)[] items)
    {
        builder.OpenComponent<CommandPage>(sequence);
        builder.AddAttribute(sequence + 1, nameof(CommandPage.Value), value);
        builder.AddAttribute(sequence + 2, nameof(CommandPage.Title), title);
        builder.AddAttribute(sequence + 3, nameof(CommandPage.ChildContent), (RenderFragment)(page =>
        {
            page.OpenComponent<CommandGroup>(0);
            page.AddAttribute(1, nameof(CommandGroup.Heading), title);
            page.AddAttribute(2, nameof(CommandGroup.ChildContent), (RenderFragment)(group =>
            {
                var itemSequence = 0;
                foreach (var item in items)
                {
                    AddItem(group, itemSequence, item.Value, item.Text, item.ToPage);
                    itemSequence += 10;
                }
            }));
            page.CloseComponent();
        }));
        builder.CloseComponent();
    }

    private static void AddItem(
        RenderTreeBuilder builder,
        int sequence,
        string value,
        string text,
        string? toPage,
        EventCallback onSelect = default)
    {
        builder.OpenComponent<CommandItem>(sequence);
        builder.AddAttribute(sequence + 1, nameof(CommandItem.Value), value);
        if (toPage is not null)
        {
            builder.AddAttribute(sequence + 2, nameof(CommandItem.ToPage), toPage);
        }

        if (onSelect.HasDelegate)
        {
            builder.AddAttribute(sequence + 3, nameof(CommandItem.OnSelect), onSelect);
        }

        builder.AddAttribute(sequence + 4, nameof(CommandItem.ChildContent), (RenderFragment)(content => content.AddContent(0, text)));
        builder.CloseComponent();
    }
}
