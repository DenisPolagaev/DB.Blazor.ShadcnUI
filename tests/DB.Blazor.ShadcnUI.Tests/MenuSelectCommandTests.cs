using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Menus, listboxes and the command palette: DropdownMenu, ContextMenu, Menubar, Select, Command
/// and Combobox. The pointer/placement engines themselves are covered by the Playwright suite;
/// these tests pin the markup contract and the C# selection/close logic.
/// </summary>
public class MenuSelectCommandTests : BunitContext
{
    public MenuSelectCommandTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void DropdownMenu_OpensFromTheTriggerAndRendersTheContract()
    {
        var cut = RenderDropdownMenu();

        Assert.Empty(cut.FindAll("[data-slot='dropdown-menu-content']"));
        cut.Find("[data-slot='dropdown-menu-trigger']").Click();

        var content = cut.Find("[data-slot='dropdown-menu-content']");
        Assert.Equal("menu", content.GetAttribute("role"));
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("true", cut.Find("[data-slot='dropdown-menu-trigger']").GetAttribute("data-a11y-expanded"));
        Assert.Equal("true", cut.Find("[data-slot='dropdown-menu-item']").GetAttribute("data-inset"));
        Assert.Equal("destructive", cut.FindAll("[data-slot='dropdown-menu-item']")[1].GetAttribute("data-variant"));
        Assert.NotNull(cut.Find("[data-slot='dropdown-menu-label']"));
        Assert.NotNull(cut.Find("[data-slot='dropdown-menu-separator']"));
        Assert.NotNull(cut.Find("[data-slot='dropdown-menu-shortcut']"));
        Assert.NotNull(cut.Find("[data-slot='dropdown-menu-group']"));
    }

    [Fact]
    public async Task DropdownMenu_ItemInvokesAndClosesWhileDisabledDoesNot()
    {
        var clicks = 0; var cut = RenderDropdownMenu(() => clicks++);
        cut.Find("[data-slot='dropdown-menu-trigger']").Click();

        await cut.FindAll("[data-slot='dropdown-menu-item']")[0].ClickAsync();
        Assert.Equal(1, clicks);
        Assert.False(cut.Instance.IsOpen);
    }

    [Fact]
    public void DropdownMenu_DisabledItemDoesNotInvoke()
    {
        var clicks = 0; var cut = RenderDropdownMenu(() => clicks++);
        cut.Find("[data-slot='dropdown-menu-trigger']").Click();

        var disabled = cut.FindAll("[data-slot='dropdown-menu-item']")[2];
        Assert.Equal("true", disabled.GetAttribute("data-disabled"));
        disabled.Click();
        Assert.Equal(0, clicks);
    }

    [Fact]
    public async Task DropdownMenu_CheckboxItemTogglesAndKeepsTheMenuOpen()
    {
        var checkedValue = false;
        var cut = Render<DropdownMenu>(parameters => parameters.AddChildContent(builder =>
        {
            AddTrigger(builder, "dropdown-menu");
            builder.OpenComponent<DropdownMenuContent>(10);
            builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<DropdownMenuCheckboxItem>(0);
                content.AddAttribute(1, "Checked", false);
                content.AddAttribute(2, "CheckedChanged", EventCallback.Factory.Create<bool>(this, value => checkedValue = value));
                content.AddAttribute(3, "ChildContent", (RenderFragment)(item => item.AddContent(0, "Show bookmarks")));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }));

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        var item = cut.Find("[data-slot='dropdown-menu-checkbox-item']");
        Assert.Equal("unchecked", item.GetAttribute("data-state"));
        Assert.Equal("false", item.GetAttribute("aria-checked"));

        await item.ClickAsync();
        Assert.True(checkedValue);
        // Radix keeps the menu open for checkbox items (several options are toggled per visit).
        Assert.True(cut.Instance.IsOpen);
    }

    [Fact]
    public async Task DropdownMenu_RadioGroupSelectsOneValue()
    {
        string? selected = "top";
        var cut = Render<DropdownMenu>(parameters => parameters.AddChildContent(builder =>
        {
            AddTrigger(builder, "dropdown-menu");
            builder.OpenComponent<DropdownMenuContent>(10);
            builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<DropdownMenuRadioGroup<string>>(0);
                content.AddAttribute(1, "Value", "top");
                content.AddAttribute(2, "ValueChanged",
                    EventCallback.Factory.Create<string?>(this, value => selected = value));
                content.AddAttribute(3, "ChildContent", (RenderFragment)(group =>
                {
                    AddRadioItem(group, 0, "top", "Top");
                    AddRadioItem(group, 10, "bottom", "Bottom");
                }));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }));

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        var radios = cut.FindAll("[data-slot='dropdown-menu-radio-item']");
        Assert.Equal("checked", radios[0].GetAttribute("data-state"));
        Assert.Equal("unchecked", radios[1].GetAttribute("data-state"));

        await radios[1].ClickAsync();
        Assert.Equal("bottom", selected);
        Assert.False(cut.Instance.IsOpen);
    }

    [Fact]
    public async Task DropdownMenu_SubmenuOpensAndCloses()
    {
        var cut = RenderDropdownMenu();
        cut.Find("[data-slot='dropdown-menu-trigger']").Click();

        Assert.Empty(cut.FindAll("[data-slot='dropdown-menu-sub-content']"));
        cut.Find("[data-slot='dropdown-menu-sub-trigger']").Click();
        Assert.Equal("open", cut.Find("[data-slot='dropdown-menu-sub-content']").GetAttribute("data-state"));
        Assert.Equal("true", cut.Find("[data-slot='dropdown-menu-sub-trigger']").GetAttribute("aria-expanded"));

        var sub = cut.FindComponent<DropdownMenuSub>().Instance;
        await cut.InvokeAsync(() => sub.CloseAsync());
        Assert.False(sub.IsOpen);
        Assert.False(sub.IsVisible);
    }

    [Fact]
    public async Task DropdownMenu_SubmenuStaysOpenWhenClickedAfterHoverAndHasATriggerId()
    {
        var cut = RenderDropdownMenu();
        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        var trigger = cut.Find("[data-slot='dropdown-menu-sub-trigger']");
        Assert.Equal(cut.FindComponent<DropdownMenuSub>().Instance.TriggerId, trigger.GetAttribute("id"));

        await trigger.TriggerEventAsync("onpointerenter", new PointerEventArgs());
        await trigger.ClickAsync();

        Assert.Equal("open", cut.Find("[data-slot='dropdown-menu-sub-content']").GetAttribute("data-state"));
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task ContextMenu_OpensAtThePointerWithTheOffset()
    {
        var cut = Render<ContextMenu>(parameters => parameters
            .Add(p => p.Offset, 5)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ContextMenuTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Right click")));
                builder.CloseComponent();

                builder.OpenComponent<ContextMenuContent>(5);
                builder.AddAttribute(6, "ChildContent", (RenderFragment)(content =>
                {
                    content.OpenComponent<ContextMenuItem>(0);
                    content.AddAttribute(1, "ChildContent", (RenderFragment)(item => item.AddContent(0, "Copy")));
                    content.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        await cut.Find("[data-slot='context-menu-trigger']").TriggerEventAsync(
            "oncontextmenu",
            new MouseEventArgs { ClientX = 100, ClientY = 50 });

        var content = cut.Find("[data-slot='context-menu-content']");
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Contains("left: 105px", content.GetAttribute("style"));
        Assert.Contains("top: 55px", content.GetAttribute("style"));
        Assert.Equal("true", cut.Find("[data-slot='context-menu-trigger']").GetAttribute("data-a11y-expanded"));
    }

    [Fact]
    public async Task ContextMenu_ItemInvokesAndCloses()
    {
        var clicks = 0;
        var cut = Render<ContextMenu>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<ContextMenuTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Right click")));
            builder.CloseComponent();
            builder.OpenComponent<ContextMenuContent>(5);
            builder.AddAttribute(6, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<ContextMenuItem>(0);
                content.AddAttribute(1, "OnClick", EventCallback.Factory.Create(this, () => clicks++));
                content.AddAttribute(2, "ChildContent", (RenderFragment)(item => item.AddContent(0, "Copy")));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }));

        await cut.Find("[data-slot='context-menu-trigger']").TriggerEventAsync(
            "oncontextmenu",
            new MouseEventArgs { ClientX = 10, ClientY = 10 });

        await cut.Find("[data-slot='context-menu-item']").ClickAsync();
        Assert.Equal(1, clicks);
        Assert.False(cut.Instance.IsOpen);
    }

    [Fact]
    public async Task Menubar_OneMenuIsOpenAtATime()
    {
        var cut = RenderMenubar();
        var triggers = cut.FindAll("[data-slot='menubar-trigger']");
        Assert.Equal(2, triggers.Count);

        await triggers[0].ClickAsync();
        Assert.Equal("open", cut.FindAll("[data-slot='menubar-trigger']")[0].GetAttribute("data-state"));

        await cut.FindAll("[data-slot='menubar-trigger']")[1].TriggerEventAsync("onpointerenter", new PointerEventArgs());
        var after = cut.FindAll("[data-slot='menubar-trigger']");
        Assert.Equal("closed", after[0].GetAttribute("data-state"));
        Assert.Equal("open", after[1].GetAttribute("data-state"));
    }

    [Fact]
    public void Menubar_RendersItemsCheckboxAndRadio()
    {
        var cut = RenderMenubar();
        cut.FindAll("[data-slot='menubar-trigger']")[0].Click();

        Assert.NotNull(cut.Find("[data-slot='menubar-content']"));
        Assert.NotNull(cut.Find("[data-slot='menubar-item']"));
        Assert.NotNull(cut.Find("[data-slot='menubar-checkbox-item']"));
        Assert.NotNull(cut.Find("[data-slot='menubar-radio-item']"));
        Assert.Equal("checked", cut.Find("[data-slot='menubar-radio-item']").GetAttribute("data-state"));
        Assert.NotNull(cut.Find("[data-slot='menubar-separator']"));
        Assert.NotNull(cut.Find("[data-slot='menubar-shortcut']"));
        Assert.NotNull(cut.Find("[data-slot='menubar-label']"));
    }

    [Fact]
    public void Select_RendersGroupsLabelsSeparatorsAndScrollButtons()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(p => p.DefaultValue, "apple")
            .AddChildContent(builder =>
            {
                AddSelectTrigger(builder, "Select a fruit");
                builder.OpenComponent<SelectContent>(10);
                builder.AddAttribute(11, "Position", SelectPosition.Popper);
                builder.AddAttribute(12, "ChildContent", (RenderFragment)(content =>
                {
                    content.OpenComponent<SelectGroup>(0);
                    content.AddAttribute(1, "ChildContent", (RenderFragment)(group =>
                    {
                        group.OpenComponent<SelectLabel>(0);
                        group.AddAttribute(1, "ChildContent", (RenderFragment)(label => label.AddContent(0, "Fruits")));
                        group.CloseComponent();
                        AddSelectItem(group, 5, "apple", "Apple");
                        AddSelectItem(group, 10, "banana", "Banana");
                    }));
                    content.CloseComponent();
                    content.OpenComponent<SelectSeparator>(20);
                    content.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        var content = cut.Find("[data-slot='select-content']");
        Assert.Equal("popper", content.GetAttribute("data-position"));
        Assert.Equal("listbox", content.GetAttribute("role"));
        Assert.True(content.HasAttribute("hidden"));

        Assert.NotNull(cut.Find("[data-slot='select-group']"));
        Assert.Equal("Fruits", cut.Find("[data-slot='select-label']").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-slot='select-separator']"));
        Assert.NotNull(cut.Find("[data-slot='select-scroll-up-button']"));
        Assert.NotNull(cut.Find("[data-slot='select-scroll-down-button']"));
        Assert.Equal(cut.Find("[data-slot='select-group']").GetAttribute("aria-labelledby"),
            cut.Find("[data-slot='select-label']").GetAttribute("id"));
    }

    [Fact]
    public void Select_ControlledValueFollowsTheParentAndRendersTheNativeSelect()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(p => p.Value, "apple")
            .Add(p => p.ValueChanged, _ => { })
            .Add(p => p.Name, "fruit")
            .Add(p => p.Required, true)
            .Add(p => p.AutoComplete, "off")
            .AddChildContent(builder =>
            {
                AddSelectTrigger(builder, "Select a fruit");
                builder.OpenComponent<SelectContent>(10);
                builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
                {
                    AddSelectItem(content, 0, "apple", "Apple");
                    AddSelectItem(content, 10, "banana", "Banana");
                }));
                builder.CloseComponent();
            }));

        Assert.Equal("Apple", cut.Find("[data-slot='select-value']").TextContent.Trim());
        var native = cut.Find("select[name='fruit']");
        Assert.True(native.HasAttribute("required"));
        Assert.Equal("off", native.GetAttribute("autocomplete"));

        cut.Render(parameters => parameters
            .Add(p => p.Value, "banana")
            .Add(p => p.ValueChanged, _ => { })
            .Add(p => p.Name, "fruit")
            .AddChildContent(builder =>
            {
                AddSelectTrigger(builder, "Select a fruit");
                builder.OpenComponent<SelectContent>(10);
                builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
                {
                    AddSelectItem(content, 0, "apple", "Apple");
                    AddSelectItem(content, 10, "banana", "Banana");
                }));
                builder.CloseComponent();
            }));

        Assert.Equal("Banana", cut.Find("[data-slot='select-value']").TextContent.Trim());
    }

    [Fact]
    public void Select_DisabledItemAndTriggerDoNothing()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(p => p.DefaultValue, "apple")
            .AddChildContent(builder =>
            {
                AddSelectTrigger(builder, "Select a fruit");
                builder.OpenComponent<SelectContent>(10);
                builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
                {
                    AddSelectItem(content, 0, "apple", "Apple");
                    AddSelectItem(content, 10, "banana", "Banana", disabled: true);
                }));
                builder.CloseComponent();
            }));

        cut.Find("[data-slot='select-trigger']").Click();
        Assert.Equal("open", cut.Find("[data-slot='select-trigger']").GetAttribute("data-state"));

        cut.FindAll("[data-slot='select-item']")[1].Click();
        Assert.Equal("Apple", cut.Find("[data-slot='select-value']").TextContent.Trim());
        Assert.Equal("open", cut.Find("[data-slot='select-trigger']").GetAttribute("data-state"));

        var disabled = Render<Select<string>>(parameters => parameters
            .Add(p => p.Disabled, true)
            .AddChildContent(builder => AddSelectTrigger(builder, "Select a fruit")));
        disabled.Find("[data-slot='select-trigger']").Click();
        Assert.Equal("closed", disabled.Find("[data-slot='select-trigger']").GetAttribute("data-state"));
        Assert.True(disabled.Find("[data-slot='select-trigger']").HasAttribute("disabled"));
    }

    [Fact]
    public void Command_BindsTheInputAndSelectsItems()
    {
        var selected = 0;
        var cut = RenderCommand(onSelect: () => selected++);

        cut.Find("[data-slot='command-input']").Input(new ChangeEventArgs { Value = "cal" });
        Assert.Equal("cal", cut.FindComponent<CommandInput>().Instance.Value);

        cut.FindAll("[data-slot='command-item']")[1].Click();
        Assert.Equal(0, selected);

        cut.FindAll("[data-slot='command-item']")[0].Click();
        Assert.Equal(1, selected);
    }

    [Fact]
    public void Command_RendersCheckedIndicatorsGroupsSeparatorsAndShortcuts()
    {
        var cut = RenderCommand();

        Assert.Equal("true", cut.Find("[data-slot='command']").GetAttribute("data-should-filter"));
        Assert.Equal("false", cut.Find("[data-slot='command']").GetAttribute("data-loop"));
        Assert.NotNull(cut.Find("[data-slot='command-group']"));
        Assert.NotNull(cut.Find("[data-slot='command-separator']"));
        Assert.NotNull(cut.Find("[data-slot='command-shortcut']"));
        Assert.Equal("true", cut.FindAll("[data-slot='command-item']")[0].GetAttribute("data-checked"));

        var looped = RenderCommand(loop: true);
        Assert.Equal("true", looped.Find("[data-slot='command']").GetAttribute("data-loop"));
    }

    [Fact]
    public void CommandDialog_RendersThePaletteInsideTheDialog()
    {
        var cut = Render<CommandDialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.Title, "Palette")
            .Add(p => p.Description, "Search")
            .AddChildContent(CommandTree(onSelect: null)));

        Assert.NotNull(cut.Find("[data-slot='command']"));
        Assert.Equal("Palette", cut.Find("[data-slot='dialog-title']").TextContent.Trim());
        Assert.Equal("Search", cut.Find("[data-slot='dialog-description']").TextContent.Trim());
        Assert.Contains("p-0", cut.Find("[data-slot='dialog-content']").ClassName);
    }

    [Fact]
    public void Combobox_SingleSelectionShowsTheLabelAndCloses()
    {
        var cut = RenderCombobox(multiple: false);

        cut.InvokeAsync(() => cut.Instance.OpenFromInputAsync());
        Assert.Equal("open", cut.Find("[data-slot='combobox-content']").GetAttribute("data-state"));

        cut.Find("[data-slot='combobox-item']").Click();
        cut.WaitForAssertion(() => Assert.Equal("Next.js", cut.Find("input[role='combobox']").GetAttribute("value")));
        Assert.Equal("closed", cut.Find("[data-slot='combobox-content']").GetAttribute("data-state"));
    }

    [Fact]
    public void Combobox_FiltersItemsAndShowsTheEmptyState()
    {
        var cut = RenderCombobox(multiple: false);

        cut.InvokeAsync(() => cut.Instance.OpenFromInputAsync());
        cut.InvokeAsync(() => cut.Instance.SetInputValueAsync("nu"));
        Assert.Single(cut.FindAll("[data-slot='combobox-item']"));

        cut.InvokeAsync(() => cut.Instance.SetInputValueAsync("zzz"));
        Assert.Empty(cut.FindAll("[data-slot='combobox-item']"));
        Assert.Equal("true", cut.Find("[data-slot='combobox-content']").GetAttribute("data-empty"));
    }

    [Fact]
    public async Task Combobox_MultipleSelectionRendersChipsAndRemovesThem()
    {
        var cut = RenderCombobox(multiple: true);

        await cut.InvokeAsync(() => cut.Instance.OpenFromInputAsync());
        var items = cut.FindAll("[data-slot='combobox-item']");
        await items[0].ClickAsync();
        await cut.FindAll("[data-slot='combobox-item']")[1].ClickAsync();

        var chips = cut.FindAll("[data-slot='combobox-chip']");
        Assert.Equal(2, chips.Count);
        Assert.Equal(2, cut.Instance.SelectedValues.Count);

        await cut.Find("[data-slot='combobox-chip-remove']").ClickAsync();
        Assert.Single(cut.FindAll("[data-slot='combobox-chip']"));
        Assert.Single(cut.Instance.SelectedValues);
    }

    [Fact]
    public void Combobox_ClearRemovesTheSelection()
    {
        var cut = RenderCombobox(multiple: false, showClear: true);

        cut.InvokeAsync(() => cut.Instance.OpenFromInputAsync());
        cut.Find("[data-slot='combobox-item']").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Instance.SelectedValue));

        var clear = cut.Find("[data-slot='combobox-clear']");
        clear.Click();
        cut.WaitForAssertion(() => Assert.Null(cut.Instance.SelectedValue));
    }

    [Fact]
    public void Combobox_DisabledInputAndTriggerRenderTheContract()
    {
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(p => p.Disabled, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ComboboxInput>(0);
                builder.AddAttribute(1, "ShowTrigger", true);
                builder.CloseComponent();
            }));

        Assert.True(cut.Find("input[role='combobox']").HasAttribute("disabled"));
        Assert.Equal("list", cut.Find("input[role='combobox']").GetAttribute("aria-autocomplete"));
        Assert.NotNull(cut.Find("[data-slot='combobox-trigger']"));
    }

    private IRenderedComponent<DropdownMenu> RenderDropdownMenu(Action? onItem = null)
    {
        var cut = Render<DropdownMenu>(parameters => parameters.AddChildContent(builder =>
        {
            AddTrigger(builder, "dropdown-menu");
            builder.OpenComponent<DropdownMenuContent>(10);
            builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
            {
                Add<DropdownMenuLabel>(content, 0, label => label.AddContent(0, "My Account"));
                Add<DropdownMenuGroup>(content, 5, group =>
                {
                    AddWith<DropdownMenuItem>(group, 0,
                        label =>
                        {
                            label.AddContent(0, "Profile");
                            label.OpenComponent<DropdownMenuShortcut>(1);
                            label.AddAttribute(2, "ChildContent", (RenderFragment)(shortcut => shortcut.AddContent(0, "⇧⌘P")));
                            label.CloseComponent();
                        },
                        (item, sequence) =>
                        {
                            item.AddAttribute(sequence, "Inset", true);
                            item.AddAttribute(sequence + 1, "OnClick", EventCallback.Factory.Create(this, () => onItem?.Invoke()));
                        });
                    AddWith<DropdownMenuItem>(group, 10,
                        label => label.AddContent(0, "Delete"),
                        (item, sequence) => item.AddAttribute(sequence, "Variant", DropdownMenuItemVariant.Destructive));
                    AddWith<DropdownMenuItem>(group, 20,
                        label => label.AddContent(0, "Disabled"),
                        (item, sequence) => item.AddAttribute(sequence, "Disabled", true));
                });
                Add<DropdownMenuSeparator>(content, 30);
                Add<DropdownMenuSub>(content, 40, sub =>
                {
                    Add<DropdownMenuSubTrigger>(sub, 0, trigger => trigger.AddContent(0, "More"));
                    Add<DropdownMenuSubContent>(sub, 5, subContent =>
                        Add<DropdownMenuItem>(subContent, 0, item => item.AddContent(0, "Sub item")));
                });
            }));
            builder.CloseComponent();
        }));
        return cut;
    }

    private static void AddTrigger(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, string slot)
    {
        builder.OpenComponent<DropdownMenuTrigger>(0);
        builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
        builder.CloseComponent();
    }

    private static void AddRadioItem(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        string value,
        string text)
    {
        builder.OpenComponent<DropdownMenuRadioItem<string>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(item => item.AddContent(0, text)));
        builder.CloseComponent();
    }

    private IRenderedComponent<Menubar> RenderMenubar()
    {
        return Render<Menubar>(parameters => parameters.AddChildContent(builder =>
        {
            Add<MenubarMenu>(builder, 0, bar =>
            {
                Add<MenubarTrigger>(bar, 0, trigger => trigger.AddContent(0, "File"));
                Add<MenubarContent>(bar, 5, content =>
                {
                    Add<MenubarItem>(content, 0, item => item.AddContent(0, "New"));
                    AddWith<MenubarCheckboxItem>(content, 10,
                        item => item.AddContent(0, "Bookmarks"),
                        (item, sequence) => item.AddAttribute(sequence, "Checked", true));
                    AddWith<MenubarRadioGroup<string>>(content, 20,
                        group =>
                        {
                            AddWith<MenubarRadioItem<string>>(group, 0,
                                item => item.AddContent(0, "Top"),
                                (item, sequence) => item.AddAttribute(sequence, "Value", "top"));
                            AddWith<MenubarRadioItem<string>>(group, 10,
                                item => item.AddContent(0, "Bottom"),
                                (item, sequence) => item.AddAttribute(sequence, "Value", "bottom"));
                        },
                        (group, sequence) => group.AddAttribute(sequence, "Value", "top"));
                    Add<MenubarSeparator>(content, 30);
                    Add<MenubarLabel>(content, 40, label => label.AddContent(0, "Label"));
                    Add<MenubarShortcut>(content, 50, shortcut => shortcut.AddContent(0, "⌘N"));
                });
            });
            Add<MenubarMenu>(builder, 100, bar =>
            {
                Add<MenubarTrigger>(bar, 0, trigger => trigger.AddContent(0, "Edit"));
                Add<MenubarContent>(bar, 5, content =>
                    Add<MenubarItem>(content, 0, item => item.AddContent(0, "Undo")));
            });
        }));
    }

    private static void AddSelectTrigger(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        string placeholder)
    {
        builder.OpenComponent<SelectTrigger>(0);
        builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger =>
        {
            trigger.OpenComponent<SelectValue>(0);
            trigger.AddAttribute(1, "Placeholder", placeholder);
            trigger.CloseComponent();
        }));
        builder.CloseComponent();
    }

    private static void AddSelectItem(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        string value,
        string text,
        bool disabled = false)
    {
        builder.OpenComponent<SelectItem<string>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "Disabled", disabled);
        builder.AddAttribute(sequence + 3, "ChildContent", (RenderFragment)(item => item.AddContent(0, text)));
        builder.CloseComponent();
    }

    private IRenderedComponent<Command> RenderCommand(Action? onSelect = null, bool loop = false)
    {
        return Render<Command>(parameters => parameters
            .Add(p => p.Label, "Commands")
            .Add(p => p.Loop, loop)
            .AddChildContent(CommandTree(onSelect)));
    }

    private RenderFragment CommandTree(Action? onSelect) => builder =>
    {
        AddWith<CommandInput>(builder, 0, null,
            (input, sequence) => input.AddAttribute(sequence, "Placeholder", "Search"));
        Add<CommandList>(builder, 5, list =>
        {
            Add<CommandEmpty>(list, 0, empty => empty.AddContent(0, "No results"));
            AddWith<CommandGroup>(list, 5,
                group =>
                {
                    AddWith<CommandItem>(group, 0,
                        item =>
                        {
                            item.AddContent(0, "Calendar");
                            item.OpenComponent<CommandShortcut>(1);
                            item.AddAttribute(2, "ChildContent", (RenderFragment)(shortcut => shortcut.AddContent(0, "⌘C")));
                            item.CloseComponent();
                        },
                        (item, sequence) =>
                        {
                            item.AddAttribute(sequence, "Value", "calendar");
                            item.AddAttribute(sequence + 1, "Checked", true);
                            item.AddAttribute(sequence + 2, "OnSelect", EventCallback.Factory.Create(this, () => onSelect?.Invoke()));
                        });
                    AddWith<CommandItem>(group, 10,
                        item => item.AddContent(0, "Settings"),
                        (item, sequence) =>
                        {
                            item.AddAttribute(sequence, "Value", "settings");
                            item.AddAttribute(sequence + 1, "Disabled", true);
                        });
                },
                (group, sequence) => group.AddAttribute(sequence, "Heading", "Suggestions"));
            Add<CommandSeparator>(list, 20);
        });
    };

    private IRenderedComponent<Combobox<string>> RenderCombobox(bool multiple, bool showClear = false)
    {
        return Render<Combobox<string>>(parameters => parameters
            .Add(p => p.Multiple, multiple)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ComboboxInput>(0);
                builder.AddAttribute(1, "Placeholder", "Select a framework");
                builder.AddAttribute(2, "ShowClear", showClear);
                builder.CloseComponent();

                builder.OpenComponent<ComboboxValue<string>>(5);
                builder.CloseComponent();

                builder.OpenComponent<ComboboxContent>(10);
                builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
                {
                    Add<ComboboxEmpty>(content, 0, empty => empty.AddContent(0, "No framework found."));
                    Add<ComboboxGroup>(content, 5, group =>
                    {
                        Add<ComboboxLabel>(group, 0, label => label.AddContent(0, "Frameworks"));
                        AddComboboxItem(group, 5, "Next.js");
                        AddComboboxItem(group, 10, "Nuxt.js");
                        AddComboboxItem(group, 15, "SvelteKit");
                    });
                    Add<ComboboxSeparator>(content, 20);
                }));
                builder.CloseComponent();
            }));
    }

    private static void AddComboboxItem(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        string value)
    {
        builder.OpenComponent<ComboboxItem<string>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(item => item.AddContent(0, value)));
        builder.CloseComponent();
    }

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
