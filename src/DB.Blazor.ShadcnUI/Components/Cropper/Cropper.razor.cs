using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Cropper</c> (DiceUI): a pan/zoom/rotate image editor with a crop area.
/// </summary>
/// <remarks>
/// <para>
/// The image, the crop overlay and every gesture live in <c>dp-cropper.js</c>. The module paints the
/// transformed image into a canvas (device-pixel-ratio aware), moves the crop overlay with the
/// pointer, zooms around the cursor on the wheel and reports only the committed crop through
/// <see cref="Cropped"/> — never one callback per frame. The component keeps the zoom and rotation
/// it asked for so <see cref="ZoomAsync"/> and <see cref="RotateAsync"/> can clamp and normalize
/// before crossing the interop boundary.
/// </para>
/// <para>
/// <see cref="GetCropDataUrlAsync"/> is the export path for a host that wants the bytes without
/// waiting for an interaction; the data URL is produced by the browser's own canvas encoder, so no
/// image codec is shipped with the library.
/// </para>
/// </remarks>
public partial class Cropper : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-cropper.js";

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Cropper>? _self;
    private string? _boundSignature;
    private string? _lastSrc;
    private string? _error;
    private double _zoom = 1;
    private double _rotation;
    private bool _bound;
    private bool _disposed;

    /// <summary>Injected JS runtime used by <c>dp-cropper.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The image to crop (a URL, a data URL or an object URL).</summary>
    [Parameter]
    public string? Src { get; set; }

    /// <summary>
    /// The crop aspect ratio (<c>width / height</c>); <c>0</c> leaves the crop area free to follow
    /// the canvas. <c>4.0 / 3.0</c> by default.
    /// </summary>
    [Parameter]
    public double AspectRatio { get; set; } = 4d / 3d;

    /// <summary>The smallest zoom the user can reach; <c>1</c> by default.</summary>
    [Parameter]
    public double MinZoom { get; set; } = 1;

    /// <summary>The largest zoom the user can reach; <c>4</c> by default.</summary>
    [Parameter]
    public double MaxZoom { get; set; } = 4;

    /// <summary>Enables wheel and button zooming.</summary>
    [Parameter]
    public bool Zoomable { get; set; } = true;

    /// <summary>Enables the rotate buttons and <see cref="RotateAsync"/>.</summary>
    [Parameter]
    public bool Rotatable { get; set; } = true;

    /// <summary>Draws the rule-of-thirds grid inside the crop area.</summary>
    [Parameter]
    public bool ShowGrid { get; set; } = true;

    /// <summary>The crop area shape: a rectangle or a circle.</summary>
    [Parameter]
    public CropperShape Shape { get; set; } = CropperShape.Rect;

    /// <summary>Disables every gesture and button; the image is still drawn.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Keeps the image visible but blocks pan, zoom, rotate and export.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Accessible name of the interactive canvas; localizes to "Crop image" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Alternative text of the underlying <c>&lt;img&gt;</c>; empty by default (decorative source).</summary>
    [Parameter]
    public string? ImageAlt { get; set; }

    /// <summary>Raised when a gesture commits a crop, with the exported data URL and source-pixel rectangle.</summary>
    [Parameter]
    public EventCallback<CropperResult> Cropped { get; set; }

    /// <summary>The last crop reported by the module, or <c>null</c> before the first interaction.</summary>
    public CropperResult? LastResult { get; private set; }

    /// <inheritdoc />
    protected override string SlotName => "cropper";

    private double EffectiveMinZoom =>
        double.IsFinite(MinZoom) && MinZoom > 0 ? MinZoom : 0.1;

    private double EffectiveMaxZoom =>
        double.IsFinite(MaxZoom) && MaxZoom >= EffectiveMinZoom ? MaxZoom : EffectiveMinZoom;

    private double InitialZoom => Math.Clamp(1, EffectiveMinZoom, EffectiveMaxZoom);

    private double EffectiveAspectRatio =>
        double.IsFinite(AspectRatio) && AspectRatio > 0 ? AspectRatio : 0;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Crop image");

    private string EffectiveImageAlt => ImageAlt ?? string.Empty;

    private bool ControlsDisabled => Disabled || ReadOnly;

    private string? Classes => MergeClass(
        "cn-cropper relative flex w-full flex-col gap-2 data-disabled:opacity-60 data-readonly:cursor-default");

    private string? RootStyle
    {
        get
        {
            var ratio = EffectiveAspectRatio;
            var computed = ratio > 0
                ? $"aspect-ratio: {ratio.ToString("0.####", CultureInfo.InvariantCulture)}"
                : "min-height: 18rem";
            return StyleWith(computed);
        }
    }

    private string? CropAreaClasses => Cx(
        "cn-cropper-crop-area pointer-events-none absolute border border-white/90 shadow-[0_0_0_9999px_rgba(0,0,0,0.45)]",
        Shape == CropperShape.Circle ? "rounded-full" : "rounded-sm");

    private static string CropAreaStyle =>
        "left: 50%; top: 50%; width: 60%; height: 45%; transform: translate(-50%, -50%)";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _zoom = InitialZoom;
        _lastSrc = Src;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!string.Equals(_lastSrc, Src, StringComparison.Ordinal))
        {
            _lastSrc = Src;
            _error = null;
            _zoom = InitialZoom;
            _rotation = 0;
        }

        _zoom = ClampZoom(_zoom);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (Src is null)
        {
            await DetachAsync();
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindCropper", _root, _self, new
            {
                src = Src,
                aspectRatio = EffectiveAspectRatio,
                minZoom = EffectiveMinZoom,
                maxZoom = EffectiveMaxZoom,
                zoomable = Zoomable,
                rotatable = Rotatable,
                showGrid = ShowGrid,
                disabled = Disabled,
                readOnly = ReadOnly,
                shape = Shape.ToDataValue(),
                zoom = _zoom,
                rotation = _rotation,
                labels = new
                {
                    imageFailed = ShadcnLocalizer.Get("Could not load the image."),
                },
            });
            _bound = true;
            _boundSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    /// <summary>Exports the current crop as a data URL (the browser's canvas encoder).</summary>
    /// <param name="type">The MIME type, <c>image/png</c> by default.</param>
    /// <param name="quality">A lossy quality in [0, 1] for JPEG/WebP; ignored by PNG.</param>
    /// <returns>The data URL, or <c>null</c> when the component is not bound or the export failed.</returns>
    public async Task<string?> GetCropDataUrlAsync(string type = "image/png", double quality = 1)
    {
        if (_disposed || _module is null || !_bound || !CanExport)
        {
            return null;
        }

        var effectiveType = string.IsNullOrWhiteSpace(type) ? "image/png" : type;
        var effectiveQuality = double.IsFinite(quality) ? Math.Clamp(quality, 0, 1) : 1;

        try
        {
            return await _module.InvokeAsync<string?>(
                "getCropDataUrl",
                _root,
                effectiveType,
                effectiveQuality);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            return null;
        }
    }

    /// <summary>Resets the zoom and rotation to their initial values.</summary>
    public async Task ResetAsync()
    {
        if (_disposed)
        {
            return;
        }

        _zoom = InitialZoom;
        _rotation = 0;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "resetCropper", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Rotates the image by <paramref name="degrees"/> and normalizes the total into [0, 360).</summary>
    /// <param name="degrees">A relative rotation; negative values rotate counter-clockwise.</param>
    public async Task RotateAsync(double degrees)
    {
        if (_disposed || Disabled || ReadOnly || !Rotatable || !double.IsFinite(degrees))
        {
            return;
        }

        _rotation = NormalizeRotation(_rotation + degrees);
        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "rotateCropperTo", _root, _rotation);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Multiplies the current zoom by <paramref name="factor"/>, clamped to the configured range.</summary>
    /// <param name="factor">A positive multiplier; <c>1.25</c> zooms in, <c>0.8</c> zooms out.</param>
    public async Task ZoomAsync(double factor)
    {
        if (_disposed || Disabled || ReadOnly || !Zoomable || !double.IsFinite(factor) || factor <= 0)
        {
            return;
        }

        var target = ClampZoom(_zoom * factor);
        if (Math.Abs(target - _zoom) < 0.000001)
        {
            return;
        }

        _zoom = target;
        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "zoomCropperTo", _root, _zoom);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's committed-crop entry point.</summary>
    /// <param name="dataUrl">The crop exported as a data URL, or <c>null</c> when the export failed.</param>
    /// <param name="x">Left edge in source-image pixels.</param>
    /// <param name="y">Top edge in source-image pixels.</param>
    /// <param name="width">Crop width in source-image pixels.</param>
    /// <param name="height">Crop height in source-image pixels.</param>
    /// <param name="sourceWidth">Natural width of the source image.</param>
    /// <param name="sourceHeight">Natural height of the source image.</param>
    [JSInvokable]
    public async Task OnCroppedAsync(
        string? dataUrl,
        double x,
        double y,
        double width,
        double height,
        double sourceWidth,
        double sourceHeight)
    {
        if (_disposed)
        {
            return;
        }

        var result = new CropperResult(dataUrl, x, y, width, height, sourceWidth, sourceHeight);
        LastResult = result;
        await Cropped.InvokeAsync(result);
    }

    /// <summary>The module's image-error entry point; renders the error state instead of a blank canvas.</summary>
    /// <param name="message">The browser message, or <c>null</c> for the localized default.</param>
    [JSInvokable]
    public Task OnImageErrorAsync(string? message) => InvokeAsync(() =>
    {
        SetImageError(message);
        StateHasChanged();
    });

    private void HandleImageLoaded()
    {
        if (_error is not null)
        {
            _error = null;
        }
    }

    private void HandleImageError() => SetImageError(null);

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        switch (args.Key)
        {
            case "ArrowLeft":
                await PanAsync(-8, 0);
                break;
            case "ArrowRight":
                await PanAsync(8, 0);
                break;
            case "ArrowUp":
                await PanAsync(0, -8);
                break;
            case "ArrowDown":
                await PanAsync(0, 8);
                break;
            case "+":
            case "=":
                await ZoomAsync(1.1);
                break;
            case "-":
                await ZoomAsync(0.9);
                break;
            case "[":
                await RotateAsync(-15);
                break;
            case "]":
                await RotateAsync(15);
                break;
        }
    }

    private async Task PanAsync(double deltaX, double deltaY)
    {
        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "panCropperBy", _root, deltaX, deltaY);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }
    }

    private Task ZoomInAsync() => ZoomAsync(1.25);

    private Task ZoomOutAsync() => ZoomAsync(0.8);

    private Task RotateLeftAsync() => RotateAsync(-90);

    private Task RotateRightAsync() => RotateAsync(90);

    private bool CanExport => !Disabled && !ReadOnly;

    private double ClampZoom(double value) => Math.Clamp(value, EffectiveMinZoom, EffectiveMaxZoom);

    private static double NormalizeRotation(double degrees)
    {
        var normalized = degrees % 360;
        return normalized < 0 ? normalized + 360 : normalized;
    }

    private void SetImageError(string? message) =>
        _error = string.IsNullOrWhiteSpace(message)
            ? ShadcnLocalizer.Get("Could not load the image.")
            : message;

    private string BuildSignature()
    {
        var ratio = EffectiveAspectRatio.ToString("0.####", CultureInfo.InvariantCulture);
        return string.Concat(
            Src,
            "|", ratio,
            "|", EffectiveMinZoom.ToString("0.####", CultureInfo.InvariantCulture),
            "|", EffectiveMaxZoom.ToString("0.####", CultureInfo.InvariantCulture),
            "|", Zoomable ? '1' : '0',
            Rotatable ? '1' : '0',
            ShowGrid ? '1' : '0',
            Disabled ? '1' : '0',
            ReadOnly ? '1' : '0',
            Shape.ToDataValue());
    }

    private async Task DetachAsync()
    {
        if (!_bound || _module is null)
        {
            return;
        }

        _bound = false;
        _boundSignature = null;
        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindCropper", _root);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await DetachAsync();
        _self?.Dispose();
        GC.SuppressFinalize(this);
    }
}
