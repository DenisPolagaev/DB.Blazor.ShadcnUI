using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the diceui <c>MaskInput</c> port: token semantics (<c>0</c>/<c>A</c>/<c>*</c>/literals), the
/// server-side formatter fallback, the unmasked callback, EditForm field notification, the
/// InputGroup composition and the byte-for-byte no-mask path.
/// </summary>
public class InputMaskTests : BunitContext
{
    public InputMaskTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Input_WithMask_RendersSeparatorsAndComputesTheUnmaskedValue()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234ab5678")
            .Add(p => p.Mask, "00/00/0000"));

        var input = cut.Find("input[data-slot='input']");
        Assert.Equal("12/34/5678", input.GetAttribute("value"));
        Assert.Equal("12345678", cut.Instance.UnmaskedValue);
    }

    [Fact]
    public void Input_WithMask_RendersTheDerivedInputContract()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "12345678")
            .Add(p => p.Mask, "00/00/0000")
            .Add(p => p.Type, "text"));

        var input = cut.Find("input[data-slot='input']");
        Assert.Contains("cn-input", input.ClassName);
        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("numeric", input.GetAttribute("inputmode"));
        Assert.Equal("[0-9][0-9]/[0-9][0-9]/[0-9][0-9][0-9][0-9]", input.GetAttribute("pattern"));
        Assert.Equal("10", input.GetAttribute("maxlength"));
        Assert.Equal("__/__/____", input.GetAttribute("placeholder"));
    }

    [Fact]
    public void Input_WithMask_KeepsPartialValuesShortAndTruncatesAtTheMaskLength()
    {
        var partial = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1")
            .Add(p => p.Mask, "00/00"));
        Assert.Equal("1", partial.Find("input").GetAttribute("value"));

        var two = Render<Input>(parameters => parameters
            .Add(p => p.Value, "12")
            .Add(p => p.Mask, "00/00"));
        Assert.Equal("12", two.Find("input").GetAttribute("value"));

        var three = Render<Input>(parameters => parameters
            .Add(p => p.Value, "123")
            .Add(p => p.Mask, "00/00"));
        Assert.Equal("12/3", three.Find("input").GetAttribute("value"));

        var tooLong = Render<Input>(parameters => parameters
            .Add(p => p.Value, "123456789")
            .Add(p => p.Mask, "00/00"));
        Assert.Equal("12/34", tooLong.Find("input").GetAttribute("value"));
        Assert.Equal("1234", tooLong.Instance.UnmaskedValue);
    }

    [Fact]
    public void Input_WithMask_AcceptsLettersForAAndAlphanumericsForStar()
    {
        var letters = Render<Input>(parameters => parameters
            .Add(p => p.Value, "ab12")
            .Add(p => p.Mask, "AA-00"));

        Assert.Equal("ab-12", letters.Find("input").GetAttribute("value"));
        Assert.Equal("ab12", letters.Instance.UnmaskedValue);

        var mixed = Render<Input>(parameters => parameters
            .Add(p => p.Value, "a1b2")
            .Add(p => p.Mask, "**-**"));

        Assert.Equal("a1-b2", mixed.Find("input").GetAttribute("value"));
        Assert.Equal("a1b2", mixed.Instance.UnmaskedValue);
    }

    [Fact]
    public void Input_WithMask_EmptyValueRendersThePlaceholderSkeleton()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, (string?)null)
            .Add(p => p.Mask, "00/00/0000")
            .Add(p => p.MaskPlaceholder, '#'));

        var input = cut.Find("input[data-slot='input']");
        Assert.Equal(string.Empty, input.GetAttribute("value"));
        Assert.Equal("##/##/####", input.GetAttribute("placeholder"));
        Assert.Equal(string.Empty, cut.Instance.UnmaskedValue);
    }

    [Fact]
    public void Input_WithMask_FormatsUserInputAndRaisesTheUnmaskedCallbackOnce()
    {
        var values = new List<string?>();
        var unmaskedValues = new List<string?>();

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, string.Empty)
            .Add(p => p.ValueChanged, (string? value) => values.Add(value))
            .Add(p => p.UnmaskedValueChanged, (string? value) => unmaskedValues.Add(value))
            .Add(p => p.Mask, "00/00/0000"));

        cut.Find("input").Input(new ChangeEventArgs { Value = "12ab345678" });

        var value = Assert.Single(values);
        var unmasked = Assert.Single(unmaskedValues);
        Assert.Equal("12/34/5678", value);
        Assert.Equal("12345678", unmasked);
        Assert.Equal("12/34/5678", cut.Instance.Value);
        Assert.Equal("12345678", cut.Instance.UnmaskedValue);
    }

    [Fact]
    public void Input_WithMask_ReadOnlyFormatsTheDisplayWithoutRaisingEvents()
    {
        var valueChanges = 0;
        var unmaskedChanges = 0;

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "12ab34")
            .Add(p => p.ValueChanged, (string? _) => valueChanges++)
            .Add(p => p.UnmaskedValueChanged, (string? _) => unmaskedChanges++)
            .Add(p => p.Mask, "00/00")
            .Add(p => p.ReadOnly, true));

        Assert.Equal("12/34", cut.Find("input").GetAttribute("value"));

        cut.Find("input").Input(new ChangeEventArgs { Value = "9999" });

        Assert.Equal(0, valueChanges);
        Assert.Equal(0, unmaskedChanges);
        Assert.Equal("12ab34", cut.Instance.Value);
    }

    [Fact]
    public void Input_WithMask_DisabledDoesNotCommitProgrammaticInput()
    {
        var unmaskedChanges = 0;

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "5551234567")
            .Add(p => p.UnmaskedValueChanged, (string? _) => unmaskedChanges++)
            .Add(p => p.Mask, "(000) 000-0000")
            .Add(p => p.Disabled, true));

        var input = cut.Find("input");
        Assert.Equal("(555) 123-4567", input.GetAttribute("value"));
        Assert.Equal("5551234567", cut.Instance.UnmaskedValue);

        input.Input(new ChangeEventArgs { Value = "0000000000" });

        Assert.Equal(0, unmaskedChanges);
        Assert.Equal("5551234567", cut.Instance.UnmaskedValue);
    }

    [Fact]
    public void Input_WithMask_NotifiesTheEditFormField()
    {
        var model = new FormModel { Phone = "5551234567" };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Input>(0);
                builder.AddAttribute(1, "Value", model.Phone);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.Phone = value));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<string?>>)(() => model.Phone));
                builder.AddAttribute(4, "Mask", "(000) 000-0000");
                builder.CloseComponent();
            })));

        cut.Find("input").Input(new ChangeEventArgs { Value = "5559998888" });

        Assert.Equal("(555) 999-8888", model.Phone);
        Assert.NotNull(changed);
        Assert.Equal("Phone", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void Input_WithMask_RespectsTheConfiguredInputModeAndAPlaceholder()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Mask, "0000")
            .Add(p => p.InputMode, "tel")
            .Add(p => p.Placeholder, "PIN"));

        var input = cut.Find("input");
        Assert.Equal("tel", input.GetAttribute("inputmode"));
        Assert.Equal("PIN", input.GetAttribute("placeholder"));
        Assert.Equal("4", input.GetAttribute("maxlength"));
    }

    [Fact]
    public void InputGroupInput_WithMask_RendersTheMaskedValueAndContract()
    {
        var cut = Render<InputGroup>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<InputGroupInput>(0);
                builder.AddAttribute(1, "Value", "5551234567");
                builder.AddAttribute(2, "Mask", "(000) 000-0000");
                builder.CloseComponent();
            }));

        var input = cut.Find("input[data-slot='input-group-control']");
        Assert.Equal("(555) 123-4567", input.GetAttribute("value"));
        Assert.Contains("cn-input", input.ClassName);
        Assert.Contains("cn-input-group-input", input.ClassName);
        Assert.Equal("numeric", input.GetAttribute("inputmode"));
        Assert.Equal(@"\([0-9][0-9][0-9]\) [0-9][0-9][0-9]-[0-9][0-9][0-9][0-9]", input.GetAttribute("pattern"));
        Assert.Equal("14", input.GetAttribute("maxlength"));

        var component = cut.FindComponent<InputGroupInput>();
        Assert.Equal("5551234567", component.Instance.UnmaskedValue);
    }

    [Fact]
    public void Input_WithoutMask_RendersExactlyThePreviousAttributes()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "plain")
            .Add(p => p.Placeholder, "Name")
            .Add(p => p.Name, "nick")
            .Add(p => p.Class, "extra"));

        var input = cut.Find("input[data-slot='input']");
        Assert.Equal(
            new[] { "data-slot", "type", "value", "placeholder", "name", "class" },
            input.Attributes
                .Select(attribute => attribute.Name)
                .Where(name => !name.StartsWith("blazor:", StringComparison.Ordinal))
                .ToArray());
        Assert.Equal("input", input.GetAttribute("data-slot"));
        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("plain", input.GetAttribute("value"));
        Assert.Equal("Name", input.GetAttribute("placeholder"));
        Assert.Equal("nick", input.GetAttribute("name"));
        Assert.Contains("cn-input", input.ClassName);
        Assert.Contains("extra", input.ClassName);
        Assert.Null(input.GetAttribute("inputmode"));
        Assert.Null(input.GetAttribute("pattern"));
        Assert.Null(input.GetAttribute("maxlength"));
    }

    [Fact]
    public void InputGroupInput_WithoutMask_RendersExactlyThePreviousAttributes()
    {
        var cut = Render<InputGroup>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<InputGroupInput>(0);
                builder.AddAttribute(1, "Value", "plain");
                builder.AddAttribute(2, "Placeholder", "Name");
                builder.CloseComponent();
            }));

        var input = cut.Find("input[data-slot='input-group-control']");
        Assert.Equal(
            new[] { "data-slot", "type", "value", "placeholder", "class" },
            input.Attributes
                .Select(attribute => attribute.Name)
                .Where(name => !name.StartsWith("blazor:", StringComparison.Ordinal))
                .ToArray());
        Assert.Null(input.GetAttribute("inputmode"));
        Assert.Null(input.GetAttribute("pattern"));
        Assert.Null(input.GetAttribute("maxlength"));
    }

    [Fact]
    public void Input_WithMask_BindsTheInputMaskModule()
    {
        var module = JSInterop.SetupModule(InputMaskBridge.ModulePath);
        module.SetupVoid("bindInputMask");

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234")
            .Add(p => p.Mask, "00/00"));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindInputMask"]));

        var bind = Assert.Single(module.Invocations["bindInputMask"]);
        Assert.Equal(3, bind.Arguments.Count);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<InputMaskBridge>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        Assert.Equal("00/00", (string?)options.GetType().GetProperty("mask")!.GetValue(options));
        Assert.Equal("_", (string?)options.GetType().GetProperty("placeholder")!.GetValue(options));
    }

    [Fact]
    public void Input_WithoutMask_DoesNotImportTheMaskModule()
    {
        Render<Input>(parameters => parameters.Add(p => p.Value, "plain"));

        Assert.Empty(JSInterop.Invocations["import"]);
    }

    [Fact]
    public void Input_WithMaskAndANativeValueType_IgnoresTheMask()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234")
            .Add(p => p.Mask, "00/00")
            .Add(p => p.Type, "number"));

        var input = cut.Find("input");
        Assert.Equal("1234", input.GetAttribute("value"));
        Assert.Null(input.GetAttribute("pattern"));
        Assert.Null(input.GetAttribute("inputmode"));
        Assert.Null(input.GetAttribute("maxlength"));
        Assert.Null(input.GetAttribute("placeholder"));
        Assert.Null(cut.Instance.UnmaskedValue);
    }

    [Theory]
    [InlineData("text")]
    [InlineData("search")]
    [InlineData("tel")]
    [InlineData("url")]
    [InlineData("email")]
    [InlineData("password")]
    public void Input_WithMaskAndATextEntryType_KeepsTheMask(string type)
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "1234")
            .Add(p => p.Mask, "00/00")
            .Add(p => p.Type, type));

        Assert.Equal("12/34", cut.Find("input").GetAttribute("value"));
        Assert.Equal("1234", cut.Instance.UnmaskedValue);
    }

    private sealed class FormModel
    {
        public string? Phone { get; set; }
    }
}
