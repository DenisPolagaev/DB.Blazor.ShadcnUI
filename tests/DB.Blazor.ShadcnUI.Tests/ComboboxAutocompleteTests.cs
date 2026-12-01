using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the autocomplete extensions: server-side <c>ItemsProvider</c>, debounce, cancellation,
/// <c>MinLength</c>, custom/manual filtering, built-in loading/empty states and focus behaviour.
/// </summary>
public class ComboboxAutocompleteTests : BunitContext
{
    public ComboboxAutocompleteTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void ServerProvider_RendersResultsAndSelectsAValue()
    {
        var calls = new List<ComboboxItemsQuery>();
        var cut = RenderServerCombobox(
            (query, _) =>
            {
                calls.Add(query);
                return Task.FromResult(new ComboboxItemsResult<string>(["React", "Vue"]));
            });

        Input(cut, "re");

        cut.WaitForAssertion(() => Assert.Contains(calls, query => query.Search == "re"));
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='combobox-item']").Count));

        cut.FindAll("[data-slot='combobox-item']")[1].Click();

        Assert.Equal("Vue", cut.Instance.SelectedValue);
    }

    [Fact]
    public void ServerProvider_ShowsTheLoadingStateWhileTheRequestIsPending()
    {
        var completion = new TaskCompletionSource<ComboboxItemsResult<string>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var cut = RenderServerCombobox((_, _) => completion.Task);

        Input(cut, "re");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='combobox-loading']")));
        Assert.Contains("Loading", cut.Find("[data-slot='combobox-loading']").TextContent);

        completion.SetResult(new ComboboxItemsResult<string>(["React"]));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='combobox-item']")));
        Assert.Empty(cut.FindAll("[data-slot='combobox-loading']"));
    }

    [Fact]
    public void ServerProvider_IgnoresAStaleResponse()
    {
        var first = new TaskCompletionSource<ComboboxItemsResult<string>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource<ComboboxItemsResult<string>>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var cut = RenderServerCombobox((query, _) => query.Search == "a" ? first.Task : second.Task);

        Input(cut, "a");
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='combobox-loading']")));

        Input(cut, "ab");
        first.SetResult(new ComboboxItemsResult<string>(["stale-a"]));
        second.SetResult(new ComboboxItemsResult<string>(["fresh-ab"]));

        cut.WaitForAssertion(() =>
        {
            var items = cut.FindAll("[data-slot='combobox-item']");
            Assert.Single(items);
            Assert.Contains("fresh-ab", items[0].TextContent);
        });
    }

    [Fact]
    public void ServerProvider_RespectsMinLength()
    {
        var calls = 0;
        var cut = RenderServerCombobox(
            (_, _) =>
            {
                calls++;
                return Task.FromResult(new ComboboxItemsResult<string>(["React"]));
            },
            minLength: 2);

        Input(cut, "r");
        Assert.Equal(0, calls);

        Input(cut, "re");
        cut.WaitForAssertion(() => Assert.Equal(1, calls));
    }

    [Fact]
    public void ServerProvider_EmptyResultRendersTheEmptyState()
    {
        var cut = RenderServerCombobox((_, _) => Task.FromResult(ComboboxItemsResult<string>.Empty));

        Input(cut, "zzz");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='combobox-empty']")));
        Assert.Contains("No results", cut.Find("[data-slot='combobox-empty']").TextContent);
        Assert.Empty(cut.FindAll("[data-slot='combobox-item']"));
    }

    [Fact]
    public void ServerProvider_UsesTheConfiguredTakeAndEmptySearchOnOpen()
    {
        ComboboxItemsQuery? last = null;
        var cut = RenderServerCombobox(
            (query, _) =>
            {
                last = query;
                return Task.FromResult(new ComboboxItemsResult<string>(["React"]));
            },
            take: 7);

        cut.Find("input[role='combobox']").TriggerEvent("onfocus", new FocusEventArgs());

        cut.WaitForAssertion(() => Assert.NotNull(last));
        Assert.Equal(string.Empty, last!.Search);
        Assert.Equal(7, last.Take);
    }

    [Fact]
    public void OpenOnFocusFalse_DoesNotOpenOrLoad()
    {
        var calls = 0;
        var cut = RenderServerCombobox(
            (_, _) =>
            {
                calls++;
                return Task.FromResult(new ComboboxItemsResult<string>(["React"]));
            },
            openOnFocus: false);

        cut.Find("input[role='combobox']").TriggerEvent("onfocus", new FocusEventArgs());

        Assert.Empty(cut.FindAll("[data-slot='combobox-content']"));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void CustomFilter_OverridesTheLabelMatch()
    {
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(combobox => combobox.Items, ["Alpha", "Beta"])
            .Add(combobox => combobox.CustomFilter, (item, _) => item == "Beta"));

        Input(cut, "zzz");

        cut.WaitForAssertion(() =>
        {
            var items = cut.FindAll("[data-slot='combobox-item']");
            Assert.Single(items);
            Assert.Contains("Beta", items[0].TextContent);
        });
    }

    [Fact]
    public void ManualMode_DoesNotFilterTheSuppliedItems()
    {
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(combobox => combobox.Items, ["Alpha", "Beta"])
            .Add(combobox => combobox.FilterMode, ComboboxFilterMode.Manual));

        Input(cut, "zzz");

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='combobox-item']").Count));
    }

    [Fact]
    public void ServerProvider_CancelsThePreviousRequestOnNewInput()
    {
        var cancellationSeen = false;
        var first = new TaskCompletionSource<ComboboxItemsResult<string>>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var cut = RenderServerCombobox(
            (query, token) =>
            {
                if (query.Search == "a")
                {
                    token.Register(() => cancellationSeen = true);
                    return first.Task;
                }

                return Task.FromResult(new ComboboxItemsResult<string>(["fresh"]));
            });

        Input(cut, "a");
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='combobox-loading']")));
        Input(cut, "ab");

        cut.WaitForAssertion(() => Assert.True(cancellationSeen));
        first.SetResult(new ComboboxItemsResult<string>(["stale"]));
        cut.WaitForAssertion(() => Assert.Contains("fresh", cut.Find("[data-slot='combobox-item']").TextContent));
    }

    [Fact]
    public void EditForm_NotifiesTheBoundFieldAfterAServerSelection()
    {
        var model = new SearchModel();
        var context = new Microsoft.AspNetCore.Components.Forms.EditContext(model);
        Microsoft.AspNetCore.Components.Forms.FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<Microsoft.AspNetCore.Components.Forms.EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => builder =>
            {
                builder.OpenComponent<Combobox<string>>(0);
                builder.AddAttribute(1, "ItemsProvider", (ComboboxItemsProvider<string>)((_, _) =>
                    Task.FromResult(new ComboboxItemsResult<string>(["React"]))));
                builder.AddAttribute(2, "FilterDelay", 0);
                builder.AddAttribute(3, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Query = value));
                builder.AddAttribute(4, "ValueExpression", (System.Linq.Expressions.Expression<Func<string?>>)(() => model.Query));
                builder.CloseComponent();
            }));

        cut.Find("input[role='combobox']").Input("re");
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='combobox-item']")));
        cut.Find("[data-slot='combobox-item']").Click();

        Assert.NotNull(changed);
        Assert.Equal(nameof(SearchModel.Query), changed!.Value.FieldName);
    }

    private IRenderedComponent<Combobox<string>> RenderServerCombobox(
        ComboboxItemsProvider<string> provider,
        int minLength = 1,
        int take = 50,
        bool openOnFocus = true) =>
        Render<Combobox<string>>(parameters => parameters
            .Add(combobox => combobox.ItemsProvider, provider)
            .Add(combobox => combobox.FilterDelay, 0)
            .Add(combobox => combobox.MinLength, minLength)
            .Add(combobox => combobox.ItemsProviderTake, take)
            .Add(combobox => combobox.OpenOnFocus, openOnFocus));

    private static void Input(IRenderedComponent<Combobox<string>> cut, string text) =>
        cut.Find("input[role='combobox']").Input(text);

    private sealed class SearchModel
    {
        public string? Query { get; set; }
    }
}
