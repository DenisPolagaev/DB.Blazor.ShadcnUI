using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Select/Combobox parity: multiple selection, chips, select-all, filtering, virtualization
/// and the server-side <c>ItemsProvider</c>, without changing the single-value paths.
/// </summary>
public class SelectComboboxAdvancedTests : BunitContext
{
    public SelectComboboxAdvancedTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void Select_Multiple_RendersChipsTogglesValuesAndRemovesThem()
    {
        IReadOnlyList<string>? changed = null;
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.Items, ["Apple", "Banana", "Cherry"])
            .Add(component => component.Values, ["Apple", "Banana"])
            .Add(component => component.ValuesChanged,
                EventCallback.Factory.Create<IReadOnlyList<string>>(this, values => changed = values)));

        var chips = cut.FindAll("[data-slot='select-chip']");
        Assert.Equal(2, chips.Count);
        Assert.Equal("Apple", chips[0].GetAttribute("data-value"));
        Assert.Equal("Banana", chips[1].GetAttribute("data-value"));
        Assert.Null(cut.Find("[data-slot='select-trigger']").GetAttribute("data-placeholder"));
        Assert.Equal("true", cut.Find("[data-slot='select-content']").GetAttribute("aria-multiselectable"));

        cut.FindAll("[data-slot='select-item']")[2].Click();

        Assert.Equal(new[] { "Apple", "Banana", "Cherry" }, cut.Instance.SelectedValues);
        Assert.Equal(3, changed!.Count);
        Assert.Equal(3, cut.FindAll("[data-slot='select-chip']").Count);

        cut.FindAll("[data-slot='select-chip-remove']")[0].Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(new[] { "Banana", "Cherry" }, cut.Instance.SelectedValues);
            Assert.Equal(new[] { "Banana", "Cherry" }, changed);
        });
    }

    [Fact]
    public void Select_Items_TriggerOpensAndClosesTheRenderedContent()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.Items, ["A", "B", "C"]));

        Assert.True(cut.Find("[data-slot='select-content']").HasAttribute("hidden"));

        cut.Find("[data-slot='select-trigger']").Click();

        Assert.False(cut.Find("[data-slot='select-content']").HasAttribute("hidden"));
        Assert.Equal("open", cut.Find("[data-slot='select-content']").GetAttribute("data-state"));

        cut.Find("[data-slot='select-trigger']").Click();

        cut.WaitForAssertion(() =>
        {
            var content = cut.Find("[data-slot='select-content']");
            Assert.True(content.HasAttribute("hidden"));
            Assert.Equal("closed", content.GetAttribute("data-state"));
        });
    }

    [Fact]
    public void Select_Items_ProgrammaticOpenReachesTheRenderedContent()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Items, ["A", "B", "C"]));

        cut.InvokeAsync(() => cut.Instance.ShowAsync());

        Assert.Equal("open", cut.Find("[data-slot='select-content']").GetAttribute("data-state"));

        cut.InvokeAsync(() => cut.Instance.CloseAsync());

        cut.WaitForAssertion(() =>
            Assert.Equal("closed", cut.Find("[data-slot='select-content']").GetAttribute("data-state")));
    }

    [Fact]
    public void Combobox_Items_ProgrammaticOpenReachesTheRenderedContent()
    {
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(component => component.Items, ["A", "B", "C"]));

        Assert.Empty(cut.FindAll("[data-slot='combobox-content']"));

        cut.InvokeAsync(() => cut.Instance.ShowAsync());

        Assert.Equal("open", cut.Find("[data-slot='combobox-content']").GetAttribute("data-state"));

        cut.InvokeAsync(() => cut.Instance.CloseAsync());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='combobox-content']")));
    }

    [Fact]
    public void Select_Multiple_MaxSelectedLabelsCollapsesTheOverflow()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.Items, ["A", "B", "C", "D"])
            .Add(component => component.DefaultValues, ["A", "B", "C", "D"])
            .Add(component => component.MaxSelectedLabels, 2));

        Assert.Equal(2, cut.FindAll("[data-slot='select-chip']").Count);
        Assert.Equal("+2", cut.Find("[data-slot='select-chip-overflow']").TextContent.Trim());
    }

    [Fact]
    public void Select_SelectAll_TogglesTheCurrentlyLoadedItems()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.SelectAll, true)
            .Add(component => component.Items, ["A", "B", "C"]));

        Assert.Empty(cut.Instance.SelectedValues);

        cut.Find("[data-slot='select-all']").Click();

        cut.WaitForAssertion(() =>
            Assert.Equal(new[] { "A", "B", "C" }, cut.Instance.SelectedValues));
        Assert.Equal("true", cut.Find("[data-slot='select-all']").GetAttribute("aria-selected"));

        cut.Find("[data-slot='select-all']").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.Instance.SelectedValues));
    }

    [Fact]
    public void Select_AllowFiltering_NarrowsItemsAndShowsTheEmptyState()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Items, ["Alpha", "Beta", "Gamma"])
            .Add(component => component.AllowFiltering, true));

        var filter = cut.Find("[data-slot='select-filter-input']");
        filter.Input("be");

        cut.WaitForAssertion(() =>
        {
            var items = cut.FindAll("[data-slot='select-item']");
            Assert.Single(items);
            Assert.Contains("Beta", items[0].TextContent);
        });

        cut.Find("[data-slot='select-filter-input']").Input("zz");

        cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("[data-slot='select-item']"));
            Assert.NotEmpty(cut.FindAll("[data-slot='select-empty']"));
        });
    }

    [Fact]
    public void Select_Virtualize_RendersTheWindowForLargeItemLists()
    {
        var items = Enumerable.Range(1, 200).Select(index => $"Item {index}").ToArray();
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Items, items)
            .Add(component => component.Virtualize, true)
            .Add(component => component.VirtualizeItemSize, 24f));

        cut.Find("[data-slot='select-trigger']").Click();

        cut.WaitForAssertion(() =>
        {
            var virtualize = cut.FindComponent<Virtualize<string>>();
            Assert.Equal(24f, virtualize.Instance.ItemSize);
            Assert.NotEmpty(cut.FindAll("[data-slot='select-item']"));
        });
    }

    [Fact]
    public void Select_ItemsProvider_LoadsFiltersAndSelects()
    {
        var calls = new List<ComboboxItemsQuery>();
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.AllowFiltering, true)
            .Add(component => component.ItemsProviderTake, 7)
            .Add(component => component.ItemsProvider, (SelectItemsProvider<string>)((query, _) =>
            {
                calls.Add(query);
                var results = query.Search switch
                {
                    "re" => new[] { "React" },
                    "vu" => new[] { "Vue" },
                    _ => new[] { "React", "Vue", "Svelte" },
                };
                return Task.FromResult(new ComboboxItemsResult<string>(results));
            })));

        cut.Find("[data-slot='select-trigger']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains(calls, query => query.Search == string.Empty && query.Take == 7);
            Assert.Equal(3, cut.FindAll("[data-slot='select-item']").Count);
        });

        cut.Find("[data-slot='select-filter-input']").Input("re");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains(calls, query => query.Search == "re");
            var items = cut.FindAll("[data-slot='select-item']");
            Assert.Single(items);
            Assert.Contains("React", items[0].TextContent);
        });

        cut.Find("[data-slot='select-item']").Click();

        Assert.Equal("React", cut.Instance.SelectedValue);
    }

    [Fact]
    public void Select_SingleValuePathStillClosesAndSelects()
    {
        string? changed = null;
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Items, ["Apple", "Banana"])
            .Add(component => component.Value, "Apple")
            .Add(component => component.ValueChanged,
                EventCallback.Factory.Create<string?>(this, value => changed = value)));

        Assert.Empty(cut.FindAll("[data-slot='select-chip']"));
        Assert.Equal("Apple", cut.Find("[data-slot='select-value']").TextContent.Trim());

        cut.FindAll("[data-slot='select-item']")[1].Click();

        Assert.Equal("Banana", changed);
        Assert.Equal("Banana", cut.Find("[data-slot='select-value']").TextContent.Trim());
        Assert.Equal("closed", cut.Find("[data-slot='select-trigger']").GetAttribute("data-state"));
    }

    [Fact]
    public void Combobox_SelectAll_TogglesTheLoadedMultipleValues()
    {
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.SelectAll, true)
            .Add(component => component.Items, ["Alpha", "Beta"]));

        Assert.True(cut.Instance.ShowSelectAll, "select-all row is not meaningful");
        cut.Find("[data-slot='combobox-trigger']").Click();
        Assert.True(cut.Instance.IsOpen, "combobox did not open");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-slot='combobox-select-all']")));

        cut.Find("[data-slot='combobox-select-all']").Click();

        cut.WaitForAssertion(() =>
            Assert.Equal(new[] { "Alpha", "Beta" }, cut.Instance.SelectedValues));
        Assert.Equal("true", cut.Find("[data-slot='combobox-select-all']").GetAttribute("aria-selected"));

        cut.Find("[data-slot='combobox-select-all']").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.Instance.SelectedValues));
    }

    [Fact]
    public void Combobox_Virtualize_RendersTheWindowForLargeItemLists()
    {
        var items = Enumerable.Range(1, 100).Select(index => $"Item {index}").ToArray();
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(component => component.Items, items)
            .Add(component => component.Virtualize, true)
            .Add(component => component.VirtualizeItemSize, 30f));

        cut.Find("[data-slot='combobox-trigger']").Click();

        cut.WaitForAssertion(() =>
        {
            var virtualize = cut.FindComponent<Virtualize<string>>();
            Assert.Equal(30f, virtualize.Instance.ItemSize);
            Assert.NotEmpty(cut.FindAll("[data-slot='combobox-item']"));
        });
    }
}
