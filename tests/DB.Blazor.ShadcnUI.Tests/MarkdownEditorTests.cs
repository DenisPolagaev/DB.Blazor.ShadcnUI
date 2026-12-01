using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>MarkdownEditor</c> contract: the pure Markdown command engine, the toolbar slots and
/// commands, the keyboard shortcuts, the Edit/Split/Preview layout, the Markdown preview with its
/// sanitizer, disabled/read-only behaviour and <c>EditForm</c> notification.
/// </summary>
public class MarkdownEditorTests : BunitContext
{
    public MarkdownEditorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IElement Textarea(IRenderedComponent<MarkdownEditor> cut) =>
        cut.Find("textarea[data-slot='markdown-editor-input']");

    [Fact]
    public void MarkdownTextEditing_WrapsAndUnwrapsInlineMarkers()
    {
        var bold = MarkdownTextEditing.Apply("Hello", 0, 5, MarkdownEditorCommands.Bold);
        Assert.Equal("**Hello**", bold.Text);
        Assert.Equal(2, bold.SelectionStart);
        Assert.Equal(7, bold.SelectionEnd);

        var unwrapped = MarkdownTextEditing.Apply(bold.Text, 0, bold.Text.Length, MarkdownEditorCommands.Bold);
        Assert.Equal("Hello", unwrapped.Text);

        var italic = MarkdownTextEditing.Apply("Hi", 0, 2, MarkdownEditorCommands.Italic);
        Assert.Equal("*Hi*", italic.Text);

        var strike = MarkdownTextEditing.Apply("Hi", 0, 2, MarkdownEditorCommands.Strikethrough);
        Assert.Equal("~~Hi~~", strike.Text);

        var code = MarkdownTextEditing.Apply("Hi", 0, 2, MarkdownEditorCommands.Code);
        Assert.Equal("`Hi`", code.Text);

        var placeholder = MarkdownTextEditing.Apply(string.Empty, 0, 0, MarkdownEditorCommands.Bold);
        Assert.Equal("**bold**", placeholder.Text);
        Assert.Equal("bold", placeholder.Text[placeholder.SelectionStart..placeholder.SelectionEnd]);
    }

    [Fact]
    public void MarkdownTextEditing_PrefixesAndRemovesBlockMarkers()
    {
        var heading = MarkdownTextEditing.Apply("one\ntwo", 0, 7, MarkdownEditorCommands.Heading1);
        Assert.Equal("# one\n# two", heading.Text);

        var plain = MarkdownTextEditing.Apply(heading.Text, 0, heading.Text.Length, MarkdownEditorCommands.Heading1);
        Assert.Equal("one\ntwo", plain.Text);

        var quote = MarkdownTextEditing.Apply("one", 0, 3, MarkdownEditorCommands.Quote);
        Assert.Equal("> one", quote.Text);

        var bullet = MarkdownTextEditing.Apply("one\ntwo", 0, 7, MarkdownEditorCommands.UnorderedList);
        Assert.Equal("- one\n- two", bullet.Text);

        var ordered = MarkdownTextEditing.Apply(bullet.Text, 0, bullet.Text.Length, MarkdownEditorCommands.OrderedList);
        Assert.Equal("1. one\n2. two", ordered.Text);

        var task = MarkdownTextEditing.Apply("one", 0, 3, MarkdownEditorCommands.TaskList);
        Assert.Equal("- [ ] one", task.Text);

        var h3 = MarkdownTextEditing.Apply("one", 0, 3, MarkdownEditorCommands.Heading3);
        Assert.Equal("### one", h3.Text);
    }

    [Fact]
    public void MarkdownTextEditing_InsertsLinksImagesTablesRulesAndCode()
    {
        var link = MarkdownTextEditing.Apply("docs", 0, 4, MarkdownEditorCommands.Link, "https://example.com");
        Assert.Equal("[docs](https://example.com)", link.Text);

        var labelled = MarkdownTextEditing.Apply(string.Empty, 0, 0, MarkdownEditorCommands.Link, "https://example.com", "Docs");
        Assert.Equal("[Docs](https://example.com)", labelled.Text);

        var image = MarkdownTextEditing.Apply(string.Empty, 0, 0, MarkdownEditorCommands.Image, "https://example.com/a.png", "Logo");
        Assert.Equal("![Logo](https://example.com/a.png)", image.Text);

        var table = MarkdownTextEditing.Apply(string.Empty, 0, 0, MarkdownEditorCommands.InsertTable);
        Assert.Contains("| Column 1 | Column 2 | Column 3 |", table.Text);
        Assert.Contains("| --- | --- | --- |", table.Text);
        Assert.Equal(5, MarkdownTextEditing.Table(3, 3).Split('\n').Length);

        var rule = MarkdownTextEditing.Apply("text", 4, 4, MarkdownEditorCommands.HorizontalRule);
        Assert.Contains("---", rule.Text);

        var block = MarkdownTextEditing.Apply("var x = 1;", 0, 10, MarkdownEditorCommands.CodeBlock);
        Assert.Equal("```\nvar x = 1;\n```", block.Text);

        var emptyBlock = MarkdownTextEditing.Apply(string.Empty, 0, 0, MarkdownEditorCommands.CodeBlock);
        Assert.Equal("```\n\n```", emptyBlock.Text);
    }

    [Fact]
    public void MarkdownTextEditing_RemovesFormattingAndIgnoresUnknownCommands()
    {
        const string markdown = "**bold** and [link](https://example.com)";
        var cleaned = MarkdownTextEditing.Apply(
            markdown,
            0,
            markdown.Length,
            MarkdownEditorCommands.RemoveFormat);

        Assert.Equal("bold and link", cleaned.Text);

        const string listMarkdown = "> ## title\n- item";
        var list = MarkdownTextEditing.Apply(
            listMarkdown,
            0,
            listMarkdown.Length,
            MarkdownEditorCommands.RemoveFormat);
        Assert.Equal("title\nitem", list.Text);

        var unknown = MarkdownTextEditing.Apply("text", 1, 2, "not-a-command");
        Assert.Equal("text", unknown.Text);
        Assert.Equal(1, unknown.SelectionStart);
        Assert.Equal(2, unknown.SelectionEnd);

        var reversed = MarkdownTextEditing.Apply("text", 3, 1, MarkdownEditorCommands.Bold);
        Assert.Equal("t**ex**t", reversed.Text);
    }

    [Fact]
    public void MarkdownEditor_RendersTheRootToolbarAndTextarea()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "# Title")
            .Add(editor => editor.Placeholder, "Write Markdown…"));

        var root = cut.Find("[data-slot='markdown-editor']");
        Assert.Contains("cn-markdown-editor", root.ClassName);
        Assert.Equal("edit", root.GetAttribute("data-view"));
        Assert.Equal("Write Markdown…", Textarea(cut).GetAttribute("placeholder"));
        Assert.Equal("Markdown editor", Textarea(cut).GetAttribute("aria-label"));
        Assert.Equal("# Title", Textarea(cut).GetAttribute("value"));

        var toolbar = cut.Find("[data-slot='markdown-editor-toolbar']");
        Assert.Equal("toolbar", toolbar.GetAttribute("role"));
        Assert.NotNull(cut.Find("[data-command='bold']"));
        Assert.NotNull(cut.Find("[data-command='view-preview']"));
        Assert.NotNull(cut.Find("[data-command='undo']"));
        Assert.Empty(cut.FindAll("[data-slot='markdown-editor-preview']"));
    }

    [Fact]
    public async Task MarkdownEditor_BoldCommandWrapsTheSelectionAndRaisesTheValue()
    {
        var values = new List<string?>();
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "Hello world")
            .Add(editor => editor.ValueChanged, (string? value) => values.Add(value)));

        await cut.InvokeAsync(async () =>
        {
            await cut.Instance.SelectAsync(0, 5);
            await cut.Instance.ExecuteCommandAsync(MarkdownEditorCommands.Bold);
        });

        Assert.Equal("**Hello** world", cut.Instance.Value);
        Assert.Equal("**Hello** world", Assert.Single(values));
        Assert.Equal("**Hello** world", Textarea(cut).GetAttribute("value"));
    }

    [Fact]
    public async Task MarkdownEditor_ToolbarButtonRunsTheCommand()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "Hello"));

        await cut.InvokeAsync(() => cut.Instance.SelectAsync(0, 5));
        cut.Find("[data-command='italic']").Click();

        Assert.Equal("*Hello*", cut.Instance.Value);
        Assert.Equal("*Hello*", Textarea(cut).GetAttribute("value"));
    }

    [Fact]
    public async Task MarkdownEditor_KeyboardShortcutsRunBoldItalicAndLink()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "Hello"));

        await cut.InvokeAsync(() => cut.Instance.SelectAsync(0, 5));
        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "b", CtrlKey = true });
        Assert.Equal("**Hello**", cut.Instance.Value);

        await cut.InvokeAsync(() => cut.Instance.SelectAsync(0, 9));
        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "i", CtrlKey = true });
        Assert.Equal("***Hello***", cut.Instance.Value);

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "k", CtrlKey = true });
        Assert.NotNull(cut.Find("[data-slot='markdown-editor-form']"));
        Assert.NotNull(cut.Find("[data-slot='markdown-editor-link-url']"));
    }

    [Fact]
    public void MarkdownEditor_LinkAndImageFormsInsertMarkdown()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, string.Empty));

        cut.Find("[data-command='link']").Click();
        cut.Find("[data-slot='markdown-editor-link-url']").Input("https://example.com");
        cut.Find("[data-slot='markdown-editor-link-text']").Input("Docs");
        cut.Find("[data-command='link-apply']").Click();

        Assert.Equal("[Docs](https://example.com)", cut.Instance.Value);
        Assert.Empty(cut.FindAll("[data-slot='markdown-editor-form']"));

        cut.InvokeAsync(() => cut.Instance.SetValueAsync(string.Empty));
        cut.Find("[data-command='image']").Click();
        cut.Find("[data-slot='markdown-editor-image-url']").Input("https://example.com/a.png");
        cut.Find("[data-slot='markdown-editor-image-alt']").Input("Logo");
        cut.Find("[data-command='image-apply']").Click();

        Assert.Equal("![Logo](https://example.com/a.png)", cut.Instance.Value);
    }

    [Fact]
    public void MarkdownEditor_TableAndRuleCommandsInsertBlockMarkdown()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, string.Empty));

        cut.Find("[data-command='table']").Click();
        Assert.Contains("| Column 1 | Column 2 | Column 3 |", cut.Instance.Value ?? string.Empty);

        cut.InvokeAsync(() => cut.Instance.SetValueAsync(string.Empty));
        cut.Find("[data-command='horizontal-rule']").Click();
        Assert.Contains("---", cut.Instance.Value ?? string.Empty);
    }

    [Fact]
    public void MarkdownEditor_SplitRendersTheMarkdownPreview()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "# Title\n\n| A | B |\n| --- | --- |\n| 1 | 2 |")
            .Add(editor => editor.ViewMode, MarkdownEditorViewMode.Split));

        Assert.Equal("split", cut.Find("[data-slot='markdown-editor']").GetAttribute("data-view"));
        Assert.NotNull(cut.Find("[data-slot='markdown-editor-input']"));
        var preview = cut.Find("[data-slot='markdown-editor-preview']");
        Assert.Equal("Title", preview.QuerySelector("h1")!.TextContent.Trim());
        Assert.NotNull(preview.QuerySelector("[data-slot='markdown-table']"));
    }

    [Fact]
    public void MarkdownEditor_PreviewModeHidesTheSourceAndDisablesFormatting()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "## Heading")
            .Add(editor => editor.ViewMode, MarkdownEditorViewMode.Preview));

        Assert.Empty(cut.FindAll("[data-slot='markdown-editor-input']"));
        Assert.NotNull(cut.Find("[data-slot='markdown-editor-preview']"));
        Assert.Equal("Heading", cut.Find("[data-slot='markdown-editor-preview'] h2").TextContent.Trim());
        Assert.True(cut.Find("[data-command='bold']").HasAttribute("disabled"));
        Assert.False(cut.Find("[data-command='view-edit']").HasAttribute("disabled"));
    }

    [Fact]
    public void MarkdownEditor_PreviewOnlyRendersOnlyTheRenderedDocument()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "# Read only preview")
            .Add(editor => editor.PreviewOnly, true));

        Assert.Empty(cut.FindAll("textarea"));
        Assert.Empty(cut.FindAll("[data-slot='markdown-editor-toolbar']"));
        Assert.Equal("preview", cut.Find("[data-slot='markdown-editor']").GetAttribute("data-view"));
        Assert.Equal("Read only preview", cut.Find("[data-slot='markdown-editor-preview'] h1").TextContent.Trim());
    }

    [Fact]
    public void MarkdownEditor_ShowPreviewOffForcesEditMode()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "text")
            .Add(editor => editor.ViewMode, MarkdownEditorViewMode.Split)
            .Add(editor => editor.ShowPreview, false));

        Assert.Empty(cut.FindAll("[data-slot='markdown-editor-preview']"));
        Assert.Empty(cut.FindAll("[data-command='view-split']"));
        Assert.Equal("edit", cut.Find("[data-slot='markdown-editor']").GetAttribute("data-view"));
    }

    [Fact]
    public void MarkdownEditor_ViewButtonsSwitchTheModeAndRaiseTheCallback()
    {
        var modes = new List<MarkdownEditorViewMode>();
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "# Title")
            .Add(editor => editor.ViewModeChanged, (MarkdownEditorViewMode mode) => modes.Add(mode)));

        cut.Find("[data-command='view-split']").Click();
        Assert.Equal(MarkdownEditorViewMode.Split, Assert.Single(modes));
        Assert.Equal("split", cut.Find("[data-slot='markdown-editor']").GetAttribute("data-view"));

        cut.Find("[data-command='view-preview']").Click();
        Assert.Equal(MarkdownEditorViewMode.Preview, cut.Instance.EffectiveViewMode);
    }

    [Fact]
    public void MarkdownEditor_TypingUpdatesThePreviewAndRaisesTheValue()
    {
        var values = new List<string?>();
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.ViewMode, MarkdownEditorViewMode.Split)
            .Add(editor => editor.ValueChanged, (string? value) => values.Add(value)));

        Textarea(cut).Input("# Typed");

        Assert.Equal("# Typed", Assert.Single(values));
        Assert.Equal("Typed", cut.Find("[data-slot='markdown-editor-preview'] h1").TextContent.Trim());
    }

    [Fact]
    public async Task MarkdownEditor_SetValueAsyncReplacesTheSource()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "old"));

        await cut.InvokeAsync(() => cut.Instance.SetValueAsync("# new"));

        Assert.Equal("# new", cut.Instance.Value);
        Assert.Equal("# new", Textarea(cut).GetAttribute("value"));
        Assert.Equal(5, cut.Instance.Selection.Start);
    }

    [Fact]
    public void MarkdownEditor_PreviewSanitizesHazardousLinks()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "[x](javascript:alert(1))")
            .Add(editor => editor.ViewMode, MarkdownEditorViewMode.Preview));

        var html = cut.Find("[data-slot='markdown-editor-preview']").InnerHtml;
        Assert.DoesNotContain("javascript:", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MarkdownEditor_HeightIsAppliedToTheBody()
    {
        var cut = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "text")
            .Add(editor => editor.Height, "320px"));

        Assert.Contains("height: 320px", cut.Find("[data-slot='markdown-editor-body']").GetAttribute("style"));

        var auto = Render<MarkdownEditor>(parameters => parameters.Add(editor => editor.Height, null));
        Assert.Null(auto.Find("[data-slot='markdown-editor-body']").GetAttribute("style"));
    }

    [Fact]
    public void MarkdownEditor_DisabledAndReadOnlyBlockEditing()
    {
        var values = new List<string?>();
        var disabled = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "text")
            .Add(editor => editor.ValueChanged, (string? value) => values.Add(value))
            .Add(editor => editor.Disabled, true));

        Assert.True(Textarea(disabled).HasAttribute("disabled"));
        Assert.True(disabled.Find("[data-command='bold']").HasAttribute("disabled"));
        Assert.Equal("true", disabled.Find("[data-slot='markdown-editor']").GetAttribute("data-disabled"));

        var readOnly = Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Value, "text")
            .Add(editor => editor.ReadOnly, true));

        Assert.True(Textarea(readOnly).HasAttribute("readonly"));
        Assert.True(readOnly.Find("[data-command='bold']").HasAttribute("disabled"));
        Assert.Empty(values);
    }

    [Fact]
    public void MarkdownEditor_NotifiesTheEditFormField()
    {
        var model = new EditorModel { Body = "old" };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<MarkdownEditor>(0);
                builder.AddAttribute(1, "Value", model.Body);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Body = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Body));
                builder.CloseComponent();
            })));

        cut.Find("textarea[data-slot='markdown-editor-input']").Input("# changed");

        Assert.Equal("# changed", model.Body);
        Assert.NotNull(changed);
        Assert.Equal("Body", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    private sealed class EditorModel
    {
        public string? Body { get; set; }
    }
}
