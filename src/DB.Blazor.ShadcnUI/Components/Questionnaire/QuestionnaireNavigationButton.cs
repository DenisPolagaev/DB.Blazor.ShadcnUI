using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Shared base of the four questionnaire navigation buttons. Each one is a real
/// <c>&lt;button&gt;</c> carrying the <c>buttonVariants</c> class list and the
/// <c>data-slot</c>/<c>data-size</c>/<c>data-variant</c> contract, plus the upstream visibility
/// state (invisible buttons are <c>hidden</c> and <c>inert</c>, like the primitive). The raw
/// element also gives the group an <see cref="ElementReference"/> for roving focus.
/// </summary>
public abstract class QuestionnaireNavigationButton : ShadcnComponent, IDisposable
{
    /// <summary>The rendered native button, focused by the action group's roving focus.</summary>
    protected ElementReference Element;

    [CascadingParameter]
    public Questionnaire? Root { get; set; }

    [CascadingParameter]
    private QuestionnaireActions? ActionsGroup { get; set; }

    /// <summary>Button variant, forwarded to <see cref="Button"/>; each part has its own default.</summary>
    /// <remarks>
    /// Nullable so a part can supply <see cref="DefaultVariant"/> without a computed parameter
    /// property (Blazor requires <c>[Parameter]</c> properties to be auto-properties, BL0007).
    /// </remarks>
    [Parameter]
    public ButtonVariant? Variant { get; set; }

    /// <summary>The variant actually forwarded: the consumer's value or the part's default.</summary>
    public ButtonVariant EffectiveVariant => Variant ?? DefaultVariant;

    /// <summary>The variant used when the consumer does not supply one.</summary>
    protected virtual ButtonVariant DefaultVariant => ButtonVariant.Default;

    /// <summary>Button size, forwarded to <see cref="Button"/>.</summary>
    [Parameter]
    public ButtonSize Size { get; set; } = ButtonSize.Default;

    /// <summary>Disables the button.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Consumer click handler, run before the navigation action.</summary>
    [Parameter]
    public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>Button content; falls back to the default label.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Whether the primitive would render the button visible.</summary>
    protected abstract bool Visible { get; }

    /// <summary>The <c>data-slot</c> of the button.</summary>
    protected abstract string Slot { get; }

    /// <summary>The placement classes of the button inside <see cref="QuestionnaireActions"/>.</summary>
    protected abstract string LayoutClasses { get; }

    /// <summary>The label used when the consumer passes no child content.</summary>
    protected abstract string DefaultLabel { get; }

    /// <summary>The navigation action the primitive attaches to the click.</summary>
    protected abstract Task NavigateAsync();

    /// <summary>The native button type.</summary>
    protected virtual string Type => "button";

    /// <summary>The keyboard shortcut the primitive advertises for the button.</summary>
    protected virtual string? KeyboardShortcut => null;

    /// <summary>The merged class list of the button.</summary>
    /// <remarks>
    /// A hidden action keeps its element (the roving-focus group registers it) but must not paint:
    /// the native <c>hidden</c> attribute loses to the button's own <c>display:flex</c>, so the
    /// primitive's hidden state is also written as the <c>hidden</c> class.
    /// </remarks>
    protected string? Classes => MergeClass(
        Cx(ButtonVariants.Get(EffectiveVariant, Size), LayoutClasses, Visible ? null : "hidden"));

    /// <summary>The rendered label.</summary>
    protected RenderFragment Content => ChildContent ?? (RenderFragment)(builder => builder.AddContent(0, DefaultLabel));

    /// <summary><c>aria-keyshortcuts</c>, only for a visible, enabled button.</summary>
    protected string? AriaKeyShortcuts => Visible && !Disabled ? KeyboardShortcut : null;

    /// <summary><c>aria-hidden</c> when the primitive would hide the button.</summary>
    protected string? AriaHidden => Visible ? null : "true";

    /// <summary>
    /// <c>tabindex</c> for the group's roving focus: exactly one visible, enabled action is in the
    /// tab order, and the arrow keys move that roving stop. Hidden buttons keep upstream's
    /// <c>-1</c>; outside a <see cref="QuestionnaireActions"/> group (or when the consumer supplies
    /// their own <c>tabindex</c>) the button keeps the native tab order.
    /// </summary>
    protected string? TabIndex
    {
        get
        {
            if (!Visible)
            {
                return "-1";
            }

            if (ActionsGroup is null || HasConsumerTabIndex)
            {
                return null;
            }

            return ActionsGroup.IsRovingTarget(this) ? "0" : "-1";
        }
    }

    /// <summary>True when <c>tabindex</c> came through <see cref="ShadcnComponent.AdditionalAttributes"/>.</summary>
    protected bool HasConsumerTabIndex =>
        AdditionalAttributes is not null && AdditionalAttributes.ContainsKey("tabindex");

    /// <summary><c>data-visible</c> render state.</summary>
    protected string? DataVisible => Visible ? "" : null;

    /// <summary><c>data-hidden</c> render state.</summary>
    protected string? DataHidden => Visible ? null : "";

    /// <summary><c>data-disabled</c> render state.</summary>
    protected string? DataDisabled => Disabled ? "" : null;

    /// <summary><c>data-status</c> render state: the active item's status, like the primitive.</summary>
    protected string? DataStatus => Root?.ActiveItemStatus?.ToDataValue();

    /// <summary>True when the button takes part in roving focus (visible and enabled).</summary>
    internal bool IsFocusable => Visible && !Disabled;

    /// <summary>Moves DOM focus to the button (the roving-focus target).</summary>
    internal ValueTask FocusAsync() => Element.FocusAsync();

    /// <summary>Asks the button to re-render after the group's roving target changed.</summary>
    internal void RequestRender() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Re-renders the button and completes once the render has been applied.</summary>
    internal Task RequestRenderAsync() => InvokeAsync(StateHasChanged);

    /// <summary>Arrow keys move focus between the visible, enabled actions of the group.</summary>
    internal Task HandleKeyDownAsync(KeyboardEventArgs args) =>
        ActionsGroup?.MoveFocusAsync(this, args.Key) ?? Task.CompletedTask;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        ActionsGroup?.Register(this);

        if (Root is not null)
        {
            Root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Runs the consumer click handler and then the navigation action.</summary>
    protected async Task HandleClickAsync(MouseEventArgs args)
    {
        if (Disabled)
        {
            return;
        }

        await OnClick.InvokeAsync(args);
        await NavigateAsync();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ActionsGroup?.Unregister(this);

        if (Root is not null)
        {
            Root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }
}
