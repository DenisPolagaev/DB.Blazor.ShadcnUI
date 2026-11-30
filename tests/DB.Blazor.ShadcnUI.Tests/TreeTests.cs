using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the data-driven <see cref="Tree{TValue}"/> contract: the ARIA tree markup, expand/collapse,
/// lazy loading, selection, tri-state checking, roving focus and the EditForm notification.
/// </summary>
public class TreeTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-tree.js";

    public TreeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindTree");
        module.SetupVoid("unbindTree");
        module.SetupVoid("focusTreeItem");
    }

    [Fact]
    public void Tree_RendersTheAriaTreeHierarchy()
    {
        var cut = RenderSample();

        var root = cut.Find("[data-slot='tree']");
        Assert.Equal("tree", root.GetAttribute("role"));
        Assert.Equal("Files", root.GetAttribute("aria-label"));
        Assert.Equal("single", root.GetAttribute("data-selection-mode"));
        Assert.Null(root.GetAttribute("aria-multiselectable"));

        var items = cut.FindAll("[data-slot='tree-item']");
        Assert.Equal(3, items.Count);
        Assert.Equal("treeitem", items[0].GetAttribute("role"));
        Assert.Equal("1", items[0].GetAttribute("aria-level"));
        Assert.Equal("false", items[0].GetAttribute("aria-expanded"));
        Assert.Equal("folder", items[0].GetAttribute("data-tree-key"));
        Assert.Equal("0", items[0].GetAttribute("tabindex"));
        Assert.Equal("-1", items[1].GetAttribute("tabindex"));
        Assert.Empty(cut.FindAll("[data-slot='tree-group']"));
    }

    [Fact]
    public void Tree_ToggleExpandsAndCollapsesTheNestedGroup()
    {
        var cut = RenderSample();

        cut.Find("[data-tree-key='folder'] [data-slot='tree-item-toggle']").Click();

        Assert.Equal("true", cut.Find("[data-tree-key='folder']").GetAttribute("aria-expanded"));
        Assert.Single(cut.FindAll("[data-slot='tree-group']"));
        Assert.Equal(4, cut.FindAll("[data-slot='tree-item']").Count);
        Assert.Equal("2", cut.Find("[data-tree-key='child']").GetAttribute("aria-level"));
        Assert.Equal("Child", cut.Find("[data-tree-key='child'] [data-slot='tree-item-label']").TextContent.Trim());

        cut.Find("[data-tree-key='folder'] [data-slot='tree-item-toggle']").Click();

        Assert.Equal("false", cut.Find("[data-tree-key='folder']").GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("[data-slot='tree-group']"));
        Assert.Equal(3, cut.FindAll("[data-slot='tree-item']").Count);
    }

    [Fact]
    public async Task Tree_LazyChildrenLoadOnceAndShowTheSpinner()
    {
        var loads = 0;
        var completion = new TaskCompletionSource<IReadOnlyList<TreeItem<string>>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var lazy = new TreeItem<string> { Id = "lazy", Label = "Lazy", HasChildren = true };

        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { lazy })
            .Add(tree => tree.ExpandAsync, _ =>
            {
                loads++;
                return completion.Task;
            }));

        var load = cut.InvokeAsync(() => cut.Instance.ToggleExpandAsync(lazy));

        Assert.NotNull(cut.Find("[data-slot='tree-loading']"));
        Assert.Equal(1, loads);

        completion.SetResult(new[] { Node("child", "Child") });
        await load;

        Assert.Empty(cut.FindAll("[data-slot='tree-loading']"));
        Assert.Equal("Child", cut.Find("[data-tree-key='child'] [data-slot='tree-item-label']").TextContent.Trim());

        // Collapse and expand again: the loaded list is cached.
        await cut.InvokeAsync(() => cut.Instance.ToggleExpandAsync(lazy));
        Assert.Empty(cut.FindAll("[data-slot='tree-group']"));
        await cut.InvokeAsync(() => cut.Instance.ToggleExpandAsync(lazy));
        Assert.Equal(1, loads);
        Assert.Single(cut.FindAll("[data-tree-key='child']"));
    }

    [Fact]
    public void Tree_SingleExpandClosesTheSiblingBranch()
    {
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[]
            {
                Branch("a", "A", Node("a1", "A1")),
                Branch("b", "B", Node("b1", "B1")),
            })
            .Add(tree => tree.SingleExpand, true));

        cut.Find("[data-tree-key='a'] [data-slot='tree-item-toggle']").Click();
        cut.Find("[data-tree-key='b'] [data-slot='tree-item-toggle']").Click();

        Assert.Equal("false", cut.Find("[data-tree-key='a']").GetAttribute("aria-expanded"));
        Assert.Equal("true", cut.Find("[data-tree-key='b']").GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("[data-tree-key='a1']"));
    }

    [Fact]
    public void Tree_SingleSelectionReportsTheValueAndAria()
    {
        string? selected = null;
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, Flat())
            .Add(tree => tree.SelectedValueChanged, value => selected = value));

        cut.Find("[data-tree-key='readme']").Click();

        Assert.Equal("readme-value", selected);
        Assert.Equal("true", cut.Find("[data-tree-key='readme']").GetAttribute("aria-selected"));
        Assert.Equal("false", cut.Find("[data-tree-key='folder']").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Tree_MultipleSelectionTogglesEachNode()
    {
        var selections = new List<IReadOnlyList<string>>();
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, Flat())
            .Add(tree => tree.SelectionMode, TreeSelectionMode.Multiple)
            .Add(tree => tree.SelectedValuesChanged, values => selections.Add(values)));

        Assert.Equal("true", cut.Find("[data-slot='tree']").GetAttribute("aria-multiselectable"));

        cut.Find("[data-tree-key='folder']").Click();
        cut.Find("[data-tree-key='readme']").Click();

        Assert.Equal(2, selections.Count);
        Assert.Equal(new[] { "folder-value", "readme-value" }, selections[^1]);
        Assert.Equal("true", cut.Find("[data-tree-key='folder']").GetAttribute("aria-selected"));
        Assert.Equal("true", cut.Find("[data-tree-key='readme']").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Tree_CheckingABranchChecksEveryDescendant()
    {
        IReadOnlySet<string>? checkedIds = null;
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Branch("p", "Parent", Node("c1", "One"), Node("c2", "Two")) })
            .Add(tree => tree.Checkable, true)
            .Add(tree => tree.CheckedIdsChanged, ids => checkedIds = ids));

        cut.Find("[data-tree-key='p'] [data-slot='tree-checkbox']").Click();

        Assert.NotNull(checkedIds);
        Assert.Equal(new[] { "c1", "c2", "p" }, checkedIds!.OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal("true", cut.Find("[data-tree-key='p']").GetAttribute("aria-checked"));

        cut.Find("[data-tree-key='p'] [data-slot='tree-item-toggle']").Click();
        Assert.Equal("true", cut.Find("[data-tree-key='c1']").GetAttribute("aria-checked"));
        Assert.Equal("true", cut.Find("[data-tree-key='c2']").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Tree_CheckingChildrenDerivesTheParentCheckedAndMixedStates()
    {
        IReadOnlySet<string>? checkedIds = null;
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Branch("p", "Parent", Node("c1", "One"), Node("c2", "Two")) })
            .Add(tree => tree.Checkable, true)
            .Add(tree => tree.CheckedIdsChanged, ids => checkedIds = ids));

        cut.Find("[data-tree-key='p'] [data-slot='tree-item-toggle']").Click();
        cut.FindAll("[data-slot='tree-checkbox']")[1].Click();

        Assert.Equal("mixed", cut.Find("[data-tree-key='p']").GetAttribute("aria-checked"));
        Assert.DoesNotContain("p", checkedIds!);
        Assert.Contains("c1", checkedIds!);

        cut.FindAll("[data-slot='tree-checkbox']")[2].Click();

        Assert.Equal("true", cut.Find("[data-tree-key='p']").GetAttribute("aria-checked"));
        Assert.Contains("p", checkedIds!);
    }

    [Fact]
    public void Tree_AllowCheckParentsFalseLeavesTheParentUnchecked()
    {
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Branch("p", "Parent", Node("c1", "One"), Node("c2", "Two")) })
            .Add(tree => tree.Checkable, true)
            .Add(tree => tree.AllowCheckParents, false)
            .Add(tree => tree.ExpandedIds, new HashSet<string> { "p" }));

        cut.FindAll("[data-slot='tree-checkbox']")[1].Click();

        Assert.Equal("false", cut.Find("[data-tree-key='p']").GetAttribute("aria-checked"));
        Assert.Equal("true", cut.Find("[data-tree-key='c1']").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Tree_DisabledNodeIsNotFocusableOrSelectable()
    {
        var selected = 0;
        var disabled = Node("locked", "Locked");
        disabled.Disabled = true;
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Node("open", "Open"), disabled })
            .Add(tree => tree.SelectedValueChanged, _ => selected++));

        var locked = cut.Find("[data-tree-key='locked']");
        Assert.Equal("true", locked.GetAttribute("aria-disabled"));
        Assert.Equal("-1", locked.GetAttribute("tabindex"));

        locked.Click();
        Assert.Equal(0, selected);
        Assert.Equal("false", cut.Find("[data-tree-key='locked']").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Tree_ArrowKeysMoveFocusAndHomeEndReachTheEdges()
    {
        var cut = Render<Tree<string>>(parameters => parameters.Add(tree => tree.Items, Flat()));

        cut.Find("[data-slot='tree-item'][tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        Assert.Equal("-1", cut.FindAll("[data-slot='tree-item']")[0].GetAttribute("tabindex"));
        Assert.Equal("0", cut.FindAll("[data-slot='tree-item']")[1].GetAttribute("tabindex"));

        cut.Find("[data-slot='tree-item'][tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "Home" });
        Assert.Equal("0", cut.FindAll("[data-slot='tree-item']")[0].GetAttribute("tabindex"));

        cut.Find("[data-slot='tree-item'][tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "End" });
        Assert.Equal("0", cut.FindAll("[data-slot='tree-item']")[2].GetAttribute("tabindex"));
    }

    [Fact]
    public void Tree_EnterSelectsAndRightLeftExpandAndCollapse()
    {
        string? selected = null;
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Branch("p", "Parent", Node("c1", "One")) })
            .Add(tree => tree.SelectedValueChanged, value => selected = value));

        cut.Find("[data-slot='tree-item'][tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("p-value", selected);
        Assert.Equal("true", cut.Find("[data-tree-key='p']").GetAttribute("aria-expanded"));

        cut.Find("[data-slot='tree-item'][tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" });
        Assert.Equal("false", cut.Find("[data-tree-key='p']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Tree_SelectionNotifiesTheEditFormField()
    {
        var model = new TreeFormModel { Path = "folder-value" };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Tree<string>>(0);
                builder.AddAttribute(1, "Items", Flat());
                builder.AddAttribute(2, "SelectedValue", model.Path);
                builder.AddAttribute(3, "SelectedValueChanged", EventCallback.Factory.Create<string?>(
                    this,
                    value => model.Path = value!));
                builder.AddAttribute(4, "ValueExpression", (Expression<Func<string?>>)(() => model.Path));
                builder.CloseComponent();
            })));

        cut.Find("[data-tree-key='readme']").Click();

        Assert.Equal("readme-value", model.Path);
        Assert.NotNull(changed);
        Assert.Equal(nameof(TreeFormModel.Path), changed!.Value.FieldName);
        Assert.Equal(context.Field(nameof(TreeFormModel.Path)), changed!.Value);
    }

    [Fact]
    public void Tree_RendersCustomIconsAndTheEmptyState()
    {
        var icon = Node("with-icon", "With icon");
        icon.Icon = (RenderFragment)(builder => builder.AddContent(0, "ICON"));
        var cut = Render<Tree<string>>(parameters => parameters.Add(tree => tree.Items, new[] { icon }));

        Assert.Equal("ICON", cut.Find("[data-slot='tree-item-icon']").TextContent.Trim());

        var empty = Render<Tree<string>>(parameters => parameters.Add(tree => tree.Items, Array.Empty<TreeItem<string>>()));
        Assert.Equal("No results.", empty.Find("[data-slot='tree-empty']").TextContent.Trim());
    }

    [Fact]
    public void Tree_ShowsConnectorLinesWhenRequested()
    {
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Branch("p", "Parent", Node("c1", "One")) })
            .Add(tree => tree.ShowLines, true)
            .Add(tree => tree.ExpandedIds, new HashSet<string> { "p" }));

        Assert.Equal("true", cut.Find("[data-slot='tree']").GetAttribute("data-show-lines"));
        Assert.Contains("border-l", cut.Find("[data-slot='tree-group']").ClassName);
    }

    [Fact]
    public void Tree_ControlledExpandedIdsDriveTheInitialStateAndReportChanges()
    {
        IReadOnlySet<string>? expanded = null;
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Branch("p", "Parent", Node("c1", "One")) })
            .Add(tree => tree.ExpandedIds, new HashSet<string> { "p" })
            .Add(tree => tree.ExpandedIdsChanged, ids => expanded = ids));

        Assert.True(cut.Find("[data-tree-key='p']").GetAttribute("aria-expanded") == "true");

        cut.Find("[data-tree-key='p'] [data-slot='tree-item-toggle']").Click();
        Assert.NotNull(expanded);
        Assert.DoesNotContain("p", expanded!);
    }

    [Fact]
    public void Tree_ControlledCheckedIdsSeedTheMixedState()
    {
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Branch("p", "Parent", Node("c1", "One"), Node("c2", "Two")) })
            .Add(tree => tree.Checkable, true)
            .Add(tree => tree.CheckedIds, new HashSet<string> { "c1" })
            .Add(tree => tree.ExpandedIds, new HashSet<string> { "p" }));

        Assert.Equal("mixed", cut.Find("[data-tree-key='p']").GetAttribute("aria-checked"));
        Assert.Equal("true", cut.Find("[data-tree-key='c1']").GetAttribute("aria-checked"));
        Assert.Equal("false", cut.Find("[data-tree-key='c2']").GetAttribute("aria-checked"));
    }

    private IRenderedComponent<Tree<string>> RenderSample() =>
        Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, Flat())
            .Add(tree => tree.AriaLabel, "Files"));

    private static TreeItem<string>[] Flat() =>
    [
        Branch("folder", "Folder", Node("child", "Child")),
        Node("readme", "Readme"),
        Node("notes", "Notes"),
    ];

    private static TreeItem<string> Node(string id, string label) =>
        new() { Id = id, Label = label, Value = $"{id}-value" };

    private static TreeItem<string> Branch(string id, string label, params TreeItem<string>[] children) =>
        new() { Id = id, Label = label, Value = $"{id}-value", Children = children };

    private sealed class TreeFormModel
    {
        public string? Path { get; set; }
    }
}


