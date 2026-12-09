using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageScrollerButton : ShadcnComponent
{
    /// <summary>The class list from the shadcn/ui <c>message-scroller.tsx</c>, verbatim.</summary>
    internal const string BaseClasses =
        "cn-message-scroller-button absolute inset-s-1/2 -translate-x-1/2 border-border bg-background text-foreground "
        + "transition-[translate,scale,opacity] duration-200 hover:bg-muted hover:text-foreground "
        + "data-[active=false]:pointer-events-none data-[active=false]:scale-95 data-[active=false]:opacity-0 "
        + "data-[active=false]:duration-400 data-[active=false]:ease-[cubic-bezier(0.7,0,0.84,0)] "
        + "data-[active=true]:translate-y-0 data-[active=true]:scale-100 data-[active=true]:opacity-100 "
        + "data-[active=true]:ease-[cubic-bezier(0.23,1,0.32,1)] "
        + "data-[direction=end]:bottom-4 data-[direction=end]:data-[active=false]:translate-y-full "
        + "data-[direction=start]:top-4 data-[direction=start]:data-[active=false]:-translate-y-full "
        + "rtl:translate-x-1/2 data-[direction=start]:[&_svg]:rotate-180";

    private MessageScroller? _root;

    /// <summary>The frame that owns the scroll state.</summary>
    [CascadingParameter] private MessageScroller? Root { get; set; }

    /// <summary>The edge this button scrolls toward, <c>end</c> by default.</summary>
    [Parameter] public MessageScrollerDirection Direction { get; set; } = MessageScrollerDirection.End;

    /// <summary>Forwarded to the underlying <see cref="Button"/>; <c>secondary</c> by default.</summary>
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Secondary;

    /// <summary>Forwarded to the underlying <see cref="Button"/>; <c>icon-sm</c> by default.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.IconSm;

    /// <summary>Native <c>type</c>; <c>button</c> so a form is never submitted by accident.</summary>
    [Parameter] public string Type { get; set; } = "button";

    /// <summary>Native <c>tabindex</c> while the button is active.</summary>
    [Parameter] public int TabIndex { get; set; }

    /// <summary>Runs before the scroll; the scroll still runs, like the primitive without <c>preventDefault</c>.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    /// <summary>Overrides the default arrow glyph and screen-reader label.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool IsActive => Root?.IsDirectionActive(Direction) ?? false;

    private string? Classes => MergeClass(BaseClasses);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.StateChanged += HandleStateChanged;
        }
    }

    private void HandleStateChanged() => _ = InvokeAsync(StateHasChanged);

    private async Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args)
    {
        // The primitive ignores a click on an inactive control (it is also inert).
        if (!IsActive || _root is null)
        {
            return;
        }

        await OnClick.InvokeAsync(args);

        if (Direction == MessageScrollerDirection.Start)
        {
            await _root.ScrollToStartAsync();
        }
        else
        {
            await _root.ScrollToEndAsync();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_root is not null)
        {
            _root.StateChanged -= HandleStateChanged;
        }

        GC.SuppressFinalize(this);
    }
}
