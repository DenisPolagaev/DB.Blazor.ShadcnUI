using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Search additions to <see cref="Tree{TValue}"/> (search/filter) and
/// <see cref="Cascader{TItem}"/> (large-set search + virtualization) and proves the existing
/// default behaviour is untouched.
/// </summary>
public class TreeCascaderSearchTests : BunitContext
{
    private const string TreeModulePath = "./_content/DB.Blazor.ShadcnUI/dp-tree.js";

    public TreeCascaderSearchTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var treeModule = JSInterop.SetupModule(TreeModulePath);
        treeModule.SetupVoid("bindTree");
        treeModule.SetupVoid("unbindTree");
        treeModule.SetupVoid("focusTreeItem");
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    // ---------------------------------------------------------------- Tree

    [Fact]
    public void Tree_SearchKeepsMatchingBranchesAndAutoExpandsThem()
    {
        var cut = RenderSearchTree();

        cut.Find("[data-slot='tree-search-input']").Input(new ChangeEventArgs { Value = "child" });

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, cut.FindAll("[data-slot='tree-item']").Count);
            Assert.NotNull(cut.Find("[data-tree-key='folder']"));
            Assert.NotNull(cut.Find("[data-tree-key='child']"));
            Assert.Empty(cut.FindAll("[data-tree-key='readme']"));
            Assert.Equal("true", cut.Find("[data-tree-key='folder']").GetAttribute("aria-expanded"));
        });
    }

    [Fact]
    public void Tree_AutoExpandMatchesFalseKeepsTheBranchCollapsed()
    {
        var cut = RenderSearchTree(configure: parameters => parameters.Add(tree => tree.AutoExpandMatches, false));

        cut.Find("[data-slot='tree-search-input']").Input(new ChangeEventArgs { Value = "child" });

        cut.WaitForAssertion(() =>
        {
            Assert.Single(cut.FindAll("[data-slot='tree-item']"));
            Assert.Equal("false", cut.Find("[data-tree-key='folder']").GetAttribute("aria-expanded"));
            Assert.Empty(cut.FindAll("[data-tree-key='child']"));
        });
    }

    [Fact]
    public void Tree_SearchRendersTheNoResultsRow()
    {
        var cut = RenderSearchTree(configure: parameters => parameters.Add(tree => tree.NoResultsText, "Nothing matched"));

        cut.Find("[data-slot='tree-search-input']").Input(new ChangeEventArgs { Value = "zzz" });

        cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("[data-slot='tree-item']"));
            Assert.Equal("Nothing matched", cut.Find("[data-slot='tree-no-results']").TextContent.Trim());
        });
    }

    [Fact]
    public void Tree_ClearSearchRestoresTheWholeTree()
    {
        var cut = RenderSearchTree();
        var input = cut.Find("[data-slot='tree-search-input']");
        input.Input(new ChangeEventArgs { Value = "readme" });
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='tree-item']")));

        cut.Find("[data-slot='tree-search-clear']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(3, cut.FindAll("[data-slot='tree-item']").Count);
            Assert.True(string.IsNullOrEmpty(cut.Find("[data-slot='tree-search-input']").GetAttribute("value")));
            Assert.Empty(cut.FindAll("[data-slot='tree-search-clear']"));
        });
    }

    [Fact]
    public void Tree_ControlledSearchTextFiltersAndRaisesChanges()
    {
        var changes = new List<string>();
        var cut = RenderSearchTree(configure: parameters => parameters
            .Add(tree => tree.SearchText, "read")
            .Add(tree => tree.SearchTextChanged, value => changes.Add(value)));

        Assert.Single(cut.FindAll("[data-slot='tree-item']"));
        Assert.NotNull(cut.Find("[data-tree-key='readme']"));

        cut.Find("[data-slot='tree-search-input']").Input(new ChangeEventArgs { Value = "readme" });

        Assert.Equal("readme", Assert.Single(changes));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='tree-item']")));
    }

    [Fact]
    public void Tree_SearchMinLengthWaitsForEnoughCharacters()
    {
        var cut = RenderSearchTree(configure: parameters => parameters.Add(tree => tree.SearchMinLength, 3));
        var input = cut.Find("[data-slot='tree-search-input']");

        input.Input(new ChangeEventArgs { Value = "ch" });
        Assert.Equal(3, cut.FindAll("[data-slot='tree-item']").Count);

        input.Input(new ChangeEventArgs { Value = "chi" });

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, cut.FindAll("[data-slot='tree-item']").Count);
            Assert.NotNull(cut.Find("[data-tree-key='child']"));
        });
    }

    [Fact]
    public void Tree_CustomFilterCanMatchBeyondTheLabel()
    {
        var items = TreeItems();
        items[1].Data = "unique-payload";
        var cut = RenderSearchTree(
            items: items,
            configure: parameters => parameters
                .Add(tree => tree.Filter, (TreeItem<string> item, string query) =>
                    item.Label.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || (item.Data?.ToString()?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)));

        cut.Find("[data-slot='tree-search-input']").Input(new ChangeEventArgs { Value = "unique" });

        cut.WaitForAssertion(() =>
        {
            Assert.Single(cut.FindAll("[data-slot='tree-item']"));
            Assert.NotNull(cut.Find("[data-tree-key='readme']"));
        });
    }

    [Fact]
    public void Tree_SearchPreservesSelectionAndExpandedStateWhenCleared()
    {
        var cut = RenderSearchTree();
        cut.Find("[data-tree-key='readme']").Click();
        Assert.Equal("true", cut.Find("[data-tree-key='readme']").GetAttribute("aria-selected"));

        cut.Find("[data-slot='tree-search-input']").Input(new ChangeEventArgs { Value = "readme" });
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='tree-item']")));
        Assert.Equal("true", cut.Find("[data-tree-key='readme']").GetAttribute("aria-selected"));

        cut.Find("[data-slot='tree-search-clear']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(3, cut.FindAll("[data-slot='tree-item']").Count);
            Assert.Equal("true", cut.Find("[data-tree-key='readme']").GetAttribute("aria-selected"));
        });
    }

    [Fact]
    public void Tree_SearchDoesNotLoadLazyChildren()
    {
        var loads = 0;
        var lazy = new TreeItem<string> { Id = "lazy", Label = "Lazy", Value = "lazy", HasChildren = true };
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { lazy })
            .Add(tree => tree.Searchable, true)
            .Add(tree => tree.ExpandAsync, _ =>
            {
                loads++;
                return Task.FromResult<IReadOnlyList<TreeItem<string>>>(
                    [new TreeItem<string> { Id = "hidden", Label = "Hidden", Value = "hidden" }]);
            }));

        cut.Find("[data-slot='tree-search-input']").Input(new ChangeEventArgs { Value = "hidden" });

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='tree-no-results']")));
        Assert.Equal(0, loads);

        // Expanding the branch is still an explicit user action and loads the children.
        cut.Find("[data-slot='tree-search-clear']").Click();
        cut.Find("[data-tree-key='lazy'] [data-slot='tree-item-toggle']").Click();
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(1, loads);
            Assert.NotNull(cut.Find("[data-tree-key='hidden']"));
        });
    }

    [Fact]
    public void Tree_DefaultConfigurationDoesNotRenderTheSearchField()
    {
        var cut = RenderSearchTree(searchable: false);

        Assert.Empty(cut.FindAll("[data-slot='tree-search-input']"));
        Assert.Equal(3, cut.FindAll("[data-slot='tree-item']").Count);
    }

    // ------------------------------------------------------------- Cascader

    [Fact]
    public void Cascader_SearchMinLengthKeepsTheColumnsUntilEnoughCharacters()
    {
        var cut = RenderCascader(parameters => parameters.Add(cascader => cascader.SearchMinLength, 3));
        Open(cut);
        var input = cut.Find("[data-slot='cascader-input']");

        input.Input(new ChangeEventArgs { Value = "to" });
        Assert.Empty(cut.FindAll("[data-search-result='true']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='cascader-column']"));

        input.Input(new ChangeEventArgs { Value = "tok" });

        cut.WaitForAssertion(() =>
        {
            var row = Assert.Single(cut.FindAll("[data-search-result='true']"));
            Assert.Contains("Tokyo", row.TextContent);
        });
    }

    [Fact]
    public void Cascader_SearchDebounceAppliesTheLatestQueryAfterTheDelay()
    {
        var cut = RenderCascader(parameters => parameters.Add(cascader => cascader.SearchDebounce, 300));
        Open(cut);

        cut.Find("[data-slot='cascader-input']").Input(new ChangeEventArgs { Value = "tok" });

        // Still on the column view: the query is not applied synchronously.
        Assert.Empty(cut.FindAll("[data-search-result='true']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='cascader-column']"));

        cut.WaitForAssertion(
            () =>
            {
                var row = Assert.Single(cut.FindAll("[data-search-result='true']"));
                Assert.Contains("Tokyo", row.TextContent);
            },
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Cascader_MaxSearchResultsCapsTheResultList()
    {
        var options = Enumerable.Range(1, 5)
            .Select(index => new CascaderOption
            {
                Id = $"city{index}",
                Label = $"City {index}",
                Value = $"city{index}",
            })
            .ToList();

        var cut = Render<Cascader<string>>(parameters => parameters
            .Add(cascader => cascader.Options, options)
            .Add(cascader => cascader.MaxSearchResults, 2));
        Open(cut);

        cut.Find("[data-slot='cascader-input']").Input(new ChangeEventArgs { Value = "city" });

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-search-result='true']").Count));
    }

    [Fact]
    public void Cascader_SearchEmptyTextIsUsedWhenNothingMatches()
    {
        var cut = RenderCascader(parameters => parameters
            .Add(cascader => cascader.SearchEmptyText, "Nothing here"));
        Open(cut);

        cut.Find("[data-slot='cascader-input']").Input(new ChangeEventArgs { Value = "zzz" });

        cut.WaitForAssertion(() =>
            Assert.Equal("Nothing here", cut.Find("[data-slot='cascader-empty']").TextContent.Trim()));
    }

    [Fact]
    public void Cascader_VirtualizeRendersTheColumnsAndTheSearchResults()
    {
        var cut = RenderCascader(parameters => parameters
            .Add(cascader => cascader.Virtualize, true)
            .Add(cascader => cascader.VirtualizeItemSize, 28f));
        Open(cut);

        Assert.Contains(cut.FindAll("[data-slot='cascader-item']"), row => row.TextContent.Contains("Asia"));
        Assert.Contains(cut.FindAll("[data-slot='cascader-item']"), row => row.TextContent.Contains("Europe"));

        cut.Find("[data-slot='cascader-input']").Input(new ChangeEventArgs { Value = "tok" });

        cut.WaitForAssertion(() =>
        {
            var row = Assert.Single(cut.FindAll("[data-search-result='true']"));
            Assert.Contains("Tokyo", row.TextContent);
            Assert.NotEmpty(row.QuerySelectorAll("mark"));
        });
    }

    [Fact]
    public void Cascader_VirtualizeKeepsAsynchronousLevelsWorking()
    {
        var options = new List<CascaderOption<string>>
        {
            new() { Id = "asia", Label = "Asia", Value = "asia", HasChildren = true },
        };
        var loads = 0;

        var cut = Render<Cascader<string>>(parameters => parameters
            .Add(cascader => cascader.Options, options)
            .Add(cascader => cascader.Virtualize, true)
            .Add(cascader => cascader.AsyncLoader, option =>
            {
                loads++;
                Assert.Equal("asia", option.Key);
                return Task.FromResult<IReadOnlyList<CascaderOption<string>>>(
                    [new CascaderOption { Id = "japan", Label = "Japan", Value = "japan" }]);
            }));
        Open(cut);

        ClickRow(cut, "Asia");

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(1, loads);
            Assert.Contains(cut.FindAll("[data-slot='cascader-item']"), row => row.TextContent.Contains("Japan"));
        });
    }

    [Fact]
    public void Cascader_DefaultSearchBehaviourRemainsImmediate()
    {
        var cut = RenderCascader();
        Open(cut);

        cut.Find("[data-slot='cascader-input']").Input(new ChangeEventArgs { Value = "tok" });

        var row = Assert.Single(cut.FindAll("[data-search-result='true']"));
        Assert.Contains("Tokyo", row.TextContent);
    }

    // -------------------------------------------------------------- helpers

    private IRenderedComponent<Tree<string>> RenderSearchTree(
        bool searchable = true,
        IReadOnlyList<TreeItem<string>>? items = null,
        Action<ComponentParameterCollectionBuilder<Tree<string>>>? configure = null) =>
        Render<Tree<string>>(parameters =>
        {
            parameters.Add(tree => tree.Items, items ?? TreeItems());
            parameters.Add(tree => tree.Searchable, searchable);
            configure?.Invoke(parameters);
        });

    private static TreeItem<string>[] TreeItems() =>
    [
        Branch("folder", "Folder", Node("child", "Child")),
        Node("readme", "Readme"),
        Node("notes", "Notes"),
    ];

    private static TreeItem<string> Node(string id, string label) =>
        new() { Id = id, Label = label, Value = $"{id}-value" };

    private static TreeItem<string> Branch(string id, string label, params TreeItem<string>[] children) =>
        new() { Id = id, Label = label, Value = $"{id}-value", Children = children };

    private IRenderedComponent<Cascader<string>> RenderCascader(
        Action<ComponentParameterCollectionBuilder<Cascader<string>>>? configure = null) =>
        Render<Cascader<string>>(parameters =>
        {
            parameters.Add(cascader => cascader.Options, CascaderOptions());
            configure?.Invoke(parameters);
        });

    private static IReadOnlyList<CascaderOption<string>> CascaderOptions() =>
    [
        new CascaderOption
        {
            Id = "asia",
            Label = "Asia",
            Value = "asia",
            Children =
            [
                new CascaderOption
                {
                    Id = "japan",
                    Label = "Japan",
                    Value = "japan",
                    Children =
                    [
                        new CascaderOption { Id = "tokyo", Label = "Tokyo", Value = "tokyo" },
                        new CascaderOption { Id = "osaka", Label = "Osaka", Value = "osaka" },
                    ],
                },
                new CascaderOption { Id = "china", Label = "China", Value = "china" },
            ],
        },
        new CascaderOption
        {
            Id = "europe",
            Label = "Europe",
            Value = "europe",
            Children =
            [
                new CascaderOption { Id = "france", Label = "France", Value = "france" },
                new CascaderOption { Id = "spain", Label = "Spain", Value = "spain" },
            ],
        },
    ];

    private static void Open(IRenderedComponent<Cascader<string>> cut)
    {
        cut.Find("[data-slot='cascader-trigger']").Click();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='cascader-panel']")));
    }

    private static IElement Row(IRenderedComponent<Cascader<string>> cut, string label) =>
        cut.FindAll("[data-slot='cascader-item']")
            .First(item => item.TextContent.Contains(label, StringComparison.Ordinal));

    private static void ClickRow(IRenderedComponent<Cascader<string>> cut, string label) =>
        Row(cut, label).Click();
}
