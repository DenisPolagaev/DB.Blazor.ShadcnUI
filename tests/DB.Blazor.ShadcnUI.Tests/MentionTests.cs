using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Mention"/> contract: trigger detection at a word boundary, local and
/// asynchronous filtering, the suggestion list markup, keyboard navigation, insertion and focus
/// behaviour, and the disabled/read-only state.
/// </summary>
public class MentionTests : BunitContext
{
    private static readonly MentionItem[] Users =
    [
        new() { Id = "1", Label = "Olivia Martin", Description = "olivia@email.com", Avatar = "OM" },
        new() { Id = "2", Label = "Isabella Nguyen", Description = "isabella@email.com", Avatar = "IN" },
        new() { Id = "3", Label = "Emma Wilson", Description = "emma@email.com", Avatar = "EW" },
        new() { Id = "4", Label = "Jackson Lee", Description = "jackson@email.com", Avatar = "JL" },
        new() { Id = "5", Label = "William Kim", Description = "will@email.com", Avatar = "WK" },
    ];

    public MentionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<Mention> RenderMention(
        Action<string?>? changed = null,
        IReadOnlyList<MentionItem>? items = null,
        Func<string, Task<IReadOnlyList<MentionItem>>>? provider = null,
        string trigger = "@",
        int minChars = 0,
        int maxSuggestions = 8,
        int debounce = 0,
        bool disabled = false,
        bool readOnly = false,
        Func<IReadOnlyList<MentionItem>, string, IReadOnlyList<MentionItem>>? filter = null,
        string? value = null) =>
        Render<Mention>(parameters => parameters
            .Add(mention => mention.Value, value)
            .Add(mention => mention.ValueChanged, text => changed?.Invoke(text))
            .Add(mention => mention.Items, items ?? Users)
            .Add(mention => mention.Provider, provider)
            .Add(mention => mention.Trigger, trigger)
            .Add(mention => mention.MinChars, minChars)
            .Add(mention => mention.MaxSuggestions, maxSuggestions)
            .Add(mention => mention.DebounceMilliseconds, debounce)
            .Add(mention => mention.Disabled, disabled)
            .Add(mention => mention.ReadOnly, readOnly)
            .Add(mention => mention.Filter, filter));

    private static AngleSharp.Dom.IElement Input(IRenderedComponent<Mention> cut) =>
        cut.Find("[data-slot='mention-input']");

    private static void Type(IRenderedComponent<Mention> cut, string text) =>
        Input(cut).Input(new ChangeEventArgs { Value = text });

    private static void Key(IRenderedComponent<Mention> cut, string key) =>
        Input(cut).KeyDown(new KeyboardEventArgs { Key = key });

    [Fact]
    public void Mention_RendersAComboboxTextarea()
    {
        var cut = RenderMention();

        var root = cut.Find("[data-slot='mention']");
        var input = Input(cut);
        Assert.Equal("combobox", input.GetAttribute("role"));
        Assert.Equal("Mention", input.GetAttribute("aria-label"));
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Null(input.GetAttribute("aria-controls"));
        Assert.Empty(cut.FindAll("[data-slot='mention-content']"));
        Assert.Contains("cn-mention", root.ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public void Mention_TypingTheTriggerOpensEverySuggestion()
    {
        var cut = RenderMention();
        Type(cut, "@");

        var content = cut.Find("[data-slot='mention-content']");
        Assert.Equal("listbox", content.GetAttribute("role"));
        Assert.Equal(5, cut.FindAll("[data-slot='mention-item']").Count);
        Assert.Equal("true", Input(cut).GetAttribute("aria-expanded"));
        Assert.Equal("0", content.GetAttribute("data-caret-line"));
        Assert.Equal("1", content.GetAttribute("data-caret-column"));
    }

    [Fact]
    public void Mention_RequiresAWordBoundaryBeforeTheTrigger()
    {
        var cut = RenderMention();
        Type(cut, "email@example");

        Assert.Empty(cut.FindAll("[data-slot='mention-content']"));
        Assert.Equal("false", Input(cut).GetAttribute("aria-expanded"));

        Type(cut, "hello @");

        Assert.Single(cut.FindAll("[data-slot='mention-content']"));
        Assert.Equal(5, cut.FindAll("[data-slot='mention-item']").Count);
    }

    [Fact]
    public void Mention_FiltersByLabelDescriptionAndId()
    {
        var cut = RenderMention();
        Type(cut, "@oli");

        Assert.Single(cut.FindAll("[data-slot='mention-item']"));
        Assert.Equal("Olivia Martin", cut.Find("[data-slot='mention-item-label']").TextContent.Trim());

        Type(cut, "@email.com");
        Assert.Equal(5, cut.FindAll("[data-slot='mention-item']").Count);

        Type(cut, "@nobody");
        Assert.Empty(cut.FindAll("[data-slot='mention-item']"));
        Assert.Single(cut.FindAll("[data-slot='mention-empty']"));
    }

    [Fact]
    public void Mention_MinCharsKeepsTheMenuClosedUntilEnoughCharactersAreTyped()
    {
        var cut = RenderMention(minChars: 2);

        Type(cut, "@o");
        Assert.Empty(cut.FindAll("[data-slot='mention-content']"));

        Type(cut, "@ol");
        Assert.Single(cut.FindAll("[data-slot='mention-content']"));
        Assert.Single(cut.FindAll("[data-slot='mention-item']"));
    }

    [Fact]
    public void Mention_ArrowKeysMoveTheHighlightAndEnterInsertsTheLabel()
    {
        string? changed = null;
        var cut = RenderMention(value => changed = value);

        Type(cut, "@");
        Key(cut, "ArrowDown");
        Key(cut, "Enter");

        Assert.Equal("@Isabella Nguyen ", changed);
        Assert.Equal("@Isabella Nguyen ", Input(cut).GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-slot='mention-content']"));
        Assert.Equal("2", cut.Instance.SelectedItemIds[0]);
    }

    [Fact]
    public void Mention_ArrowUpWrapsToTheLastSuggestion()
    {
        string? changed = null;
        var cut = RenderMention(value => changed = value);

        Type(cut, "@");
        Key(cut, "ArrowUp");
        Key(cut, "Enter");

        Assert.Equal("@William Kim ", changed);
    }

    [Fact]
    public void Mention_TabInsertsTheHighlightedSuggestion()
    {
        string? changed = null;
        var cut = RenderMention(value => changed = value);

        Type(cut, "@");
        Key(cut, "Tab");

        Assert.Equal("@Olivia Martin ", changed);
        Assert.Empty(cut.FindAll("[data-slot='mention-content']"));
    }

    [Fact]
    public void Mention_EscapeClosesTheMenuWithoutChangingTheValue()
    {
        var changes = new List<string?>();
        var cut = RenderMention(changes.Add);

        Type(cut, "@");
        Key(cut, "Escape");

        Assert.Empty(cut.FindAll("[data-slot='mention-content']"));
        Assert.Equal(["@"], changes);
        Assert.Equal("@", Input(cut).GetAttribute("value"));
    }

    [Fact]
    public void Mention_ClickingASuggestionInsertsIt()
    {
        string? changed = null;
        var cut = RenderMention(value => changed = value);

        Type(cut, "@");
        cut.FindAll("[data-slot='mention-item']")[2].Click();

        Assert.Equal("@Emma Wilson ", changed);
        Assert.Equal("3", cut.Instance.SelectedItemIds[0]);
    }

    [Fact]
    public void Mention_MaxSuggestionsTruncatesTheList()
    {
        var cut = RenderMention(maxSuggestions: 2);

        Type(cut, "@");

        var items = cut.FindAll("[data-slot='mention-item']");
        Assert.Equal(2, items.Count);
        Assert.Equal("Olivia Martin", items[0].GetAttribute("data-label"));
        Assert.Equal("Isabella Nguyen", items[1].GetAttribute("data-label"));
    }

    [Fact]
    public void Mention_CustomTriggerAndFilterAreApplied()
    {
        string? changed = null;
        MentionItem[] commands =
        [
            new() { Id = "help", Label = "help" },
            new() { Id = "restart", Label = "restart" },
            new() { Id = "reload", Label = "reload" },
            new() { Id = "quit", Label = "quit" },
        ];
        var cut = RenderMention(
            value => changed = value,
            items: commands,
            trigger: "/",
            filter: (items, query) => items.Where(item =>
                item.Label.StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToArray());

        Type(cut, "/re");

        var items = cut.FindAll("[data-slot='mention-item']");
        Assert.Equal(2, items.Count);
        Assert.Equal("restart", items[0].GetAttribute("data-label"));
        Assert.Equal("reload", items[1].GetAttribute("data-label"));

        Key(cut, "ArrowDown");
        Key(cut, "Enter");
        Assert.Equal("/reload ", changed);
    }

    [Fact]
    public void Mention_AsyncProviderReceivesTheQueryAndRendersItsResult()
    {
        var queries = new List<string>();
        var cut = RenderMention(
            provider: query =>
            {
                queries.Add(query);
                return Task.FromResult<IReadOnlyList<MentionItem>>(
                [
                    new() { Id = "remote-1", Label = $"Remote for {query}" },
                ]);
            });

        Type(cut, "@ol");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='mention-item']")));
        Assert.Equal(["ol"], queries);
        Assert.Equal("Remote for ol", cut.Find("[data-slot='mention-item-label']").TextContent.Trim());
    }

    [Fact]
    public void Mention_ProviderShowsTheLoadingStateAndIgnoresStaleQueries()
    {
        var first = new TaskCompletionSource<IReadOnlyList<MentionItem>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource<IReadOnlyList<MentionItem>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var cut = RenderMention(provider: _ => ++calls == 1 ? first.Task : second.Task);

        Type(cut, "@o");
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='mention-loading']")));

        Type(cut, "@ol");
        second.SetResult([new() { Id = "new", Label = "New result" }]);
        cut.WaitForAssertion(() => Assert.Equal("New result", cut.Find("[data-slot='mention-item-label']").TextContent.Trim()));

        first.SetResult([new() { Id = "old", Label = "Stale result" }]);
        Assert.Equal("New result", cut.Find("[data-slot='mention-item-label']").TextContent.Trim());
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Mention_DisabledAndReadOnlyKeepTheMenuClosed()
    {
        var disabled = RenderMention(disabled: true);
        Type(disabled, "@");
        Assert.Empty(disabled.FindAll("[data-slot='mention-content']"));
        Assert.True(Input(disabled).HasAttribute("disabled"));

        var readOnly = RenderMention(readOnly: true);
        Type(readOnly, "@");
        Assert.Empty(readOnly.FindAll("[data-slot='mention-content']"));
        Assert.True(Input(readOnly).HasAttribute("readonly"));
    }

    [Fact]
    public void Mention_RendersAvatarDescriptionAndTheDefaultEmptyState()
    {
        var cut = RenderMention();

        Type(cut, "@");
        Assert.Equal(5, cut.FindAll("[data-slot='mention-item-avatar']").Count);
        Assert.Equal("OM", cut.Find("[data-slot='mention-item-avatar']").TextContent.Trim());
        Assert.Equal("olivia@email.com", cut.Find("[data-slot='mention-item-description']").TextContent.Trim());

        Type(cut, "@zzz");
        Assert.Empty(cut.FindAll("[data-slot='mention-item']"));
        Assert.Contains("No results", cut.Find("[data-slot='mention-empty']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Mention_ItemTemplateReplacesTheDefaultContent()
    {
        var cut = Render<Mention>(parameters => parameters
            .Add(mention => mention.Items, Users)
            .Add(mention => mention.ItemTemplate, item => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-item");
                builder.AddContent(2, $"custom:{item.Label}");
                builder.CloseElement();
            }));

        Type(cut, "@");

        Assert.Equal(5, cut.FindAll(".custom-item").Count);
        Assert.Equal("custom:Olivia Martin", cut.Find(".custom-item").TextContent.Trim());
    }

    [Fact]
    public void Mention_InsertsAfterTheTriggerPositionInsideExistingText()
    {
        string? changed = null;
        var cut = RenderMention(value => changed = value);

        Type(cut, "Hello @ol world");
        Assert.Empty(cut.FindAll("[data-slot='mention-item']"));
        Assert.Empty(cut.FindAll("[data-slot='mention-content']"));

        Type(cut, "Hello @ol");
        Key(cut, "Enter");

        Assert.Equal("Hello @Olivia Martin ", changed);
    }
}
