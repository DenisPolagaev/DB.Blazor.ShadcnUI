using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Interactive, scale and data-loading extensions of <see cref="Chart"/>: logarithmic value
/// axes, wheel zoom/drag pan with an imperative API, RTL metadata, animation flags and an async
/// <c>LoadData</c> source.
/// </summary>
public partial class Chart
{
    private double _zoom = 1;
    private double _panX;
    private double _panY;
    private bool _chartPanning;
    private double _panStartClientX;
    private double _panStartClientY;
    private double _panStartOffsetX;
    private double _panStartOffsetY;
    private bool _loadStarted;
    private bool _isLoading;
    private string? _loadError;

    /// <summary>Scale of the value axis; linear by default.</summary>
    [Parameter]
    public ChartScale YAxisScale { get; set; } = ChartScale.Linear;

    /// <summary>Allows the mouse wheel to zoom the chart between <see cref="MinZoom"/> and <see cref="MaxZoom"/>.</summary>
    [Parameter]
    public bool EnableZoom { get; set; }

    /// <summary>Allows dragging the plot to pan while zoomed.</summary>
    [Parameter]
    public bool EnablePan { get; set; }

    /// <summary>Smallest zoom factor (1 by default).</summary>
    [Parameter]
    public double MinZoom { get; set; } = 1;

    /// <summary>Largest zoom factor (8 by default).</summary>
    [Parameter]
    public double MaxZoom { get; set; } = 8;

    /// <summary>Use the animated enter state hook on the root; on by default.</summary>
    [Parameter]
    public bool Animated { get; set; } = true;

    /// <summary>Duration of the enter animation in milliseconds (500 by default).</summary>
    [Parameter]
    public int AnimationDurationMs { get; set; } = 500;

    /// <summary>
    /// Loads the chart data asynchronously once after the first render. The result replaces
    /// <see cref="Data"/> and <see cref="Series"/> for this instance; errors are raised through
    /// <see cref="LoadError"/> and rendered as an accessible message when <see cref="LoadErrorText"/> is set.
    /// </summary>
    [Parameter]
    public Func<CancellationToken, Task<ChartLoadResult?>>? LoadData { get; set; }

    /// <summary>Accessible text rendered while <see cref="LoadData"/> is running; defaults to a localized "Loading".</summary>
    [Parameter]
    public string? LoadingText { get; set; }

    /// <summary>Optional error text rendered when <see cref="LoadData"/> throws.</summary>
    [Parameter]
    public string? LoadErrorText { get; set; }

    /// <summary>Raised when <see cref="LoadData"/> throws.</summary>
    [Parameter]
    public EventCallback<Exception> LoadError { get; set; }

    /// <summary>Raised after <see cref="LoadData"/> returned a non-null result and the chart adopted it.</summary>
    [Parameter]
    public EventCallback<ChartLoadResult> DataLoaded { get; set; }

    /// <summary>Raised with the new zoom factor after wheel or imperative zooming.</summary>
    [Parameter]
    public EventCallback<double> ZoomChanged { get; set; }

    /// <summary>Text direction; inherited from <see cref="DirectionProvider"/> when omitted.</summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <summary>True while the <see cref="LoadData"/> request is in flight.</summary>
    public bool IsLoadingData => _isLoading;

    /// <summary>The last error message of <see cref="LoadData"/>, or <c>null</c>.</summary>
    public string? LoadErrorMessage => _loadError;

    /// <summary>The current zoom factor (1 = full view).</summary>
    public double Zoom => _zoom;

    /// <summary>True when the chart uses a right-to-left direction.</summary>
    public bool IsRtl =>
        string.Equals(Dir ?? DirectionAttribute, "rtl", StringComparison.OrdinalIgnoreCase);

    /// <summary>Zooms in by one step (multiplies by 1.25).</summary>
    public Task ZoomInAsync() => ZoomToAsync(_zoom * 1.25);

    /// <summary>Zooms out by one step (divides by 1.25).</summary>
    public Task ZoomOutAsync() => ZoomToAsync(_zoom / 1.25);

    /// <summary>Keeps the current zoom factor inside <see cref="MinZoom"/>..<see cref="MaxZoom"/>.</summary>
    public async Task ZoomToAsync(double zoom)
    {
        var min = Math.Max(1, MinZoom);
        var max = Math.Max(min, MaxZoom);
        var next = Math.Clamp(double.IsFinite(zoom) ? zoom : 1, min, max);
        if (Math.Abs(next - _zoom) < 0.0001)
        {
            return;
        }

        _zoom = next;
        if (_zoom <= 1)
        {
            _panX = 0;
            _panY = 0;
        }
        else
        {
            ClampPan();
        }

        await ZoomChanged.InvokeAsync(_zoom);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Restores the zoom and pan to the full chart.</summary>
    public async Task ResetZoomAsync()
    {
        _zoom = 1;
        _panX = 0;
        _panY = 0;
        await ZoomChanged.InvokeAsync(1);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Pans the zoomed view by fractions of the viewport width/height.</summary>
    /// <param name="deltaX">Horizontal delta as a fraction of the full viewport (-1..1 per full width).</param>
    /// <param name="deltaY">Vertical delta as a fraction of the full viewport.</param>
    public async Task PanByAsync(double deltaX, double deltaY)
    {
        if (_zoom <= 1)
        {
            return;
        }

        _panX += deltaX;
        _panY += deltaY;
        ClampPan();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Re-runs <see cref="LoadData"/> (when configured) and replaces the chart data.</summary>
    public async Task ReloadDataAsync()
    {
        if (LoadData is null || _disposed)
        {
            return;
        }

        _isLoading = true;
        _loadError = null;
        await InvokeAsync(StateHasChanged);
        try
        {
            var result = await LoadData(CancellationToken.None);
            if (result is not null)
            {
                Data = result.Data;
                Series = result.Series;
                _gradients = null;
                _bars = null;
                _lines = null;
                _areas = null;
                BuildBarGroups();
                BuildBandLabels();
                await DataLoaded.InvokeAsync(result);
            }
        }
        catch (Exception exception)
        {
            _loadError = exception.Message;
            await LoadError.InvokeAsync(exception);
        }
        finally
        {
            _isLoading = false;
            if (!_disposed)
            {
                await InvokeAsync(StateHasChanged);
            }
        }
    }

    private async Task TryLoadDataAsync()
    {
        if (_loadStarted || LoadData is null)
        {
            return;
        }

        _loadStarted = true;
        await ReloadDataAsync();
    }

    private (double[] Ticks, double Min, double Max) BuildValueAxis(double min, double max)
    {
        if (YAxisScale != ChartScale.Log)
        {
            var linear = ChartGeometry.BuildAxis(min, max, YAxisTickCount);
            return (linear.Ticks.ToArray(), linear.NiceMin, linear.NiceMax);
        }

        if (!double.IsFinite(max) || max <= 1)
        {
            max = 10;
        }

        var minValue = double.IsFinite(min) && min > 0 ? min : 1;
        var minExponent = (int)Math.Floor(Math.Log10(minValue));
        var maxExponent = (int)Math.Ceiling(Math.Log10(max));
        if (maxExponent <= minExponent)
        {
            maxExponent = minExponent + 1;
        }

        var step = Math.Max(1, (int)Math.Ceiling((maxExponent - minExponent) / 6d));
        var ticks = new List<double>();
        for (var exponent = minExponent; exponent <= maxExponent; exponent += step)
        {
            ticks.Add(Math.Pow(10, exponent));
        }

        if (ticks.Count == 0)
        {
            ticks.Add(1);
        }

        return (ticks.ToArray(), Math.Pow(10, minExponent), Math.Pow(10, maxExponent));
    }

    private double ScaleValue(double value) =>
        YAxisScale == ChartScale.Log
            ? Math.Log10(Math.Max(value, _niceMin > 0 ? _niceMin : 1))
            : value;

    private string ComputeViewBox()
    {
        var width = LayoutWidth / _zoom;
        var height = LayoutHeight / _zoom;
        var x = (_panX * LayoutWidth) + ((LayoutWidth - width) / 2);
        var y = (_panY * LayoutHeight) + ((LayoutHeight - height) / 2);
        x = Math.Clamp(x, 0, Math.Max(0, LayoutWidth - width));
        y = Math.Clamp(y, 0, Math.Max(0, LayoutHeight - height));
        return $"{N(x)} {N(y)} {N(width)} {N(height)}";
    }

    private void ClampPan()
    {
        var limitX = (LayoutWidth - (LayoutWidth / _zoom)) / Math.Max(1, LayoutWidth);
        var limitY = (LayoutHeight - (LayoutHeight / _zoom)) / Math.Max(1, LayoutHeight);
        _panX = Math.Clamp(_panX, -limitX / 2, limitX / 2);
        _panY = Math.Clamp(_panY, -limitY / 2, limitY / 2);
    }

    private Task HandleChartWheelAsync(WheelEventArgs args)
    {
        if (!EnableZoom || _disposed)
        {
            return Task.CompletedTask;
        }

        return ZoomToAsync(args.DeltaY < 0 ? _zoom * 1.15 : _zoom / 1.15);
    }

    private void HandleChartPointerDown(PointerEventArgs args)
    {
        if (!EnablePan || _zoom <= 1)
        {
            return;
        }

        _chartPanning = true;
        _panStartClientX = args.ClientX;
        _panStartClientY = args.ClientY;
        _panStartOffsetX = _panX;
        _panStartOffsetY = _panY;
    }

    private void HandleChartPointerMove(PointerEventArgs args)
    {
        if (!_chartPanning || !EnablePan || _zoom <= 1)
        {
            return;
        }

        var dx = (args.ClientX - _panStartClientX) / Math.Max(1, LayoutWidth / _zoom);
        var dy = (args.ClientY - _panStartClientY) / Math.Max(1, LayoutHeight / _zoom);
        _panX = _panStartOffsetX + dx;
        _panY = _panStartOffsetY + dy;
        ClampPan();
        _ = InvokeAsync(StateHasChanged);
    }

    private void HandleChartPointerUp(PointerEventArgs args)
    {
        _ = args;
        _chartPanning = false;
    }
}
