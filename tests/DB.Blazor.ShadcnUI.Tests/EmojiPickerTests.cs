using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="EmojiPicker"/> contract: the trigger/content slots, the curated data, name,
/// keyword and shortcode search, category filtering, selection and close, skin tones, the
/// virtualized row window, disabled state, the <c>EditForm</c> notification, Enter on the search
/// field, the empty state, custom categories and the pass-through attributes.
/// </summary>
public class EmojiPickerTests : BunitContext
{
    public EmojiPickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private IRenderedComponent<EmojiPicker> RenderPicker(
        bool open = false,
        Action<ComponentParameterCollectionBuilder<EmojiPicker>>? configure = null) =>
        Render<EmojiPicker>(parameters =>
        {
            parameters.Add(picker => picker.Open, open);
            configure?.Invoke(parameters);
        });

    [Fact]
    public void EmojiPicker_RendersTheTriggerAndKeepsTheContentClosed()
    {
        var cut = RenderPicker(configure: parameters => parameters
            .Add(picker => picker.Placeholder, "Add a reaction")
            .Add(picker => picker.AriaLabel, "Reaction"));

        var root = cut.Find("[data-slot='emoji-picker']");
        Assert.Contains("cn-emoji-picker", root.ClassName);

        var trigger = cut.Find("[data-slot='emoji-picker-trigger']");
        Assert.Equal("true", trigger.GetAttribute("data-empty"));
        Assert.Equal("Reaction", trigger.GetAttribute("aria-label"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Contains("Add a reaction", trigger.TextContent);
        Assert.Empty(cut.FindAll("[data-slot='emoji-picker-content']"));
    }

    [Fact]
    public void EmojiPicker_ClickingTheTriggerOpensThePopover()
    {
        var cut = RenderPicker();

        cut.Find("[data-slot='emoji-picker-trigger']").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='emoji-picker-content']")));
        Assert.Equal("true", cut.Find("[data-slot='emoji-picker-trigger']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void EmojiPicker_OpenRendersSearchCategoriesGridAndSkinTones()
    {
        var cut = RenderPicker(open: true);

        Assert.NotNull(cut.Find("[data-slot='emoji-picker-content']"));
        Assert.Equal("dialog", cut.Find("[data-slot='emoji-picker-content']").GetAttribute("role"));
        Assert.NotNull(cut.Find("[data-slot='emoji-picker-search']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='emoji-picker-category']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='emoji-picker-item']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='emoji-picker-skin-tone']"));
        Assert.NotNull(cut.Find("[data-slot='emoji-picker-grid']"));
    }

    [Fact]
    public void EmojiPicker_SearchesByName()
    {
        var cut = RenderPicker(open: true);

        cut.Find("[data-slot='emoji-picker-search']").Input(new ChangeEventArgs { Value = "grinning face" });

        var first = cut.FindAll("[data-slot='emoji-picker-item']")[0];
        Assert.Equal("grinning face", first.GetAttribute("data-name"));
        Assert.NotEqual(550, cut.FindAll("[data-slot='emoji-picker-item']").Count);
    }

    [Fact]
    public void EmojiPicker_SearchesByShortcodeAndKeyword()
    {
        var cut = RenderPicker(open: true);

        cut.Find("[data-slot='emoji-picker-search']").Input(new ChangeEventArgs { Value = ":thumbsup:" });

        var item = cut.Find("[data-slot='emoji-picker-item']");
        Assert.Equal("thumbs up", item.GetAttribute("data-name"));
        Assert.Equal("+1", item.GetAttribute("data-shortcode"));
    }

    [Fact]
    public void EmojiPicker_FiltersByCategory()
    {
        var cut = RenderPicker(open: true);

        cut.Find("[data-slot='emoji-picker-category'][data-category='flags']").Click();

        var items = cut.FindAll("[data-slot='emoji-picker-item']");
        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.Equal("flags", item.GetAttribute("data-category")));
        Assert.Equal("active", cut.Find("[data-slot='emoji-picker-category'][data-category='flags']").GetAttribute("data-state"));
    }

    [Fact]
    public void EmojiPicker_SelectingCommitsTheValueAndCloses()
    {
        string? selected = null;
        var cut = RenderPicker(open: true, configure: parameters => parameters
            .Add(picker => picker.ValueChanged, value => selected = value));

        cut.Find("[data-slot='emoji-picker-item'][data-name='grinning face']").Click();

        Assert.Equal("😀", selected);
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='emoji-picker-content']")),
            TimeSpan.FromMilliseconds(900));
        Assert.Equal("😀", cut.Find("[data-slot='emoji-picker-trigger']").GetAttribute("data-selected"));
    }

    [Fact]
    public void EmojiPicker_CloseOnSelectFalseKeepsThePopoverOpen()
    {
        string? selected = null;
        var cut = RenderPicker(open: true, configure: parameters => parameters
            .Add(picker => picker.CloseOnSelect, false)
            .Add(picker => picker.ValueChanged, value => selected = value));

        cut.Find("[data-slot='emoji-picker-item'][data-name='grinning face']").Click();

        Assert.Equal("😀", selected);
        Assert.NotEmpty(cut.FindAll("[data-slot='emoji-picker-content']"));
        Assert.Equal("selected", cut.Find("[data-slot='emoji-picker-item'][data-name='grinning face']").GetAttribute("data-state"));
    }

    [Fact]
    public void EmojiPicker_AppliesTheSelectedSkinTone()
    {
        string? selected = null;
        var cut = RenderPicker(open: true, configure: parameters => parameters
            .Add(picker => picker.ValueChanged, value => selected = value));

        cut.Find("[data-slot='emoji-picker-search']").Input(new ChangeEventArgs { Value = "thumbs up" });
        cut.Find("[data-slot='emoji-picker-skin-tone'][data-tone='5']").Click();
        cut.Find("[data-slot='emoji-picker-item'][data-name='thumbs up']").Click();

        Assert.Equal("👍🏿", selected);
    }

    [Fact]
    public void EmojiPicker_ToneParameterSelectsTheInitialTone()
    {
        var cut = RenderPicker(open: true, configure: parameters => parameters
            .Add(picker => picker.Tone, EmojiSkinTone.Dark));

        cut.Find("[data-slot='emoji-picker-search']").Input(new ChangeEventArgs { Value = "thumbs up" });

        Assert.Equal("👍🏿", cut.Find("[data-slot='emoji-picker-item'][data-name='thumbs up']").TextContent.Trim());
        Assert.Equal("selected", cut.Find("[data-slot='emoji-picker-skin-tone'][data-tone='5']").GetAttribute("data-state"));
    }

    [Fact]
    public void EmojiPicker_VirtualizesToTheVisibleRowWindow()
    {
        var cut = RenderPicker(open: true, configure: parameters => parameters
            .Add(picker => picker.ScrollTop, 36 * 40)
            .Add(picker => picker.ItemSize, 36)
            .Add(picker => picker.VisibleRows, 6)
            .Add(picker => picker.Columns, 8));

        var items = cut.FindAll("[data-slot='emoji-picker-item']");
        Assert.InRange(items.Count, 1, 96);
        Assert.NotEqual("grinning face", items[0].GetAttribute("data-name"));

        var rows = cut.FindAll("[data-slot='emoji-picker-row']");
        Assert.True(rows.Count < 20);
    }

    [Fact]
    public void EmojiPicker_DisabledMarksTheTriggerAndEveryControl()
    {
        var cut = RenderPicker(open: true, configure: parameters => parameters
            .Add(picker => picker.Disabled, true));

        Assert.Equal("true", cut.Find("[data-slot='emoji-picker']").GetAttribute("data-disabled"));
        Assert.True(cut.Find("[data-slot='emoji-picker-trigger']").HasAttribute("disabled"));
        Assert.All(cut.FindAll("[data-slot='emoji-picker-item']"), item => Assert.True(item.HasAttribute("disabled")));
        Assert.All(cut.FindAll("[data-slot='emoji-picker-skin-tone']"), tone => Assert.True(tone.HasAttribute("disabled")));
    }

    [Fact]
    public void EmojiPicker_NotifiesTheEditFormField()
    {
        var model = new FormModel();
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<EmojiPicker>(0);
                builder.AddAttribute(1, "Open", true);
                builder.AddAttribute(2, "Value", model.Emoji);
                builder.AddAttribute(3, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Emoji = value));
                builder.AddAttribute(4, "ValueExpression", (Expression<Func<string?>>)(() => model.Emoji));
                builder.CloseComponent();
            })));

        cut.Find("[data-slot='emoji-picker-item'][data-name='grinning face']").Click();

        Assert.Equal("😀", model.Emoji);
        Assert.NotNull(changed);
        Assert.Equal(nameof(FormModel.Emoji), changed!.Value.FieldName);
    }

    [Fact]
    public void EmojiPicker_EnterInTheSearchFieldSelectsTheFirstResult()
    {
        string? selected = null;
        var cut = RenderPicker(open: true, configure: parameters => parameters
            .Add(picker => picker.ValueChanged, value => selected = value));

        var search = cut.Find("[data-slot='emoji-picker-search']");
        search.Input(new ChangeEventArgs { Value = "party popper" });
        cut.Find("[data-slot='emoji-picker-search']").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("🎉", selected);
    }

    [Fact]
    public void EmojiPicker_ShowsTheEmptyState()
    {
        var cut = RenderPicker(open: true);

        cut.Find("[data-slot='emoji-picker-search']").Input(new ChangeEventArgs { Value = "zzzz-no-emoji" });

        Assert.Empty(cut.FindAll("[data-slot='emoji-picker-item']"));
        Assert.NotNull(cut.Find("[data-slot='emoji-picker-empty']"));
        Assert.Contains("No emoji found", cut.Find("[data-slot='emoji-picker-empty']").TextContent);
    }

    [Fact]
    public void EmojiPicker_UsesCustomCategories()
    {
        var categories = new List<EmojiCategory>
        {
            new("reactions", "Reactions",
            [
                new Emoji { Char = "👍", Name = "thumbs up", Category = "reactions", Shortcode = "+1" },
                new Emoji { Char = "🎉", Name = "party popper", Category = "reactions", Shortcode = "tada" },
            ]),
            new("status", "Status",
            [
                new Emoji { Char = "✅", Name = "check mark button", Category = "status", Shortcode = "white_check_mark" },
            ]),
        };

        var cut = RenderPicker(open: true, configure: parameters =>
            parameters.Add(picker => picker.Categories, categories));

        Assert.Equal(3, cut.FindAll("[data-slot='emoji-picker-category']").Count);
        var items = cut.FindAll("[data-slot='emoji-picker-item']");
        Assert.Equal(3, items.Count);
        Assert.Contains(items, item => item.GetAttribute("data-category") == "status");
        Assert.DoesNotContain(items, item => item.GetAttribute("data-name") == "grinning face");
    }

    [Fact]
    public void EmojiPicker_ShowsTheSelectedValueOnTheTrigger()
    {
        var cut = RenderPicker(configure: parameters => parameters.Add(picker => picker.Value, "🎉"));

        var trigger = cut.Find("[data-slot='emoji-picker-trigger']");
        Assert.Equal("🎉", trigger.GetAttribute("data-selected"));
        Assert.Contains("🎉", trigger.TextContent);
        Assert.Null(trigger.GetAttribute("data-empty"));
    }

    [Fact]
    public void EmojiPicker_ForwardsClassAndAdditionalAttributes()
    {
        var cut = RenderPicker(configure: parameters => parameters
            .Add(picker => picker.Class, "max-w-sm")
            .AddUnmatched("data-testid", "reaction-picker"));

        var root = cut.Find("[data-slot='emoji-picker']");
        Assert.Contains("max-w-sm", root.ClassName);
        Assert.Equal("reaction-picker", root.GetAttribute("data-testid"));
    }

    [Fact]
    public void EmojiPicker_UsesTheConfiguredGridGeometry()
    {
        var cut = RenderPicker(open: true, configure: parameters => parameters
            .Add(picker => picker.Columns, 6)
            .Add(picker => picker.ItemSize, 44)
            .Add(picker => picker.VisibleRows, 4));

        var grid = cut.Find("[data-slot='emoji-picker-grid']");
        Assert.Contains("176px", grid.GetAttribute("style"));

        var row = cut.Find("[data-slot='emoji-picker-row']");
        Assert.Contains("repeat(6", row.GetAttribute("style"));
        Assert.Contains("44px", row.GetAttribute("style"));
    }

    [Fact]
    public void EmojiPicker_DocsPageCompilesAndRenders()
    {
        var cut = Render<P1EmojiPickerDocs>(parameters => parameters.Add(docs => docs.Slug, "emoji-picker"));

        Assert.Equal("Emoji Picker", cut.Find("h1").TextContent.Trim());
        Assert.Equal(4, cut.FindAll("[data-slot='emoji-picker']").Count);
    }

    private sealed class FormModel
    {
        [Required]
        public string? Emoji { get; set; }
    }
}
