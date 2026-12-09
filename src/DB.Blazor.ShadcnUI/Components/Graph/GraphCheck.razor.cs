using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphCheck : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private int _done;
    private int _total;

    /// <summary>The tasks.</summary>
    [Parameter] public IReadOnlyList<GraphCheckItem> Items { get; set; } = [];

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        _total = 0;
        _done = 0;
        Count(Items);
    }

    private void Count(IReadOnlyList<GraphCheckItem> items)
    {
        foreach (var item in items)
        {
            _total++;
            if (item.Done)
            {
                _done++;
            }

            if (item.Items is { Count: > 0 })
            {
                Count(item.Items);
            }
        }
    }
}
