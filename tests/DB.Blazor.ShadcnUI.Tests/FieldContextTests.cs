using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The <see cref="FieldContext"/> contract of <c>Field</c>: the ids its parts reuse, the
/// <c>aria-describedby</c> built from the registered description/error, the invalid state fed by
/// the ambient <c>EditContext</c>, and the <see cref="Input"/>/<see cref="Textarea"/> wiring that
/// makes hand-written <c>Id</c>/<c>For</c> optional.
/// </summary>
public class FieldContextTests : BunitContext
{
    public FieldContextTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void FieldContext_DescribedByFollowsTheRegisteredParts()
    {
        var context = new FieldContext("dp-field-test");

        Assert.Equal("dp-field-test-control", context.ControlId);
        Assert.Equal("dp-field-test-description", context.DescriptionId);
        Assert.Equal("dp-field-test-error", context.ErrorId);
        Assert.False(context.HasDescription);
        Assert.False(context.HasError);
        Assert.Null(context.DescribedBy);

        context.RegisterDescription();

        Assert.True(context.HasDescription);
        Assert.Equal("dp-field-test-description", context.DescribedBy);

        context.RegisterError(true);

        Assert.True(context.HasError);
        Assert.Equal("dp-field-test-description dp-field-test-error", context.DescribedBy);

        context.UnregisterDescription();

        Assert.Equal("dp-field-test-error", context.DescribedBy);

        context.UnregisterError();

        Assert.Null(context.DescribedBy);
    }

    [Fact]
    public void Field_AutoWiresTheLabelTheControlAndTheDescription()
    {
        var cut = Render<Field>(parameters => parameters.AddChildContent(builder =>
        {
            AddPart<FieldLabel>(builder, 0, "Email");
            AddInput(builder, 5);
            AddPart<FieldDescription>(builder, 10, "We never share it.");
        }));

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input");
            var controlId = input.GetAttribute("id");

            Assert.False(string.IsNullOrWhiteSpace(controlId));
            Assert.EndsWith("-control", controlId!, StringComparison.Ordinal);
            Assert.Equal(controlId, cut.Find("[data-slot='field-label']").GetAttribute("for"));

            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
            Assert.Equal(ElementId(controlId!) + "-description", descriptionId);
            Assert.Equal(descriptionId, input.GetAttribute("aria-describedby"));
            Assert.Null(input.GetAttribute("aria-invalid"));
            Assert.Null(input.GetAttribute("data-invalid"));
        });
    }

    [Fact]
    public void Field_ValidationMessageAddsTheErrorIdAndMarksTheControlInvalid()
    {
        var model = new Model();
        var editContext = new EditContext(model);
        var store = new ValidationMessageStore(editContext);
        store.Add(FieldIdentifier.Create(() => model.Name), "Name is required.");
        editContext.NotifyValidationStateChanged();

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, editContext)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder => AddField(
                builder,
                0,
                For(() => model.Name),
                field =>
                {
                    AddPart<FieldLabel>(field, 0, "Name");
                    AddInput(field, 5);
                    AddPart<FieldDescription>(field, 10, "Your display name.");
                    Add<FieldError>(field, 15);
                }))));

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input");
            var controlId = input.GetAttribute("id");
            Assert.NotNull(controlId);

            var descriptionId = ElementId(controlId!) + "-description";
            var errorId = ElementId(controlId!) + "-error";

            Assert.Equal(errorId, cut.Find("[data-slot='field-error']").GetAttribute("id"));
            Assert.Equal(descriptionId + " " + errorId, input.GetAttribute("aria-describedby"));
            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("true", input.GetAttribute("data-invalid"));
            Assert.Contains("Name is required.", cut.Find("[role='alert']").TextContent);
        });
    }

    [Fact]
    public void Field_MarksTheControlValidWhenTheMessageDisappears()
    {
        var model = new Model();
        var editContext = new EditContext(model);
        var store = new ValidationMessageStore(editContext);
        store.Add(FieldIdentifier.Create(() => model.Name), "Name is required.");
        editContext.NotifyValidationStateChanged();

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, editContext)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder => AddField(
                builder,
                0,
                For(() => model.Name),
                field =>
                {
                    AddInput(field, 0);
                    Add<FieldError>(field, 5);
                }))));

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid")));

        store.Clear();
        editContext.NotifyValidationStateChanged();

        cut.WaitForAssertion(() =>
        {
            var input = cut.Find("input");
            Assert.Null(input.GetAttribute("aria-invalid"));
            Assert.Null(input.GetAttribute("data-invalid"));
            Assert.Null(input.GetAttribute("aria-describedby"));
            Assert.Empty(cut.FindAll("[data-slot='field-error']"));
        });
    }

    [Fact]
    public void Field_ExplicitIdAndForWinOverTheContext()
    {
        var cut = Render<Field>(parameters => parameters.AddChildContent(builder =>
        {
            AddPart<FieldLabel>(builder, 0, "Email", ("For", "custom-label-target"));
            AddInput(builder, 5, id: "custom-control");
        }));

        var input = cut.Find("input");
        Assert.Equal("custom-control", input.GetAttribute("id"));
        Assert.Equal("custom-label-target", cut.Find("[data-slot='field-label']").GetAttribute("for"));
    }

    [Fact]
    public void Textarea_ConsumesTheEnclosingField()
    {
        var cut = Render<Field>(parameters => parameters.AddChildContent(builder =>
        {
            AddPart<FieldLabel>(builder, 0, "Bio");
            builder.OpenComponent<Textarea>(5);
            builder.CloseComponent();
            AddPart<FieldDescription>(builder, 10, "A short biography.");
        }));

        cut.WaitForAssertion(() =>
        {
            var textarea = cut.Find("textarea");
            Assert.Equal(cut.Find("[data-slot='field-label']").GetAttribute("for"), textarea.GetAttribute("id"));
            Assert.Equal(
                cut.Find("[data-slot='field-description']").GetAttribute("id"),
                textarea.GetAttribute("aria-describedby"));
        });
    }

    [Fact]
    public void Field_MultipleDescriptionsGetUniqueIdsAndAreAllReferenced()
    {
        var cut = Render<Field>(parameters => parameters.AddChildContent(builder =>
        {
            AddInput(builder, 0);
            AddPart<FieldDescription>(builder, 5, "Minimum 50");
            AddPart<FieldDescription>(builder, 10, "Maximum 10000");
        }));

        cut.WaitForAssertion(() =>
        {
            var descriptions = cut.FindAll("[data-slot='field-description']");
            Assert.Equal(2, descriptions.Count);

            var ids = descriptions.Select(description => description.GetAttribute("id")).ToArray();
            Assert.All(ids, id => Assert.NotNull(id));
            Assert.Equal(2, ids.Distinct(StringComparer.Ordinal).Count());

            var describedBy = cut.Find("input").GetAttribute("aria-describedby");
            Assert.NotNull(describedBy);
            foreach (var id in ids)
            {
                Assert.Contains(id!, describedBy);
            }
        });
    }

    [Fact]
    public void Input_OutsideAFieldKeepsNoAriaDescribedBy()
    {
        var cut = Render<Input>(parameters => parameters.Add(p => p.Value, "hello"));

        var input = cut.Find("input");
        Assert.Null(input.GetAttribute("aria-describedby"));
        Assert.Null(input.GetAttribute("aria-invalid"));
        Assert.Null(input.GetAttribute("data-invalid"));
    }

    [Fact]
    public void Input_ClearButtonUsesLogicalInlinePositioning()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.Clearable, true));

        var button = cut.Find("[data-slot='input-clear']");
        Assert.Contains("end-0", button.ClassName);
        Assert.Contains("pe-2.5", button.ClassName);
        Assert.DoesNotContain("right-0", button.ClassName);
        Assert.DoesNotContain("pr-2.5", button.ClassName);

        var input = cut.Find("input");
        Assert.Contains("pe-9", input.ClassName);
        Assert.DoesNotContain("pr-9", input.ClassName);
    }

    private static Expression<Func<object?>> For<T>(Expression<Func<T>> expression) =>
        Expression.Lambda<Func<object?>>(
            Expression.Convert(expression.Body, typeof(object)),
            expression.Parameters);

    /// <summary>The id of the field that owns a control id: <c>{field.ElementId}-control</c> minus the suffix.</summary>
    private static string ElementId(string controlId) =>
        controlId.Replace("-control", string.Empty, StringComparison.Ordinal);

    private static void AddField(
        RenderTreeBuilder builder,
        int sequence,
        Expression<Func<object?>> forExpression,
        RenderFragment children)
    {
        builder.OpenComponent<Field>(sequence);
        builder.AddAttribute(sequence + 1, nameof(Field.For), forExpression);
        builder.AddAttribute(sequence + 2, "ChildContent", children);
        builder.CloseComponent();
    }

    private static void AddInput(RenderTreeBuilder builder, int sequence, string? id = null)
    {
        builder.OpenComponent<Input>(sequence);
        builder.AddAttribute(sequence + 1, "Value", "ada@example.com");
        if (id is not null)
        {
            builder.AddAttribute(sequence + 2, "Id", id);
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

    private static void Add<TComponent>(RenderTreeBuilder builder, int sequence)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        builder.CloseComponent();
    }

    private sealed class Model
    {
        public string? Name { get; set; }
    }
}
