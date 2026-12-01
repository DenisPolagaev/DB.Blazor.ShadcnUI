using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>PromptInput</c> contract: the prompt-kit slots, the two-way text, Enter/Shift+Enter/
/// Ctrl+Enter submission, the char counter and limit, attachments (file picker, size/count limits,
/// removal), the stop button while streaming and the resize/focus module bridge.
/// </summary>
public class PromptInputTests : BunitContext
{
    private const string PromptInputModule = "./_content/DB.Blazor.ShadcnUI/dp-prompt-input.js";

    public PromptInputTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<PromptInput> RenderPrompt(
        Action<ComponentParameterCollectionBuilder<PromptInput>>? configure = null) =>
        Render<PromptInput>(parameters => configure?.Invoke(parameters));

    private static AngleSharp.Dom.IElement Textarea(IRenderedComponent<PromptInput> cut) =>
        cut.Find("[data-slot='prompt-input-textarea']");

    [Fact]
    public void PromptInput_RendersTheSourceSlots()
    {
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Placeholder, "Ask the agent")
            .Add(p => p.AriaLabel, "Message"));

        var root = cut.Find("[data-slot='prompt-input']");
        Assert.Contains("cn-prompt-input", root.ClassName ?? string.Empty);
        Assert.Equal("Ask the agent", Textarea(cut).GetAttribute("placeholder"));
        Assert.Equal("Message", Textarea(cut).GetAttribute("aria-label"));
        Assert.Equal("1", Textarea(cut).GetAttribute("rows"));
        Assert.NotNull(cut.Find("[data-slot='prompt-input-actions']"));
        Assert.NotNull(cut.Find("[data-slot='prompt-input-submit']"));
        Assert.Empty(cut.FindAll("[data-slot='prompt-input-stop']"));
        Assert.NotNull(cut.Find("[data-slot='prompt-input-file']"));
    }

    [Fact]
    public void PromptInput_RaisesValueChangedForEveryKeystroke()
    {
        var values = new List<string?>();
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.ValueChanged, value => values.Add(value)));

        Textarea(cut).Input("hello world");

        Assert.Equal(["hello world"], values);
        Assert.Equal("hello world", cut.Instance.Value);
    }

    [Fact]
    public void PromptInput_SubmitsOnEnterWithTheTextAndAttachments()
    {
        PromptSubmit? submitted = null;
        var attachment = PromptAttachment.Create("readme.md", 12, "text/markdown");
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "Fix the build")
            .Add(p => p.Attachments, [attachment])
            .Add(p => p.Submitted, value => submitted = value));

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.NotNull(submitted);
        Assert.Equal("Fix the build", submitted!.Text);
        Assert.Same(attachment, Assert.Single(submitted.Attachments));
    }

    [Fact]
    public void PromptInput_RollsBackTheBrowserNewlineAfterAnEnterSubmit()
    {
        var values = new List<string?>();
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.MaxLength, 10)
            .Add(p => p.ValueChanged, value => values.Add(value)));

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

        // The browser inserts the newline after the keydown handler; the input event carries it.
        Textarea(cut).Input("hello\n");

        Assert.Empty(values);
        Assert.Equal("hello", Textarea(cut).GetAttribute("value"));
        Assert.Equal("5/10", cut.Find("[data-slot='prompt-input-counter']").TextContent.Trim());
    }

    [Fact]
    public void PromptInput_ShiftEnterKeepsTheNewline()
    {
        var values = new List<string?>();
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.ValueChanged, value => values.Add(value)));

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter", ShiftKey = true });
        Textarea(cut).Input("hello\n");

        Assert.Equal(["hello\n"], values);
    }

    [Fact]
    public void PromptInput_ShiftEnterDoesNotSubmit()
    {
        var submissions = 0;
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "line one")
            .Add(p => p.Submitted, _ => submissions++));

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter", ShiftKey = true });

        Assert.Equal(0, submissions);
    }

    [Fact]
    public void PromptInput_CtrlEnterSubmitsEvenWhenSubmitOnEnterIsOff()
    {
        var submissions = 0;
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "send me")
            .Add(p => p.SubmitOnEnter, false)
            .Add(p => p.Submitted, _ => submissions++));

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(0, submissions);

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter", CtrlKey = true });
        Assert.Equal(1, submissions);
    }

    [Fact]
    public void PromptInput_MetaEnterSubmitsToo()
    {
        var submissions = 0;
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "send me")
            .Add(p => p.Submitted, _ => submissions++));

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter", MetaKey = true });

        Assert.Equal(1, submissions);
    }

    [Fact]
    public void PromptInput_DoesNotSubmitEmptyText()
    {
        var submissions = 0;
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "   ")
            .Add(p => p.Submitted, _ => submissions++));

        Assert.False(cut.Instance.CanSubmit);
        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(0, submissions);
    }

    [Fact]
    public void PromptInput_DisabledBlocksEverything()
    {
        var submissions = 0;
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "text")
            .Add(p => p.Disabled, true)
            .Add(p => p.Submitted, _ => submissions++));

        var root = cut.Find("[data-slot='prompt-input']");
        Assert.Equal("true", root.GetAttribute("data-disabled"));
        Assert.True(Textarea(cut).HasAttribute("disabled"));
        Assert.True(cut.Find("[data-slot='prompt-input-submit']").HasAttribute("disabled"));

        Textarea(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(0, submissions);
        Assert.False(cut.Instance.CanSubmit);
    }

    [Fact]
    public void PromptInput_StreamingShowsTheStopButtonAndRaisesStopped()
    {
        var stopped = 0;
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "generating")
            .Add(p => p.IsStreaming, true)
            .Add(p => p.Stopped, () => stopped++));

        Assert.Empty(cut.FindAll("[data-slot='prompt-input-submit']"));
        var stop = cut.Find("[data-slot='prompt-input-stop']");
        Assert.Equal("Stop", stop.GetAttribute("aria-label"));
        Assert.False(cut.Instance.CanSubmit);

        stop.Click();

        Assert.Equal(1, stopped);
    }

    [Fact]
    public void PromptInput_RendersTheCharacterCounterAndMaxLength()
    {
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "abc")
            .Add(p => p.MaxLength, 10));

        Assert.Equal("3/10", cut.Find("[data-slot='prompt-input-counter']").TextContent.Trim());
        Assert.Equal("10", Textarea(cut).GetAttribute("maxlength"));
        Assert.False(cut.Instance.IsOverLimit);
    }

    [Fact]
    public void PromptInput_TruncatesAValueBeyondMaxLength()
    {
        var values = new List<string?>();
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.MaxLength, 4)
            .Add(p => p.ValueChanged, value => values.Add(value)));

        Textarea(cut).Input("too long");

        Assert.Equal(["too "], values);
        Assert.Equal("too ", cut.Instance.Value);
    }

    [Fact]
    public void PromptInput_FileInputIsAccessibleAndHonoursAccept()
    {
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Accept, "image/*")
            .Add(p => p.Multiple, false));

        var input = cut.Find("[data-slot='prompt-input-file']");
        Assert.Equal("Attach files", input.GetAttribute("aria-label"));
        Assert.Equal("image/*", input.GetAttribute("accept"));
        Assert.False(input.HasAttribute("multiple"));
        Assert.Null(input.GetAttribute("tabindex"));
    }

    [Fact]
    public void PromptInput_RendersChipsAndRemovesThem()
    {
        IReadOnlyList<PromptAttachment>? changed = null;
        var keep = PromptAttachment.Create("keep.txt", 10);
        var remove = PromptAttachment.Create("remove.txt", 20);
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Attachments, [keep, remove])
            .Add(p => p.AttachmentsChanged, value => changed = value));

        var chips = cut.FindAll("[data-slot='prompt-input-attachments'] [data-slot='attachment']");
        Assert.Equal(2, chips.Count);
        Assert.Contains("remove.txt", cut.Find("[data-slot='prompt-input-attachments']").TextContent);

        cut.FindAll("[data-slot='attachment-action']")[1].Click();

        Assert.NotNull(changed);
        Assert.Same(keep, Assert.Single(changed!));

        // The list is controlled: the consumer feeds the new value back.
        cut.Render(parameters => parameters
            .Add(p => p.Attachments, changed)
            .Add(p => p.AttachmentsChanged, value => changed = value));

        Assert.Single(cut.Instance.VisibleAttachments);
        Assert.Single(cut.FindAll("[data-slot='prompt-input-attachments'] [data-slot='attachment']"));
    }

    [Fact]
    public void PromptInput_HidesAttachmentsWhenTheSlotIsOff()
    {
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.ShowAttachments, false)
            .Add(p => p.Attachments, [PromptAttachment.Create("a.txt")]));

        Assert.Empty(cut.FindAll("[data-slot='prompt-input-attachments']"));
        Assert.Empty(cut.FindAll("[data-slot='prompt-input-file']"));
        Assert.Empty(cut.Instance.VisibleAttachments);
    }

    [Fact]
    public async Task PromptInput_AddsPickedFilesAsAttachments()
    {
        IReadOnlyList<PromptAttachment>? changed = null;
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.AttachmentsChanged, value => changed = value));

        var input = cut.FindComponents<InputFile>().Single();
        await cut.InvokeAsync(() => input.UploadFiles(
            InputFileContent.CreateFromText("hello", "note.txt", contentType: "text/plain")));

        Assert.NotNull(changed);
        var attachment = Assert.Single(changed!);
        Assert.Equal("note.txt", attachment.Name);
        Assert.Equal("text/plain", attachment.ContentType);
        Assert.Equal(5, attachment.Size);
        Assert.Equal("hello", System.Text.Encoding.UTF8.GetString(attachment.Data!));
        Assert.Single(cut.FindAll("[data-slot='prompt-input-attachments'] [data-slot='attachment']"));
    }

    [Fact]
    public async Task PromptInput_RejectsAFileOverMaxFileSize()
    {
        var rejections = new List<PromptInputRejection>();
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.MaxFileSize, 4)
            .Add(p => p.Rejected, rejection => rejections.Add(rejection)));

        var input = cut.FindComponents<InputFile>().Single();
        await cut.InvokeAsync(() => input.UploadFiles(
            InputFileContent.CreateFromText("too large", "big.txt")));

        var rejection = Assert.Single(rejections);
        Assert.Equal(PromptInputRejectionReason.TooLarge, rejection.Reason);
        Assert.Equal("big.txt", rejection.FileName);
        Assert.Empty(cut.Instance.VisibleAttachments);
    }

    [Fact]
    public async Task PromptInput_RejectsFilesOverMaxFileCount()
    {
        var rejections = new List<PromptInputRejection>();
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.MaxFileCount, 1)
            .Add(p => p.Rejected, rejection => rejections.Add(rejection)));

        var input = cut.FindComponents<InputFile>().Single();
        await cut.InvokeAsync(() => input.UploadFiles(
            InputFileContent.CreateFromText("one", "one.txt"),
            InputFileContent.CreateFromText("two", "two.txt")));

        var rejection = Assert.Single(rejections);
        Assert.Equal(PromptInputRejectionReason.TooMany, rejection.Reason);
        Assert.Equal("two.txt", rejection.FileName);
        Assert.Single(cut.Instance.VisibleAttachments);
    }

    [Fact]
    public void PromptInput_RendersActionsAndFooterSlots()
    {
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Actions, builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "data-testid", "model-picker");
                builder.AddContent(2, "GPT-5");
                builder.CloseElement();
            })
            .Add(p => p.Footer, builder => builder.AddContent(0, "Enter to send")));

        Assert.NotNull(cut.Find("[data-slot='prompt-input-actions'] [data-testid='model-picker']"));
        Assert.Equal("Enter to send", cut.Find("[data-slot='prompt-input-footer']").TextContent.Trim());
    }

    [Fact]
    public void PromptInput_DefaultsTheAriaLabelAndMergesTheClass()
    {
        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Class, "max-w-xl")
            .AddUnmatched("data-testid", "composer"));

        var root = cut.Find("[data-slot='prompt-input']");
        Assert.Contains("max-w-xl", root.ClassName ?? string.Empty);
        Assert.Equal("composer", root.GetAttribute("data-testid"));
        Assert.Equal("Message prompt", Textarea(cut).GetAttribute("aria-label"));
    }

    [Fact]
    public void PromptInput_ShowsTheDropzoneWhileDragging()
    {
        var cut = RenderPrompt();

        cut.Find("[data-slot='prompt-input']").TriggerEvent("ondragover", new DragEventArgs());

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-slot='prompt-input']").GetAttribute("data-dragging")));
        Assert.NotNull(cut.Find("[data-slot='prompt-input-dropzone']"));
    }

    [Fact]
    public void PromptInput_ParticipatesInEditFormValidation()
    {
        var model = new PromptFormModel();
        var context = new EditContext(model);
        var store = new ValidationMessageStore(context);
        var field = FieldIdentifier.Create(() => model.Text);

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<PromptInput>(0);
                builder.AddAttribute(1, "Value", model.Text);
                builder.AddAttribute(2, "ValueChanged",
                    EventCallback.Factory.Create<string?>(this, value => model.Text = value));
                builder.AddAttribute(3, "ValueExpression", (System.Linq.Expressions.Expression<Func<string?>>)(() => model.Text));
                builder.CloseComponent();
            })));

        Assert.Null(cut.Find("[data-slot='prompt-input-textarea']").GetAttribute("aria-invalid"));

        store.Add(field, "Required");
        context.NotifyValidationStateChanged();

        cut.WaitForAssertion(() => Assert.Equal(
            "true",
            cut.Find("[data-slot='prompt-input-textarea']").GetAttribute("aria-invalid")));

        cut.Find("[data-slot='prompt-input-textarea']").Input("hello");

        Assert.Equal("hello", model.Text);
    }

    private sealed class PromptFormModel
    {
        public string? Text { get; set; }
    }

    [Fact]
    public void PromptInput_BindsTheResizeModuleOnFirstRender()
    {
        var module = JSInterop.SetupModule(PromptInputModule);
        module.SetupVoid("promptInputBind");
        module.SetupVoid("promptInputResize");
        module.SetupVoid("promptInputUnbind");

        var cut = RenderPrompt(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.MaxHeight, 300));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["promptInputBind"]));

        var import = Assert.Single(JSInterop.Invocations["import"]);
        Assert.Equal(PromptInputModule, import.Arguments[0]);
        Assert.Equal(300, module.Invocations["promptInputBind"][0].Arguments[1]);
    }

    [Fact]
    public async Task PromptInput_FocusAsyncCallsTheModule()
    {
        var module = JSInterop.SetupModule(PromptInputModule);
        module.SetupVoid("promptInputBind");
        module.SetupVoid("promptInputResize");
        module.SetupVoid("promptInputFocus");

        var cut = RenderPrompt();

        await cut.InvokeAsync(() => cut.Instance.FocusAsync());

        Assert.Single(module.Invocations["promptInputFocus"]);
    }

    [Fact]
    public async Task PromptInput_UnbindsTheModuleWhenDisposed()
    {
        var module = JSInterop.SetupModule(PromptInputModule);
        module.SetupVoid("promptInputBind");
        module.SetupVoid("promptInputResize");
        module.SetupVoid("promptInputUnbind");

        var cut = RenderPrompt();

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Single(module.Invocations["promptInputUnbind"]);
    }
}
