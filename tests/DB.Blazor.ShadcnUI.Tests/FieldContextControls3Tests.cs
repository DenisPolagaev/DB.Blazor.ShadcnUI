using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The <see cref="FieldContext"/> contract of the composite fields: <c>PhoneInput</c>, <c>Mention</c>,
/// <c>VoiceInput</c> and <c>VoicePicker</c> take the field's control id as well as the
/// <c>aria-describedby</c> built from the registered description and error, mirror the field's
/// invalid state in <c>aria-invalid</c>/<c>data-invalid</c>, and an explicit <c>Id</c> still wins.
/// </summary>
public class FieldContextControls3Tests : BunitContext
{
    public FieldContextControls3Tests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    /// <summary>The element that carries the field identity of each family.</summary>
    public static TheoryData<Type, string> Controls => new()
    {
        { typeof(PhoneInput), "phone-input-control" },
        { typeof(Mention), "mention-input" },
        { typeof(VoiceInput), "voice-input" },
        { typeof(VoicePicker), "voice-picker-trigger" },
    };

    [Theory]
    [MemberData(nameof(Controls))]
    public void Control_ConsumesTheEnclosingField(Type component, string slot)
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, component));

        cut.WaitForAssertion(() =>
        {
            var control = cut.Find(Selector(slot));
            var controlId = control.GetAttribute("id");

            Assert.False(string.IsNullOrWhiteSpace(controlId));
            Assert.EndsWith("-control", controlId!, StringComparison.Ordinal);
            Assert.Equal(cut.Find("[data-slot='field-label']").GetAttribute("for"), controlId);

            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
            var errorId = cut.Find("[data-slot='field-error']").GetAttribute("id");
            Assert.NotNull(descriptionId);
            Assert.NotNull(errorId);

            var describedBy = control.GetAttribute("aria-describedby");
            Assert.NotNull(describedBy);
            Assert.Contains(descriptionId!, describedBy);
            Assert.Contains(errorId!, describedBy);

            // The field id belongs to the focusable control only; no wrapper duplicates it.
            Assert.Single(cut.FindAll($"[id='{controlId}']"));

            // The enclosing field is valid here, so the invalid attributes stay off.
            Assert.Null(control.GetAttribute("aria-invalid"));
            Assert.Null(control.GetAttribute("data-invalid"));
        });
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void Control_InvalidFieldMarksTheControl(Type component, string slot)
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, component), invalid: true);

        cut.WaitForAssertion(() =>
        {
            var control = cut.Find(Selector(slot));
            Assert.Equal("true", control.GetAttribute("aria-invalid"));
            Assert.Equal("true", control.GetAttribute("data-invalid"));
        });
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void Control_ExplicitIdWinsOverTheFieldControlId(Type component, string slot)
    {
        const string explicitId = "custom-field-control";

        var cut = RenderInField(builder =>
            AddComponent(builder, 5, component, ("Id", explicitId)));

        cut.WaitForAssertion(() =>
        {
            var control = cut.Find(Selector(slot));
            Assert.Equal(explicitId, control.GetAttribute("id"));
            Assert.Single(cut.FindAll($"[id='{explicitId}']"));

            // The label keeps pointing at the field's control id: only the control id is overridden.
            var labelFor = cut.Find("[data-slot='field-label']").GetAttribute("for");
            Assert.NotNull(labelFor);
            Assert.NotEqual(explicitId, labelFor);
            Assert.EndsWith("-control", labelFor!, StringComparison.Ordinal);
        });
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void Control_OutsideAFieldIsUnchanged(Type component, string slot)
    {
        var cut = Render(builder => AddComponent(builder, 0, component));

        var control = cut.Find(Selector(slot));
        Assert.Null(control.GetAttribute("id"));
        Assert.Null(control.GetAttribute("aria-describedby"));
        Assert.Null(control.GetAttribute("aria-invalid"));
        Assert.Null(control.GetAttribute("data-invalid"));
    }

    [Fact]
    public void Mention_KeepsThePopupAriaControlsOnTheTextarea()
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, typeof(Mention)));

        cut.WaitForAssertion(() =>
        {
            var textarea = cut.Find(Selector("mention-input"));
            Assert.Equal("combobox", textarea.GetAttribute("role"));
            Assert.Null(textarea.GetAttribute("aria-controls"));
            Assert.Equal("Mention", textarea.GetAttribute("aria-label"));
        });
    }

    [Fact]
    public void VoicePicker_KeepsTheListboxAriaControlsOnTheTrigger()
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, typeof(VoicePicker)));

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find(Selector("voice-picker-trigger"));
            Assert.Equal("combobox", trigger.GetAttribute("role"));
            Assert.Equal("listbox", trigger.GetAttribute("aria-haspopup"));
            Assert.False(string.IsNullOrWhiteSpace(trigger.GetAttribute("aria-controls")));
            Assert.Equal("Voice picker", trigger.GetAttribute("aria-label"));
        });
    }

    [Fact]
    public void PhoneInput_GivesTheCountrySelectorItsOwnId()
    {
        var cut = RenderInField(builder => AddComponent(builder, 5, typeof(PhoneInput)));

        cut.WaitForAssertion(() =>
        {
            var controlId = cut.Find(Selector("phone-input-control")).GetAttribute("id");
            var triggers = cut.FindAll(Selector("select-trigger"));

            Assert.NotNull(controlId);
            Assert.Single(triggers);
            Assert.Equal(controlId + "-country", triggers[0].GetAttribute("id"));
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
