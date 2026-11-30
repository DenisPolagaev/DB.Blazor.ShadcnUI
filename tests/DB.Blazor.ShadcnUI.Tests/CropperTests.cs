using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Cropper"/> contract: the canvas/image/crop slots, the aspect-ratio and shape
/// markers, disabled/read-only behaviour, the JS bind options and unbind lifecycle, the export and
/// reset/rotate/zoom interop, the committed-crop callback and the image-error state.
/// </summary>
public class CropperTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-cropper.js";
    private const string Source = "data:image/svg+xml;charset=utf-8,%3Csvg%20xmlns%3D%22http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%22%20width%3D%22800%22%20height%3D%22600%22%3E%3C%2Fsvg%3E";

    public CropperTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<Cropper> RenderCropper(
        Action<ComponentParameterCollectionBuilder<Cropper>>? configure = null)
    {
        return Render<Cropper>(parameters =>
        {
            parameters.Add(cropper => cropper.Src, Source);
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void Cropper_RendersTheCanvasImageCropAreaGridAndControls()
    {
        var cut = RenderCropper(parameters => parameters.Add(cropper => cropper.AriaLabel, "Crop photo"));

        var root = cut.Find("[data-slot='cropper']");
        Assert.Equal("rect", root.GetAttribute("data-shape"));

        var canvas = cut.Find("[data-slot='cropper-canvas']");
        Assert.Equal("application", canvas.GetAttribute("role"));
        Assert.Equal("Crop photo", canvas.GetAttribute("aria-label"));
        Assert.Equal("0", canvas.GetAttribute("tabindex"));
        Assert.Equal(Source, cut.Find("[data-slot='cropper-image']").GetAttribute("src"));

        var crop = cut.Find("[data-slot='cropper-crop-area']");
        Assert.Equal("rect", crop.GetAttribute("data-shape"));
        Assert.NotNull(cut.Find("[data-slot='cropper-grid']"));
        Assert.NotNull(cut.Find("[data-slot='cropper-controls']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='cropper-zoom-in']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='cropper-rotate-right']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='cropper-reset']"));
    }

    [Fact]
    public void Cropper_UsesTheAspectRatioInTheRootStyle()
    {
        var cut = RenderCropper(parameters => parameters.Add(cropper => cropper.AspectRatio, 1.5));

        var style = cut.Find("[data-slot='cropper']").GetAttribute("style");
        Assert.Contains("aspect-ratio", style);
        Assert.Contains("1.5", style);

        var free = RenderCropper(parameters => parameters.Add(cropper => cropper.AspectRatio, 0));
        Assert.Contains("min-height", free.Find("[data-slot='cropper']").GetAttribute("style"));
    }

    [Fact]
    public void Cropper_CircleShapeMarksTheRootAndCropArea()
    {
        var cut = RenderCropper(parameters => parameters.Add(cropper => cropper.Shape, CropperShape.Circle));

        Assert.Equal("circle", cut.Find("[data-slot='cropper']").GetAttribute("data-shape"));
        var crop = cut.Find("[data-slot='cropper-crop-area']");
        Assert.Equal("circle", crop.GetAttribute("data-shape"));
        Assert.Contains("rounded-full", crop.ClassName);
    }

    [Fact]
    public void Cropper_DisabledMarksTheSurfaceAndEveryControl()
    {
        var cut = RenderCropper(parameters => parameters.Add(cropper => cropper.Disabled, true));

        var root = cut.Find("[data-slot='cropper']");
        Assert.Equal("true", root.GetAttribute("data-disabled"));
        var canvas = cut.Find("[data-slot='cropper-canvas']");
        Assert.Equal("true", canvas.GetAttribute("aria-disabled"));
        Assert.Equal("-1", canvas.GetAttribute("tabindex"));
        Assert.All(
            cut.FindAll("[data-slot='cropper-controls'] button"),
            button => Assert.True(button.HasAttribute("disabled")));
    }

    [Fact]
    public void Cropper_ReadOnlyKeepsTheSurfaceButDisablesTheCommands()
    {
        var cut = RenderCropper(parameters => parameters.Add(cropper => cropper.ReadOnly, true));

        var root = cut.Find("[data-slot='cropper']");
        Assert.Equal("true", root.GetAttribute("data-readonly"));
        Assert.Null(root.GetAttribute("data-disabled"));
        Assert.All(
            cut.FindAll("[data-slot='cropper-controls'] button"),
            button => Assert.True(button.HasAttribute("disabled")));
    }

    [Fact]
    public void Cropper_ImportsTheModuleAndSnapshotsTheOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindCropper");

        var cut = RenderCropper(parameters => parameters
            .Add(cropper => cropper.AspectRatio, 1)
            .Add(cropper => cropper.MinZoom, 0.5)
            .Add(cropper => cropper.MaxZoom, 3)
            .Add(cropper => cropper.Zoomable, false)
            .Add(cropper => cropper.ShowGrid, false)
            .Add(cropper => cropper.Shape, CropperShape.Circle));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCropper"]));
        Assert.Contains(
            JSInterop.Invocations["import"],
            invocation => invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var bind = Assert.Single(module.Invocations["bindCropper"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<Cropper>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal(Source, type.GetProperty("src")!.GetValue(options));
        Assert.Equal(1d, type.GetProperty("aspectRatio")!.GetValue(options));
        Assert.Equal(0.5d, type.GetProperty("minZoom")!.GetValue(options));
        Assert.Equal(3d, type.GetProperty("maxZoom")!.GetValue(options));
        Assert.False((bool)type.GetProperty("zoomable")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("showGrid")!.GetValue(options)!);
        Assert.Equal("circle", type.GetProperty("shape")!.GetValue(options));
        Assert.Equal(1d, type.GetProperty("zoom")!.GetValue(options));
        Assert.Equal(0d, type.GetProperty("rotation")!.GetValue(options));
    }

    [Fact]
    public async Task Cropper_UnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindCropper");
        module.SetupVoid("unbindCropper");

        var cut = RenderCropper();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCropper"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindCropper"]);
    }

    [Fact]
    public async Task Cropper_GetCropDataUrlUsesTheModuleExport()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindCropper");

        var cut = RenderCropper();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCropper"]));
        var root = Assert.IsType<ElementReference>(module.Invocations["bindCropper"][0].Arguments[0]);
        module.Setup<string>("getCropDataUrl", root, "image/jpeg", 0.8).SetResult("data:image/png;base64,QQ==");

        var data = await cut.InvokeAsync(() => cut.Instance.GetCropDataUrlAsync("image/jpeg", 0.8));

        Assert.Equal("data:image/png;base64,QQ==", data);
        var call = Assert.Single(module.Invocations["getCropDataUrl"]);
        Assert.IsType<ElementReference>(call.Arguments[0]);
        Assert.Equal("image/jpeg", call.Arguments[1]);
        Assert.Equal(0.8, call.Arguments[2]);
    }

    [Fact]
    public async Task Cropper_ResetInvokesTheModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindCropper");
        module.SetupVoid("resetCropper");

        var cut = RenderCropper();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCropper"]));

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Single(module.Invocations["resetCropper"]);
    }

    [Fact]
    public async Task Cropper_RotateNormalizesTheAngleAndClampsThroughTheModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindCropper");
        module.SetupVoid("rotateCropperTo");

        var cut = RenderCropper();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCropper"]));

        await cut.InvokeAsync(() => cut.Instance.RotateAsync(450));
        await cut.InvokeAsync(() => cut.Instance.RotateAsync(-180));

        var calls = module.Invocations["rotateCropperTo"];
        Assert.Equal(2, calls.Count);
        Assert.Equal(90d, calls[0].Arguments[1]);
        Assert.Equal(270d, calls[1].Arguments[1]);
    }

    [Fact]
    public async Task Cropper_ZoomClampsToTheConfiguredRange()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindCropper");
        module.SetupVoid("zoomCropperTo");

        var cut = RenderCropper(parameters => parameters
            .Add(cropper => cropper.MinZoom, 1)
            .Add(cropper => cropper.MaxZoom, 2));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCropper"]));

        await cut.InvokeAsync(() => cut.Instance.ZoomAsync(5));
        await cut.InvokeAsync(() => cut.Instance.ZoomAsync(0.01));
        await cut.InvokeAsync(() => cut.Instance.ZoomAsync(0));

        var calls = module.Invocations["zoomCropperTo"];
        Assert.Equal(2, calls.Count);
        Assert.Equal(2d, calls[0].Arguments[1]);
        Assert.Equal(1d, calls[1].Arguments[1]);
    }

    [Fact]
    public async Task Cropper_IgnoresRotateZoomAndExportWhenTheFeatureIsOff()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindCropper");
        module.SetupVoid("rotateCropperTo");
        module.SetupVoid("zoomCropperTo");

        var cut = RenderCropper(parameters => parameters
            .Add(cropper => cropper.Zoomable, false)
            .Add(cropper => cropper.Rotatable, false));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCropper"]));

        await cut.InvokeAsync(() => cut.Instance.ZoomAsync(2));
        await cut.InvokeAsync(() => cut.Instance.RotateAsync(90));
        Assert.Empty(module.Invocations["zoomCropperTo"]);
        Assert.Empty(module.Invocations["rotateCropperTo"]);

        var disabled = RenderCropper(parameters => parameters.Add(cropper => cropper.Disabled, true));
        disabled.WaitForAssertion(() => Assert.Equal(2, module.Invocations["bindCropper"].Count));
        var exported = await disabled.InvokeAsync(() => disabled.Instance.GetCropDataUrlAsync());
        Assert.Null(exported);
        Assert.Empty(module.Invocations["getCropDataUrl"]);
    }

    [Fact]
    public void Cropper_NoModuleIsImportedWithoutASource()
    {
        var cut = Render<Cropper>();

        Assert.NotNull(cut.Find("[data-slot='cropper-empty']"));
        Assert.Empty(JSInterop.Invocations["import"]);
    }

    [Fact]
    public async Task Cropper_ImageErrorRendersTheErrorSlot()
    {
        var cut = RenderCropper();

        Assert.Empty(cut.FindAll("[data-slot='cropper-error']"));

        await cut.InvokeAsync(() => cut.Instance.OnImageErrorAsync(null));

        Assert.Equal("Could not load the image.", cut.Find("[data-slot='cropper-error']").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-slot='cropper']").GetAttribute("data-error"));

        await cut.InvokeAsync(() => cut.Instance.OnImageErrorAsync("boom"));

        Assert.Equal("boom", cut.Find("[data-slot='cropper-error']").TextContent.Trim());
    }

    [Fact]
    public async Task Cropper_OnCroppedRaisesTheResult()
    {
        CropperResult? reported = null;
        var cut = RenderCropper(parameters => parameters
            .Add(cropper => cropper.Cropped, result => reported = result));

        await cut.InvokeAsync(() => cut.Instance.OnCroppedAsync(
            "data:image/png;base64,QQ==",
            10,
            20,
            300,
            200,
            800,
            600));

        Assert.NotNull(reported);
        Assert.Equal("data:image/png;base64,QQ==", reported!.DataUrl);
        Assert.Equal(10, reported.X);
        Assert.Equal(20, reported.Y);
        Assert.Equal(300, reported.Width);
        Assert.Equal(200, reported.Height);
        Assert.Equal(800, reported.SourceWidth);
        Assert.Equal(600, reported.SourceHeight);
        Assert.Same(reported, cut.Instance.LastResult);
    }

    [Fact]
    public void Cropper_DocsPageCompilesAndRenders()
    {
        var cut = Render<P1CropperDocs>(parameters => parameters.Add(docs => docs.Slug, "cropper"));

        Assert.Equal("Cropper", cut.Find("h1").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll("[data-slot='cropper']"));
    }
}
