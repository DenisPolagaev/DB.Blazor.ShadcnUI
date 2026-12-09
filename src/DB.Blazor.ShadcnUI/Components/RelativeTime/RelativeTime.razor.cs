using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class RelativeTime : ShadcnComponent
{
    private Timer? _timer;
    private TimeSpan _interval;
    private bool _rendered;
    private bool _disposed;

    /// <summary>The instant to describe; <c>null</c> renders an empty <c>&lt;time&gt;</c>.</summary>
    [Parameter] public DateTimeOffset? Value { get; set; }

    /// <summary>Length of the phrase: long, short or narrow.</summary>
    [Parameter] public RelativeTimeStyle TimeStyle { get; set; } = RelativeTimeStyle.Long;

    /// <summary>Tick the phrase while the component is alive; one timer per instance.</summary>
    [Parameter] public bool UpdateAutomatically { get; set; } = true;

    /// <summary>How often the ticker re-renders; ignored when <see cref="Now"/> is set.</summary>
    [Parameter] public TimeSpan UpdateInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>A fixed “now”, for tests and deterministic previews; disables the ticker.</summary>
    [Parameter] public DateTimeOffset? Now { get; set; }

    /// <summary>The culture of the phrase and the tooltip; defaults to <see cref="ShadcnLocalizer.CurrentCulture"/>.</summary>
    [Parameter] public CultureInfo? Culture { get; set; }

    /// <summary>Render the absolute instant in the <c>title</c> attribute.</summary>
    [Parameter] public bool ShowTooltip { get; set; } = true;

    /// <summary>A standard .NET date/time format for the tooltip; <c>f</c> when omitted.</summary>
    [Parameter] public string? TooltipFormat { get; set; }

    /// <summary>An explicit accessible name; when omitted the visible phrase is the name.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    private CultureInfo EffectiveCulture => Culture ?? ShadcnLocalizer.CurrentCulture;

    private DateTimeOffset EffectiveNow => Now ?? DateTimeOffset.UtcNow;

    private string? Text => Value is { } value
        ? RelativeTimeFormatter.Format(value, EffectiveNow, TimeStyle, EffectiveCulture)
        : null;

    private string? Tooltip => ShowTooltip && Value is { } value
        ? value.ToString(TooltipFormat ?? "f", EffectiveCulture)
        : null;

    private string? DateTimeValue => Value?.ToString("O", CultureInfo.InvariantCulture);

    private string? Classes => MergeClass("cn-relative-time tabular-nums whitespace-nowrap");

    /// <summary>Formats a relative phrase without rendering; the public entry point for tests and hosts.</summary>
    /// <param name="value">The instant to describe.</param>
    /// <param name="now">The reference instant.</param>
    /// <param name="style">Phrase length; <c>long</c> when omitted.</param>
    /// <param name="culture">Phrase culture; the current localizer culture when omitted.</param>
    public static string Format(
        DateTimeOffset value,
        DateTimeOffset now,
        RelativeTimeStyle style = RelativeTimeStyle.Long,
        CultureInfo? culture = null) =>
        RelativeTimeFormatter.Format(value, now, style, culture ?? ShadcnLocalizer.CurrentCulture);

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        _rendered = true;
        StartTimer();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!_rendered)
        {
            return;
        }

        if (UpdateAutomatically && Now is null && UpdateInterval > TimeSpan.Zero)
        {
            if (_timer is null || _interval != UpdateInterval)
            {
                StartTimer();
            }
        }
        else
        {
            StopTimer();
        }
    }

    private void StartTimer()
    {
        StopTimer();
        if (_disposed || !UpdateAutomatically || Now is not null || UpdateInterval <= TimeSpan.Zero)
        {
            return;
        }

        _interval = UpdateInterval;
        _timer = new Timer(OnTick, null, _interval, _interval);
    }

    private void StopTimer()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void OnTick(object? state)
    {
        if (_disposed)
        {
            return;
        }

        _ = InvokeAsync(() =>
        {
            if (!_disposed)
            {
                StateHasChanged();
            }
        });
    }

    /// <summary>Stops the ticker.</summary>
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        StopTimer();
        return ValueTask.CompletedTask;
    }
}
