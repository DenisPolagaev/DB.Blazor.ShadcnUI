using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>ResizableHandle</c> (react-resizable-panels <c>Separator</c>): the draggable
/// divider between two <see cref="ResizablePanel"/>s.
/// </summary>
/// <remarks>
/// <para>
/// The pointer drag lives in <c>dp-resizable.js</c>; this component owns the low-frequency
/// interactions: the ARIA value, the keyboard (<c>Arrow</c> ±1 %, <c>Shift</c> ±10 %, <c>Home</c>
/// / <c>End</c> to the bounds, <c>Enter</c> / <c>Space</c> to toggle a collapsible panel) and the
/// double-click reset.
/// </para>
/// <para>
/// <c>aria-orientation</c> describes the handle itself, not the group: a horizontal group gets a
/// vertical separator and vice versa — the inverted value the shadcn class list keys on.
/// </para>
/// </remarks>
public partial class ResizableHandle : ShadcnComponent
{
    /// <summary>The owning group, injected by <see cref="ResizablePanelGroup"/>.</summary>
    [CascadingParameter]
    private ResizablePanelGroup? Group { get; set; }

    /// <summary>Renders the visible grip (<c>cn-resizable-handle-icon</c>).</summary>
    [Parameter]
    public bool WithHandle { get; set; }

    /// <summary>Freezes the handle: no drag, no keyboard, not focusable.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Extra content after the grip (the React component spreads <c>children</c> too).</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Accessible name of the resize separator. When <c>null</c> (the default) the localized
    /// "Resize {n}" string is used, with <c>n</c> the one-based handle position in the group. The
    /// label is announced with the separator role and its <c>aria-valuenow/min/max</c>; keyboard
    /// resizing is always available (Arrow ±1%, Shift+Arrow ±10%, Home/End to the bounds,
    /// Enter/Space to collapse or restore a collapsible neighbour).
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The divider this handle represents, as registered by the group.</summary>
    private int Index => Group?.HandleIndex(this) ?? -1;

    /// <summary>The panel before the divider: the one <c>aria-valuenow</c> describes.</summary>
    private ResizablePanel? Target => Group?.PanelBefore(Index);

    /// <summary>The axis of the handle itself: a horizontal group gets a vertical separator.</summary>
    private string OrientationValue => Group?.IsHorizontal == false ? "horizontal" : "vertical";

    private string ValueNow => Format(ValueNowPercentage);

    private double ValueNowPercentage =>
        Group is { HasSizes: true } group ? group.GetSizeAt(Index) : Target?.DefaultSize ?? 50d;

    private string ValueMin => Format(Target?.MinSize ?? 0d);

    private string ValueMax => Format(Target?.MaxSize ?? 100d);

    private string EffectiveAriaLabel =>
        AriaLabel ?? ShadcnLocalizer.Format("Resize {0}", Math.Max(1, Index + 1));

    /// <inheritdoc />
    protected override void OnInitialized() => Group?.Register(this);

    /// <inheritdoc />
    public void Dispose() => Group?.Unregister(this);

    private static string Format(double value) => Math.Round(value).ToString("0", CultureInfo.InvariantCulture);

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled || Index < 0 || Group is not { } group)
        {
            return;
        }

        var step = args.ShiftKey ? 10d : 1d;
        var horizontal = group.IsHorizontal;
        switch (args.Key)
        {
            case "ArrowRight" when horizontal:
            case "ArrowDown" when !horizontal:
                await group.ResizeByAsync(Index, step);
                break;
            case "ArrowLeft" when horizontal:
            case "ArrowUp" when !horizontal:
                await group.ResizeByAsync(Index, -step);
                break;
            case "Home":
                await group.ResizeToEdgeAsync(Index, toMinimum: true);
                break;
            case "End":
                await group.ResizeToEdgeAsync(Index, toMinimum: false);
                break;
            case "Enter" or " ":
                await group.ToggleCollapseAsync(Index);
                break;
        }
    }

    private async Task HandleDoubleClickAsync()
    {
        if (Disabled || Group is not { } group)
        {
            return;
        }

        await group.ResetAsync();
    }


    private string? Classes => MergeClass("cn-resizable-handle relative flex w-px items-center justify-center bg-border ring-offset-background after:absolute after:inset-y-0 after:left-1/2 after:w-1 after:-translate-x-1/2 focus-visible:ring-1 focus-visible:ring-ring focus-visible:outline-hidden aria-[orientation=horizontal]:h-px aria-[orientation=horizontal]:w-full aria-[orientation=horizontal]:after:left-0 aria-[orientation=horizontal]:after:h-1 aria-[orientation=horizontal]:after:w-full aria-[orientation=horizontal]:after:translate-x-0 aria-[orientation=horizontal]:after:-translate-y-1/2 [&[aria-orientation=horizontal]>div]:rotate-90");

}
