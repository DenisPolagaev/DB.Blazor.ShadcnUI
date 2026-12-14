using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The P1 accessibility contract of the option lists: <c>aria-setsize</c>/<c>aria-posinset</c> stay
/// truthful while <c>Virtualize</c> renders only a window of options (and while a filter narrows
/// the list), and a <c>Select</c>/<c>Combobox</c> inside a <c>Field</c> reuses the field's control
/// id, description ids and invalid state without hand-wired <c>Id</c>/<c>For</c>.
/// </summary>
public class SelectVirtualizationA11yTests : BunitContext
{
    public SelectVirtualizationA11yTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void Select_VirtualizedItemsCarrySetSizeAndSequentialPositions()
    {
        var items = Enumerable.Range(1, 30).Select(index => $"Item {index}").ToArray();
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Items, items)
            .Add(component => component.Virtualize, true)
            .Add(component => component.VirtualizeItemSize, 24f));

        cut.Find("[data-slot='select-trigger']").Click();

        cut.WaitForAssertion(() =>
        {
            var options = cut.FindAll("[data-slot='select-item']");
            Assert.NotEmpty(options);

            var positions = new List<int>(options.Count);
            foreach (var option in options)
            {
                var index = Array.IndexOf(items, option.TextContent.Trim());
                Assert.InRange(index, 0, items.Length - 1);

                // The window is only a slice of the list, but the reported size and position are
                // those of the whole list: "n of 30", not "n of <rendered options>".
                Assert.Equal("30", option.GetAttribute("aria-setsize"));
                Assert.Equal(
                    (index + 1).ToString(CultureInfo.InvariantCulture),
                    option.GetAttribute("aria-posinset"));
                positions.Add(index + 1);
            }

            // The rendered window is contiguous, so the positions form an ascending run.
            Assert.Equal(
                Enumerable.Range(positions[0], positions.Count).ToArray(),
                positions.ToArray());
        });
    }

    [Fact]
    public void Select_FilteredListUsesTheFilteredCount()
    {
        var items = new[] { "Apple", "Apricot", "Banana", "Blueberry", "Cherry" };
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Items, items)
            .Add(component => component.AllowFiltering, true));

        cut.Find("[data-slot='select-filter-input']").Input("ap");

        cut.WaitForAssertion(() =>
        {
            var options = cut.FindAll("[data-slot='select-item']");
            Assert.Equal(2, options.Count);
            Assert.Equal("1", options[0].GetAttribute("aria-posinset"));
            Assert.Equal("2", options[1].GetAttribute("aria-posinset"));
            Assert.All(options, option => Assert.Equal("2", option.GetAttribute("aria-setsize")));
        });
    }

    [Fact]
    public void Select_ItemsProviderOmitsTheUnknownTotal()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.ItemsProvider, (SelectItemsProvider<string>)((_, _) =>
                Task.FromResult(new ComboboxItemsResult<string>(["React", "Vue"])))));

        cut.Find("[data-slot='select-trigger']").Click();

        cut.WaitForAssertion(() =>
        {
            var options = cut.FindAll("[data-slot='select-item']");
            Assert.Equal(2, options.Count);

            // One page of an unknown result set: a total would be a guess, so it is omitted while
            // the position inside the page is still reported.
            Assert.All(options, option => Assert.Null(option.GetAttribute("aria-setsize")));
            Assert.Equal("1", options[0].GetAttribute("aria-posinset"));
            Assert.Equal("2", options[1].GetAttribute("aria-posinset"));
        });
    }

    [Fact]
    public void Select_ItemsProviderReportsTheTotalWhenItIsKnown()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.ItemsProvider, (SelectItemsProvider<string>)((_, _) =>
                Task.FromResult(new ComboboxItemsResult<string>(["React", "Vue"], 40)))));

        cut.Find("[data-slot='select-trigger']").Click();

        cut.WaitForAssertion(() =>
        {
            var options = cut.FindAll("[data-slot='select-item']");
            Assert.Equal(2, options.Count);
            Assert.All(options, option => Assert.Equal("40", option.GetAttribute("aria-setsize")));
            Assert.Equal("1", options[0].GetAttribute("aria-posinset"));
            Assert.Equal("2", options[1].GetAttribute("aria-posinset"));
        });
    }

    [Fact]
    public void Select_StandaloneTriggerKeepsTheGeneratedId()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.Items, new[] { "Oslo", "Bergen" }));

        var trigger = cut.Find("[data-slot='select-trigger']");
        Assert.Equal(cut.Instance.TriggerId, trigger.GetAttribute("id"));
        Assert.Null(trigger.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Select_FieldWiresTheTriggerIdDescriptionAndInvalidState()
    {
        var cut = Render<Field>(parameters => parameters
            .Add(field => field.Invalid, true)
            .AddChildContent(builder =>
            {
                AddPart<FieldLabel>(builder, 0, "City");
                AddSelect(builder, 5, ["Oslo", "Bergen"]);
                AddPart<FieldDescription>(builder, 10, "Where you live.");
            }));

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find("[data-slot='select-trigger']");
            var controlId = trigger.GetAttribute("id");

            Assert.False(string.IsNullOrWhiteSpace(controlId));
            Assert.EndsWith("-control", controlId!, StringComparison.Ordinal);
            Assert.Equal(controlId, cut.Find("[data-slot='field-label']").GetAttribute("for"));
            Assert.Equal(controlId, cut.Find("[data-slot='select-content']").GetAttribute("aria-labelledby"));

            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
            Assert.Equal(descriptionId, trigger.GetAttribute("aria-describedby"));

            Assert.Equal("true", trigger.GetAttribute("aria-invalid"));
            Assert.Equal("true", trigger.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void Select_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = Render<Field>(parameters => parameters
            .AddChildContent(builder =>
            {
                AddPart<FieldLabel>(builder, 0, "City", ("For", "city"));
                AddSelect(builder, 5, ["Oslo", "Bergen"], id: "city");
                AddPart<FieldDescription>(builder, 10, "Where you live.");
            }));

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find("[data-slot='select-trigger']");
            Assert.Equal("city", trigger.GetAttribute("id"));
            Assert.Equal("city", cut.Find("[data-slot='field-label']").GetAttribute("for"));
            Assert.Equal(
                cut.Find("[data-slot='field-description']").GetAttribute("id"),
                trigger.GetAttribute("aria-describedby"));
        });
    }

    [Fact]
    public void Combobox_VirtualizedItemsCarrySetSizeAndSequentialPositions()
    {
        var items = Enumerable.Range(1, 30).Select(index => $"Item {index}").ToArray();
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(component => component.Items, items)
            .Add(component => component.Virtualize, true)
            .Add(component => component.VirtualizeItemSize, 30f));

        cut.Find("[data-slot='combobox-trigger']").Click();

        cut.WaitForAssertion(() =>
        {
            var options = cut.FindAll("[data-slot='combobox-item']");
            Assert.NotEmpty(options);

            var positions = new List<int>(options.Count);
            foreach (var option in options)
            {
                var index = Array.IndexOf(items, option.TextContent.Trim());
                Assert.InRange(index, 0, items.Length - 1);

                Assert.Equal("30", option.GetAttribute("aria-setsize"));
                Assert.Equal(
                    (index + 1).ToString(CultureInfo.InvariantCulture),
                    option.GetAttribute("aria-posinset"));
                positions.Add(index + 1);
            }

            Assert.Equal(
                Enumerable.Range(positions[0], positions.Count).ToArray(),
                positions.ToArray());
        });
    }

    [Fact]
    public void Combobox_FilteredListUsesTheFilteredCount()
    {
        var items = new[] { "Apple", "Apricot", "Banana", "Blueberry", "Cherry" };
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(component => component.Items, items));

        cut.Find("[data-slot='combobox-trigger']").Click();
        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll("[data-slot='combobox-item']").Count));

        cut.Find("input[role='combobox']").Input("ap");

        cut.WaitForAssertion(() =>
        {
            var options = cut.FindAll("[data-slot='combobox-item']");
            Assert.Equal(2, options.Count);
            Assert.Equal("1", options[0].GetAttribute("aria-posinset"));
            Assert.Equal("2", options[1].GetAttribute("aria-posinset"));
            Assert.All(options, option => Assert.Equal("2", option.GetAttribute("aria-setsize")));
        });
    }

    [Fact]
    public void Combobox_FieldWiresTheInputAndInvalidState()
    {
        var cut = Render<Field>(parameters => parameters
            .Add(field => field.Invalid, true)
            .AddChildContent(builder =>
            {
                AddPart<FieldLabel>(builder, 0, "City");
                AddCombobox(builder, 5, ["Oslo", "Bergen"]);
                AddPart<FieldDescription>(builder, 10, "Where you live.");
            }));

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input[role='combobox']");
            var controlId = input.GetAttribute("id");

            Assert.False(string.IsNullOrWhiteSpace(controlId));
            Assert.EndsWith("-control", controlId!, StringComparison.Ordinal);
            Assert.Equal(controlId, cut.Find("[data-slot='field-label']").GetAttribute("for"));
            Assert.Equal(
                cut.Find("[data-slot='field-description']").GetAttribute("id"),
                input.GetAttribute("aria-describedby"));
            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("true", input.GetAttribute("data-invalid"));
        });
    }

    private static void AddSelect(RenderTreeBuilder builder, int sequence, string[] items, string? id = null)
    {
        builder.OpenComponent<Select<string>>(sequence);
        builder.AddAttribute(sequence + 1, nameof(Select<string>.Items), items);
        if (id is not null)
        {
            builder.AddAttribute(sequence + 2, nameof(Select<string>.Id), id);
        }

        builder.CloseComponent();
    }

    private static void AddCombobox(RenderTreeBuilder builder, int sequence, string[] items)
    {
        builder.OpenComponent<Combobox<string>>(sequence);
        builder.AddAttribute(sequence + 1, nameof(Combobox<string>.Items), items);
        builder.CloseComponent();
    }

    private static void AddPart<TComponent>(
        RenderTreeBuilder builder,
        int sequence,
        string content,
        params (string Name, object Value)[] attributes)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        var index = sequence + 1;
        foreach (var (name, value) in attributes)
        {
            builder.AddAttribute(index++, name, value);
        }

        builder.AddAttribute(index, "ChildContent", (RenderFragment)(child => child.AddContent(0, content)));
        builder.CloseComponent();
    }
}
