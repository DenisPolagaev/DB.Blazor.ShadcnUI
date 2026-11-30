using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Creatable combobox: diceui's tags-input behaviour ported onto the multiple combobox. Enter and
/// a delimited paste create values, Backspace on an empty input removes the last chip, duplicates
/// (ordinal) and <c>MaxItems</c> are enforced, and the create option lives in the empty state.
/// </summary>
public class ComboboxCreatableTests : BunitContext
{
    public ComboboxCreatableTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void Creatable_IsIgnoredOnASingleCombobox()
    {
        var cut = RenderCombobox(multiple: false, creatable: true);

        Type(cut, "react");

        Assert.Empty(cut.FindAll("[data-slot='combobox-create']"));

        Press(cut, "Enter");

        Assert.Null(cut.Instance.SelectedValue);
    }

    [Fact]
    public void Creatable_WithoutTheFlagKeepsTheEmptyStateUntouched()
    {
        var cut = RenderCombobox(multiple: true, creatable: false);

        Type(cut, "react");

        Assert.True(cut.Find("[data-slot='combobox-content']").GetAttribute("data-empty") is "true");
        Assert.Empty(cut.FindAll("[data-slot='combobox-create']"));

        Press(cut, "Enter");

        Assert.Empty(cut.Instance.SelectedValues);
    }

    [Fact]
    public void Creatable_ShowsTheCreateOptionInTheEmptyState()
    {
        var cut = RenderCombobox(multiple: true, creatable: true);

        Type(cut, "react");

        var create = cut.Find("[data-slot='combobox-create']");
        Assert.Equal("option", create.GetAttribute("role"));
        Assert.Equal("false", create.GetAttribute("aria-selected"));
        Assert.Equal("Create \"react\"", create.TextContent.Trim());
    }

    [Fact]
    public void Creatable_EnterCreatesTheValueAndClearsTheInput()
    {
        var cut = RenderCombobox(multiple: true, creatable: true);

        Type(cut, "react");
        Press(cut, "Enter");

        Assert.Equal(new[] { "react" }, cut.Instance.SelectedValues);
        Assert.Null(cut.Instance.SearchValue);
        Assert.Equal("react", cut.Find("[data-slot='combobox-chip']").GetAttribute("data-value"));
    }

    [Fact]
    public void Creatable_RejectedValueIsNotAddedAndTheInputStays()
    {
        var cut = RenderCombobox(multiple: true, creatable: true, onCreate: _ => null);

        Type(cut, "react");
        Press(cut, "Enter");

        Assert.Empty(cut.Instance.SelectedValues);
        Assert.Equal("react", cut.Instance.SearchValue);
    }

    [Fact]
    public void Creatable_OnCreateNormalizesTheValue()
    {
        var cut = RenderCombobox(
            multiple: true,
            creatable: true,
            onCreate: value => value.Trim().ToUpperInvariant());

        Type(cut, "  react  ");
        Press(cut, "Enter");

        Assert.Equal(new[] { "REACT" }, cut.Instance.SelectedValues);
        Assert.Equal("REACT", cut.Find("[data-slot='combobox-chip']").GetAttribute("data-value"));
    }

    [Fact]
    public void Creatable_OnCreateDuplicateOfANormalizedValueIsIgnored()
    {
        var cut = RenderCombobox(
            multiple: true,
            creatable: true,
            onCreate: value => value.ToUpperInvariant());

        Type(cut, "REACT");
        Press(cut, "Enter");
        Type(cut, "react");
        Press(cut, "Enter");

        Assert.Equal(new[] { "REACT" }, cut.Instance.SelectedValues);
    }

    [Fact]
    public void Creatable_DuplicateValueIsNotAddedTwice()
    {
        var cut = RenderCombobox(multiple: true, creatable: true, defaultValues: ["react"]);

        Type(cut, "react");
        Press(cut, "Enter");
        Type(cut, "react");
        Press(cut, "Enter");

        Assert.Equal(new[] { "react" }, cut.Instance.SelectedValues);
        Assert.Single(cut.FindAll("[data-slot='combobox-chip']"));
    }

    [Fact]
    public void Creatable_MaxItemsBlocksNewValues()
    {
        var cut = RenderCombobox(multiple: true, creatable: true, maxItems: 2, defaultValues: ["a"]);

        Type(cut, "b");
        Press(cut, "Enter");
        Assert.Equal(new[] { "a", "b" }, cut.Instance.SelectedValues);

        Type(cut, "c");
        Press(cut, "Enter");

        Assert.Equal(new[] { "a", "b" }, cut.Instance.SelectedValues);
        Assert.Equal("c", cut.Instance.SearchValue);
        Assert.Empty(cut.FindAll("[data-slot='combobox-create']"));
    }

    [Fact]
    public async Task Creatable_PasteAddsEveryDelimitedValueAndNotifiesOnce()
    {
        var calls = 0;
        IReadOnlyList<string>? last = null;
        var cut = RenderCombobox(
            multiple: true,
            creatable: true,
            values: [],
            valuesChanged: next =>
            {
                calls++;
                last = next;
            });

        await cut.InvokeAsync(() => cut.FindComponent<ComboboxChipsInput<string>>().Instance.HandlePasteAsync("a, b, c"));

        Assert.Equal(new[] { "a", "b", "c" }, cut.Instance.SelectedValues);
        Assert.Equal(3, cut.FindAll("[data-slot='combobox-chip']").Count);
        Assert.Equal(1, calls);
        Assert.NotNull(last);
        Assert.Equal(new[] { "a", "b", "c" }, last!);
    }

    [Fact]
    public void Creatable_PasteSplitsOnTheDelimiters()
    {
        var cut = RenderCombobox(multiple: true, creatable: true, delimiters: [";", "|"]);

        Type(cut, "a; b|c");

        Assert.Equal(new[] { "a", "b", "c" }, cut.Instance.SelectedValues);
        Assert.Null(cut.Instance.SearchValue);
    }

    [Fact]
    public void Creatable_PasteSkipsDuplicatesAndEmptyParts()
    {
        var cut = RenderCombobox(multiple: true, creatable: true, defaultValues: ["b"]);

        Type(cut, "a, b, , a");

        Assert.Equal(new[] { "b", "a" }, cut.Instance.SelectedValues);
    }

    [Fact]
    public void Creatable_BackspaceOnAnEmptyInputRemovesTheLastChip()
    {
        var cut = RenderCombobox(multiple: true, creatable: true, defaultValues: ["a", "b"]);

        Press(cut, "Backspace");

        Assert.Equal(new[] { "a" }, cut.Instance.SelectedValues);
        Assert.Single(cut.FindAll("[data-slot='combobox-chip']"));
    }

    [Fact]
    public void Creatable_BackspaceDoesNothingWhenTheFlagIsOff()
    {
        var cut = RenderCombobox(multiple: true, creatable: false, defaultValues: ["a", "b"]);

        Press(cut, "Backspace");

        Assert.Equal(new[] { "a", "b" }, cut.Instance.SelectedValues);
    }

    [Fact]
    public void Creatable_TheCreateOptionAddsTheTypedValue()
    {
        var cut = RenderCombobox(multiple: true, creatable: true);

        Type(cut, "react");
        cut.Find("[data-slot='combobox-create']").Click();

        Assert.Equal(new[] { "react" }, cut.Instance.SelectedValues);
        Assert.Null(cut.Instance.SearchValue);
    }

    private static void Type(IRenderedComponent<Combobox<string>> cut, string text) =>
        cut.Find("input[role='combobox']").Input(text);

    private static void Press(IRenderedComponent<Combobox<string>> cut, string key) =>
        cut.Find("input[role='combobox']").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = key });

    private IRenderedComponent<Combobox<string>> RenderCombobox(
        bool multiple,
        bool creatable,
        IReadOnlyList<string>? items = null,
        IReadOnlyList<string>? defaultValues = null,
        IReadOnlyList<string>? values = null,
        IReadOnlyList<string>? delimiters = null,
        int? maxItems = null,
        Func<string, string?>? onCreate = null,
        Action<IReadOnlyList<string>>? valuesChanged = null)
    {
        return Render<Combobox<string>>(parameters =>
        {
            parameters.Add(p => p.Multiple, multiple);
            parameters.Add(p => p.Creatable, creatable);
            if (maxItems is { } limit)
            {
                parameters.Add(p => p.MaxItems, limit);
            }

            if (delimiters is not null)
            {
                parameters.Add(p => p.Delimiters, delimiters);
            }

            if (onCreate is not null)
            {
                parameters.Add(p => p.OnCreate, onCreate);
            }

            if (values is not null)
            {
                parameters.Add(p => p.Values, values);
            }
            else if (defaultValues is not null)
            {
                parameters.Add(p => p.DefaultValues, defaultValues);
            }

            if (valuesChanged is not null)
            {
                parameters.Add(p => p.ValuesChanged,
                    EventCallback.Factory.Create<IReadOnlyList<string>>(this, valuesChanged));
            }

            parameters.AddChildContent(builder =>
            {
                if (multiple)
                {
                    builder.OpenComponent<ComboboxChips<string>>(0);
                    builder.AddAttribute(1, "ChildContent", (RenderFragment)(chips =>
                    {
                        Add<ComboboxValue<string>>(chips, 0);
                        Add<ComboboxChipsInput<string>>(chips, 5);
                    }));
                    builder.CloseComponent();
                }
                else
                {
                    builder.OpenComponent<ComboboxInput<string>>(0);
                    builder.AddAttribute(1, "Placeholder", "Select a framework");
                    builder.CloseComponent();
                }

                builder.OpenComponent<ComboboxContent<string>>(10);
                builder.AddAttribute(11, "ChildContent", (RenderFragment)(content =>
                {
                    Add<ComboboxEmpty<string>>(content, 0, empty => empty.AddContent(0, "No items found."));
                    Add<ComboboxList>(content, 5, list =>
                    {
                        var sequence = 0;
                        foreach (var item in items ?? [])
                        {
                            list.OpenComponent<ComboboxItem<string>>(sequence);
                            list.AddAttribute(sequence + 1, "Value", item);
                            list.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(option => option.AddContent(0, item)));
                            list.CloseComponent();
                            sequence += 10;
                        }
                    });
                }));
                builder.CloseComponent();
            });
        });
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
}
