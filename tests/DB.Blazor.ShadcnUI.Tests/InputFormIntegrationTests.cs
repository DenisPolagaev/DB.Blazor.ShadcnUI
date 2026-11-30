using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Form-control parity: every input that advertises an expression parameter must notify the
/// <see cref="EditContext"/> field <em>after</em> the bound model changed (Blazor's
/// <c>InputBase</c> order, so the validator sees the new value), and <see cref="InputOTP"/> must
/// forward the input attributes (<c>id</c>, <c>required</c>, …) to the real <c>&lt;input&gt;</c>,
/// not to its layout container.
/// </summary>
public class InputFormIntegrationTests : BunitContext
{
    public InputFormIntegrationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Input_WithoutMask_NotifiesTheEditFormFieldAfterTheModel()
    {
        var model = new FormModel { Message = "hello" };
        var (changed, updatedWhenNotified) = Watch(model, out var context, () => model.Message == "world");

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Input>(0);
                builder.AddAttribute(1, "Value", model.Message);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Message = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Message));
                builder.CloseComponent();
            })));

        cut.Find("input").Input(new ChangeEventArgs { Value = "world" });

        Assert.Equal("world", model.Message);
        AssertField(changed(), updatedWhenNotified(), model, "Message");
    }

    [Fact]
    public void Textarea_NotifiesTheEditFormField()
    {
        var model = new FormModel { Message = "hello" };
        var (changed, updatedWhenNotified) = Watch(model, out var context, () => model.Message == "world");

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Textarea>(0);
                builder.AddAttribute(1, "Value", model.Message);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Message = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Message));
                builder.CloseComponent();
            })));

        cut.Find("textarea").Input(new ChangeEventArgs { Value = "world" });

        Assert.Equal("world", model.Message);
        AssertField(changed(), updatedWhenNotified(), model, "Message");
    }

    [Fact]
    public void Checkbox_NotifiesTheEditFormField()
    {
        var model = new FormModel { Accepted = false };
        var (changed, updatedWhenNotified) = Watch(model, out var context, () => model.Accepted);

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Checkbox>(0);
                builder.AddAttribute(1, "Checked", model.Accepted);
                builder.AddAttribute(2, "CheckedChanged", EventCallback.Factory.Create<bool>(this, value => model.Accepted = value));
                builder.AddAttribute(3, "CheckedExpression", (Expression<Func<bool>>)(() => model.Accepted));
                builder.CloseComponent();
            })));

        cut.Find("button").Click();

        Assert.True(model.Accepted);
        AssertField(changed(), updatedWhenNotified(), model, "Accepted");
    }

    [Fact]
    public void Switch_NotifiesTheEditFormField()
    {
        var model = new FormModel { Enabled = false };
        var (changed, updatedWhenNotified) = Watch(model, out var context, () => model.Enabled);

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Switch>(0);
                builder.AddAttribute(1, "Checked", model.Enabled);
                builder.AddAttribute(2, "CheckedChanged", EventCallback.Factory.Create<bool>(this, value => model.Enabled = value));
                builder.AddAttribute(3, "CheckedExpression", (Expression<Func<bool>>)(() => model.Enabled));
                builder.CloseComponent();
            })));

        cut.Find("button").Click();

        Assert.True(model.Enabled);
        AssertField(changed(), updatedWhenNotified(), model, "Enabled");
    }

    [Fact]
    public void InputGroupInput_WithMask_NotifiesTheEditFormField()
    {
        var model = new FormModel { Phone = "5551234567" };
        var (changed, updatedWhenNotified) = Watch(model, out var context, () => model.Phone == "(555) 999-8888");

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<InputGroup>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(group =>
                {
                    group.OpenComponent<InputGroupInput>(0);
                    group.AddAttribute(1, "Value", model.Phone);
                    group.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Phone = value));
                    group.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Phone));
                    group.AddAttribute(4, "Mask", "(000) 000-0000");
                    group.CloseComponent();
                }));
                builder.CloseComponent();
            })));

        cut.Find("input").Input(new ChangeEventArgs { Value = "5559998888" });

        Assert.Equal("(555) 999-8888", model.Phone);
        AssertField(changed(), updatedWhenNotified(), model, "Phone");
    }

    [Fact]
    public void InputGroupInput_ReadOnlyFormatsTheMaskWithoutCommitting()
    {
        var values = new List<string?>();

        var cut = Render<InputGroup>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<InputGroupInput>(0);
                builder.AddAttribute(1, "Value", "5551234567");
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => values.Add(value)));
                builder.AddAttribute(3, "Mask", "(000) 000-0000");
                builder.AddAttribute(4, "ReadOnly", true);
                builder.CloseComponent();
            }));

        var input = cut.Find("input");
        Assert.True(input.HasAttribute("readonly"));
        Assert.Equal("(555) 123-4567", input.GetAttribute("value"));

        input.Input(new ChangeEventArgs { Value = "0000000000" });

        Assert.Empty(values);
        Assert.Equal("5551234567", cut.FindComponent<InputGroupInput>().Instance.UnmaskedValue);
    }

    [Fact]
    public void InputOTP_ForwardsAttributesToTheRealInput()
    {
        var cut = Render<InputOTP>(parameters => parameters
            .Add(p => p.Length, 6)
            .AddUnmatched("id", "otp-verification")
            .AddUnmatched("required", true)
            .AddUnmatched("aria-invalid", "true"));

        var input = cut.Find("input");
        Assert.Equal("otp-verification", input.GetAttribute("id"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));

        var container = cut.Find("[data-slot='input-otp']");
        Assert.False(container.HasAttribute("id"));
        Assert.False(container.HasAttribute("required"));
        Assert.False(container.HasAttribute("aria-invalid"));
    }

    private static void AssertField(
        FieldIdentifier? changed,
        bool updatedWhenNotified,
        FormModel model,
        string fieldName)
    {
        Assert.NotNull(changed);
        Assert.Equal(fieldName, changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
        Assert.True(updatedWhenNotified, "the model must be updated before the field-change notification");
    }

    private static (Func<FieldIdentifier?> Changed, Func<bool> UpdatedWhenNotified) Watch(
        FormModel model,
        out EditContext context,
        Func<bool> modelUpdated)
    {
        context = new EditContext(model);
        FieldIdentifier? changed = null;
        var updated = false;
        context.OnFieldChanged += (_, args) =>
        {
            changed = args.FieldIdentifier;
            updated = modelUpdated();
        };

        return (() => changed, () => updated);
    }

    private sealed class FormModel
    {
        public string? Message { get; set; }

        public bool Accepted { get; set; }

        public bool Enabled { get; set; }

        public string? Phone { get; set; }
    }
}
