using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>ResizablePanel</c> (react-resizable-panels <c>Panel</c>): one region of a
/// <see cref="ResizablePanelGroup"/>.
/// </summary>
/// <remarks>
/// The panel does not carry a pixel width. Like the React library it is a flex child with
/// <c>flex-grow: &lt;percent&gt;; flex-basis: 0</c>, so the group keeps the panels proportional
/// when it is resized. <see cref="Size"/> makes the value controlled: it then overrides the
/// group's distribution, and every change is reported through <see cref="SizeChanged"/>.
/// </remarks>
public partial class ResizablePanel : ShadcnComponent
{
    private readonly string _generatedId = ShadcnId.New("resizable-panel");

    /// <summary>The owning group, injected by <see cref="ResizablePanelGroup"/>.</summary>
    [CascadingParameter]
    private ResizablePanelGroup? Owner { get; set; }

    /// <summary>Stable panel identifier, rendered as <c>data-panel-id</c>; generated when omitted.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>
    /// Initial size in percent. When omitted the panel takes an equal share of what the
    /// explicitly sized panels leave over.
    /// </summary>
    [Parameter]
    public double? DefaultSize { get; set; }

    /// <summary>Smallest size in percent the drag and the keyboard may shrink the panel to (10 by default).</summary>
    [Parameter]
    public double MinSize { get; set; } = 10d;

    /// <summary>Largest size in percent the drag and the keyboard may grow the panel to (100 by default).</summary>
    [Parameter]
    public double MaxSize { get; set; } = 100d;

    /// <summary>Lets the panel collapse below <see cref="MinSize"/> while the drag passes it.</summary>
    [Parameter]
    public bool Collapsible { get; set; }

    /// <summary>The size in percent a <see cref="Collapsible"/> panel snaps to when collapsed (0 by default).</summary>
    [Parameter]
    public double CollapsedSize { get; set; }

    /// <summary>Controlled size in percent; wins over the group's distribution.</summary>
    [Parameter]
    public double? Size { get; set; }

    /// <summary>Raised with the new percentage when the group recomputes the size.</summary>
    [Parameter]
    public EventCallback<double> SizeChanged { get; set; }

    /// <summary>The panel content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    internal string PanelId => Id ?? _generatedId;

    /// <summary>The percentage the panel renders: the controlled value first, then the group's share.</summary>
    internal double DisplaySize => Size ?? Owner?.GetSize(this) ?? DefaultSize ?? 100d;

    /// <summary>The share the panel shows before the group has computed its distribution.</summary>
    internal double FallbackSize => Size ?? DefaultSize ?? 100d;

    private string GrowText => DisplaySize.ToString("0.###", CultureInfo.InvariantCulture);

    private string? PanelStyle => StyleWith($"flex-grow: {GrowText}", "flex-basis: 0");

    /// <inheritdoc />
    protected override void OnInitialized() => Owner?.Register(this);

    internal Task NotifySizeAsync(double value) => SizeChanged.InvokeAsync(Math.Round(value, 3));

    /// <inheritdoc />
    public void Dispose() => Owner?.Unregister(this);


    private string? Classes => MergeClass("min-h-0 min-w-0 overflow-hidden");

}
