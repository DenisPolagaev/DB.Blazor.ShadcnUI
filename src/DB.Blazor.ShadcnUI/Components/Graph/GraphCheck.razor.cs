using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphCheck : GraphComponentBase
{
    private int _done;
    private int _total;

    /// <summary>The tasks.</summary>
    [Parameter] public IReadOnlyList<GraphCheckItem> Items { get; set; } = [];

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
