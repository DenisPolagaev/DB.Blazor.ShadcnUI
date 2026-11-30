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
/// Pins the <see cref="SignaturePad"/> contract: the canvas/button slots, height and ink options,
/// disabled/read-only behaviour, the JS bind options and unbind lifecycle, clear/undo/export/import
/// interop, the value callback, the <c>EditForm</c> notification and the keyboard commands.
/// </summary>
public class SignaturePadTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-signature.js";
    private const string FirstValue = "data:image/png;base64,AAAA";
    private const string SecondValue = "data:image/png;base64,BBBB";

    public SignaturePadTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<SignaturePad> RenderPad(
        Action<ComponentParameterCollectionBuilder<SignaturePad>>? configure = null)
    {
        return Render<SignaturePad>(parameters => configure?.Invoke(parameters));
    }

    [Fact]
    public void SignaturePad_RendersTheCanvasAndBothButtons()
    {
        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, FirstValue)
            .Add(pad => pad.AriaLabel, "Signature")
            .Add(pad => pad.Height, 180));

        var root = cut.Find("[data-slot='signature-pad']");
        Assert.Null(root.GetAttribute("data-empty"));
        Assert.Contains("height: 180px", root.GetAttribute("style"));

        var canvas = cut.Find("[data-slot='signature-canvas']");
        Assert.Equal("application", canvas.GetAttribute("role"));
        Assert.Equal("Signature", canvas.GetAttribute("aria-label"));
        Assert.Equal("0", canvas.GetAttribute("tabindex"));
        Assert.Contains("background-color: transparent", canvas.GetAttribute("style"));

        Assert.NotNull(cut.Find("[data-slot='signature-clear']"));
        Assert.NotNull(cut.Find("[data-slot='signature-undo']"));
        Assert.Contains("Signed", cut.Find("span.sr-only").TextContent);
    }

    [Fact]
    public void SignaturePad_EmptyPadDisablesTheCommandsAndMarksTheRoot()
    {
        var cut = RenderPad();

        Assert.Equal("true", cut.Find("[data-slot='signature-pad']").GetAttribute("data-empty"));
        Assert.True(cut.Find("[data-slot='signature-clear']").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-slot='signature-undo']").HasAttribute("disabled"));
        Assert.Contains("Empty", cut.Find("span.sr-only").TextContent);
    }

    [Fact]
    public void SignaturePad_ShowFlagsHideTheCommands()
    {
        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.ShowClear, false)
            .Add(pad => pad.ShowUndo, false));

        Assert.Empty(cut.FindAll("[data-slot='signature-clear']"));
        Assert.Empty(cut.FindAll("[data-slot='signature-undo']"));
        Assert.Empty(cut.FindAll("[data-slot='signature-controls']"));
    }

    [Fact]
    public void SignaturePad_DisabledSkipsTheModuleAndShowsTheValueAsAnImage()
    {
        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, FirstValue)
            .Add(pad => pad.Disabled, true));

        var root = cut.Find("[data-slot='signature-pad']");
        Assert.Equal("true", root.GetAttribute("data-disabled"));
        Assert.Equal("-1", cut.Find("[data-slot='signature-canvas']").GetAttribute("tabindex"));
        Assert.Equal("true", cut.Find("[data-slot='signature-canvas']").GetAttribute("aria-disabled"));
        Assert.Equal(FirstValue, cut.Find("[data-slot='signature-preview']").GetAttribute("src"));
        Assert.True(cut.Find("[data-slot='signature-clear']").HasAttribute("disabled"));
        Assert.Empty(JSInterop.Invocations["import"]);
    }

    [Fact]
    public async Task SignaturePad_ReadOnlyBindsWithoutAllowingCommands()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");
        module.SetupVoid("clearSignature");

        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, FirstValue)
            .Add(pad => pad.ReadOnly, true));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));
        var options = module.Invocations["bindSignaturePad"][0].Arguments[2]!;
        Assert.True((bool)options.GetType().GetProperty("readOnly")!.GetValue(options)!);
        Assert.True(cut.Find("[data-slot='signature-clear']").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-slot='signature-undo']").HasAttribute("disabled"));

        await cut.InvokeAsync(() => cut.Instance.ClearAsync());
        await cut.InvokeAsync(() => cut.Instance.UndoAsync());

        Assert.Equal(FirstValue, cut.Instance.Value);
        Assert.Empty(module.Invocations["clearSignature"]);
        Assert.Empty(module.Invocations["undoSignature"]);
    }

    [Fact]
    public void SignaturePad_ImportsTheModuleAndSnapshotsTheOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");

        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, FirstValue)
            .Add(pad => pad.StrokeColor, "#1d4ed8")
            .Add(pad => pad.StrokeWidth, 3)
            .Add(pad => pad.BackgroundColor, "#f8fafc")
            .Add(pad => pad.Height, 200));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));
        Assert.Contains(
            JSInterop.Invocations["import"],
            invocation => invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var bind = Assert.Single(module.Invocations["bindSignaturePad"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<SignaturePad>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal(FirstValue, type.GetProperty("value")!.GetValue(options));
        Assert.Equal("#1d4ed8", type.GetProperty("strokeColor")!.GetValue(options));
        Assert.Equal(3d, type.GetProperty("strokeWidth")!.GetValue(options));
        Assert.Equal("#f8fafc", type.GetProperty("backgroundColor")!.GetValue(options));
        Assert.Contains("background-color: #f8fafc", cut.Find("[data-slot='signature-canvas']").GetAttribute("style"));
    }

    [Fact]
    public async Task SignaturePad_UnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");
        module.SetupVoid("unbindSignaturePad");

        var cut = RenderPad(parameters => parameters.Add(pad => pad.Value, FirstValue));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindSignaturePad"]);
    }

    [Fact]
    public async Task SignaturePad_ClearEmptiesTheValueAndInvokesTheModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");
        module.SetupVoid("clearSignature");
        string? changed = "not-called";

        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, FirstValue)
            .Add(pad => pad.ValueChanged, value => changed = value));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));

        await cut.InvokeAsync(() => cut.Instance.ClearAsync());

        Assert.Null(cut.Instance.Value);
        Assert.Null(changed);
        var call = Assert.Single(module.Invocations["clearSignature"]);
        Assert.IsType<ElementReference>(call.Arguments[0]);
        Assert.Equal(false, call.Arguments[1]);
        Assert.Equal("true", cut.Find("[data-slot='signature-pad']").GetAttribute("data-empty"));
    }

    [Fact]
    public async Task SignaturePad_UndoReturnsThePreviousValueFromTheModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");
        string? changed = null;

        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, FirstValue)
            .Add(pad => pad.ValueChanged, value => changed = value));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));
        var root = Assert.IsType<ElementReference>(module.Invocations["bindSignaturePad"][0].Arguments[0]);
        module.Setup<string>("undoSignature", root, false).SetResult(SecondValue);

        await cut.InvokeAsync(() => cut.Instance.UndoAsync());

        Assert.Equal(SecondValue, cut.Instance.Value);
        Assert.Equal(SecondValue, changed);
        var call = Assert.Single(module.Invocations["undoSignature"]);
        Assert.IsType<ElementReference>(call.Arguments[0]);
        Assert.Equal(false, call.Arguments[1]);
    }

    [Fact]
    public async Task SignaturePad_OnChangedAppliesTheValue()
    {
        string? changed = null;
        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, null)
            .Add(pad => pad.ValueChanged, value => changed = value));

        await cut.InvokeAsync(() => cut.Instance.OnChanged(SecondValue));

        Assert.Equal(SecondValue, cut.Instance.Value);
        Assert.Equal(SecondValue, changed);
        Assert.Null(cut.Find("[data-slot='signature-pad']").GetAttribute("data-empty"));
        Assert.False(cut.Find("[data-slot='signature-clear']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task SignaturePad_OnChangedNotifiesTheEditForm()
    {
        var model = new SignatureModel();
        var context = new EditContext(model);
        FieldIdentifier? changedField = null;
        var updatedWhenNotified = false;
        context.OnFieldChanged += (_, args) =>
        {
            changedField = args.FieldIdentifier;
            updatedWhenNotified = model.Signature == SecondValue;
        };

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<SignaturePad>(0);
                builder.AddAttribute(1, nameof(SignaturePad.Value), model.Signature);
                builder.AddAttribute(2, nameof(SignaturePad.ValueChanged), EventCallback.Factory.Create<string?>(this, value => model.Signature = value));
                builder.AddAttribute(3, nameof(SignaturePad.ValueExpression), (Expression<Func<string?>>)(() => model.Signature));
                builder.CloseComponent();
            })));

        var pad = cut.FindComponent<SignaturePad>();
        await cut.InvokeAsync(() => pad.Instance.OnChanged(SecondValue));

        Assert.Equal(SecondValue, model.Signature);
        Assert.NotNull(changedField);
        Assert.Equal(nameof(SignatureModel.Signature), changedField!.Value.FieldName);
        Assert.True(updatedWhenNotified);
    }

    [Fact]
    public async Task SignaturePad_ToDataUrlUsesTheModuleExport()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");

        var cut = RenderPad(parameters => parameters.Add(pad => pad.Value, FirstValue));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));
        var root = Assert.IsType<ElementReference>(module.Invocations["bindSignaturePad"][0].Arguments[0]);
        module.Setup<string>("exportSignatureData", root, "image/jpeg").SetResult(SecondValue);

        var data = await cut.InvokeAsync(() => cut.Instance.ToDataUrlAsync("image/jpeg"));

        Assert.Equal(SecondValue, data);
        var call = Assert.Single(module.Invocations["exportSignatureData"]);
        Assert.IsType<ElementReference>(call.Arguments[0]);
        Assert.Equal("image/jpeg", call.Arguments[1]);
    }

    [Fact]
    public async Task SignaturePad_ToDataUrlFallsBackToThePngValueWithoutTheModule()
    {
        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, FirstValue)
            .Add(pad => pad.Disabled, true));

        Assert.Equal(FirstValue, await cut.InvokeAsync(() => cut.Instance.ToDataUrlAsync()));
        Assert.Null(await cut.InvokeAsync(() => cut.Instance.ToDataUrlAsync("image/jpeg")));
    }

    [Fact]
    public async Task SignaturePad_SetValueAsyncReplacesTheSignature()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");
        module.SetupVoid("setSignatureValue");
        string? changed = null;

        var cut = RenderPad(parameters => parameters
            .Add(pad => pad.Value, null)
            .Add(pad => pad.ValueChanged, value => changed = value));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));

        await cut.InvokeAsync(() => cut.Instance.SetValueAsync(SecondValue));

        Assert.Equal(SecondValue, cut.Instance.Value);
        Assert.Equal(SecondValue, changed);
        var call = Assert.Single(module.Invocations["setSignatureValue"]);
        Assert.IsType<ElementReference>(call.Arguments[0]);
        Assert.Equal(SecondValue, call.Arguments[1]);
    }

    [Fact]
    public async Task SignaturePad_KeyboardTriggersUndoAndClear()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");
        module.SetupVoid("clearSignature");

        var cut = RenderPad(parameters => parameters.Add(pad => pad.Value, FirstValue));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));
        var root = Assert.IsType<ElementReference>(module.Invocations["bindSignaturePad"][0].Arguments[0]);
        module.Setup<string>("undoSignature", root, false).SetResult(SecondValue);

        var canvas = cut.Find("[data-slot='signature-canvas']");
        canvas.TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "z", CtrlKey = true });
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["undoSignature"]));
        Assert.Equal(SecondValue, cut.Instance.Value);

        canvas.TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Delete" });
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["clearSignature"]));
        Assert.Null(cut.Instance.Value);
    }

    [Fact]
    public async Task SignaturePad_ClearButtonUsesTheSamePath()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSignaturePad");
        module.SetupVoid("clearSignature");

        var cut = RenderPad(parameters => parameters.Add(pad => pad.Value, FirstValue));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSignaturePad"]));

        cut.Find("[data-slot='signature-clear']").Click();

        cut.WaitForAssertion(() => Assert.Null(cut.Instance.Value));
        Assert.Single(module.Invocations["clearSignature"]);
    }

    [Fact]
    public void SignaturePad_DocsPageCompilesAndRenders()
    {
        var cut = Render<P1SignaturePadDocs>(parameters => parameters.Add(docs => docs.Slug, "signature-pad"));

        Assert.Equal("Signature Pad", cut.Find("h1").TextContent.Trim());
        Assert.True(cut.FindAll("[data-slot='signature-pad']").Count >= 3);
    }

    private sealed class SignatureModel
    {
        public string? Signature { get; set; }
    }
}
