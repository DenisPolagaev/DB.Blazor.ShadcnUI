using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>SheetContent</c>: a modal panel docked to one edge.</summary>
public partial class SheetContent : ShadcnOverlayBase
{
    private ElementReference _panel;

    /// <summary>The sheet root this content belongs to.</summary>
    [CascadingParameter]
    public Sheet? Root { get; set; }

    /// <summary>Sheet body.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Returns focus to the element that opened the sheet when it closes; <see langword="true"/>
    /// by default.
    /// </summary>
    [Parameter]
    public bool RestoreFocus { get; set; } = true;

    /// <summary>
    /// Keeps Tab inside the panel while it is open; <see langword="true"/> by default. When
    /// <see langword="false"/> Tab moves through the page normally.
    /// </summary>
    [Parameter]
    public bool TrapFocus { get; set; } = true;

    /// <summary>
    /// Accessible name of the panel. When set it takes precedence over the generated
    /// <c>aria-labelledby</c>.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Text direction of the panel: <c>ltr</c>, <c>rtl</c> or <see langword="null"/>.</summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender) =>
        SyncAsync(_panel, Root?.ContentId, Root?.IsVisible == true, TrapFocus, RestoreFocus);

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => Root?.CloseAsync() ?? Task.CompletedTask;

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;
}
