using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="RichTextEditor"/> contract from P1 #15: the root/toolbar/content/source slots,
/// the formatting and table commands, the initial <c>Value</c> render, the module bind/unbind
/// lifecycle and its options, the debounced JS change callback, the HTML source mode, the
/// <c>EditForm</c> notification and <c>aria-invalid</c> wiring, set/get/focus interop, the optional
/// sanitizer delegate and the docs page.
/// </summary>
public class RichTextEditorTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-editor.js";

    public RichTextEditorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private IRenderedComponent<RichTextEditor> RenderEditor(
        Action<ComponentParameterCollectionBuilder<RichTextEditor>>? configure = null) =>
        Render<RichTextEditor>(parameters => configure?.Invoke(parameters));

    private ElementReference BoundRoot(BunitJSModuleInterop module)
    {
        var bind = Assert.Single(module.Invocations["bindEditor"]);
        return Assert.IsType<ElementReference>(bind.Arguments[0]);
    }

    [Fact]
    public void RichTextEditor_RendersTheRootToolbarAndContentSlots()
    {
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.AriaLabel, "Message"));

        var root = cut.Find("[data-slot='rich-text-editor']");
        Assert.Contains("cn-rich-text-editor", root.ClassName);
        Assert.Equal("wysiwyg", root.GetAttribute("data-mode"));
        Assert.Null(root.GetAttribute("data-disabled"));

        var toolbar = cut.Find("[data-slot='rich-text-toolbar']");
        Assert.Equal("toolbar", toolbar.GetAttribute("role"));
        Assert.Equal("Text formatting", toolbar.GetAttribute("aria-label"));

        var content = cut.Find("[data-slot='rich-text-content']");
        Assert.Equal("textbox", content.GetAttribute("role"));
        Assert.Equal("true", content.GetAttribute("aria-multiline"));
        Assert.Equal("Message", content.GetAttribute("aria-label"));
        Assert.Equal("true", content.GetAttribute("contenteditable"));
        Assert.Equal("0", content.GetAttribute("tabindex"));
    }

    [Fact]
    public void RichTextEditor_RendersTheInitialValueAsTrustedHtml()
    {
        const string html = "<p>Hello <strong>world</strong></p><ul><li>One</li></ul>";

        var cut = RenderEditor(parameters => parameters.Add(editor => editor.Value, html));

        var content = cut.Find("[data-slot='rich-text-content']");
        Assert.Contains("<strong>world</strong>", content.InnerHtml);
        Assert.Contains("<li>One</li>", content.InnerHtml);
    }

    [Fact]
    public void RichTextEditor_HidesTheToolbarWhenShowToolbarIsFalse()
    {
        var cut = RenderEditor(parameters => parameters.Add(editor => editor.ShowToolbar, false));

        Assert.Empty(cut.FindAll("[data-slot='rich-text-toolbar']"));
        Assert.Empty(cut.FindAll("[data-slot='rich-text-button']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='rich-text-content']"));
    }

    [Fact]
    public void RichTextEditor_ToolbarHasTheCoreFormattingCommands()
    {
        var cut = RenderEditor();

        var commands = cut
            .FindAll("[data-slot='rich-text-button'][data-command]")
            .Select(button => button.GetAttribute("data-command"))
            .ToList();

        foreach (var expected in new[]
                 {
                     "bold", "italic", "underline", "strike", "h1", "h2", "bullet-list",
                     "numbered-list", "blockquote", "code", "link", "undo", "redo",
                     "remove-format", "toggle-source",
                 })
        {
            Assert.Contains(expected, commands);
        }
    }

    [Fact]
    public void RichTextEditor_TogglesTheTableButtonsWithAllowTables()
    {
        var withTables = RenderEditor();
        Assert.NotEmpty(withTables.FindAll("[data-command='insert-table']"));
        Assert.NotEmpty(withTables.FindAll("[data-command='add-row']"));
        Assert.NotEmpty(withTables.FindAll("[data-command='delete-row']"));
        Assert.NotEmpty(withTables.FindAll("[data-command='add-column']"));
        Assert.NotEmpty(withTables.FindAll("[data-command='delete-column']"));
        Assert.NotEmpty(withTables.FindAll("[data-command='delete-table']"));

        var withoutTables = RenderEditor(parameters => parameters.Add(editor => editor.AllowTables, false));
        Assert.Empty(withoutTables.FindAll("[data-command='insert-table']"));
        Assert.Empty(withoutTables.FindAll("[data-command='delete-table']"));
        Assert.NotEmpty(withoutTables.FindAll("[data-command='bold']"));
    }

    [Fact]
    public void RichTextEditor_ShowsTheImageFormOnlyWhenAllowImagesIsSet()
    {
        var withoutImages = RenderEditor();
        Assert.Empty(withoutImages.FindAll("[data-command='insert-image']"));

        var cut = RenderEditor(parameters => parameters.Add(editor => editor.AllowImages, true));
        var image = cut.Find("[data-command='insert-image']");
        Assert.Equal("false", image.GetAttribute("aria-pressed"));

        image.Click();

        Assert.NotEmpty(cut.FindAll("[data-slot='rich-text-image-input']"));
        Assert.Equal("true", cut.Find("[data-command='insert-image']").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void RichTextEditor_DisabledLocksTheSurfaceAndSkipsTheModule()
    {
        var cut = RenderEditor(parameters => parameters.Add(editor => editor.Disabled, true));

        var root = cut.Find("[data-slot='rich-text-editor']");
        Assert.Equal("true", root.GetAttribute("data-disabled"));
        Assert.Equal("true", root.GetAttribute("aria-disabled"));

        var content = cut.Find("[data-slot='rich-text-content']");
        Assert.Equal("false", content.GetAttribute("contenteditable"));
        Assert.Equal("true", content.GetAttribute("aria-disabled"));
        Assert.Equal("-1", content.GetAttribute("tabindex"));

        Assert.All(
            cut.FindAll("[data-slot='rich-text-button']"),
            button => Assert.True(button.HasAttribute("disabled")));

        Assert.Empty(JSInterop.Invocations["import"]);
    }

    [Fact]
    public void RichTextEditor_ReadOnlyKeepsTheContentAndDisablesTheCommands()
    {
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.ReadOnly, true)
            .Add(editor => editor.Value, "<p>Locked</p>"));

        var root = cut.Find("[data-slot='rich-text-editor']");
        Assert.Equal("true", root.GetAttribute("data-readonly"));
        Assert.Null(root.GetAttribute("data-disabled"));

        var content = cut.Find("[data-slot='rich-text-content']");
        Assert.Equal("false", content.GetAttribute("contenteditable"));
        Assert.Equal("true", content.GetAttribute("aria-readonly"));
        Assert.Contains("Locked", content.InnerHtml);

        Assert.All(
            cut.FindAll("[data-slot='rich-text-button']"),
            button => Assert.True(button.HasAttribute("disabled")));
        Assert.Empty(JSInterop.Invocations["import"]);
    }

    [Fact]
    public void RichTextEditor_BindsTheModuleWithTheEditorOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindEditor");

        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.Value, "<p>Hello</p>")
            .Add(editor => editor.Placeholder, "Type here")
            .Add(editor => editor.PasteAsPlainText, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindEditor"]));
        Assert.Contains(
            JSInterop.Invocations["import"],
            invocation => invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var bind = Assert.Single(module.Invocations["bindEditor"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<RichTextEditor>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("<p>Hello</p>", type.GetProperty("html")!.GetValue(options));
        Assert.Equal("Type here", type.GetProperty("placeholder")!.GetValue(options));
        Assert.False((bool)type.GetProperty("pasteAsPlainText")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("readOnly")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("disabled")!.GetValue(options)!);
    }

    [Fact]
    public async Task RichTextEditor_UnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindEditor");
        module.SetupVoid("unbindEditor");

        var cut = RenderEditor();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindEditor"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindEditor"]);
    }

    [Fact]
    public async Task RichTextEditor_ExecInvokesTheModuleAndReportsTheValue()
    {
        const string html = "<p><strong>bold</strong></p>";
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindEditor");

        string? changed = null;
        var cut = RenderEditor(parameters => parameters.Add(editor => editor.ValueChanged, value => changed = value));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindEditor"]));
        var root = BoundRoot(module);

        module.Setup<string>("execEditor", root, "bold", null).SetResult(html);

        await cut.InvokeAsync(() => cut.Instance.ExecAsync("bold"));

        var call = Assert.Single(module.Invocations["execEditor"]);
        Assert.Equal(root, call.Arguments[0]);
        Assert.Equal("bold", call.Arguments[1]);
        Assert.Equal(html, cut.Instance.Value);
        Assert.Equal(html, changed);
    }

    [Fact]
    public async Task RichTextEditor_JsContentCallbackUpdatesTheValueAndRaisesChanged()
    {
        string? changed = null;
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.Value, "<p>old</p>")
            .Add(editor => editor.ValueChanged, value => changed = value));

        await cut.InvokeAsync(() => cut.Instance.OnContentChangedAsync("<p>new</p>"));

        Assert.Equal("<p>new</p>", cut.Instance.Value);
        Assert.Equal("<p>new</p>", changed);
    }

    [Fact]
    public async Task RichTextEditor_JsContentCallbackNotifiesTheEditFormFieldAfterTheModel()
    {
        var model = new FormModel { Body = "old" };
        var context = new EditContext(model);
        const string html = "<p>new</p>";
        FieldIdentifier? changed = null;
        var updatedWhenNotified = false;
        context.OnFieldChanged += (_, args) =>
        {
            changed = args.FieldIdentifier;
            updatedWhenNotified = model.Body == html;
        };

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<RichTextEditor>(0);
                builder.AddAttribute(1, "Value", model.Body);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Body = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Body));
                builder.CloseComponent();
            })));

        await cut.InvokeAsync(() =>
            cut.FindComponent<RichTextEditor>().Instance.OnContentChangedAsync(html));

        Assert.Equal(html, model.Body);
        Assert.NotNull(changed);
        Assert.Equal(nameof(FormModel.Body), changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
        Assert.True(updatedWhenNotified, "the model must be updated before the field-change notification");
    }

    [Fact]
    public void RichTextEditor_SourceToggleShowsTheTextareaAndAppliesTheHtml()
    {
        string? changed = null;
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.Value, "<p>Hello</p>")
            .Add(editor => editor.ValueChanged, value => changed = value));

        cut.Find("[data-command='toggle-source']").Click();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='rich-text-source']")));

        Assert.Equal("source", cut.Find("[data-slot='rich-text-editor']").GetAttribute("data-mode"));
        Assert.Equal("true", cut.Find("[data-command='toggle-source']").GetAttribute("aria-pressed"));
        var textarea = cut.Find("[data-slot='rich-text-source']");
        Assert.Equal("<p>Hello</p>", textarea.GetAttribute("value") ?? textarea.TextContent);

        textarea.Input(new ChangeEventArgs { Value = "<p>Edited</p>" });
        cut.Find("[data-command='source-apply']").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='rich-text-content']")));
        Assert.Equal("wysiwyg", cut.Find("[data-slot='rich-text-editor']").GetAttribute("data-mode"));
        Assert.Equal("<p>Edited</p>", cut.Instance.Value);
        Assert.Equal("<p>Edited</p>", changed);
    }

    [Fact]
    public void RichTextEditor_SourceCancelKeepsTheValue()
    {
        string? changed = null;
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.Value, "<p>Hello</p>")
            .Add(editor => editor.ValueChanged, value => changed = value));

        cut.Find("[data-command='toggle-source']").Click();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='rich-text-source']")));

        cut.Find("[data-slot='rich-text-source']").Input(new ChangeEventArgs { Value = "<p>Discarded</p>" });
        cut.Find("[data-command='source-cancel']").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='rich-text-content']")));
        Assert.Equal("<p>Hello</p>", cut.Instance.Value);
        Assert.Null(changed);
    }

    [Fact]
    public void RichTextEditor_AppliesHeightAndPlaceholder()
    {
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.Height, "320px")
            .Add(editor => editor.Placeholder, "Type here"));

        var content = cut.Find("[data-slot='rich-text-content']");
        Assert.Contains("height: 320px", content.GetAttribute("style"));
        Assert.Equal("Type here", content.GetAttribute("data-placeholder"));
        Assert.Equal("Type here", content.GetAttribute("aria-placeholder"));
        Assert.Contains("empty:before:content-[attr(data-placeholder)]", content.ClassName);

        var growing = RenderEditor(parameters => parameters.Add(editor => editor.Height, null));
        Assert.Null(growing.Find("[data-slot='rich-text-content']").GetAttribute("style"));
    }

    [Fact]
    public void RichTextEditor_UsesTheDefaultHeightAndAccessibleName()
    {
        var cut = RenderEditor();

        Assert.Contains("height: 240px", cut.Find("[data-slot='rich-text-content']").GetAttribute("style"));
        Assert.Equal("Rich text editor", cut.Find("[data-slot='rich-text-content']").GetAttribute("aria-label"));
    }

    [Fact]
    public void RichTextEditor_RendersAriaInvalidFromTheEditForm()
    {
        var model = new FormModel();
        var context = new EditContext(model);
        var store = new ValidationMessageStore(context);
        store.Add(FieldIdentifier.Create((Expression<Func<string?>>)(() => model.Body)), "Required");

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<RichTextEditor>(0);
                builder.AddAttribute(1, "ValueExpression", (Expression<Func<string?>>)(() => model.Body));
                builder.CloseComponent();
            })));

        var root = cut.Find("[data-slot='rich-text-editor']");
        Assert.Equal("true", root.GetAttribute("aria-invalid"));
        Assert.Equal("true", root.GetAttribute("data-invalid"));
    }

    [Fact]
    public async Task RichTextEditor_SetHtmlAsyncReportsTheNewValue()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindEditor");

        string? changed = null;
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.Value, "<p>a</p>")
            .Add(editor => editor.ValueChanged, value => changed = value));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindEditor"]));

        await cut.InvokeAsync(() => cut.Instance.SetHtmlAsync("<p>b</p>"));

        Assert.Equal("<p>b</p>", cut.Instance.Value);
        Assert.Equal("<p>b</p>", changed);
        var set = Assert.Single(module.Invocations["setEditorHtml"]);
        Assert.Equal("<p>b</p>", set.Arguments[1]);
    }

    [Fact]
    public async Task RichTextEditor_GetHtmlFallsBackToTheParameter()
    {
        var cut = RenderEditor(parameters => parameters.Add(editor => editor.Value, "<p>value</p>"));

        Assert.Equal("<p>value</p>", await cut.InvokeAsync(() => cut.Instance.GetHtmlAsync()));
    }

    [Fact]
    public async Task RichTextEditor_GetHtmlUsesTheModuleWhenBound()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindEditor");

        var cut = RenderEditor(parameters => parameters.Add(editor => editor.Value, "<p>value</p>"));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindEditor"]));

        module.Setup<string>("getEditorHtml", BoundRoot(module)).SetResult("<p>module</p>");

        var html = await cut.InvokeAsync(() => cut.Instance.GetHtmlAsync());

        Assert.Equal("<p>module</p>", html);
        Assert.Single(module.Invocations["getEditorHtml"]);
    }

    [Fact]
    public async Task RichTextEditor_IgnoresExecAndFocusWhileDisabled()
    {
        var cut = RenderEditor(parameters => parameters.Add(editor => editor.Disabled, true));

        await cut.InvokeAsync(() => cut.Instance.ExecAsync("bold"));
        await cut.InvokeAsync(() => cut.Instance.FocusAsync());

        Assert.Empty(JSInterop.Invocations["execEditor"]);
        Assert.Empty(JSInterop.Invocations["focusEditor"]);
        Assert.Empty(JSInterop.Invocations["import"]);
    }

    [Fact]
    public async Task RichTextEditor_AppliesTheOptionalSanitizer()
    {
        string? changed = null;
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.SanitizeHtml, (Func<string?, string?>)(html => html?.Replace("<script", "&lt;script", StringComparison.OrdinalIgnoreCase)))
            .Add(editor => editor.ValueChanged, value => changed = value));

        await cut.InvokeAsync(() => cut.Instance.OnContentChangedAsync("<p>x</p><script>bad()</script>"));

        Assert.DoesNotContain("<script", cut.Instance.Value);
        Assert.Contains("&lt;script", cut.Instance.Value);
        Assert.Equal(cut.Instance.Value, changed);
    }

    [Fact]
    public async Task RichTextEditor_SelectionCallbackUpdatesThePressedState()
    {
        var cut = RenderEditor();

        Assert.Equal("false", cut.Find("[data-command='bold']").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-command='h1']").GetAttribute("aria-pressed"));

        await cut.InvokeAsync(() => cut.Instance.OnSelectionChangedAsync("bold,h1"));

        Assert.Equal("true", cut.Find("[data-command='bold']").GetAttribute("aria-pressed"));
        Assert.Equal("true", cut.Find("[data-command='h1']").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-command='italic']").GetAttribute("aria-pressed"));

        await cut.InvokeAsync(() => cut.Instance.OnSelectionChangedAsync(string.Empty));

        Assert.Equal("false", cut.Find("[data-command='bold']").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void RichTextEditor_RendersTheToolbarExtraFragment()
    {
        var cut = RenderEditor(parameters => parameters.Add(
            editor => editor.ToolbarExtra,
            (RenderFragment)(builder => builder.AddMarkupContent(0, "<span data-slot='rich-text-extra'>count</span>"))));

        var extra = cut.Find("[data-slot='rich-text-extra']");
        Assert.Equal("count", extra.TextContent);
        Assert.NotEmpty(cut.FindAll("[data-slot='rich-text-toolbar'] [data-slot='rich-text-extra']"));
    }

    [Fact]
    public void RichTextEditor_StaticEditorsFollowExternalValueChanges()
    {
        var cut = RenderEditor(parameters => parameters
            .Add(editor => editor.ReadOnly, true)
            .Add(editor => editor.Value, "<p>first</p>"));

        Assert.Contains("first", cut.Find("[data-slot='rich-text-content']").InnerHtml);

        cut.Render(parameters => parameters
            .Add(editor => editor.ReadOnly, true)
            .Add(editor => editor.Value, "<p>second</p>"));

        Assert.Contains("second", cut.Find("[data-slot='rich-text-content']").InnerHtml);
    }

    [Fact]
    public void RichTextEditor_DocsPageCompilesAndRenders()
    {
        var cut = Render<P1RichTextEditorDocs>();

        Assert.Equal("Rich Text Editor", cut.Find("h1").TextContent.Trim());
        Assert.True(cut.FindAll("[data-slot='rich-text-editor']").Count >= 5);
        Assert.NotEmpty(cut.FindAll("[data-slot='rich-text-toolbar']"));
        Assert.NotEmpty(cut.FindAll("[data-command='insert-table']"));
    }

    private sealed class FormModel
    {
        public string? Body { get; set; }
    }
}
