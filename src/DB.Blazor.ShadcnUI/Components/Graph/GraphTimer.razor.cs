using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphTimer : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private Timer? _timer;

    /// <summary>Elapsed time, relative time or the local clock.</summary>
    [Parameter] public GraphTimerKind Kind { get; set; } = GraphTimerKind.Elapsed;

    /// <summary>The origin instant for elapsed/ago.</summary>
    [Parameter] public DateTimeOffset? At { get; set; }

    [Parameter] public string? Caption { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private string ValueText => Kind switch
    {
        GraphTimerKind.Clock => DateTimeOffset.Now.ToString("HH:mm:ss", ShadcnLocalizer.CurrentCulture),
        GraphTimerKind.Ago => FormatAgo(Elapsed),
        _ => FormatHms(Elapsed),
    };

    private string Spoken => Kind switch
    {
        GraphTimerKind.Clock => ShadcnLocalizer.Format("GraphLocalTime", ValueText),
        GraphTimerKind.Ago => ValueText,
        _ => ShadcnLocalizer.Format("GraphElapsed", ValueText),
    };

    private TimeSpan Elapsed
    {
        get
        {
            if (At is not DateTimeOffset origin)
            {
                return TimeSpan.Zero;
            }

            var elapsed = DateTimeOffset.UtcNow - origin;
            return elapsed > TimeSpan.Zero ? elapsed : TimeSpan.Zero;
        }
    }

    protected override void OnAfterRender(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        _timer = new Timer(_ => _ = InvokeAsync(StateHasChanged), null, 1000, 1000);
    }

    private static string FormatHms(TimeSpan elapsed)
    {
        var total = (long)Math.Max(0, Math.Floor(elapsed.TotalSeconds));
        var days = total / 86_400;
        var hours = total % 86_400 / 3_600;
        var minutes = total % 3_600 / 60;
        var seconds = total % 60;
        var clock = $"{hours:00}:{minutes:00}:{seconds:00}";
        return days > 0 ? $"{days}d {clock}" : clock;
    }

    private static string FormatAgo(TimeSpan elapsed)
    {
        if (elapsed.TotalSeconds < 60)
        {
            return ShadcnLocalizer.Format("GraphSecondsAgo", Math.Max(0, (int)elapsed.TotalSeconds));
        }

        if (elapsed.TotalMinutes < 60)
        {
            return ShadcnLocalizer.Format("GraphMinutesAgo", (int)elapsed.TotalMinutes);
        }

        return elapsed.TotalHours < 48
            ? ShadcnLocalizer.Format("GraphHoursAgo", (int)elapsed.TotalHours)
            : ShadcnLocalizer.Format("GraphDaysAgo", (int)elapsed.TotalDays);
    }

    /// <summary>Stops the ticker.</summary>
    public ValueTask DisposeAsync()
    {
        _timer?.Dispose();
        _timer = null;
        return ValueTask.CompletedTask;
    }
}
