using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Radix's <c>Collapsible</c>: controlled through <c>Open</c>/<c>OpenChanged</c>, uncontrolled with
/// <c>DefaultOpen</c>.
/// </summary>
/// <remarks>
/// Like the floating roots, closing is two-phase: <see cref="IsOpen"/> goes false at once (so the
/// content renders <c>data-state="closed"</c>), while <see cref="IsVisible"/> keeps it mounted for
/// <see cref="CloseAnimationMilliseconds"/> so the exit animation can run, then it is removed —
/// exactly like Radix without <c>forceMount</c>.
/// </remarks>
public partial class Collapsible : ShadcnComponent
{
    private bool _internalOpen;
    private bool _closing;
    private bool? _previousOpen;

    /// <summary>Controlled open state.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open change callback.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Initial state of an uncontrolled collapsible.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; }

    /// <summary>Disables the trigger.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Trigger + content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The id of the content panel, used by <c>aria-controls</c>.</summary>
    public string ContentId { get; private set; } = string.Empty;

    /// <summary>True when the content is shown.</summary>
    public bool IsOpen => OpenChanged.HasDelegate ? Open : _internalOpen;

    /// <summary>True while the content is rendered — open, or playing its exit animation.</summary>
    public bool IsVisible => IsOpen || _closing;

    /// <summary>
    /// True once <see cref="IsOpen"/> has changed at least once. The first render of an open panel
    /// has no measured height yet, so its height animation would resolve the CSS variable to
    /// <c>auto</c> and jump; <see cref="CollapsibleContent"/> skips the animation until this is set.
    /// </summary>
    internal bool AnimationsEnabled { get; private set; }

    /// <summary>How long the exit animation runs before the content is removed (nova uses 200 ms).</summary>
    protected virtual int CloseAnimationMilliseconds => 200;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _internalOpen = DefaultOpen;
        ContentId = $"{ElementId}-content";
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Controlled updates that bypass SetOpenAsync (the consumer rewrites Open) still have to
        // enable animations once the state actually changes.
        var open = IsOpen;
        if (_previousOpen is { } previous && previous != open)
        {
            AnimationsEnabled = true;
        }

        _previousOpen = open;
    }

    /// <summary>Opens the collapsible.</summary>
    public Task ShowAsync() => SetOpenAsync(true);

    /// <summary>Closes the collapsible (with the exit animation).</summary>
    public Task CloseAsync() => SetOpenAsync(false);

    /// <summary>Flips the collapsible.</summary>
    public Task ToggleAsync() => SetOpenAsync(!IsOpen);

    internal async Task SetOpenAsync(bool value)
    {
        if (Disabled)
        {
            return;
        }

        if (value)
        {
            if (IsOpen && !_closing)
            {
                return;
            }

            AnimationsEnabled = true;
            _closing = false;
            _internalOpen = true;
            if (OpenChanged.HasDelegate)
            {
                Open = true;
            }

            await OpenChanged.InvokeAsync(true);
            await InvokeAsync(StateHasChanged);
            return;
        }

        if (!IsOpen || _closing)
        {
            return;
        }

        // `IsOpen` goes false at once (data-state="closed", the exit animation runs) while
        // `IsVisible` keeps the content mounted until the animation delay elapses.
        AnimationsEnabled = true;
        _closing = true;
        _internalOpen = false;
        if (OpenChanged.HasDelegate)
        {
            Open = false;
        }

        await OpenChanged.InvokeAsync(false);
        await InvokeAsync(StateHasChanged);

        await Task.Delay(CloseAnimationMilliseconds);

        _closing = false;
        await InvokeAsync(StateHasChanged);
    }
}
