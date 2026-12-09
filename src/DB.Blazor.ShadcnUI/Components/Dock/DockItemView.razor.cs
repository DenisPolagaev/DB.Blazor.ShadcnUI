using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One rendered <see cref="DockItem"/>: the trigger (link or button), the badge, the active dot,
/// the tooltip and the optional persistent label. Shared by the data-driven <see cref="Dock"/> list
/// and by <see cref="DockIcon"/>.
/// </summary>
public partial class DockItemView
{


    /// <summary>The dock entry to render.</summary>
    [Parameter, EditorRequired] public DockItem Item { get; set; } = default!;

    /// <summary>The zero-based position in the dock, rendered as <c>data-index</c>.</summary>
    [Parameter] public int Index { get; set; }

    [CascadingParameter] private DockContext? Context { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "dock-item";

    private bool ShowLabels => Context?.ShowLabels ?? false;

    private bool ShowTooltip => !ShowLabels && !string.IsNullOrWhiteSpace(Item.Label);

    private RenderFragment PlainGlyph => builder =>
        builder.AddContent(
            0,
            string.IsNullOrWhiteSpace(Item.Label)
                ? "•"
                : System.Globalization.StringInfo.GetNextTextElement(Item.Label));

}
