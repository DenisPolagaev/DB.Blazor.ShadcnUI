using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The generic value families bind an arbitrary <c>TItem</c> (not only a string): records are
/// compared structurally, the selected content comes from the registered item, and the DOM still
/// receives a string through <c>ToStringFunc</c>.
/// </summary>
public class GenericValueTests : BunitContext
{
    public GenericValueTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    private sealed record Person(int Id, string Name);

    [Fact]
    public void Select_RecordValue_RendersTheSelectedItemAndRaisesTheRecord()
    {
        var alice = new Person(1, "Alice");
        var bob = new Person(2, "Bob");
        Person? changed = null;

        var cut = Render<Select<Person>>(parameters =>
        {
            parameters.Add(p => p.Value, alice);
            parameters.Add(p => p.ValueChanged,
                EventCallback.Factory.Create<Person?>(this, value => changed = value));
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<SelectTrigger<Person>>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger =>
                {
                    trigger.OpenComponent<SelectValue<Person>>(0);
                    trigger.CloseComponent();
                }));
                builder.CloseComponent();

                builder.OpenComponent<SelectContent<Person>>(10);
                builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
                {
                    AddSelectItem(content, 0, alice);
                    AddSelectItem(content, 10, bob);
                }));
                builder.CloseComponent();
            });
        });

        Assert.Equal(alice, cut.Instance.SelectedValue);
        cut.WaitForAssertion(() =>
            Assert.Equal("Alice", cut.Find("[data-slot='select-value']").TextContent.Trim()));

        cut.FindAll("[data-slot='select-item']")[1].Click();

        Assert.Equal(bob, changed);
        Assert.Equal(bob, cut.Instance.SelectedValue);
        cut.WaitForAssertion(() =>
            Assert.Equal("Bob", cut.Find("[data-slot='select-value']").TextContent.Trim()));
    }

    [Fact]
    public void RadioGroup_NullableInt_SelectsTheTypedValue()
    {
        int? changed = null;

        var cut = Render<RadioGroup<int?>>(parameters =>
        {
            parameters.Add(p => p.Value, (int?)1);
            parameters.Add(p => p.ValueChanged,
                EventCallback.Factory.Create<int?>(this, value => changed = value));
            parameters.AddChildContent(builder =>
            {
                AddRadioItem(builder, 0, 1);
                AddRadioItem(builder, 10, 2);
            });
        });

        Assert.Equal("checked", cut.FindAll("[data-slot='radio-group-item']")[0].GetAttribute("data-state"));

        cut.FindAll("[data-slot='radio-group-item']")[1].Click();

        Assert.Equal(2, changed);
        Assert.Equal((int?)2, cut.Instance.SelectedValue);
    }

    [Fact]
    public void Combobox_RecordValue_FiltersByToStringFuncAndSelects()
    {
        var alice = new Person(1, "Alice");
        var bob = new Person(2, "Bob");
        Person? changed = null;

        var cut = Render<Combobox<Person>>(parameters =>
        {
            parameters.Add(p => p.ToStringFunc, (Func<Person?, string?>)(person => person?.Name));
            parameters.Add(p => p.ValueChanged,
                EventCallback.Factory.Create<Person?>(this, value => changed = value));
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<ComboboxInput<Person>>(0);
                builder.CloseComponent();

                builder.OpenComponent<ComboboxContent<Person>>(10);
                builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
                {
                    content.OpenComponent<ComboboxList>(0);
                    content.AddAttribute(1, "ChildContent", (RenderFragment)(list =>
                    {
                        AddComboboxItem(list, 0, alice);
                        AddComboboxItem(list, 10, bob);
                    }));
                    content.CloseComponent();
                }));
                builder.CloseComponent();
            });
        });

        cut.Find("input[role='combobox']").Input("Bo");

        cut.WaitForAssertion(() =>
        {
            var items = cut.FindAll("[data-slot='combobox-item']");
            Assert.Single(items);
            Assert.Equal("Bob", items[0].TextContent.Trim());
        });

        cut.Find("[data-slot='combobox-item']").Click();

        Assert.Equal(bob, changed);
        Assert.Equal(bob, cut.Instance.SelectedValue);
        cut.WaitForAssertion(() =>
            Assert.Equal("Bob", cut.Find("input[role='combobox']").GetAttribute("value")));
    }

    [Fact]
    public void Tabs_RecordValue_ActivatesTheMatchingPanel()
    {
        var first = new Person(1, "One");
        var second = new Person(2, "Two");

        var cut = Render<Tabs<Person>>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, first);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<TabsList<Person>>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(list =>
                {
                    AddTabTrigger(list, 0, first, "One");
                    AddTabTrigger(list, 10, second, "Two");
                }));
                builder.CloseComponent();

                AddTabContent(builder, 20, first, "One panel");
                AddTabContent(builder, 30, second, "Two panel");
            });
        });

        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[0].GetAttribute("data-state"));
        Assert.Equal("inactive", cut.FindAll("[data-slot='tabs-trigger']")[1].GetAttribute("data-state"));

        cut.FindAll("[data-slot='tabs-trigger']")[1].Click();

        Assert.Equal("inactive", cut.FindAll("[data-slot='tabs-trigger']")[0].GetAttribute("data-state"));
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[1].GetAttribute("data-state"));
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-content']")[1].GetAttribute("data-state"));
    }

    [Fact]
    public void Accordion_RecordValues_TogglesByValue()
    {
        var first = new Person(1, "One");
        var second = new Person(2, "Two");

        var cut = Render<Accordion<Person>>(parameters =>
        {
            parameters.Add(p => p.Type, AccordionType.Multiple);
            parameters.Add(p => p.DefaultValues, new[] { first });
            parameters.AddChildContent(builder =>
            {
                AddAccordionItem(builder, 0, first, "One");
                AddAccordionItem(builder, 10, second, "Two");
            });
        });

        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[0].GetAttribute("data-state"));
        Assert.Equal("closed", cut.FindAll("[data-slot='accordion-item']")[1].GetAttribute("data-state"));

        cut.FindAll("[data-slot='accordion-trigger']")[1].Click();

        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[0].GetAttribute("data-state"));
        Assert.Equal("open", cut.FindAll("[data-slot='accordion-item']")[1].GetAttribute("data-state"));
    }

    private static void AddSelectItem(RenderTreeBuilder builder, int sequence, Person person)
    {
        builder.OpenComponent<SelectItem<Person>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", person);
        builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(content => content.AddContent(0, person.Name)));
        builder.CloseComponent();
    }

    private static void AddRadioItem(RenderTreeBuilder builder, int sequence, int? value)
    {
        builder.OpenComponent<RadioGroupItem<int?>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.CloseComponent();
    }

    private static void AddComboboxItem(RenderTreeBuilder builder, int sequence, Person person)
    {
        builder.OpenComponent<ComboboxItem<Person>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", person);
        builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(content => content.AddContent(0, person.Name)));
        builder.CloseComponent();
    }

    private static void AddTabTrigger(RenderTreeBuilder builder, int sequence, Person value, string text)
    {
        builder.OpenComponent<TabsTrigger<Person>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(content => content.AddContent(0, text)));
        builder.CloseComponent();
    }

    private static void AddTabContent(RenderTreeBuilder builder, int sequence, Person value, string text)
    {
        builder.OpenComponent<TabsContent<Person>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(content => content.AddContent(0, text)));
        builder.CloseComponent();
    }

    private static void AddAccordionItem(RenderTreeBuilder builder, int sequence, Person value, string text)
    {
        builder.OpenComponent<AccordionItem<Person>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(item =>
        {
            item.OpenComponent<AccordionTrigger<Person>>(sequence + 3);
            item.AddAttribute(sequence + 4, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, text)));
            item.CloseComponent();

            item.OpenComponent<AccordionContent<Person>>(sequence + 5);
            item.AddAttribute(sequence + 6, "ChildContent", (RenderFragment)(content => content.AddContent(0, text)));
            item.CloseComponent();
        }));
        builder.CloseComponent();
    }
}
