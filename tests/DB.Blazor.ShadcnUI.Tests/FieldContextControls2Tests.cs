using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The <see cref="FieldContext"/> contract of the composite controls: <c>ColorPicker</c>,
/// <c>SignaturePad</c>, <c>FileUpload</c> and <c>InputOTP</c> take the field's control id and
/// <c>aria-describedby</c> when they are used inside a <c>Field</c>, mirror its invalid state in
/// <c>aria-invalid</c>/<c>data-invalid</c>, and an explicit <c>Id</c> still wins.
/// </summary>
public class FieldContextControls2Tests : BunitContext
{
    public FieldContextControls2Tests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void ColorPicker_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => Add<ColorPicker>(builder, 5));

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find("[data-slot='color-picker-trigger']");
            AssertWired(cut, trigger);
            Assert.Null(trigger.GetAttribute("aria-invalid"));
            Assert.Null(trigger.GetAttribute("data-invalid"));
            Assert.Null(cut.Find("[data-slot='color-picker']").GetAttribute("data-invalid"));
            Assert.Null(cut.Find("[data-slot='color-picker']").GetAttribute("aria-invalid"));
        });
    }

    [Fact]
    public void ColorPicker_InvalidFieldMarksTheTriggerAndTheRoot()
    {
        var cut = RenderInField(builder => Add<ColorPicker>(builder, 5), invalid: true, error: true);

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find("[data-slot='color-picker-trigger']");
            AssertWired(cut, trigger, withError: true);
            Assert.Equal("true", trigger.GetAttribute("aria-invalid"));
            Assert.Equal("true", trigger.GetAttribute("data-invalid"));

            var root = cut.Find("[data-slot='color-picker']");
            Assert.Equal("true", root.GetAttribute("aria-invalid"));
            Assert.Equal("true", root.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void ColorPicker_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<ColorPicker>(5);
            builder.AddAttribute(6, nameof(ColorPicker.Id), "custom-accent");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find("[data-slot='color-picker-trigger']");
            Assert.Equal("custom-accent", trigger.GetAttribute("id"));
            Assert.Single(cut.FindAll("[id='custom-accent']"));
        });
    }

    [Fact]
    public void ColorPicker_OutsideAFieldKeepsTheGeneratedTriggerId()
    {
        var cut = Render<ColorPicker>();

        var trigger = cut.Find("[data-slot='color-picker-trigger']");
        Assert.EndsWith("-trigger", trigger.GetAttribute("id")!, StringComparison.Ordinal);
        Assert.Null(trigger.GetAttribute("aria-describedby"));
        Assert.Null(trigger.GetAttribute("aria-invalid"));
        Assert.Null(trigger.GetAttribute("data-invalid"));
    }

    [Fact]
    public void SignaturePad_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => Add<SignaturePad>(builder, 5));

        cut.WaitForAssertion(() =>
        {
            var canvas = cut.Find("[data-slot='signature-canvas']");
            Assert.Equal("application", canvas.GetAttribute("role"));
            AssertWired(cut, canvas);

            // The canvas keeps the internal status span alongside the field description.
            var statusId = cut.Find("span.sr-only").GetAttribute("id");
            Assert.NotNull(statusId);
            Assert.Contains(statusId!, canvas.GetAttribute("aria-describedby"));

            Assert.Null(canvas.GetAttribute("aria-invalid"));
            Assert.Null(canvas.GetAttribute("data-invalid"));
            Assert.Null(cut.Find("[data-slot='signature-pad']").GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void SignaturePad_InvalidFieldMarksTheCanvasAndTheRoot()
    {
        var cut = RenderInField(builder => Add<SignaturePad>(builder, 5), invalid: true, error: true);

        cut.WaitForAssertion(() =>
        {
            var canvas = cut.Find("[data-slot='signature-canvas']");
            AssertWired(cut, canvas, withError: true);
            Assert.Equal("true", canvas.GetAttribute("aria-invalid"));
            Assert.Equal("true", canvas.GetAttribute("data-invalid"));

            var root = cut.Find("[data-slot='signature-pad']");
            Assert.Equal("true", root.GetAttribute("aria-invalid"));
            Assert.Equal("true", root.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void SignaturePad_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<SignaturePad>(5);
            builder.AddAttribute(6, nameof(SignaturePad.Id), "custom-signature");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() =>
        {
            var canvas = cut.Find("[data-slot='signature-canvas']");
            Assert.Equal("custom-signature", canvas.GetAttribute("id"));
            Assert.Single(cut.FindAll("[id='custom-signature']"));
        });
    }

    [Fact]
    public void SignaturePad_OutsideAFieldDescribesOnlyItsStatus()
    {
        var cut = Render<SignaturePad>();

        var canvas = cut.Find("[data-slot='signature-canvas']");
        Assert.Null(canvas.GetAttribute("id"));
        Assert.Equal("application", canvas.GetAttribute("role"));
        Assert.Equal(cut.Find("span.sr-only").GetAttribute("id"), canvas.GetAttribute("aria-describedby"));
        Assert.Null(canvas.GetAttribute("aria-invalid"));
        Assert.Null(canvas.GetAttribute("data-invalid"));
    }

    [Fact]
    public void FileUpload_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => Add<FileUpload>(builder, 5));

        cut.WaitForAssertion(() =>
        {
            var dropzone = cut.Find("[data-slot='file-upload-dropzone']");
            Assert.Equal("button", dropzone.GetAttribute("role"));
            AssertWired(cut, dropzone);

            var input = cut.Find("input[data-slot='file-upload-input']");
            var inputId = input.GetAttribute("id");
            Assert.NotNull(inputId);
            Assert.EndsWith("-input", inputId!, StringComparison.Ordinal);
            Assert.NotEqual(dropzone.GetAttribute("id"), inputId);
            Assert.Equal(cut.Find("[data-slot='field-description']").GetAttribute("id"), input.GetAttribute("aria-describedby"));
            Assert.Null(input.GetAttribute("aria-invalid"));
            Assert.Null(input.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void FileUpload_InvalidFieldMarksTheDropzoneAndTheNativeInput()
    {
        var cut = RenderInField(builder => Add<FileUpload>(builder, 5), invalid: true, error: true);

        cut.WaitForAssertion(() =>
        {
            var dropzone = cut.Find("[data-slot='file-upload-dropzone']");
            AssertWired(cut, dropzone, withError: true);
            Assert.Equal("true", dropzone.GetAttribute("aria-invalid"));
            Assert.Equal("true", dropzone.GetAttribute("data-invalid"));

            var input = cut.Find("input[data-slot='file-upload-input']");
            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("true", input.GetAttribute("data-invalid"));
            Assert.Contains(
                cut.Find("[data-slot='field-error']").GetAttribute("id")!,
                input.GetAttribute("aria-describedby"));
        });
    }

    [Fact]
    public void FileUpload_ExplicitIdStaysOnTheNativeInputWithoutADuplicate()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<FileUpload>(5);
            builder.AddAttribute(6, nameof(FileUpload.Id), "custom-attachments");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input[data-slot='file-upload-input']");
            Assert.Equal("custom-attachments", input.GetAttribute("id"));
            Assert.Single(cut.FindAll("[id='custom-attachments']"));

            // The dropzone still carries the field id the label targets.
            Assert.Equal(
                cut.Find("[data-slot='field-label']").GetAttribute("for"),
                cut.Find("[data-slot='file-upload-dropzone']").GetAttribute("id"));
        });
    }

    [Fact]
    public void FileUpload_OutsideAFieldKeepsNoFieldIds()
    {
        var cut = Render<FileUpload>();

        var dropzone = cut.Find("[data-slot='file-upload-dropzone']");
        Assert.Null(dropzone.GetAttribute("id"));
        Assert.Null(dropzone.GetAttribute("aria-describedby"));
        Assert.Null(dropzone.GetAttribute("aria-invalid"));
        Assert.Null(dropzone.GetAttribute("data-invalid"));

        var input = cut.Find("input[data-slot='file-upload-input']");
        Assert.StartsWith("dp-file-upload-input-", input.GetAttribute("id"), StringComparison.Ordinal);
        Assert.Null(input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void InputOTP_ConsumesTheEnclosingField()
    {
        var cut = RenderInField(builder => AddOtp(builder, 5));

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input");
            AssertWired(cut, input);
            Assert.Null(input.GetAttribute("aria-invalid"));
            Assert.Null(input.GetAttribute("data-invalid"));

            var slots = cut.FindAll("[data-slot='input-otp-slot']");
            Assert.Equal(3, slots.Count);
            Assert.All(slots, slot => Assert.Equal("img", slot.GetAttribute("role")));
        });
    }

    [Fact]
    public void InputOTP_InvalidFieldMarksTheInput()
    {
        var cut = RenderInField(builder => AddOtp(builder, 5), invalid: true, error: true);

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input");
            AssertWired(cut, input, withError: true);
            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("true", input.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void InputOTP_ExplicitIdWinsOverTheFieldControlId()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<InputOTP>(5);
            builder.AddAttribute(6, nameof(InputOTP.Id), "custom-code");
            builder.AddAttribute(7, nameof(InputOTP.Pattern), "###");
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input");
            Assert.Equal("custom-code", input.GetAttribute("id"));
            Assert.Single(cut.FindAll("[id='custom-code']"));
        });
    }

    [Fact]
    public void InputOTP_OutsideAFieldKeepsNoIdOrDescription()
    {
        var cut = Render<InputOTP>(parameters => parameters.Add(p => p.Pattern, "###"));

        var input = cut.Find("input");
        Assert.Null(input.GetAttribute("id"));
        Assert.Null(input.GetAttribute("aria-describedby"));
        Assert.Null(input.GetAttribute("aria-invalid"));
        Assert.Null(input.GetAttribute("data-invalid"));
    }

    /// <summary>
    /// Renders a label, one control and a description (plus an optional error) inside a <c>Field</c>,
    /// the composition the context wiring is meant to make hand-wiring-free.
    /// </summary>
    private IRenderedComponent<Field> RenderInField(
        Action<RenderTreeBuilder> control,
        bool invalid = false,
        bool error = false) =>
        Render<Field>(parameters => parameters
            .Add(field => field.Invalid, invalid)
            .AddChildContent(builder =>
            {
                AddPart<FieldLabel>(builder, 0, "Value");
                control(builder);
                AddPart<FieldDescription>(builder, 20, "Help text.");
                if (error)
                {
                    builder.OpenComponent<FieldError>(30);
                    builder.AddAttribute(31, nameof(FieldError.Errors), new string?[] { "Value is required." });
                    builder.CloseComponent();
                }
            }));

    /// <summary>
    /// Asserts the control id, the label target, the description id and (optionally) the error id of a
    /// wired control, and that the field id is rendered exactly once.
    /// </summary>
    private static void AssertWired(IRenderedComponent<Field> cut, IElement control, bool withError = false)
    {
        var controlId = control.GetAttribute("id");
        Assert.False(string.IsNullOrWhiteSpace(controlId));
        Assert.EndsWith("-control", controlId!, StringComparison.Ordinal);
        Assert.Equal(cut.Find("[data-slot='field-label']").GetAttribute("for"), controlId);
        Assert.Single(cut.FindAll($"[id='{controlId}']"));

        var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
        var describedBy = control.GetAttribute("aria-describedby");
        Assert.NotNull(describedBy);
        Assert.Contains(descriptionId!, describedBy);

        if (withError)
        {
            var errorId = cut.Find("[data-slot='field-error']").GetAttribute("id");
            Assert.NotNull(errorId);
            Assert.Contains(errorId!, describedBy);
        }
    }

    private static void Add<TComponent>(RenderTreeBuilder builder, int sequence)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        builder.CloseComponent();
    }

    private static void AddOtp(RenderTreeBuilder builder, int sequence)
    {
        builder.OpenComponent<InputOTP>(sequence);
        builder.AddAttribute(sequence + 1, nameof(InputOTP.Pattern), "###");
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
