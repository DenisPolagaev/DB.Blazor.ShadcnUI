using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphCountdown : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private Timer? _timer;
    private bool _finished;

    /// <summary>The target instant.</summary>
    [Parameter] public DateTimeOffset? To { get; set; }

    /// <summary>What to show when the countdown reaches zero.</summary>
    [Parameter] public string Done { get; set; } = ShadcnLocalizer.Get("GraphDone");

    [Parameter] public string? Caption { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private string ValueText
    {
        get
        {
            if (To is not DateTimeOffset target)
            {
                return "00:00:00";
            }

            var remaining = target - DateTimeOffset.UtcNow;
            _finished = remaining <= TimeSpan.Zero;
            return _finished ? Done : Format(remaining);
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

    private static string Format(TimeSpan remaining)
    {
        var total = (long)Math.Max(0, Math.Floor(remaining.TotalSeconds));
        var days = total / 86_400;
        var hours = total % 86_400 / 3_600;
        var minutes = total % 3_600 / 60;
        var seconds = total % 60;
        var clock = $"{hours:00}:{minutes:00}:{seconds:00}";
        return days > 0 ? $"{days}d {clock}" : clock;
    }

    /// <summary>Stops the ticker.</summary>
    public ValueTask DisposeAsync()
    {
        _timer?.Dispose();
        _timer = null;
        return ValueTask.CompletedTask;
    }
}
