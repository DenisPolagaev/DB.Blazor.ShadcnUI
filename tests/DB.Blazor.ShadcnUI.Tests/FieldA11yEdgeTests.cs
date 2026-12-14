using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The accessibility edges of the <see cref="FieldContext"/> wiring: the label carries its own id so a
/// focusable root that <c>for</c> cannot label (the file dropzone, the signature canvas, the dictation
/// widget) can name itself with <c>aria-labelledby</c>; a nested control can opt out of the field
/// context (the phone input's country selector); and a multi-thumb slider puts the field identity and
/// ARIA on the focusable thumbs instead of the container.
/// </summary>
public class FieldA11yEdgeTests : BunitContext
{
    public FieldA11yEdgeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    /// <summary>The controls whose focusable root is not an HTML labelable element.</summary>
    public static TheoryData<Type, string> NonLabelableRoots => new()
    {
        { typeof(FileUpload), "file-upload-dropzone" },
        { typeof(SignaturePad), "signature-canvas" },
        { typeof(VoiceInput), "voice-input" },
    };

    [Fact]
    public void FieldContext_LabelIdDerivesFromTheFieldElementId()
    {
        var context = new FieldContext("dp-field-edge");

        Assert.Equal("dp-field-edge-control", context.ControlId);
        Assert.Equal("dp-field-edge-label", context.LabelId);
        Assert.Equal("dp-field-edge-description", context.DescriptionId);
        Assert.Equal("dp-field-edge-error", context.ErrorId);
    }

    [Fact]
    public void FieldLabel_RendersTheFieldLabelIdAndStillTargetsTheControl()
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, typeof(Input)));

        cut.WaitForAssertion(() =>
        {
            var label = cut.Find("[data-slot='field-label']");
            var input = cut.Find("input");
            var controlId = input.GetAttribute("id");

            Assert.NotNull(controlId);
            Assert.Equal(controlId, label.GetAttribute("for"));
            Assert.Equal(controlId.Replace("-control", "-label", StringComparison.Ordinal), label.GetAttribute("id"));

            // A native labelable control is named by `for` alone; no duplicate ARIA wiring.
            Assert.Null(input.GetAttribute("aria-labelledby"));
        });
    }

    [Fact]
    public void FieldLabel_OutsideAFieldHasNoId()
    {
        var cut = Render<FieldLabel>(parameters => parameters.AddChildContent("Email"));

        var label = cut.Find("[data-slot='field-label']");
        Assert.Null(label.GetAttribute("id"));
        Assert.Null(label.GetAttribute("for"));
    }

    [Theory]
    [MemberData(nameof(NonLabelableRoots))]
    public void NonLabelableRoot_IsNamedByTheFieldLabel(Type component, string slot)
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, component));

        cut.WaitForAssertion(() =>
        {
            var root = cut.Find(Selector(slot));
            var label = cut.Find("[data-slot='field-label']");
            var labelId = label.GetAttribute("id");
            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");

            Assert.NotNull(labelId);
            Assert.EndsWith("-label", labelId!, StringComparison.Ordinal);
            Assert.Equal(labelId, root.GetAttribute("aria-labelledby"));
            Assert.Single(cut.FindAll($"[id='{labelId}']"));

            Assert.NotNull(descriptionId);
            Assert.Contains(descriptionId!, root.GetAttribute("aria-describedby"));
        });
    }

    [Theory]
    [MemberData(nameof(NonLabelableRoots))]
    public void NonLabelableRoot_KeepsTheInvalidMarker(Type component, string slot)
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, component), invalid: true);

        cut.WaitForAssertion(() =>
        {
            var root = cut.Find(Selector(slot));

            Assert.Equal("true", root.GetAttribute("aria-invalid"));
            Assert.Equal("true", root.GetAttribute("data-invalid"));
            Assert.Equal(
                cut.Find("[data-slot='field-label']").GetAttribute("id"),
                root.GetAttribute("aria-labelledby"));
        });
    }

    [Fact]
    public void VoicePicker_TriggerStaysANativeLabelledControl()
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, typeof(VoicePicker)));

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find(Selector("voice-picker-trigger"));

            // A <button> is labelable, so `for` labels it and no aria-labelledby is emitted.
            Assert.Equal("button", trigger.TagName.ToLowerInvariant());
            Assert.Null(trigger.GetAttribute("aria-labelledby"));
            Assert.Equal(cut.Find("[data-slot='field-label']").GetAttribute("for"), trigger.GetAttribute("id"));
        });
    }

    [Fact]
    public void PhoneInput_CountrySelectorIgnoresTheFieldAria()
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, typeof(PhoneInput)), invalid: true);

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find(Selector("phone-input-control"));
            var trigger = cut.Find(Selector("select-trigger"));

            // The phone number is the field's control and carries the field ARIA.
            Assert.NotNull(input.GetAttribute("aria-describedby"));
            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("true", input.GetAttribute("data-invalid"));

            // The country selector is a nested control: it must not describe the field twice.
            Assert.Null(trigger.GetAttribute("aria-describedby"));
            Assert.Null(trigger.GetAttribute("aria-invalid"));
            Assert.Null(trigger.GetAttribute("data-invalid"));

            // Its own id stays as it was (the phone number keeps the field's control id).
            Assert.Equal(input.GetAttribute("id") + "-country", trigger.GetAttribute("id"));
            Assert.Null(trigger.GetAttribute("aria-labelledby"));
        });
    }

    [Fact]
    public void Select_InsideAFieldStillConsumesTheContext()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<Select<string>>(5);
            builder.AddAttribute(6, "Items", new[] { "one", "two" });
            builder.CloseComponent();
        }, invalid: true);

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find(Selector("select-trigger"));
            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
            var errorId = cut.Find("[data-slot='field-error']").GetAttribute("id");
            var describedBy = trigger.GetAttribute("aria-describedby");

            Assert.NotNull(describedBy);
            Assert.Contains(descriptionId!, describedBy);
            Assert.Contains(errorId!, describedBy);
            Assert.Equal("true", trigger.GetAttribute("aria-invalid"));
            Assert.Equal("true", trigger.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void Slider_MultiThumbThumbsCarryTheFieldIdentityAndAria()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<Slider>(5);
            builder.AddAttribute(6, "Values", (IReadOnlyList<double>)new[] { 20d, 80d });
            builder.AddAttribute(7, "Min", 0d);
            builder.AddAttribute(8, "Max", 100d);
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() =>
        {
            var root = cut.Find(Selector("slider"));
            var controlId = cut.Find("[data-slot='field-label']").GetAttribute("for");
            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
            var describedBy = root.GetAttribute("aria-describedby");

            Assert.NotNull(controlId);
            Assert.NotNull(descriptionId);
            Assert.NotNull(describedBy);
            Assert.Contains(descriptionId!, describedBy);

            // The focusable thumbs own the marker: the first keeps the field control id, the rest a
            // numbered sibling, so a FieldLabel still targets a focusable element without duplicates.
            var thumbs = cut.FindAll("[data-slot='slider-thumb']");
            Assert.Equal(2, thumbs.Count);
            Assert.All(thumbs, thumb => Assert.Equal("slider", thumb.GetAttribute("role")));

            Assert.Equal(controlId, thumbs[0].GetAttribute("id"));
            Assert.Equal(controlId + "-1", thumbs[1].GetAttribute("id"));
            Assert.Single(cut.FindAll($"[id='{controlId}']"));

            Assert.All(thumbs, thumb => Assert.Equal(describedBy, thumb.GetAttribute("aria-describedby")));
            Assert.All(thumbs, thumb => Assert.Null(thumb.GetAttribute("aria-invalid")));
            Assert.All(thumbs, thumb => Assert.Null(thumb.GetAttribute("data-invalid")));

            // The container no longer owns the focusable id; its describedby is unchanged.
            Assert.Null(root.GetAttribute("id"));
            Assert.Null(root.GetAttribute("aria-invalid"));
        });
    }

    [Fact]
    public void Slider_MultiThumbInvalidFieldMarksEveryThumb()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<Slider>(5);
            builder.AddAttribute(6, "Values", (IReadOnlyList<double>)new[] { 20d, 80d });
            builder.CloseComponent();
        }, invalid: true);

        cut.WaitForAssertion(() =>
        {
            var thumbs = cut.FindAll("[data-slot='slider-thumb']");
            Assert.Equal(2, thumbs.Count);
            Assert.All(thumbs, thumb =>
            {
                Assert.Equal("true", thumb.GetAttribute("aria-invalid"));
                Assert.Equal("true", thumb.GetAttribute("data-invalid"));
            });

            var root = cut.Find(Selector("slider"));
            Assert.Equal("true", root.GetAttribute("aria-invalid"));
            Assert.Equal("true", root.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void Slider_SingleThumbKeepsTheRangeInputWiring()
    {
        var cut = RenderInField(builder =>
        {
            builder.OpenComponent<Slider>(5);
            builder.AddAttribute(6, "Value", 40d);
            builder.CloseComponent();
        });

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input[type='range']");
            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");

            Assert.Equal(cut.Find("[data-slot='field-label']").GetAttribute("for"), input.GetAttribute("id"));
            Assert.Contains(descriptionId!, input.GetAttribute("aria-describedby"));
            Assert.Null(input.GetAttribute("aria-invalid"));
            Assert.Null(input.GetAttribute("data-invalid"));

            // The decorative thumb stays out of the accessibility tree.
            var thumb = Assert.Single(cut.FindAll("[data-slot='slider-thumb']"));
            Assert.Null(thumb.GetAttribute("role"));
            Assert.Null(thumb.GetAttribute("id"));
            Assert.Null(thumb.GetAttribute("aria-describedby"));

            Assert.Null(cut.Find(Selector("slider")).GetAttribute("id"));
        });
    }

    /// <summary>
    /// Renders a label, the control, a description and an error inside one <c>Field</c> — the
    /// composition the context wiring is meant to make hand-wiring-free.
    /// </summary>
    private IRenderedComponent<Field> RenderInField(Action<RenderTreeBuilder> control, bool invalid = false) =>
        Render<Field>(parameters => parameters
            .Add(field => field.Invalid, invalid)
            .AddChildContent(builder =>
            {
                AddPart<FieldLabel>(builder, 0, "Value");
                control(builder);
                AddPart<FieldDescription>(builder, 20, "Help text.");
                AddComponent(builder, 30, typeof(FieldError), ("Errors", new[] { "Value is required." }));
            }));

    private static string Selector(string slot) => $"[data-slot='{slot}']";

    private static void AddComponent(
        RenderTreeBuilder builder,
        int sequence,
        Type component,
        params (string Name, object Value)[] attributes)
    {
        builder.OpenComponent(sequence, component);
        var index = sequence + 1;
        foreach (var (name, value) in attributes)
        {
            builder.AddAttribute(index++, name, value);
        }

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
